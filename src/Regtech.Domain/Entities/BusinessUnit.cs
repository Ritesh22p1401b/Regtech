using System;

namespace Regtech.Domain.Entities
{
    public class BusinessUnit
    {
        public const int CodeMaxLength = 50;
        public const int NameMaxLength = 200;
        public const int LocationMaxLength = 200;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public Guid? ParentBusinessUnitId { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public BusinessUnitType UnitType { get; set; }
        public string Location { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public enum BusinessUnitType
    {
        HeadOffice = 1,
        ZonalOffice = 2,
        RegionalOffice = 3,
        Branch = 4,
        CentralisedProcessingCentre = 5,
        Department = 6,
        Other = 99
    }
}
