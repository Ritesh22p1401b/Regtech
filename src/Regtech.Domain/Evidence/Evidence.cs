using System;
using System.Collections.Generic;
using System.Linq;

namespace Regtech.Domain.Evidence
{
    public enum EvidenceRequestStatus
    {
        NotRequested = 1,
        Requested = 2,
        Received = 3,
        PartiallyReceived = 4,
        Processing = 5,
        NeedsReview = 6,
        Accepted = 7,
        Rejected = 8,
        Unreadable = 9,
        NotApplicable = 10
    }

    /// <summary>What the user sees: the stored status, or Overdue when the request is past due and waiting on the client.</summary>
    public enum EvidenceDisplayStatus
    {
        NotRequested = 1,
        Requested = 2,
        Received = 3,
        PartiallyReceived = 4,
        Processing = 5,
        NeedsReview = 6,
        Accepted = 7,
        Rejected = 8,
        Unreadable = 9,
        NotApplicable = 10,
        Overdue = 11
    }

    public enum ConfidentialityClass
    {
        Internal = 1,
        Confidential = 2,
        Restricted = 3
    }

    public enum EvidenceFileType
    {
        Unknown = 0,
        Pdf = 1,
        Docx = 2,
        Xlsx = 3,
        Xls = 4,
        Csv = 5,
        Png = 6,
        Jpeg = 7
    }

    public enum FileProcessingStatus
    {
        Received = 1,
        Processing = 2,
        Readable = 3,
        Unreadable = 4,
        Quarantined = 5
    }

    public enum MalwareScanStatus
    {
        NotScanned = 0,
        Clean = 1,
        Infected = 2,
        ScanFailed = 3
    }

    public enum FileReviewStatus
    {
        Pending = 1,
        Accepted = 2,
        Rejected = 3
    }

    public class ChecklistTemplate
    {
        public const int NameMaxLength = 200;
        public const int TextMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class ChecklistTemplateItem
    {
        public const int CategoryMaxLength = 100;
        public const int TitleMaxLength = 300;

        public Guid Id { get; set; }
        public Guid TemplateId { get; set; }
        public int Sequence { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public ConfidentialityClass DefaultConfidentiality { get; set; }
    }

    public class EvidenceRequest
    {
        public const int ReferenceMaxLength = 20;
        public const int ReasonMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }

        /// <summary>Sequential per engagement: R-001, R-002, ...</summary>
        public int Number { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public DateTime? PeriodFrom { get; set; }
        public DateTime? PeriodTo { get; set; }
        public DateTime? DueDate { get; set; }
        public string AssignedClientUserId { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public EvidenceRequestStatus Status { get; set; }

        /// <summary>Reason for the last reviewer decision (rejection, partial receipt, not applicable).</summary>
        public string StatusReason { get; set; }
        public DateTime? RequestedUtc { get; set; }
        public string RequestedByUserId { get; set; }
        public DateTime? ReviewedUtc { get; set; }
        public string ReviewedByUserId { get; set; }
        public Guid? SourceTemplateItemId { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }

        public string Reference => "R-" + Number.ToString("000");
    }

    public class EvidenceFile
    {
        public const int FileNameMaxLength = 260;
        public const int StorageKeyMaxLength = 200;
        public const int MessageMaxLength = 1000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public Guid RequestId { get; set; }

        /// <summary>Groups the versions of one logical document.</summary>
        public Guid DocumentKey { get; set; }
        public int Version { get; set; }
        public string OriginalFileName { get; set; }
        public string DeclaredContentType { get; set; }
        public EvidenceFileType DetectedType { get; set; }
        public string StorageKey { get; set; }
        public long SizeBytes { get; set; }
        public string Sha256 { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public string Note { get; set; }
        public DateTime UploadedUtc { get; set; }
        public string UploadedByUserId { get; set; }

        public FileProcessingStatus ProcessingStatus { get; set; }
        public string ProcessingMessage { get; set; }
        public DateTime? ProcessedUtc { get; set; }
        public int? PageCount { get; set; }
        public int? SheetCount { get; set; }
        public int? RowCount { get; set; }
        public bool? HasTextLayer { get; set; }

        public MalwareScanStatus ScanStatus { get; set; }
        public string ScanEngine { get; set; }
        public DateTime? ScannedUtc { get; set; }

        public Guid? DuplicateOfFileId { get; set; }

        public FileReviewStatus ReviewStatus { get; set; }
        public string ReviewComment { get; set; }
        public DateTime? ReviewedUtc { get; set; }
        public string ReviewedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    /// <summary>Pure status rules for evidence requests.</summary>
    public static class EvidenceRules
    {
        /// <summary>States in which the request is waiting on whoever provides the evidence.</summary>
        public static readonly EvidenceRequestStatus[] AwaitingProvider =
        {
            EvidenceRequestStatus.Requested, EvidenceRequestStatus.PartiallyReceived,
            EvidenceRequestStatus.Rejected, EvidenceRequestStatus.Unreadable
        };

        public static bool IsOverdue(EvidenceRequest request, DateTime today) =>
            request.DueDate.HasValue && request.DueDate.Value.Date < today.Date && AwaitingProvider.Contains(request.Status);

        public static EvidenceDisplayStatus DisplayStatus(EvidenceRequest request, DateTime today) =>
            IsOverdue(request, today) ? EvidenceDisplayStatus.Overdue : (EvidenceDisplayStatus)(int)request.Status;

        /// <summary>Evidence still missing: requested but not yet usable.</summary>
        public static bool IsMissing(EvidenceRequestStatus status) => AwaitingProvider.Contains(status);

        /// <summary>Uploads are accepted while the request is open for evidence.</summary>
        public static bool AcceptsUploads(EvidenceRequestStatus status) =>
            status != EvidenceRequestStatus.NotRequested && status != EvidenceRequestStatus.Accepted && status != EvidenceRequestStatus.NotApplicable;

        /// <summary>
        /// Request status after processing, from its current files (latest version of each document):
        /// any readable file → Needs Review; otherwise any unreadable or quarantined file → Unreadable.
        /// </summary>
        public static EvidenceRequestStatus AfterProcessing(IEnumerable<EvidenceFile> currentFiles)
        {
            var files = currentFiles.Where(f => f.ReviewStatus != FileReviewStatus.Rejected).ToList();
            if (files.Any(f => f.ProcessingStatus == FileProcessingStatus.Readable)) return EvidenceRequestStatus.NeedsReview;
            if (files.Any(f => f.ProcessingStatus == FileProcessingStatus.Processing || f.ProcessingStatus == FileProcessingStatus.Received))
                return EvidenceRequestStatus.Processing;
            return EvidenceRequestStatus.Unreadable;
        }

        /// <summary>Latest version of each logical document.</summary>
        public static IEnumerable<EvidenceFile> CurrentVersions(IEnumerable<EvidenceFile> files) =>
            files.GroupBy(f => f.DocumentKey).Select(g => g.OrderByDescending(f => f.Version).First());

        public static bool IsDownloadable(EvidenceFile file) =>
            file.ProcessingStatus != FileProcessingStatus.Quarantined &&
            file.ScanStatus != MalwareScanStatus.Infected && file.ScanStatus != MalwareScanStatus.ScanFailed;
    }

    /// <summary>
    /// Category names of the 14 minimum areas in para 11 of the Commercial Banks Concurrent Audit Directions, 2026,
    /// as recorded (paraphrased) in docs/RESEARCH/REGULATORY_RESEARCH.md. Categories only; no documents are prescribed.
    /// </summary>
    public static class ConcurrentAuditAreas
    {
        public const string Source = "Commercial Banks – Concurrent Audit Directions, 2026, para 11 (area names as summarised in the Phase 0 research; verify against the official text)";

        public static readonly string[] Names =
        {
            "Cash (including physical verification)",
            "Loans and advances",
            "KYC / AML",
            "Remittances and bills (including SWIFT)",
            "Housekeeping, reconciliations, GL and parking accounts",
            "Treasury",
            "Non-fund-based business",
            "Foreign exchange",
            "Clearing",
            "Merchant banking",
            "Credit and debit cards",
            "Employee conduct",
            "Mis-selling",
            "Compliance with RBI directions and internal policies"
        };
    }
}
