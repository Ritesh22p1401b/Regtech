using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Application.Library;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Workpapers;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Workpapers
{
    /// <summary>
    /// Audit procedures (organisation library), engagement workpapers with deterministic sampling and results, exception
    /// disposition, review and sign-off, and the concurrent-auditor register with its rotation rules. Every method checks
    /// membership and role here; pages only display.
    /// </summary>
    public sealed partial class WorkpaperService : ServiceBase
    {
        internal const OrganisationRole Drafters = OrganisationRole.Auditor | OrganisationRole.AuditManager | OrganisationRole.EngagementPartner;
        internal const OrganisationRole Approvers = OrganisationRole.AuditManager | OrganisationRole.EngagementPartner;
        internal const OrganisationRole RegisterEditors = OrganisationRole.AuditManager | OrganisationRole.EngagementPartner;
        internal const OrganisationRole PolicyRecorders = OrganisationRole.EngagementPartner;

        private readonly RegulatoryLibraryService _library;

        internal WorkpaperService(ReguAuditDbContext db, AccessControl access, RegulatoryLibraryService library) : base(db, access)
        {
            _library = library;
        }

        internal static DateTime Today => DateTime.UtcNow.Date;

        // ================================================================ helpers

        private OrganisationMember Member(Guid organisationId, string entityType, object id, string operation, OrganisationRole requires = OrganisationRole.None)
        {
            var member = Access.RequireRole(organisationId, OrganisationRole.None, entityType, id, operation);
            if (requires != OrganisationRole.None && !member.Roles.HasAny(requires))
                throw Access.Deny(organisationId, entityType, id, operation + ": requires " + requires);
            return member;
        }

        private void RequireDifferentPerson(Guid organisationId, string entityType, Guid id, string operation, params string[] earlierUserIds)
        {
            if (earlierUserIds.Any(u => u != null && u == Access.CurrentUserId))
                throw Access.Deny(organisationId, entityType, id, operation + ": the preparer may not decide (four-eyes)");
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

        internal static IEnumerable<Guid> ParseIds(string csv) =>
            (csv ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty);

        private static string FormatIds(IEnumerable<Guid> ids)
        {
            var list = ids.Distinct().ToList();
            return list.Count == 0 ? null : string.Join(",", list.Select(c => c.ToString("D")));
        }

        // ================================================================ procedure library

        /// <summary>Organisations whose procedure library the user may open.</summary>
        public IReadOnlyList<WorkOption> ListOrganisations()
        {
            var userId = Access.CurrentUserId;
            var orgIds = Db.OrganisationMembers.AsNoTracking().Where(m => m.UserId == userId && m.IsActive).ToList()
                .Where(m => (m.Roles & ~OrganisationRole.ClientContributor) != 0).Select(m => m.OrganisationId).ToList();
            return Db.Organisations.AsNoTracking().Where(o => orgIds.Contains(o.Id) && o.IsActive).OrderBy(o => o.Name)
                .Select(o => new WorkOption { Id = o.Id, Text = o.Name }).ToList();
        }

        public ProcedureLibrary GetProcedures(Guid organisationId)
        {
            var member = Member(organisationId, "Organisation", organisationId, "GetProcedures");
            var org = Db.Organisations.AsNoTracking().Single(o => o.Id == organisationId);
            var rows = Db.Procedures.AsNoTracking().Where(p => p.OrganisationId == organisationId).ToList();
            return new ProcedureLibrary
            {
                OrganisationId = organisationId, OrganisationName = org.Name,
                CanDraft = member.Roles.HasAny(Drafters), CanApprove = member.Roles.HasAny(Approvers),
                Procedures = rows.OrderBy(p => p.Code).ThenByDescending(p => p.Version).Select(Summary).ToList()
            };
        }

        private static ProcedureSummary Summary(AuditProcedure p) => new ProcedureSummary
        {
            Id = p.Id, Code = p.Code, Version = p.Version, Area = p.Area, Title = p.Title, Status = p.Status, FromStarter = p.FromStarter,
            RequiresPhysicalVerification = p.RequiresPhysicalVerification,
            AuditTypes = string.Join(", ", CodeList.Parse(p.AuditTypes).Select(v => ((AuditType)v).ToString())),
            EntityCategories = string.Join(", ", CodeList.Parse(p.EntityCategories).Select(v => ((EntityCategory)v).ToString())),
            Complete = MissingForApproval(p).Count == 0
        };

        /// <summary>Fields a procedure needs before approval (the prompt's procedure definition).</summary>
        internal static IReadOnlyList<string> MissingForApproval(AuditProcedure p)
        {
            var missing = new List<string>();
            void Need(string value, string field) { if (string.IsNullOrWhiteSpace(value)) missing.Add(field); }
            Need(p.Objective, "Objective");
            Need(p.Criterion, "Criterion");
            Need(p.RequiredEvidence, "Required evidence");
            Need(p.Population, "Population");
            Need(p.TestSteps, "Test steps");
            Need(p.ExpectedResult, "Expected result");
            Need(p.ExceptionConditions, "Exception conditions");
            Need(p.Limitations, "Limitations");
            if (CodeList.Parse(p.AuditTypes).Count == 0) missing.Add("Audit types");
            if (CodeList.Parse(p.EntityCategories).Count == 0) missing.Add("Entity categories");
            if (string.IsNullOrWhiteSpace(p.SourceNote) && !ParseIds(p.ClauseIds).Any()) missing.Add("Source (a source note or a cited clause)");
            return missing;
        }

        private AuditProcedure LoadProcedure(Guid id, string operation, out OrganisationMember member, OrganisationRole requires = OrganisationRole.None)
        {
            var p = Db.Procedures.SingleOrDefault(x => x.Id == id);
            if (p == null) throw Access.Deny(null, "Procedure", id, operation + ": not found");
            member = Member(p.OrganisationId, "Procedure", id, operation, requires);
            return p;
        }

        public ProcedureDetail GetProcedure(Guid id)
        {
            var p = LoadProcedure(id, "GetProcedure", out var member);
            return Detail(p, member);
        }

        private ProcedureDetail Detail(AuditProcedure p, OrganisationMember member)
        {
            var clauses = ParseIds(p.ClauseIds).ToList();
            var valid = _library.ValidCitations(clauses);
            var names = Names(new[] { p.CreatedByUserId, p.ApprovedByUserId });
            var me = Access.CurrentUserId;
            var versions = Db.Procedures.AsNoTracking().Where(x => x.OrganisationId == p.OrganisationId && x.Code == p.Code).OrderByDescending(x => x.Version).ToList();
            var missing = MissingForApproval(p);
            return new ProcedureDetail
            {
                Id = p.Id, OrganisationId = p.OrganisationId, Version = p.Version, Status = p.Status, FromStarter = p.FromStarter,
                Values = InputOf(p, clauses),
                Citations = clauses.Select(c => valid.TryGetValue(c, out var cite) ? cite : "Clause no longer verified/published (" + c + ")").ToList(),
                MissingForApproval = missing.ToList(),
                CreatedBy = Name(names, p.CreatedByUserId), CreatedUtc = p.CreatedUtc, ApprovedBy = Name(names, p.ApprovedByUserId), ApprovedUtc = p.ApprovedUtc,
                CanEdit = p.Status == ProcedureStatus.Draft && member.Roles.HasAny(Drafters),
                CanApprove = p.Status == ProcedureStatus.Draft && member.Roles.HasAny(Approvers) && p.CreatedByUserId != me && p.UpdatedByUserId != me && missing.Count == 0,
                CanRetire = p.Status == ProcedureStatus.Approved && member.Roles.HasAny(Approvers),
                CanNewVersion = p.Status != ProcedureStatus.Draft && member.Roles.HasAny(Drafters) && versions.All(v => v.Status != ProcedureStatus.Draft) && versions[0].Id == p.Id,
                Versions = versions.Select(Summary).ToList(),
                RowVersion = p.RowVersion
            };
        }

        private static ProcedureInput InputOf(AuditProcedure p, IEnumerable<Guid> clauses) => new ProcedureInput
        {
            Code = p.Code, Area = p.Area, Title = p.Title, Objective = p.Objective, Criterion = p.Criterion, RequiredEvidence = p.RequiredEvidence,
            Population = p.Population, SamplingMethod = p.SamplingMethod, TestSteps = p.TestSteps, ExpectedResult = p.ExpectedResult,
            ExceptionConditions = p.ExceptionConditions, Limitations = p.Limitations, SourceNote = p.SourceNote, ClauseIds = clauses.ToList(),
            AuditTypes = CodeList.Parse(p.AuditTypes).Select(v => (AuditType)v).ToList(),
            EntityCategories = CodeList.Parse(p.EntityCategories).Select(v => (EntityCategory)v).ToList(),
            RequiresPhysicalVerification = p.RequiresPhysicalVerification, ValueTolerance = p.ValueTolerance
        };

        private void Apply(AuditProcedure p, ProcedureInput input, bool includeCode)
        {
            var clauses = (input.ClauseIds ?? new List<Guid>()).Distinct().ToList();
            var valid = _library.ValidCitations(clauses);
            var types = (input.AuditTypes ?? new List<AuditType>()).Distinct().ToList();
            var categories = (input.EntityCategories ?? new List<EntityCategory>()).Distinct().ToList();
            var v = new Validation();
            if (includeCode) v.Required(Validation.Clean(input.Code), "Code", AuditProcedure.CodeMaxLength);
            v.Required(Validation.Clean(input.Area), "Area", AuditProcedure.AreaMaxLength)
             .Required(Validation.Clean(input.Title), "Title", AuditProcedure.TitleMaxLength)
             .Optional(Validation.Clean(input.Objective), "Objective", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.Criterion), "Criterion", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.RequiredEvidence), "Required evidence", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.Population), "Population", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.TestSteps), "Test steps", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.ExpectedResult), "Expected result", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.ExceptionConditions), "Exception conditions", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.Limitations), "Limitations", AuditProcedure.TextMaxLength)
             .Optional(Validation.Clean(input.SourceNote), "Source note", AuditProcedure.SourceMaxLength)
             .Defined(input.SamplingMethod, "Sampling method")
             .Check(input.ValueTolerance >= 0 && input.ValueTolerance <= 1000000000m, "The value tolerance must be 0 or more.")
             .Check(types.All(t => Enum.IsDefined(typeof(AuditType), t)), "An audit type is not valid.")
             .Check(categories.All(c => Enum.IsDefined(typeof(EntityCategory), c)), "An entity category is not valid.")
             .Check(clauses.Count <= 10, "At most 10 clauses per procedure.")
             .Check(clauses.All(valid.ContainsKey), "Every cited clause must be verified in a published version of the regulatory library.")
             .ThrowIfInvalid();
            if (includeCode) p.Code = Validation.Clean(input.Code);
            p.Area = Validation.Clean(input.Area);
            p.Title = Validation.Clean(input.Title);
            p.Objective = Validation.Clean(input.Objective);
            p.Criterion = Validation.Clean(input.Criterion);
            p.RequiredEvidence = Validation.Clean(input.RequiredEvidence);
            p.Population = Validation.Clean(input.Population);
            p.SamplingMethod = input.SamplingMethod;
            p.TestSteps = Validation.Clean(input.TestSteps);
            p.ExpectedResult = Validation.Clean(input.ExpectedResult);
            p.ExceptionConditions = Validation.Clean(input.ExceptionConditions);
            p.Limitations = Validation.Clean(input.Limitations);
            p.SourceNote = Validation.Clean(input.SourceNote);
            p.ClauseIds = FormatIds(clauses);
            p.AuditTypes = CodeList.Format(types.Select(t => (int)t));
            p.EntityCategories = CodeList.Format(categories.Select(c => (int)c));
            p.RequiresPhysicalVerification = input.RequiresPhysicalVerification;
            p.ValueTolerance = input.ValueTolerance;
        }

        public Guid CreateProcedure(Guid organisationId, ProcedureInput input)
        {
            Member(organisationId, "Organisation", organisationId, "CreateProcedure", Drafters);
            var p = new AuditProcedure
            {
                Id = Guid.NewGuid(), OrganisationId = organisationId, Version = 1, Status = ProcedureStatus.Draft,
                CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            Apply(p, input, includeCode: true);
            var code = p.Code;
            if (Db.Procedures.Any(x => x.OrganisationId == organisationId && x.Code == code))
                throw new ValidationFailedException("A procedure with this code already exists. Create a new version of it instead.");
            return InTransaction(() =>
            {
                Db.Procedures.Add(p);
                Db.SaveChanges();
                Audit(AuditActions.ProcedureCreated, organisationId, "Procedure", p.Id, "Code=" + p.Code + "; Version=1");
                return p.Id;
            }, "A procedure with this code already exists.");
        }

        public void UpdateProcedure(Guid id, ProcedureInput input, byte[] rowVersion)
        {
            var p = LoadProcedure(id, "UpdateProcedure", out _, Drafters);
            if (p.Status != ProcedureStatus.Draft) throw new ValidationFailedException("An approved or retired procedure cannot be changed. Create a new version.");
            SetRowVersion(Db, p, rowVersion);
            Apply(p, input, includeCode: false);
            p.UpdatedUtc = DateTime.UtcNow; p.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ProcedureUpdated, p.OrganisationId, "Procedure", p.Id, "Code=" + p.Code + "; Version=" + p.Version);
            }, "This procedure was changed by someone else. Reload and try again.");
        }

        /// <summary>Approval by a manager or partner other than the author; retires the previously approved version of the code.</summary>
        public void ApproveProcedure(Guid id, byte[] rowVersion)
        {
            var p = LoadProcedure(id, "ApproveProcedure", out _, Approvers);
            RequireDifferentPerson(p.OrganisationId, "Procedure", id, "ApproveProcedure", p.CreatedByUserId, p.UpdatedByUserId);
            if (p.Status != ProcedureStatus.Draft) throw new ValidationFailedException("Only a draft procedure can be approved.");
            var missing = MissingForApproval(p);
            if (missing.Count > 0) throw new ValidationFailedException("Complete these fields before approval: " + string.Join(", ", missing) + ".");
            var invalid = ParseIds(p.ClauseIds).Where(c => !_library.ValidCitations(new[] { c }).ContainsKey(c)).ToList();
            if (invalid.Count > 0) throw new ValidationFailedException("A cited clause is no longer verified in a published version. Edit the citations.");
            SetRowVersion(Db, p, rowVersion);
            var previous = Db.Procedures.Where(x => x.OrganisationId == p.OrganisationId && x.Code == p.Code && x.Status == ProcedureStatus.Approved && x.Id != p.Id).ToList();
            var now = DateTime.UtcNow;
            p.Status = ProcedureStatus.Approved; p.ApprovedUtc = now; p.ApprovedByUserId = Access.CurrentUserId;
            foreach (var old in previous) { old.Status = ProcedureStatus.Retired; old.RetiredUtc = now; old.RetiredByUserId = Access.CurrentUserId; }
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ProcedureApproved, p.OrganisationId, "Procedure", p.Id, "Code=" + p.Code + "; Version=" + p.Version +
                    (previous.Count > 0 ? "; Retired=" + string.Join(",", previous.Select(o => o.Id)) : ""));
            }, "This procedure was changed by someone else. Reload and try again.");
        }

        public void RetireProcedure(Guid id, byte[] rowVersion)
        {
            var p = LoadProcedure(id, "RetireProcedure", out _, Approvers);
            if (p.Status != ProcedureStatus.Approved) throw new ValidationFailedException("Only an approved procedure can be retired.");
            SetRowVersion(Db, p, rowVersion);
            p.Status = ProcedureStatus.Retired; p.RetiredUtc = DateTime.UtcNow; p.RetiredByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ProcedureRetired, p.OrganisationId, "Procedure", p.Id, "Code=" + p.Code + "; Version=" + p.Version);
            }, "This procedure was changed by someone else. Reload and try again.");
        }

        /// <summary>Copies the latest version into a new draft with the same code. Existing workpapers keep their version.</summary>
        public Guid NewProcedureVersion(Guid id)
        {
            var p = LoadProcedure(id, "NewProcedureVersion", out _, Drafters);
            var versions = Db.Procedures.AsNoTracking().Where(x => x.OrganisationId == p.OrganisationId && x.Code == p.Code).ToList();
            if (versions.Any(v => v.Status == ProcedureStatus.Draft)) throw new ValidationFailedException("A draft version of this procedure already exists.");
            if (versions.Max(v => v.Version) != p.Version) throw new ValidationFailedException("Create the new version from the latest version.");
            var copy = new AuditProcedure
            {
                Id = Guid.NewGuid(), OrganisationId = p.OrganisationId, Code = p.Code, Version = p.Version + 1, Area = p.Area, Title = p.Title,
                Objective = p.Objective, Criterion = p.Criterion, RequiredEvidence = p.RequiredEvidence, Population = p.Population,
                SamplingMethod = p.SamplingMethod, TestSteps = p.TestSteps, ExpectedResult = p.ExpectedResult, ExceptionConditions = p.ExceptionConditions,
                Limitations = p.Limitations, SourceNote = p.SourceNote, ClauseIds = p.ClauseIds, AuditTypes = p.AuditTypes, EntityCategories = p.EntityCategories,
                RequiresPhysicalVerification = p.RequiresPhysicalVerification, ValueTolerance = p.ValueTolerance, FromStarter = p.FromStarter,
                Status = ProcedureStatus.Draft, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.Procedures.Add(copy);
                Db.SaveChanges();
                Audit(AuditActions.ProcedureCreated, p.OrganisationId, "Procedure", copy.Id, "Code=" + copy.Code + "; Version=" + copy.Version + "; From=" + p.Id);
                return copy.Id;
            }, "A draft version of this procedure already exists.");
        }

        /// <summary>
        /// Adds the 14 para 11 areas as draft procedures (area and RBI-listed sub-points only). Codes already present are skipped.
        /// Applies to concurrent audit of commercial banks only (para 3).
        /// </summary>
        public int AddConcurrentAuditStarter(Guid organisationId)
        {
            Member(organisationId, "Organisation", organisationId, "AddConcurrentAuditStarter", Drafters);
            var existing = Db.Procedures.AsNoTracking().Where(p => p.OrganisationId == organisationId).Select(p => p.Code).ToList();
            var now = DateTime.UtcNow;
            var rows = ConcurrentAuditStarter.Procedures.Where(s => !existing.Contains(s.Code)).Select(s => new AuditProcedure
            {
                Id = Guid.NewGuid(), OrganisationId = organisationId, Code = s.Code, Version = 1, Area = s.Area,
                Title = "Concurrent audit: " + s.Area, TestSteps = s.Steps, SourceNote = s.Source,
                SamplingMethod = SamplingMethod.Random,
                AuditTypes = CodeList.Format(new[] { (int)AuditType.ConcurrentAudit }),
                EntityCategories = CodeList.Format(new[] { (int)EntityCategory.CommercialBank }),
                RequiresPhysicalVerification = s.Physical, FromStarter = true, Status = ProcedureStatus.Draft,
                CreatedUtc = now, CreatedByUserId = Access.CurrentUserId
            }).ToList();
            if (rows.Count == 0) return 0;
            return InTransaction(() =>
            {
                Db.Procedures.AddRange(rows);
                Db.SaveChanges();
                Audit(AuditActions.ProcedureStarterAdded, organisationId, "Organisation", organisationId,
                    "Added=" + rows.Count + "; Codes=" + string.Join(",", rows.Select(r => r.Code)) + "; Source=" + ConcurrentAuditRules.Source + " para 11");
                return rows.Count;
            });
        }
    }
}
