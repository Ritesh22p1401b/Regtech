using System;

namespace Regtech.Domain.Entities
{
    /// <summary>An auditee (bank, NBFC, company) profile owned by one organisation.</summary>
    public class RegulatedEntity
    {
        public const int LegalNameMaxLength = 300;
        public const int ShortNameMaxLength = 100;
        public const int RegistrationReferenceMaxLength = 100;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public string LegalName { get; set; }
        public string ShortName { get; set; }
        public EntityCategory Category { get; set; }
        public string JurisdictionCode { get; set; }

        /// <summary>Licence or registration reference as provided by the user (for example an RBI licence number).</summary>
        public string RegistrationReference { get; set; }

        public bool IsActive { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }
}
