using System;

namespace Regtech.Domain.Engagements
{
    public class EngagementScopeUnit
    {
        public Guid EngagementId { get; set; }
        public Guid BusinessUnitId { get; set; }
        public DateTime AddedUtc { get; set; }
        public string AddedByUserId { get; set; }
    }

    public class EngagementTeamMember
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string UserId { get; set; }
        public EngagementRole Role { get; set; }
        public DateTime AddedUtc { get; set; }
        public string AddedByUserId { get; set; }
    }
}
