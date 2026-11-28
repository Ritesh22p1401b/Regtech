using System;

namespace Regtech.Domain.Organisations
{
    /// <summary>Organisation-scoped roles. A member may hold several.</summary>
    [Flags]
    public enum OrganisationRole
    {
        None = 0,
        OrganisationAdministrator = 1 << 0,
        EngagementPartner = 1 << 1,
        AuditManager = 1 << 2,
        Auditor = 1 << 3,
        ComplianceOfficer = 1 << 4,
        RiskManager = 1 << 5,
        ReadOnlyReviewer = 1 << 6,
        ClientContributor = 1 << 7
    }

    public static class OrganisationRoles
    {
        public const OrganisationRole All =
            OrganisationRole.OrganisationAdministrator | OrganisationRole.EngagementPartner | OrganisationRole.AuditManager |
            OrganisationRole.Auditor | OrganisationRole.ComplianceOfficer | OrganisationRole.RiskManager |
            OrganisationRole.ReadOnlyReviewer | OrganisationRole.ClientContributor;

        public static bool HasAny(this OrganisationRole roles, OrganisationRole required) => (roles & required) != 0;

        public static bool IsValid(OrganisationRole roles) => roles != OrganisationRole.None && (roles & ~All) == 0;
    }
}
