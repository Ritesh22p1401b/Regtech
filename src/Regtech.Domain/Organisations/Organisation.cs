using System;

namespace Regtech.Domain.Organisations
{
    /// <summary>A tenant: an audit firm or a regulated entity's internal audit department.</summary>
    public class Organisation
    {
        public const int NameMaxLength = 200;

        public Guid Id { get; set; }
        public string Name { get; set; }
        public OrganisationKind Kind { get; set; }

        /// <summary>ISO 3166-1 alpha-2 code of the home jurisdiction (for example IN).</summary>
        public string JurisdictionCode { get; set; }

        public bool IsActive { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public enum OrganisationKind
    {
        AuditFirm = 1,
        InternalAuditDepartment = 2
    }
}
