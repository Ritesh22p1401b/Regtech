using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Application.Library;
using Regtech.Domain.Auditing;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Risk
{
    /// <summary>
    /// RBIA risk assessment and planning for one regulated entity: audit universe, risk register, controls, prior
    /// findings, coverage, methodology, assessments, the Annual Audit Plan and engagement audit programmes.
    /// Every method checks organisation membership and role here; pages only display.
    /// </summary>
    public sealed partial class RiskService : ServiceBase
    {
        internal const OrganisationRole Preparers = OrganisationRole.Auditor | OrganisationRole.AuditManager | OrganisationRole.EngagementPartner;
        internal const OrganisationRole Approvers = OrganisationRole.AuditManager | OrganisationRole.EngagementPartner;
        internal const OrganisationRole Publishers = OrganisationRole.EngagementPartner;
        internal const OrganisationRole MethodologyDrafters = OrganisationRole.AuditManager | OrganisationRole.EngagementPartner;

        /// <summary>Para 22: assess at least annually.</summary>
        public const int StaleAfterMonths = 12;

        private readonly RegulatoryLibraryService _library;

        internal RiskService(ReguAuditDbContext db, AccessControl access, RegulatoryLibraryService library) : base(db, access)
        {
            _library = library;
        }

        internal static DateTime Today => DateTime.UtcNow.Date;

        // ================================================================ access

        private sealed class EntityScope
        {
            public RegulatedEntity Entity;
            public OrganisationMember Member;
            public bool Has(OrganisationRole roles) => Member.Roles.HasAny(roles);
        }

        /// <summary>Any active member other than a client contributor alone may view; foreign and missing ids are denied alike.</summary>
        private EntityScope Scope(Guid entityId, string operation, OrganisationRole requires = OrganisationRole.None, string entityType = "RegulatedEntity", object entityKey = null)
        {
            var entity = Db.RegulatedEntities.AsNoTracking().SingleOrDefault(e => e.Id == entityId);
            if (entity == null) throw Access.Deny(null, entityType, entityKey ?? entityId, operation + ": not found");
            var member = Access.RequireRole(entity.OrganisationId, OrganisationRole.None, entityType, entityKey ?? entityId, operation);
            if (requires != OrganisationRole.None && !member.Roles.HasAny(requires))
                throw Access.Deny(entity.OrganisationId, entityType, entityKey ?? entityId, operation + ": requires " + requires);
            return new EntityScope { Entity = entity, Member = member };
        }

        private static RiskPermissions PermissionsOf(EntityScope s) => new RiskPermissions
        {
            CanPrepare = s.Has(Preparers),
            CanApprove = s.Has(Approvers),
            CanPublish = s.Has(Publishers),
            CanDraftMethodology = s.Has(MethodologyDrafters),
            IsRiskManager = s.Has(OrganisationRole.RiskManager)
        };

        private static RiskEntityHeader HeaderOf(EntityScope s) => new RiskEntityHeader
        {
            EntityId = s.Entity.Id,
            OrganisationId = s.Entity.OrganisationId,
            EntityName = s.Entity.LegalName,
            Category = s.Entity.Category,
            RbiBasisApplies = RbiaTemplates.RbiBasisApplies(s.Entity.Category),
            ApplicabilityNote = RbiaTemplates.ApplicabilityNote(s.Entity.Category),
            Permissions = PermissionsOf(s)
        };

        /// <summary>Four-eyes: the person who prepared or submitted something may not approve it.</summary>
        private void RequireDifferentPerson(Guid organisationId, string entityType, Guid id, string operation, params string[] earlierUserIds)
        {
            if (earlierUserIds.Any(u => u != null && u == Access.CurrentUserId))
                throw Access.Deny(organisationId, entityType, id, operation + ": the preparer or submitter may not decide (four-eyes)");
        }

        private Dictionary<string, string> Names(IEnumerable<string> userIds)
        {
            var ids = userIds.Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList();
            return Db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionary(u => u.Id, u => u.DisplayName);
        }

        private static string Name(Dictionary<string, string> names, string userId) =>
            userId != null && names.TryGetValue(userId, out var n) ? n : null;

        private static void SetRowVersion<T>(DbContext db, T entity, byte[] rowVersion) where T : class
        {
            if (rowVersion != null) db.Entry(entity).Property("RowVersion").OriginalValue = rowVersion;
        }

        // ================================================================ entities and dashboard

        /// <summary>Entities whose risk pages the user may open (any organisation where they are a non-client member).</summary>
        public IReadOnlyList<RiskEntityOption> ListEntities()
        {
            var userId = Access.CurrentUserId;
            var orgs = Db.OrganisationMembers.AsNoTracking().Where(m => m.UserId == userId && m.IsActive).ToList()
                .Where(m => (m.Roles & ~OrganisationRole.ClientContributor) != 0).Select(m => m.OrganisationId).ToList();
            return (from e in Db.RegulatedEntities.AsNoTracking()
                    join o in Db.Organisations.AsNoTracking() on e.OrganisationId equals o.Id
                    where orgs.Contains(e.OrganisationId) && e.IsActive && o.IsActive
                    orderby o.Name, e.LegalName
                    select new RiskEntityOption { EntityId = e.Id, OrganisationName = o.Name, EntityName = e.LegalName, Category = e.Category }).ToList();
        }

        public RiskDashboard GetDashboard(Guid entityId)
        {
            var s = Scope(entityId, "GetRiskDashboard");
            var rows = UniverseRows(entityId);
            var active = rows.Where(r => r.IsActive).ToList();
            var current = CurrentMethodology(entityId);
            var cells = current == null
                ? RbiaTemplates.Para17Cells.Select(c => new MatrixCell { Inherent = c.Inherent, Control = c.Control, Label = c.Label, Rating = c.Rating }).ToList()
                : Db.MatrixCells.AsNoTracking().Where(c => c.MethodologyId == current.Id).ToList();
            var approved = ApprovedAssessments(entityId);

            var heat = cells.OrderByDescending(c => c.Inherent).ThenBy(c => c.Control).Select(c => new HeatCell
            {
                Inherent = c.Inherent, Control = c.Control, Label = c.Label, Rating = c.Rating,
                Count = approved.Count(a => a.InherentLevel == c.Inherent && a.ControlLevel == c.Control && active.Any(r => r.Id == a.UniverseItemId))
            }).ToList();

            return new RiskDashboard
            {
                Header = HeaderOf(s),
                CurrentMethodology = current == null ? null : Summary(current),
                Methodologies = Db.RiskMethodologies.AsNoTracking().Where(m => m.RegulatedEntityId == entityId).OrderByDescending(m => m.VersionNumber).ToList().Select(Summary).ToList(),
                UniverseCount = active.Count,
                AssessedCount = active.Count(r => r.Rating != null),
                StaleCount = active.Count(r => r.IsStale),
                Unassessed = active.Where(r => r.Rating == null).ToList(),
                Overdue = active.Where(r => r.IsOverdue).OrderBy(r => r.DueDate).ToList(),
                Escalated = active.Where(r => r.Escalated || r.FullTesting).ToList(),
                ByRating = Enum.GetValues(typeof(OverallRating)).Cast<OverallRating>().ToDictionary(r => r, r => active.Count(x => x.Rating == r)),
                Heat = heat,
                Pending = Pending(s),
                Plans = Db.AuditPlans.AsNoTracking().Where(p => p.RegulatedEntityId == entityId).OrderByDescending(p => p.PeriodStart).ToList()
                    .Select(p => new PlanSummary
                    {
                        Id = p.Id, Title = p.Title, PeriodStart = p.PeriodStart, PeriodEnd = p.PeriodEnd, Status = p.Status,
                        IncludedItems = Db.AuditPlanItems.Count(i => i.PlanId == p.Id && i.Included)
                    }).ToList(),
                ApprovedControls = Db.Controls.Count(c => c.RegulatedEntityId == entityId && c.Status == ControlStatus.Approved),
                DraftControls = Db.Controls.Count(c => c.RegulatedEntityId == entityId && c.Status == ControlStatus.Draft)
            };
        }

        private List<PendingRiskItem> Pending(EntityScope s)
        {
            var entityId = s.Entity.Id;
            var list = new List<PendingRiskItem>();
            var methodologies = Db.RiskMethodologies.AsNoTracking().Where(m => m.RegulatedEntityId == entityId && m.Status == MethodologyStatus.Submitted).ToList();
            var assessments = (from a in Db.RiskAssessments.AsNoTracking()
                               join u in Db.UniverseItems.AsNoTracking() on a.UniverseItemId equals u.Id
                               where a.RegulatedEntityId == entityId && (a.Status == AssessmentStatus.Submitted || a.OverrideStatus == OverrideStatus.Pending)
                               select new { a, u.Code, u.Name }).ToList();
            var plans = Db.AuditPlans.AsNoTracking().Where(p => p.RegulatedEntityId == entityId && p.Status == PlanStatus.Submitted).ToList();
            var controls = Db.Controls.AsNoTracking().Where(c => c.RegulatedEntityId == entityId && c.Status == ControlStatus.Draft).ToList();
            var names = Names(methodologies.Select(m => m.SubmittedByUserId).Concat(assessments.Select(x => x.a.SubmittedByUserId))
                .Concat(assessments.Select(x => x.a.OverrideProposedByUserId)).Concat(plans.Select(p => p.SubmittedByUserId)).Concat(controls.Select(c => c.CreatedByUserId)));

            list.AddRange(methodologies.Select(m => new PendingRiskItem { Kind = "Methodology approval", Title = m.Name + " v" + m.VersionNumber, Url = "/Risk/Methodology?id=" + m.Id, By = Name(names, m.SubmittedByUserId), Since = m.SubmittedUtc }));
            list.AddRange(assessments.Where(x => x.a.Status == AssessmentStatus.Submitted).Select(x => new PendingRiskItem { Kind = "Assessment approval", Title = x.Code + " " + x.Name, Url = "/Risk/Assessment?id=" + x.a.Id, By = Name(names, x.a.SubmittedByUserId), Since = x.a.SubmittedUtc }));
            list.AddRange(assessments.Where(x => x.a.OverrideStatus == OverrideStatus.Pending).Select(x => new PendingRiskItem { Kind = "Risk override", Title = x.Code + " " + x.Name + " → " + x.a.OverrideRating, Url = "/Risk/Assessment?id=" + x.a.Id, By = Name(names, x.a.OverrideProposedByUserId) }));
            list.AddRange(plans.Select(p => new PendingRiskItem { Kind = "Plan publication", Title = p.Title, Url = "/Risk/Plan?id=" + p.Id, By = Name(names, p.SubmittedByUserId), Since = p.SubmittedUtc }));
            list.AddRange(controls.Select(c => new PendingRiskItem { Kind = "Control approval", Title = c.Code + " " + c.Title, Url = "/Risk/Controls?entity=" + entityId, By = Name(names, c.CreatedByUserId), Since = c.CreatedUtc }));
            return list;
        }

        private static MethodologySummary Summary(RiskMethodology m) => new MethodologySummary
        {
            Id = m.Id, VersionNumber = m.VersionNumber, Name = m.Name, Basis = m.Basis, Status = m.Status, ApprovedUtc = m.ApprovedUtc, BoardApprovalReference = m.BoardApprovalReference
        };

        internal RiskMethodology CurrentMethodology(Guid entityId) =>
            Db.RiskMethodologies.AsNoTracking().Where(m => m.RegulatedEntityId == entityId && m.Status == MethodologyStatus.Approved)
                .OrderByDescending(m => m.VersionNumber).FirstOrDefault();

        private List<RiskAssessment> ApprovedAssessments(Guid entityId) =>
            Db.RiskAssessments.AsNoTracking().Where(a => a.RegulatedEntityId == entityId && a.Status == AssessmentStatus.Approved).ToList();

        /// <summary>Universe rows with their current approved rating, coverage and derived due date (never stored).</summary>
        internal List<UniverseRow> UniverseRows(Guid entityId)
        {
            var items = Db.UniverseItems.AsNoTracking().Where(i => i.RegulatedEntityId == entityId).OrderBy(i => i.Code).ToList();
            var units = Db.BusinessUnits.AsNoTracking().Where(u => u.RegulatedEntityId == entityId).ToDictionary(u => u.Id, u => u.Code + " " + u.Name);
            var approved = ApprovedAssessments(entityId).ToDictionary(a => a.UniverseItemId);
            var open = Db.RiskAssessments.AsNoTracking().Where(a => a.RegulatedEntityId == entityId && (a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Submitted))
                .Select(a => a.UniverseItemId).ToList();
            var itemIds = items.Select(i => i.Id).ToList();
            var lastAudited = Db.Coverage.AsNoTracking().Where(c => itemIds.Contains(c.UniverseItemId)).GroupBy(c => c.UniverseItemId)
                .Select(g => new { g.Key, Last = g.Max(c => c.CompletedOn) }).ToDictionary(x => x.Key, x => (DateTime?)x.Last);
            var openFindings = Db.PriorFindings.AsNoTracking().Where(f => itemIds.Contains(f.UniverseItemId) && f.Status == PriorFindingStatus.Open)
                .GroupBy(f => f.UniverseItemId).Select(g => new { g.Key, Count = g.Count() }).ToDictionary(x => x.Key, x => x.Count);
            var current = CurrentMethodology(entityId);
            var methodologies = Db.RiskMethodologies.AsNoTracking().Where(m => m.RegulatedEntityId == entityId).ToDictionary(m => m.Id);
            var today = Today;

            return items.Select(i =>
            {
                approved.TryGetValue(i.Id, out var a);
                lastAudited.TryGetValue(i.Id, out var last);
                var row = new UniverseRow
                {
                    Id = i.Id, Code = i.Code, Name = i.Name, Kind = i.Kind, RiskOwner = i.RiskOwner, IsActive = i.IsActive,
                    BusinessUnitName = i.BusinessUnitId != null && units.TryGetValue(i.BusinessUnitId.Value, out var un) ? un : null,
                    LastAudited = last,
                    OpenPriorFindings = openFindings.TryGetValue(i.Id, out var of) ? of : 0,
                    HasOpenAssessment = open.Contains(i.Id)
                };
                if (a != null)
                {
                    row.AssessmentId = a.Id;
                    row.Rating = a.EffectiveRating;
                    row.CellLabel = a.CellLabel;
                    row.Trend = a.Trend;
                    row.Escalated = a.Escalated;
                    row.FullTesting = a.FullTesting;
                    row.OverrideApplied = a.OverrideStatus == OverrideStatus.Approved;
                    row.AssessedOn = a.AsOfDate;
                    row.IsStale = a.AsOfDate.AddMonths(StaleAfterMonths) < today;
                    var m = current ?? (methodologies.TryGetValue(a.MethodologyId, out var am) ? am : null);
                    if (m != null && row.Rating != null)
                    {
                        row.FrequencyMonths = RbiaEngine.FrequencyMonths(m.FrequencyFor(row.Rating.Value), m.MaxIntervalMonths);
                        row.DueDate = RbiaEngine.DueDate(last, row.FrequencyMonths, today);
                        row.IsOverdue = last != null && row.DueDate < today;
                    }
                }
                return row;
            }).ToList();
        }

        // ================================================================ audit universe

        public UniverseView GetUniverse(Guid entityId)
        {
            var s = Scope(entityId, "GetUniverse");
            var units = Units(entityId);
            var used = Db.UniverseItems.AsNoTracking().Where(i => i.RegulatedEntityId == entityId && i.BusinessUnitId != null).Select(i => i.BusinessUnitId.Value).ToList();
            return new UniverseView
            {
                Header = HeaderOf(s),
                Items = UniverseRows(entityId),
                Units = units,
                UnitsNotInUniverse = units.Count(u => !used.Contains(u.Id))
            };
        }

        private List<UnitOption> Units(Guid entityId) =>
            Db.BusinessUnits.AsNoTracking().Where(u => u.RegulatedEntityId == entityId && u.IsActive).OrderBy(u => u.Code)
                .Select(u => new UnitOption { Id = u.Id, Code = u.Code, Name = u.Name, UnitType = u.UnitType }).ToList();

        private void ValidateItem(Guid entityId, UniverseItemInput input, out string code, out string name)
        {
            code = Validation.Clean(input.Code);
            name = Validation.Clean(input.Name);
            var unitId = input.BusinessUnitId;
            new Validation()
                .Required(code, "Code", AuditUniverseItem.CodeMaxLength)
                .Required(name, "Name", AuditUniverseItem.NameMaxLength)
                .Optional(Validation.Clean(input.Description), "Description", AuditUniverseItem.DescriptionMaxLength)
                .Optional(Validation.Clean(input.RiskOwner), "Risk owner", AuditUniverseItem.OwnerMaxLength)
                .Defined(input.Kind, "Kind")
                .Check(unitId == null || Db.BusinessUnits.Any(u => u.Id == unitId && u.RegulatedEntityId == entityId), "The business unit must belong to this entity.")
                .ThrowIfInvalid();
        }

        public Guid CreateUniverseItem(Guid entityId, UniverseItemInput input)
        {
            var s = Scope(entityId, "CreateUniverseItem", Preparers);
            ValidateItem(entityId, input, out var code, out var name);
            var item = new AuditUniverseItem
            {
                Id = Guid.NewGuid(), OrganisationId = s.Entity.OrganisationId, RegulatedEntityId = entityId, BusinessUnitId = input.BusinessUnitId,
                Kind = input.Kind, Code = code, Name = name, Description = Validation.Clean(input.Description), RiskOwner = Validation.Clean(input.RiskOwner),
                IsActive = true, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.UniverseItems.Add(item);
                Db.SaveChanges();
                Audit(AuditActions.UniverseItemCreated, item.OrganisationId, "UniverseItem", item.Id, "Entity=" + entityId + "; Kind=" + item.Kind + "; Code=" + item.Code);
                return item.Id;
            }, "An audit universe item with this code already exists for the entity.");
        }

        /// <summary>Adds every active branch or unit of the entity that is not yet in the universe. Returns how many were added.</summary>
        public int AddUnitsToUniverse(Guid entityId)
        {
            var s = Scope(entityId, "AddUnitsToUniverse", Preparers);
            var used = Db.UniverseItems.Where(i => i.RegulatedEntityId == entityId).Select(i => new { i.BusinessUnitId, i.Code }).ToList();
            var add = Units(entityId).Where(u => used.All(x => x.BusinessUnitId != u.Id && !string.Equals(x.Code, u.Code, StringComparison.OrdinalIgnoreCase))).ToList();
            return InTransaction(() =>
            {
                foreach (var u in add)
                {
                    var item = new AuditUniverseItem
                    {
                        Id = Guid.NewGuid(), OrganisationId = s.Entity.OrganisationId, RegulatedEntityId = entityId, BusinessUnitId = u.Id,
                        Kind = u.UnitType == BusinessUnitType.Branch ? UniverseItemKind.Branch : UniverseItemKind.BusinessUnit,
                        Code = u.Code, Name = u.Name, IsActive = true, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
                    };
                    Db.UniverseItems.Add(item);
                    Db.SaveChanges();
                    Audit(AuditActions.UniverseItemCreated, item.OrganisationId, "UniverseItem", item.Id, "Entity=" + entityId + "; FromUnit=" + u.Id + "; Code=" + item.Code);
                }
                return add.Count;
            });
        }

        private (AuditUniverseItem Item, EntityScope Scope) LoadItem(Guid itemId, string operation, OrganisationRole requires = OrganisationRole.None, bool tracking = false)
        {
            var item = (tracking ? Db.UniverseItems : Db.UniverseItems.AsNoTracking()).SingleOrDefault(i => i.Id == itemId);
            if (item == null) throw Access.Deny(null, "UniverseItem", itemId, operation + ": not found");
            return (item, Scope(item.RegulatedEntityId, operation, requires, "UniverseItem", itemId));
        }

        public void UpdateUniverseItem(Guid itemId, UniverseItemInput input, byte[] rowVersion)
        {
            var (item, _) = LoadItem(itemId, "UpdateUniverseItem", Preparers, tracking: true);
            ValidateItem(item.RegulatedEntityId, input, out var code, out var name);
            SetRowVersion(Db, item, rowVersion);
            item.Kind = input.Kind; item.Code = code; item.Name = name; item.BusinessUnitId = input.BusinessUnitId;
            item.Description = Validation.Clean(input.Description); item.RiskOwner = Validation.Clean(input.RiskOwner); item.IsActive = input.IsActive;
            item.UpdatedUtc = DateTime.UtcNow; item.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.UniverseItemUpdated, item.OrganisationId, "UniverseItem", item.Id, "Code=" + item.Code + "; Active=" + item.IsActive);
            }, "An audit universe item with this code already exists for the entity.");
        }

        public UniverseItemDetail GetUniverseItem(Guid itemId)
        {
            var (item, s) = LoadItem(itemId, "GetUniverseItem");
            var entityId = item.RegulatedEntityId;
            var risks = Db.RiskEntries.AsNoTracking().Where(r => r.UniverseItemId == itemId && r.IsActive).OrderBy(r => r.Title).ToList();
            var riskIds = risks.Select(r => r.Id).ToList();
            var links = (from l in Db.RiskControls.AsNoTracking()
                         join c in Db.Controls.AsNoTracking() on l.ControlId equals c.Id
                         where riskIds.Contains(l.RiskEntryId)
                         select new { l.RiskEntryId, c.Id, c.Code, c.Title, c.Status }).ToList();
            var assessments = Db.RiskAssessments.AsNoTracking().Where(a => a.UniverseItemId == itemId).OrderByDescending(a => a.CreatedUtc).ToList();
            var versions = Db.RiskMethodologies.AsNoTracking().Where(m => m.RegulatedEntityId == entityId).ToDictionary(m => m.Id, m => m.VersionNumber);
            var names = Names(risks.Select(r => r.RmRatedByUserId).Concat(assessments.Select(a => a.CreatedByUserId)).Concat(assessments.Select(a => a.ApprovedByUserId)));
            var coverage = (from c in Db.Coverage.AsNoTracking()
                            where c.UniverseItemId == itemId
                            join e in Db.Engagements.AsNoTracking() on c.EngagementId equals e.Id into ej
                            from e in ej.DefaultIfEmpty()
                            orderby c.CompletedOn descending
                            select new CoverageView { Id = c.Id, EngagementId = c.EngagementId, EngagementReference = e == null ? null : e.Reference, PeriodFrom = c.PeriodFrom, PeriodTo = c.PeriodTo, CompletedOn = c.CompletedOn, Note = c.Note }).ToList();
            var current = CurrentMethodology(entityId);
            var hasOpen = assessments.Any(a => a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Submitted);
            var prepare = s.Has(Preparers);

            return new UniverseItemDetail
            {
                Header = HeaderOf(s),
                Id = item.Id, Kind = item.Kind, Code = item.Code, Name = item.Name, Description = item.Description, BusinessUnitId = item.BusinessUnitId,
                RiskOwner = item.RiskOwner, IsActive = item.IsActive, RowVersion = item.RowVersion,
                Status = UniverseRows(entityId).Single(r => r.Id == itemId),
                Risks = risks.Select(r => new RiskEntryView
                {
                    Id = r.Id, Title = r.Title, Description = r.Description, Category = r.Category, RiskOwner = r.RiskOwner,
                    RmRating = r.RmRating, RmNote = r.RmNote, RmRatedUtc = r.RmRatedUtc, RmRatedBy = Name(names, r.RmRatedByUserId), RowVersion = r.RowVersion,
                    Controls = links.Where(l => l.RiskEntryId == r.Id).Select(l => new ControlSummary { Id = l.Id, Code = l.Code, Title = l.Title, Status = l.Status }).ToList()
                }).ToList(),
                PriorFindings = Db.PriorFindings.AsNoTracking().Where(f => f.UniverseItemId == itemId).OrderByDescending(f => f.ReportedOn).ToList()
                    .Select(f => new PriorFindingView { Id = f.Id, Reference = f.Reference, Title = f.Title, Rating = f.Rating, ReportedOn = f.ReportedOn, Status = f.Status, ClosedOn = f.ClosedOn, Source = f.Source }).ToList(),
                Coverage = coverage,
                Assessments = assessments.Select(a => new AssessmentSummary
                {
                    Id = a.Id, Status = a.Status, AsOfDate = a.AsOfDate, MethodologyVersion = versions.TryGetValue(a.MethodologyId, out var v) ? v : 0,
                    CalculatedRating = a.CalculatedRating, EffectiveRating = a.EffectiveRating, CellLabel = a.CellLabel, OverrideStatus = a.OverrideStatus,
                    PreparedBy = Name(names, a.CreatedByUserId), ApprovedBy = Name(names, a.ApprovedByUserId)
                }).ToList(),
                LinkableControls = Db.Controls.AsNoTracking().Where(c => c.RegulatedEntityId == entityId && c.Status != ControlStatus.Retired).OrderBy(c => c.Code)
                    .Select(c => new ControlSummary { Id = c.Id, Code = c.Code, Title = c.Title, Status = c.Status }).ToList(),
                Engagements = Db.Engagements.AsNoTracking().Where(e => e.RegulatedEntityId == entityId).OrderByDescending(e => e.PeriodStart)
                    .Select(e => new EngagementOption { Id = e.Id, Reference = e.Reference, Title = e.Title }).ToList(),
                Units = Units(entityId),
                CanStartAssessment = prepare && item.IsActive && current != null && !hasOpen,
                CannotStartReason = !prepare ? null
                    : !item.IsActive ? "The item is inactive."
                    : current == null ? "No approved methodology yet."
                    : hasOpen ? "An assessment is already open for this item." : null
            };
        }

        // ================================================================ risk register

        private static void ValidateRisk(RiskEntryInput input) => new Validation()
            .Required(Validation.Clean(input.Title), "Title", RiskRegisterEntry.TitleMaxLength)
            .Optional(Validation.Clean(input.Description), "Description", RiskRegisterEntry.TextMaxLength)
            .Optional(Validation.Clean(input.Category), "Category", RiskRegisterEntry.CategoryMaxLength)
            .Optional(Validation.Clean(input.RiskOwner), "Risk owner", RiskRegisterEntry.OwnerMaxLength)
            .ThrowIfInvalid();

        public Guid AddRisk(Guid itemId, RiskEntryInput input)
        {
            var (item, _) = LoadItem(itemId, "AddRisk", Preparers);
            ValidateRisk(input);
            var risk = new RiskRegisterEntry
            {
                Id = Guid.NewGuid(), OrganisationId = item.OrganisationId, RegulatedEntityId = item.RegulatedEntityId, UniverseItemId = itemId,
                Title = Validation.Clean(input.Title), Description = Validation.Clean(input.Description), Category = Validation.Clean(input.Category),
                RiskOwner = Validation.Clean(input.RiskOwner), IsActive = true, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.RiskEntries.Add(risk);
                Db.SaveChanges();
                Audit(AuditActions.RiskEntryCreated, risk.OrganisationId, "RiskEntry", risk.Id, "Item=" + itemId);
                return risk.Id;
            });
        }

        private (RiskRegisterEntry Risk, EntityScope Scope) LoadRisk(Guid riskId, string operation, OrganisationRole requires)
        {
            var risk = Db.RiskEntries.SingleOrDefault(r => r.Id == riskId);
            if (risk == null) throw Access.Deny(null, "RiskEntry", riskId, operation + ": not found");
            return (risk, Scope(risk.RegulatedEntityId, operation, requires, "RiskEntry", riskId));
        }

        public void UpdateRisk(Guid riskId, RiskEntryInput input, bool isActive, byte[] rowVersion)
        {
            var (risk, _) = LoadRisk(riskId, "UpdateRisk", Preparers);
            ValidateRisk(input);
            SetRowVersion(Db, risk, rowVersion);
            risk.Title = Validation.Clean(input.Title); risk.Description = Validation.Clean(input.Description);
            risk.Category = Validation.Clean(input.Category); risk.RiskOwner = Validation.Clean(input.RiskOwner); risk.IsActive = isActive;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.RiskEntryUpdated, risk.OrganisationId, "RiskEntry", risk.Id, "Active=" + isActive);
            });
        }

        /// <summary>The Risk Management function's own rating (para 13). Only risk managers set it; internal audit cannot.</summary>
        public void SetRiskManagementRating(Guid riskId, RiskLevel? rating, string note, byte[] rowVersion)
        {
            var (risk, _) = LoadRisk(riskId, "SetRiskManagementRating", OrganisationRole.RiskManager);
            var text = Validation.Clean(note);
            new Validation().Optional(text, "Note", RiskRegisterEntry.TextMaxLength)
                .Check(rating == null || Enum.IsDefined(typeof(RiskLevel), rating.Value), "Choose a valid rating.").ThrowIfInvalid();
            SetRowVersion(Db, risk, rowVersion);
            risk.RmRating = rating; risk.RmNote = text; risk.RmRatedUtc = DateTime.UtcNow; risk.RmRatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.RiskManagementRatingSet, risk.OrganisationId, "RiskEntry", risk.Id, "RmRating=" + (rating?.ToString() ?? "cleared"));
            });
        }

        public void LinkControl(Guid riskId, Guid controlId, bool link)
        {
            var (risk, _) = LoadRisk(riskId, "LinkControl", Preparers);
            var control = Db.Controls.AsNoTracking().SingleOrDefault(c => c.Id == controlId && c.RegulatedEntityId == risk.RegulatedEntityId);
            if (control == null) throw Access.Deny(risk.OrganisationId, "Control", controlId, "LinkControl: not found for this entity");
            var existing = Db.RiskControls.SingleOrDefault(l => l.RiskEntryId == riskId && l.ControlId == controlId);
            if (link && control.Status == ControlStatus.Retired) throw new ValidationFailedException("A retired control cannot be linked.");
            InTransaction(() =>
            {
                if (link && existing == null) Db.RiskControls.Add(new RiskControlLink { RiskEntryId = riskId, ControlId = controlId });
                if (!link && existing != null) Db.RiskControls.Remove(existing);
                Db.SaveChanges();
                Audit(AuditActions.RiskEntryUpdated, risk.OrganisationId, "RiskEntry", riskId, (link ? "LinkedControl=" : "UnlinkedControl=") + controlId);
            });
        }

        // ================================================================ control library

        public ControlLibraryView GetControls(Guid entityId)
        {
            var s = Scope(entityId, "GetControls");
            var controls = Db.Controls.AsNoTracking().Where(c => c.RegulatedEntityId == entityId).OrderBy(c => c.Code).ToList();
            var ids = controls.Select(c => c.Id).ToList();
            var counts = Db.RiskControls.AsNoTracking().Where(l => ids.Contains(l.ControlId)).GroupBy(l => l.ControlId).Select(g => new { g.Key, N = g.Count() }).ToDictionary(x => x.Key, x => x.N);
            var names = Names(controls.Select(c => c.CreatedByUserId).Concat(controls.Select(c => c.ApprovedByUserId)));
            var approve = s.Has(Approvers);
            var me = Access.CurrentUserId;
            return new ControlLibraryView
            {
                Header = HeaderOf(s),
                Controls = controls.Select(c => new ControlView
                {
                    Id = c.Id, Code = c.Code, Title = c.Title, Description = c.Description, ControlType = c.ControlType, Nature = c.Nature,
                    Frequency = c.Frequency, Owner = c.Owner, SourceReference = c.SourceReference, Status = c.Status,
                    CreatedBy = Name(names, c.CreatedByUserId), ApprovedBy = Name(names, c.ApprovedByUserId),
                    LinkedRisks = counts.TryGetValue(c.Id, out var n) ? n : 0,
                    CanApprove = approve && c.Status == ControlStatus.Draft && c.CreatedByUserId != me,
                    RowVersion = c.RowVersion
                }).ToList()
            };
        }

        private static void ValidateControl(ControlInput input, out string code, out string title)
        {
            code = Validation.Clean(input.Code);
            title = Validation.Clean(input.Title);
            new Validation()
                .Required(code, "Code", ControlDefinition.CodeMaxLength)
                .Required(title, "Title", ControlDefinition.TitleMaxLength)
                .Optional(Validation.Clean(input.Description), "Description", ControlDefinition.TextMaxLength)
                .Optional(Validation.Clean(input.Frequency), "Frequency", ControlDefinition.ShortMaxLength)
                .Optional(Validation.Clean(input.Owner), "Owner", ControlDefinition.ShortMaxLength)
                .Optional(Validation.Clean(input.SourceReference), "Source reference", ControlDefinition.ShortMaxLength)
                .Defined(input.ControlType, "Control type")
                .Defined(input.Nature, "Nature")
                .ThrowIfInvalid();
        }

        public Guid CreateControl(Guid entityId, ControlInput input)
        {
            var s = Scope(entityId, "CreateControl", Preparers);
            ValidateControl(input, out var code, out var title);
            var control = new ControlDefinition
            {
                Id = Guid.NewGuid(), OrganisationId = s.Entity.OrganisationId, RegulatedEntityId = entityId, Code = code, Title = title,
                Description = Validation.Clean(input.Description), ControlType = input.ControlType, Nature = input.Nature,
                Frequency = Validation.Clean(input.Frequency), Owner = Validation.Clean(input.Owner), SourceReference = Validation.Clean(input.SourceReference),
                Status = ControlStatus.Draft, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.Controls.Add(control);
                Db.SaveChanges();
                Audit(AuditActions.ControlCreated, control.OrganisationId, "Control", control.Id, "Entity=" + entityId + "; Code=" + code);
                return control.Id;
            }, "A control with this code already exists for the entity.");
        }

        private (ControlDefinition Control, EntityScope Scope) LoadControl(Guid controlId, string operation, OrganisationRole requires)
        {
            var control = Db.Controls.SingleOrDefault(c => c.Id == controlId);
            if (control == null) throw Access.Deny(null, "Control", controlId, operation + ": not found");
            return (control, Scope(control.RegulatedEntityId, operation, requires, "Control", controlId));
        }

        public void UpdateControl(Guid controlId, ControlInput input, byte[] rowVersion)
        {
            var (control, _) = LoadControl(controlId, "UpdateControl", Preparers);
            if (control.Status != ControlStatus.Draft) throw new ValidationFailedException("Only draft controls can be edited. Retire it and add a new control instead.");
            ValidateControl(input, out var code, out var title);
            SetRowVersion(Db, control, rowVersion);
            control.Code = code; control.Title = title; control.Description = Validation.Clean(input.Description);
            control.ControlType = input.ControlType; control.Nature = input.Nature; control.Frequency = Validation.Clean(input.Frequency);
            control.Owner = Validation.Clean(input.Owner); control.SourceReference = Validation.Clean(input.SourceReference);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ControlUpdated, control.OrganisationId, "Control", control.Id, "Code=" + code);
            }, "A control with this code already exists for the entity.");
        }

        public void ApproveControl(Guid controlId, byte[] rowVersion)
        {
            var (control, _) = LoadControl(controlId, "ApproveControl", Approvers);
            RequireDifferentPerson(control.OrganisationId, "Control", controlId, "ApproveControl", control.CreatedByUserId);
            if (control.Status != ControlStatus.Draft) throw new ValidationFailedException("Only draft controls can be approved.");
            SetRowVersion(Db, control, rowVersion);
            control.Status = ControlStatus.Approved; control.ApprovedUtc = DateTime.UtcNow; control.ApprovedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ControlApproved, control.OrganisationId, "Control", control.Id, "Code=" + control.Code);
            }, "This control was changed by someone else. Reload and try again.");
        }

        public void RetireControl(Guid controlId, byte[] rowVersion)
        {
            var (control, _) = LoadControl(controlId, "RetireControl", Approvers);
            if (control.Status == ControlStatus.Retired) throw new ValidationFailedException("The control is already retired.");
            SetRowVersion(Db, control, rowVersion);
            control.Status = ControlStatus.Retired;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ControlRetired, control.OrganisationId, "Control", control.Id, "Code=" + control.Code);
            });
        }

        // ================================================================ prior findings and coverage

        public Guid AddPriorFinding(Guid itemId, PriorFindingInput input)
        {
            var (item, _) = LoadItem(itemId, "AddPriorFinding", Preparers);
            var reference = Validation.Clean(input.Reference);
            var title = Validation.Clean(input.Title);
            new Validation()
                .Required(reference, "Reference", PriorFinding.ReferenceMaxLength)
                .Required(title, "Title", PriorFinding.TitleMaxLength)
                .Optional(Validation.Clean(input.Source), "Source", PriorFinding.SourceMaxLength)
                .Defined(input.Rating, "Rating")
                .Defined(input.Status, "Status")
                .Check(input.ReportedOn != null, "Reported on is required.")
                .Check(input.ReportedOn == null || input.ReportedOn.Value.Date <= Today, "Reported on cannot be in the future.")
                .Check(input.Status != PriorFindingStatus.Closed || input.ClosedOn != null, "A closed finding needs a closed date.")
                .Check(input.ClosedOn == null || input.ReportedOn == null || input.ClosedOn >= input.ReportedOn, "Closed on cannot be before reported on.")
                .ThrowIfInvalid();
            var finding = new PriorFinding
            {
                Id = Guid.NewGuid(), OrganisationId = item.OrganisationId, UniverseItemId = itemId, Reference = reference, Title = title,
                Rating = input.Rating, ReportedOn = input.ReportedOn.Value.Date, Status = input.Status,
                ClosedOn = input.Status == PriorFindingStatus.Closed ? input.ClosedOn?.Date : null, Source = Validation.Clean(input.Source),
                CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.PriorFindings.Add(finding);
                Db.SaveChanges();
                Audit(AuditActions.PriorFindingRecorded, item.OrganisationId, "PriorFinding", finding.Id, "Item=" + itemId + "; Rating=" + finding.Rating + "; Status=" + finding.Status);
                return finding.Id;
            });
        }

        public Guid RecordCoverage(Guid itemId, CoverageInput input)
        {
            var (item, _) = LoadItem(itemId, "RecordCoverage", Preparers);
            var engagementId = input.EngagementId;
            var entityId = item.RegulatedEntityId;
            new Validation()
                .Check(input.PeriodFrom != null && input.PeriodTo != null, "The audited period is required.")
                .Check(input.PeriodFrom == null || input.PeriodTo == null || input.PeriodFrom <= input.PeriodTo, "The period must end on or after it starts.")
                .Check(input.CompletedOn != null, "The completion date is required.")
                .Check(input.CompletedOn == null || input.CompletedOn.Value.Date <= Today, "The completion date cannot be in the future.")
                .Optional(Validation.Clean(input.Note), "Note", AuditCoverage.NoteMaxLength)
                .Check(engagementId == null || Db.Engagements.Any(e => e.Id == engagementId && e.RegulatedEntityId == entityId), "The engagement must be for this entity.")
                .ThrowIfInvalid();
            var coverage = new AuditCoverage
            {
                Id = Guid.NewGuid(), OrganisationId = item.OrganisationId, UniverseItemId = itemId, EngagementId = engagementId,
                PeriodFrom = input.PeriodFrom.Value.Date, PeriodTo = input.PeriodTo.Value.Date, CompletedOn = input.CompletedOn.Value.Date,
                Note = Validation.Clean(input.Note), CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.Coverage.Add(coverage);
                Db.SaveChanges();
                Audit(AuditActions.CoverageRecorded, item.OrganisationId, "Coverage", coverage.Id, "Item=" + itemId + "; Completed=" + coverage.CompletedOn.ToString("yyyy-MM-dd"));
                return coverage.Id;
            });
        }
    }
}
