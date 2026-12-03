using System;
using System.Collections.Generic;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;

namespace Regtech.Application
{
    // Read models returned to the web tier. They are plain data: no EF types, no tracking.

    public sealed class OrganisationSummary
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public OrganisationKind Kind { get; set; }
        public string JurisdictionCode { get; set; }
        public bool IsActive { get; set; }
        public int ActiveMemberCount { get; set; }
    }

    public sealed class MyOrganisation
    {
        public Guid OrganisationId { get; set; }
        public string Name { get; set; }
        public OrganisationRole Roles { get; set; }
    }

    public sealed class MemberView
    {
        public Guid MemberId { get; set; }
        public string UserId { get; set; }
        public string DisplayName { get; set; }
        public string Email { get; set; }
        public OrganisationRole Roles { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class RegulatedEntityView
    {
        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public string LegalName { get; set; }
        public string ShortName { get; set; }
        public EntityCategory Category { get; set; }
        public string JurisdictionCode { get; set; }
        public string RegistrationReference { get; set; }
        public bool IsActive { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class BusinessUnitView
    {
        public Guid Id { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public Guid? ParentBusinessUnitId { get; set; }
        public string ParentName { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public BusinessUnitType UnitType { get; set; }
        public string Location { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class EngagementSummary
    {
        public Guid Id { get; set; }
        public string Reference { get; set; }
        public string Title { get; set; }
        public string EntityName { get; set; }
        public AuditType AuditType { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public EngagementStatus Status { get; set; }
    }

    public sealed class TeamMemberView
    {
        public Guid TeamMemberId { get; set; }
        public string UserId { get; set; }
        public string DisplayName { get; set; }
        public EngagementRole Role { get; set; }
    }

    public sealed class EngagementDetail
    {
        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public string EntityName { get; set; }
        public EntityCategory EntityCategory { get; set; }
        public string Reference { get; set; }
        public string Title { get; set; }
        public AuditType AuditType { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public string Objectives { get; set; }
        public string Scope { get; set; }
        public EngagementStatus Status { get; set; }
        public Guid? PriorEngagementId { get; set; }
        public string PriorEngagementReference { get; set; }
        public string PriorAuditReference { get; set; }
        public string CancellationReason { get; set; }
        public byte[] RowVersion { get; set; }

        public IReadOnlyList<BusinessUnitView> ScopeUnits { get; set; }
        public IReadOnlyList<TeamMemberView> Team { get; set; }

        /// <summary>What the current user may do. Advisory for the UI only; the server re-checks every action.</summary>
        public bool CanEdit { get; set; }
        public IReadOnlyList<EngagementStatus> AllowedTransitions { get; set; }
        public IReadOnlyList<string> PlanningGaps { get; set; }
    }

    public sealed class AuditEventView
    {
        public long Id { get; set; }
        public DateTime OccurredUtc { get; set; }
        public string ActorDisplayName { get; set; }
        public string Action { get; set; }
        public string Details { get; set; }
    }

    public sealed class CreateEngagementRequest
    {
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public string Reference { get; set; }
        public string Title { get; set; }
        public AuditType AuditType { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public string Objectives { get; set; }
        public string Scope { get; set; }
        public Guid? PriorEngagementId { get; set; }
        public string PriorAuditReference { get; set; }
    }

    public sealed class UpdateEngagementRequest
    {
        public Guid EngagementId { get; set; }
        public byte[] RowVersion { get; set; }
        public string Title { get; set; }
        public AuditType AuditType { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public string Objectives { get; set; }
        public string Scope { get; set; }
        public Guid? PriorEngagementId { get; set; }
        public string PriorAuditReference { get; set; }
    }

    public sealed class SignInResult
    {
        public bool Succeeded { get; set; }
        public bool LockedOut { get; set; }
        /// <summary>The password was right and the account has MFA: no identity yet; the second step must follow.</summary>
        public bool MfaRequired { get; set; }
        public string UserId { get; set; }
        public System.Security.Claims.ClaimsIdentity Identity { get; set; }
    }
}
