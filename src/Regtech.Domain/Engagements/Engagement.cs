using System;

namespace Regtech.Domain.Engagements
{
    public class Engagement
    {
        public const int ReferenceMaxLength = 50;
        public const int TitleMaxLength = 200;
        public const int TextMaxLength = 4000;
        public const int PriorAuditReferenceMaxLength = 200;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }

        /// <summary>User-assigned reference, unique within the organisation.</summary>
        public string Reference { get; set; }

        public string Title { get; set; }
        public AuditType AuditType { get; set; }

        /// <summary>Inclusive audit period, stored as dates (time part is always midnight).</summary>
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }

        public string Objectives { get; set; }
        public string Scope { get; set; }
        public EngagementStatus Status { get; set; }

        /// <summary>Earlier engagement in this organisation for the same entity, if any.</summary>
        public Guid? PriorEngagementId { get; set; }

        /// <summary>Free-text reference to a prior audit report not held in the system.</summary>
        public string PriorAuditReference { get; set; }

        public string CancellationReason { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }

        public bool IsOpenForEditing =>
            Status == EngagementStatus.Draft || Status == EngagementStatus.Planned || Status == EngagementStatus.InProgress;
    }

    public enum AuditType
    {
        RiskBasedInternalAudit = 1,
        ConcurrentAudit = 2,
        StatutoryBranchAudit = 3,
        StatutoryCentralAudit = 4,
        Other = 99
    }

    public enum EngagementStatus
    {
        Draft = 1,
        Planned = 2,
        InProgress = 3,
        InReview = 4,
        Closed = 5,
        Cancelled = 6
    }

    public enum EngagementRole
    {
        Lead = 1,
        Auditor = 2,
        Reviewer = 3,
        ReadOnly = 4
    }
}
