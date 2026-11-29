using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Organisations;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Logging;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Common
{
    /// <summary>
    /// Server-side authorisation. Every check reads roles and memberships from the database, fails
    /// closed, and records denials in the audit trail (in a separate transaction, so a rollback of the
    /// caller's work cannot erase the denial record).
    /// </summary>
    internal sealed class AccessControl
    {
        private readonly ReguAuditDbContext _db;
        private readonly IUserContext _user;
        private readonly string _connectionString;

        public AccessControl(ReguAuditDbContext db, IUserContext user, string connectionString)
        {
            _db = db;
            _user = user;
            _connectionString = connectionString;
        }

        public string CurrentUserId
        {
            get
            {
                if (string.IsNullOrEmpty(_user?.UserId)) throw new AccessDeniedException();
                return _user.UserId;
            }
        }

        public bool IsPlatformAdministrator()
        {
            var userId = _user?.UserId;
            if (string.IsNullOrEmpty(userId)) return false;
            return _db.Roles.Any(r => r.Name == PlatformRoles.PlatformAdministrator && r.Users.Any(u => u.UserId == userId));
        }

        /// <summary>Whether the caller holds the given platform (Identity) role, read from the database.</summary>
        public bool HasPlatformRole(string roleName)
        {
            var userId = _user?.UserId;
            if (string.IsNullOrEmpty(userId)) return false;
            return _db.Roles.Any(r => r.Name == roleName && r.Users.Any(u => u.UserId == userId));
        }

        public void RequirePlatformRole(string roleName, string entityType, object entityId, string operation)
        {
            if (!HasPlatformRole(roleName)) throw Deny(null, entityType, entityId, operation + ": requires " + roleName);
        }

        /// <summary>Whether the caller is an active member of at least one active organisation.</summary>
        public bool IsActiveMemberOfAnyOrganisation()
        {
            var userId = _user?.UserId;
            if (string.IsNullOrEmpty(userId)) return false;
            return _db.OrganisationMembers.Any(m => m.UserId == userId && m.IsActive &&
                _db.Organisations.Any(o => o.Id == m.OrganisationId && o.IsActive));
        }

        public void RequirePlatformAdministrator(string operation)
        {
            if (!IsPlatformAdministrator()) throw Deny(null, "Platform", null, operation + ": not a platform administrator");
        }

        /// <summary>The caller's active membership of the organisation, or null.</summary>
        public OrganisationMember Membership(Guid organisationId)
        {
            var userId = _user?.UserId;
            if (string.IsNullOrEmpty(userId)) return null;
            return _db.OrganisationMembers.AsNoTracking().SingleOrDefault(m =>
                m.OrganisationId == organisationId && m.UserId == userId && m.IsActive &&
                _db.Organisations.Any(o => o.Id == organisationId && o.IsActive));
        }

        /// <summary>
        /// Requires an active membership holding at least one of <paramref name="anyOf"/>
        /// (<see cref="OrganisationRole.None"/> means any role other than ClientContributor alone).
        /// </summary>
        public OrganisationMember RequireRole(Guid organisationId, OrganisationRole anyOf, string entityType, object entityId, string operation)
        {
            var member = Membership(organisationId);
            var allowed = member != null && (anyOf == OrganisationRole.None
                ? (member.Roles & ~OrganisationRole.ClientContributor) != 0
                : member.Roles.HasAny(anyOf));
            if (!allowed) throw Deny(organisationId, entityType, entityId, operation + ": requires " + anyOf);
            return member;
        }

        public EngagementAccess LoadEngagement(Guid engagementId, string operation, bool tracking = false)
        {
            var access = EngagementAccessFor(engagementId, tracking);
            if (access == null) throw Deny(null, "Engagement", engagementId, operation + ": not found");
            if (!access.CanView) throw Deny(access.Engagement.OrganisationId, "Engagement", engagementId, operation + ": not on team");
            return access;
        }

        /// <summary>
        /// The current user's standing on an engagement, or null if it does not exist. Does not deny or log:
        /// callers that allow other routes in (an assigned client contributor) decide and deny themselves.
        /// </summary>
        public EngagementAccess EngagementAccessFor(Guid engagementId, bool tracking = false)
        {
            var query = tracking ? _db.Engagements : _db.Engagements.AsNoTracking();
            var engagement = query.SingleOrDefault(e => e.Id == engagementId);
            if (engagement == null) return null;

            var member = Membership(engagement.OrganisationId);
            var userId = _user?.UserId;
            var teamRoles = member == null
                ? new List<EngagementRole>()
                : _db.EngagementTeamMembers.AsNoTracking()
                    .Where(t => t.EngagementId == engagementId && t.UserId == userId)
                    .Select(t => t.Role).ToList();
            return new EngagementAccess(engagement, member, teamRoles);
        }

        /// <summary>Records an access denial and returns the exception for the caller to throw.</summary>
        public AccessDeniedException Deny(Guid? organisationId, string entityType, object entityId, string reason)
        {
            try
            {
                AuditTrail.AppendStandalone(_connectionString, AuditActions.AccessDenied, organisationId,
                    _user?.UserId, entityType, entityId?.ToString(), reason);
            }
            catch (Exception ex)
            {
                // Never let logging failure turn a denial into an allow; still deny.
                AppLog.Error(ex, "Failed to record access denial for {EntityType} {EntityId}", entityType, entityId);
            }
            return new AccessDeniedException();
        }
    }

    internal sealed class EngagementAccess
    {
        public EngagementAccess(Engagement engagement, OrganisationMember member, IReadOnlyCollection<EngagementRole> teamRoles)
        {
            Engagement = engagement;
            Member = member;
            TeamRoles = teamRoles;
        }

        public Engagement Engagement { get; }
        public OrganisationMember Member { get; }
        public IReadOnlyCollection<EngagementRole> TeamRoles { get; }

        public bool IsPartner => Member != null && Member.Roles.HasAny(OrganisationRole.EngagementPartner);
        public bool IsLead => TeamRoles.Contains(EngagementRole.Lead);
        public bool IsReviewer => TeamRoles.Contains(EngagementRole.Reviewer);

        public bool CanView =>
            Member != null && (Member.Roles & ~OrganisationRole.ClientContributor) != 0 && (IsPartner || TeamRoles.Count > 0);

        public bool CanEdit => Engagement.IsOpenForEditing && (IsPartner || IsLead);

        /// <summary>Evidence can still be added and reviewed: not Closed or Cancelled.</summary>
        public bool IsActive => Engagement.Status != EngagementStatus.Closed && Engagement.Status != EngagementStatus.Cancelled;

        /// <summary>Team members who may upload evidence (not read-only members).</summary>
        public bool CanUploadAsTeam => CanView && IsActive && (IsPartner || TeamRoles.Any(r => r != EngagementRole.ReadOnly));

        public bool CanReviewEvidence => CanView && IsActive && (IsPartner || IsLead || IsReviewer);

        public bool MayMoveTo(EngagementStatus target)
        {
            if (!EngagementWorkflow.IsAllowed(Engagement.Status, target)) return false;
            switch (target)
            {
                case EngagementStatus.Planned:
                case EngagementStatus.InReview:
                    return IsLead || IsPartner;
                case EngagementStatus.InProgress:
                    return Engagement.Status == EngagementStatus.InReview ? IsReviewer || IsPartner : IsLead || IsPartner;
                case EngagementStatus.Closed:
                    return (IsReviewer || IsPartner) && !IsLead; // segregation of duties
                case EngagementStatus.Cancelled:
                    return IsPartner;
                default:
                    return false;
            }
        }
    }
}
