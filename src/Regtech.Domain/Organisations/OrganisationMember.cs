using System;

namespace Regtech.Domain.Organisations
{
    public class OrganisationMember
    {
        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }

        /// <summary>Identity user id.</summary>
        public string UserId { get; set; }

        public OrganisationRole Roles { get; set; }
        public bool IsActive { get; set; }
        public DateTime AddedUtc { get; set; }
        public string AddedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }
}
