using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Application.Organisations;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Engagements
{
    /// <summary>Audit engagement lifecycle: creation, details, scope, team, status workflow and history.</summary>
    public sealed class EngagementService : ServiceBase
    {
        private const OrganisationRole Creators = OrganisationRole.EngagementPartner | OrganisationRole.AuditManager;

        internal EngagementService(ReguAuditDbContext db, AccessControl access)
            : base(db, access)
        {
        }

        // ---------------------------------------------------------------- queries

        /// <summary>Engagement partners see all engagements in the organisation; everyone else sees only their teams'.</summary>
        public IReadOnlyList<EngagementSummary> ListEngagements(Guid organisationId)
        {
            var member = Access.RequireRole(organisationId, OrganisationRole.None, "Organisation", organisationId, "ListEngagements");
            var userId = Access.CurrentUserId;

            var engagements = Db.Engagements.AsNoTracking().Where(e => e.OrganisationId == organisationId);
            if (!member.Roles.HasAny(OrganisationRole.EngagementPartner))
            {
                engagements = engagements.Where(e => Db.EngagementTeamMembers.Any(t => t.EngagementId == e.Id && t.UserId == userId));
            }

            return (from e in engagements
                    join r in Db.RegulatedEntities.AsNoTracking() on e.RegulatedEntityId equals r.Id
                    orderby e.PeriodStart descending, e.Reference
                    select new EngagementSummary
                    {
                        Id = e.Id,
                        Reference = e.Reference,
                        Title = e.Title,
                        EntityName = r.LegalName,
                        AuditType = e.AuditType,
                        PeriodStart = e.PeriodStart,
                        PeriodEnd = e.PeriodEnd,
                        Status = e.Status
                    }).ToList();
        }

        public EngagementDetail GetEngagement(Guid engagementId)
        {
            var access = Access.LoadEngagement(engagementId, "GetEngagement");
            var e = access.Engagement;
            var entity = Db.RegulatedEntities.AsNoTracking().Single(r => r.Id == e.RegulatedEntityId);
            var team = TeamViews(engagementId);
            var scopeUnits = OrganisationService.UnitViews(Db,
                Db.BusinessUnits.Where(u => Db.EngagementScopeUnits.Any(s => s.EngagementId == engagementId && s.BusinessUnitId == u.Id)));

            return new EngagementDetail
            {
                Id = e.Id,
                OrganisationId = e.OrganisationId,
                RegulatedEntityId = e.RegulatedEntityId,
                EntityName = entity.LegalName,
                EntityCategory = entity.Category,
                Reference = e.Reference,
                Title = e.Title,
                AuditType = e.AuditType,
                PeriodStart = e.PeriodStart,
                PeriodEnd = e.PeriodEnd,
                Objectives = e.Objectives,
                Scope = e.Scope,
                Status = e.Status,
                PriorEngagementId = e.PriorEngagementId,
                PriorEngagementReference = e.PriorEngagementId == null ? null
                    : Db.Engagements.AsNoTracking().Where(p => p.Id == e.PriorEngagementId).Select(p => p.Reference).FirstOrDefault(),
                PriorAuditReference = e.PriorAuditReference,
                CancellationReason = e.CancellationReason,
                RowVersion = e.RowVersion,
                ScopeUnits = scopeUnits,
                Team = team,
                CanEdit = access.CanEdit,
                AllowedTransitions = EngagementWorkflow.NextStatuses(e.Status).Where(access.MayMoveTo).ToList(),
                PlanningGaps = e.Status == EngagementStatus.Draft
                    ? EngagementWorkflow.PlanningGaps(e, scopeUnits.Count, team.Select(t => t.Role))
                    : new string[0]
            };
        }

        /// <summary>Organisation members who may be put on an engagement team (all active members except client contributors).</summary>
        public IReadOnlyList<MemberView> ListTeamCandidates(Guid engagementId)
        {
            var access = Access.LoadEngagement(engagementId, "ListTeamCandidates");
            return (from m in Db.OrganisationMembers.AsNoTracking()
                    join u in Db.Users.AsNoTracking() on m.UserId equals u.Id
                    where m.OrganisationId == access.Engagement.OrganisationId && m.IsActive
                    orderby u.DisplayName
                    select new MemberView { MemberId = m.Id, UserId = u.Id, DisplayName = u.DisplayName, Email = u.Email, Roles = m.Roles, IsActive = m.IsActive })
                .ToList()
                .Where(m => (m.Roles & ~OrganisationRole.ClientContributor) != 0)
                .ToList();
        }

        public IReadOnlyList<AuditEventView> GetHistory(Guid engagementId)
        {
            Access.LoadEngagement(engagementId, "GetHistory");
            var id = engagementId.ToString();
            return (from ev in Db.AuditEvents.AsNoTracking()
                    join u in Db.Users.AsNoTracking() on ev.ActorUserId equals u.Id into actors
                    from u in actors.DefaultIfEmpty()
                    where ev.EntityType == "Engagement" && ev.EntityId == id
                    orderby ev.Id descending
                    select new AuditEventView
                    {
                        Id = ev.Id,
                        OccurredUtc = ev.OccurredUtc,
                        ActorDisplayName = u.DisplayName,
                        Action = ev.Action,
                        Details = ev.Details
                    }).ToList();
        }

        // ---------------------------------------------------------------- commands

        public Guid CreateEngagement(CreateEngagementRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            Access.RequireRole(request.OrganisationId, Creators, "Organisation", request.OrganisationId, "CreateEngagement");

            var entity = Db.RegulatedEntities.AsNoTracking().SingleOrDefault(r => r.Id == request.RegulatedEntityId);
            if (entity == null || entity.OrganisationId != request.OrganisationId)
            {
                throw Access.Deny(request.OrganisationId, "RegulatedEntity", request.RegulatedEntityId, "CreateEngagement: entity not in organisation");
            }

            var engagement = new Engagement
            {
                Id = Guid.NewGuid(),
                OrganisationId = request.OrganisationId,
                RegulatedEntityId = request.RegulatedEntityId,
                Reference = Validation.Clean(request.Reference),
                Status = EngagementStatus.Draft,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
            new Validation()
                .Required(engagement.Reference, "Reference", Engagement.ReferenceMaxLength)
                .Check(entity.IsActive, "Engagements cannot be created for an inactive entity.")
                .ThrowIfInvalid();
            ApplyDetails(engagement, request.Title, request.AuditType, request.PeriodStart, request.PeriodEnd,
                request.Objectives, request.Scope, request.PriorEngagementId, request.PriorAuditReference);

            return InTransaction(() =>
            {
                Db.Engagements.Add(engagement);
                Db.EngagementTeamMembers.Add(new EngagementTeamMember
                {
                    Id = Guid.NewGuid(),
                    EngagementId = engagement.Id,
                    UserId = Access.CurrentUserId,
                    Role = EngagementRole.Lead,
                    AddedUtc = DateTime.UtcNow,
                    AddedByUserId = Access.CurrentUserId
                });
                Db.SaveChanges();
                Audit(AuditActions.EngagementCreated, engagement.OrganisationId, "Engagement", engagement.Id,
                    "Reference=" + engagement.Reference + "; AuditType=" + engagement.AuditType + "; EntityId=" + entity.Id +
                    "; Period=" + engagement.PeriodStart.ToString("yyyy-MM-dd") + ".." + engagement.PeriodEnd.ToString("yyyy-MM-dd"));
                Audit(AuditActions.TeamMemberAdded, engagement.OrganisationId, "Engagement", engagement.Id,
                    "UserId=" + Access.CurrentUserId + "; Role=" + EngagementRole.Lead + " (creator)");
                return engagement.Id;
            }, "An engagement with this reference already exists in the organisation.");
        }

        public void UpdateEngagement(UpdateEngagementRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var access = RequireEditable(request.EngagementId, "UpdateEngagement");
            var engagement = access.Engagement;

            Db.Entry(engagement).Property(e => e.RowVersion).OriginalValue = request.RowVersion;
            ApplyDetails(engagement, request.Title, request.AuditType, request.PeriodStart, request.PeriodEnd,
                request.Objectives, request.Scope, request.PriorEngagementId, request.PriorAuditReference);
            engagement.UpdatedUtc = DateTime.UtcNow;
            engagement.UpdatedByUserId = Access.CurrentUserId;

            InTransaction(() =>
            {
                var changed = OrganisationService.ChangedProperties(Db.Entry(engagement)).ToList();
                if (changed.Count == 0) return;
                Db.SaveChanges();
                Audit(AuditActions.EngagementUpdated, engagement.OrganisationId, "Engagement", engagement.Id, "Fields=" + string.Join(",", changed));
            });
        }

        /// <summary>Replaces the set of business units in scope. Units must be active and belong to the engagement's entity.</summary>
        public void SetScope(Guid engagementId, IEnumerable<Guid> businessUnitIds)
        {
            var access = RequireEditable(engagementId, "SetScope");
            var requested = (businessUnitIds ?? Enumerable.Empty<Guid>()).Distinct().ToList();
            var entityId = access.Engagement.RegulatedEntityId;

            var valid = Db.BusinessUnits.AsNoTracking()
                .Where(u => requested.Contains(u.Id) && u.RegulatedEntityId == entityId && u.IsActive)
                .Select(u => u.Id).ToList();
            if (valid.Count != requested.Count)
            {
                throw new ValidationFailedException("Scope can only include active business units of this engagement's entity.");
            }

            InTransaction(() =>
            {
                var current = Db.EngagementScopeUnits.Where(s => s.EngagementId == engagementId).ToList();
                var removed = current.Where(s => !requested.Contains(s.BusinessUnitId)).ToList();
                var added = requested.Where(id => current.All(s => s.BusinessUnitId != id)).ToList();
                if (removed.Count == 0 && added.Count == 0) return;

                Db.EngagementScopeUnits.RemoveRange(removed);
                foreach (var unitId in added)
                {
                    Db.EngagementScopeUnits.Add(new EngagementScopeUnit
                    {
                        EngagementId = engagementId,
                        BusinessUnitId = unitId,
                        AddedUtc = DateTime.UtcNow,
                        AddedByUserId = Access.CurrentUserId
                    });
                }
                Db.SaveChanges();
                Audit(AuditActions.EngagementScopeChanged, access.Engagement.OrganisationId, "Engagement", engagementId,
                    "Added=" + string.Join(",", added) + "; Removed=" + string.Join(",", removed.Select(r => r.BusinessUnitId)));
            });
        }

        public Guid AddTeamMember(Guid engagementId, string userId, EngagementRole role)
        {
            var access = RequireEditable(engagementId, "AddTeamMember");
            var orgId = access.Engagement.OrganisationId;

            var member = Db.OrganisationMembers.AsNoTracking()
                .SingleOrDefault(m => m.OrganisationId == orgId && m.UserId == userId && m.IsActive);
            if (member == null) throw Access.Deny(orgId, "Engagement", engagementId, "AddTeamMember: user not an active member");

            var existingRoles = Db.EngagementTeamMembers.AsNoTracking()
                .Where(t => t.EngagementId == engagementId && t.UserId == userId).Select(t => t.Role).ToList();

            new Validation()
                .Defined(role, "Engagement role")
                .Check(IsEligible(member.Roles, role), RoleEligibilityMessage(role))
                .Check(!existingRoles.Contains(role), "This person already has that role on the engagement.")
                .Check(!(role == EngagementRole.Reviewer && existingRoles.Contains(EngagementRole.Lead)) &&
                       !(role == EngagementRole.Lead && existingRoles.Contains(EngagementRole.Reviewer)),
                    "The same person cannot be both Lead and Reviewer (segregation of duties).")
                .ThrowIfInvalid();

            var teamMember = new EngagementTeamMember
            {
                Id = Guid.NewGuid(),
                EngagementId = engagementId,
                UserId = userId,
                Role = role,
                AddedUtc = DateTime.UtcNow,
                AddedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.EngagementTeamMembers.Add(teamMember);
                Db.SaveChanges();
                Audit(AuditActions.TeamMemberAdded, orgId, "Engagement", engagementId, "UserId=" + userId + "; Role=" + role);
                return teamMember.Id;
            });
        }

        public void RemoveTeamMember(Guid engagementId, Guid teamMemberId)
        {
            var access = RequireEditable(engagementId, "RemoveTeamMember");
            var teamMember = Db.EngagementTeamMembers.SingleOrDefault(t => t.Id == teamMemberId && t.EngagementId == engagementId);
            if (teamMember == null) throw Access.Deny(access.Engagement.OrganisationId, "Engagement", engagementId, "RemoveTeamMember: not on this engagement");

            if (teamMember.Role == EngagementRole.Lead &&
                !Db.EngagementTeamMembers.Any(t => t.EngagementId == engagementId && t.Role == EngagementRole.Lead && t.Id != teamMemberId))
            {
                throw new ValidationFailedException("An engagement must keep at least one Lead.");
            }

            InTransaction(() =>
            {
                Db.EngagementTeamMembers.Remove(teamMember);
                Db.SaveChanges();
                Audit(AuditActions.TeamMemberRemoved, access.Engagement.OrganisationId, "Engagement", engagementId,
                    "UserId=" + teamMember.UserId + "; Role=" + teamMember.Role);
            });
        }

        public void ChangeStatus(Guid engagementId, EngagementStatus target, byte[] rowVersion, string reason = null)
        {
            var access = Access.LoadEngagement(engagementId, "ChangeStatus", tracking: true);
            var engagement = access.Engagement;
            var from = engagement.Status;

            if (!EngagementWorkflow.IsAllowed(from, target))
            {
                throw new ValidationFailedException("An engagement cannot move from " + from + " to " + target + ".");
            }
            if (!access.MayMoveTo(target))
            {
                throw Access.Deny(engagement.OrganisationId, "Engagement", engagementId, "ChangeStatus " + from + "->" + target + ": not permitted for caller");
            }

            reason = Validation.Clean(reason);
            var validation = new Validation().Optional(reason, "Reason", Engagement.TextMaxLength);
            if (target == EngagementStatus.Cancelled) validation.Check(reason != null, "A reason is required to cancel an engagement.");
            if (target == EngagementStatus.Planned)
            {
                var scopeCount = Db.EngagementScopeUnits.Count(s => s.EngagementId == engagementId);
                var roles = Db.EngagementTeamMembers.Where(t => t.EngagementId == engagementId).Select(t => t.Role).ToList();
                foreach (var gap in EngagementWorkflow.PlanningGaps(engagement, scopeCount, roles)) validation.Check(false, gap);
            }
            validation.ThrowIfInvalid();

            Db.Entry(engagement).Property(e => e.RowVersion).OriginalValue = rowVersion;
            engagement.Status = target;
            if (target == EngagementStatus.Cancelled) engagement.CancellationReason = reason;
            engagement.UpdatedUtc = DateTime.UtcNow;
            engagement.UpdatedByUserId = Access.CurrentUserId;

            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.EngagementStatusChanged, engagement.OrganisationId, "Engagement", engagementId,
                    "From=" + from + "; To=" + target + (reason == null ? "" : "; Reason=" + reason));
            });
        }

        // ---------------------------------------------------------------- helpers

        private EngagementAccess RequireEditable(Guid engagementId, string operation)
        {
            var access = Access.LoadEngagement(engagementId, operation, tracking: true);
            if (!access.IsPartner && !access.IsLead)
            {
                throw Access.Deny(access.Engagement.OrganisationId, "Engagement", engagementId, operation + ": not Lead or Partner");
            }
            if (!access.Engagement.IsOpenForEditing)
            {
                throw new ValidationFailedException("A " + access.Engagement.Status + " engagement cannot be edited.");
            }
            return access;
        }

        private void ApplyDetails(Engagement engagement, string title, AuditType auditType, DateTime periodStart, DateTime periodEnd,
            string objectives, string scope, Guid? priorEngagementId, string priorAuditReference)
        {
            title = Validation.Clean(title);
            objectives = Validation.Clean(objectives);
            scope = Validation.Clean(scope);
            priorAuditReference = Validation.Clean(priorAuditReference);

            var validation = new Validation()
                .Required(title, "Title", Engagement.TitleMaxLength)
                .Defined(auditType, "Audit type")
                .Check(periodStart != default(DateTime) && periodEnd != default(DateTime), "The audit period start and end dates are required.")
                .Check(periodEnd.Date >= periodStart.Date, "The audit period end date must be on or after the start date.")
                .Optional(objectives, "Objectives", Engagement.TextMaxLength)
                .Optional(scope, "Scope", Engagement.TextMaxLength)
                .Optional(priorAuditReference, "Prior audit reference", Engagement.PriorAuditReferenceMaxLength);

            if (priorEngagementId != null)
            {
                var prior = Db.Engagements.AsNoTracking().SingleOrDefault(p => p.Id == priorEngagementId);
                validation.Check(prior != null && prior.Id != engagement.Id && prior.OrganisationId == engagement.OrganisationId &&
                                 prior.RegulatedEntityId == engagement.RegulatedEntityId,
                    "The prior engagement must be another engagement for the same entity in this organisation.");
            }
            validation.ThrowIfInvalid();

            engagement.Title = title;
            engagement.AuditType = auditType;
            engagement.PeriodStart = periodStart.Date;
            engagement.PeriodEnd = periodEnd.Date;
            engagement.Objectives = objectives;
            engagement.Scope = scope;
            engagement.PriorEngagementId = priorEngagementId;
            engagement.PriorAuditReference = priorAuditReference;
        }

        private List<TeamMemberView> TeamViews(Guid engagementId) =>
            (from t in Db.EngagementTeamMembers.AsNoTracking()
             join u in Db.Users.AsNoTracking() on t.UserId equals u.Id
             where t.EngagementId == engagementId
             orderby t.Role, u.DisplayName
             select new TeamMemberView { TeamMemberId = t.Id, UserId = u.Id, DisplayName = u.DisplayName, Role = t.Role })
            .ToList();

        internal static bool IsEligible(OrganisationRole roles, EngagementRole role)
        {
            switch (role)
            {
                case EngagementRole.Lead:
                case EngagementRole.Reviewer:
                    return roles.HasAny(OrganisationRole.AuditManager | OrganisationRole.EngagementPartner);
                case EngagementRole.Auditor:
                    return roles.HasAny(OrganisationRole.Auditor | OrganisationRole.AuditManager | OrganisationRole.ComplianceOfficer | OrganisationRole.RiskManager);
                case EngagementRole.ReadOnly:
                    return (roles & ~OrganisationRole.ClientContributor) != 0;
                default:
                    return false;
            }
        }

        private static string RoleEligibilityMessage(EngagementRole role)
        {
            switch (role)
            {
                case EngagementRole.Lead:
                case EngagementRole.Reviewer:
                    return "A " + role + " must hold the Audit Manager or Engagement Partner role.";
                case EngagementRole.Auditor:
                    return "An Auditor must hold the Auditor, Audit Manager, Compliance Officer or Risk Manager role.";
                default:
                    return "Client contributors cannot be added to an engagement team.";
            }
        }
    }
}
