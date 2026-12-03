using System;
using System.Collections.Generic;
using System.IO;
using Regtech.Domain.Engagements;
using Regtech.Domain.Evidence;

namespace Regtech.Application.Evidence
{
    /// <summary>
    /// Evidence settings supplied by the host. Plain values only, so the web project needs no Infrastructure types.
    /// </summary>
    public sealed class EvidenceSettings
    {
        public const long DefaultMaxUploadBytes = 25L * 1024 * 1024;

        /// <summary>Folder for evidence originals. Must be outside the web root.</summary>
        public string StorePath { get; set; }

        /// <summary>"Defender" (Microsoft Defender MpCmdRun) or "None".</summary>
        public string MalwareScanner { get; set; }

        public string DefenderPath { get; set; }

        /// <summary>Refuse uploads unless a malware scanner is configured (required in production).</summary>
        public bool RequireMalwareScan { get; set; }

        public long MaxUploadBytes { get; set; } = DefaultMaxUploadBytes;

        /// <summary>%LOCALAPPDATA%\ReguAudit\evidence: per-user, outside the repository and the web root.</summary>
        public static string DefaultStorePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReguAudit", "evidence");

        /// <summary>
        /// Throws if <paramref name="storePath"/> is inside <paramref name="webRoot"/> (evidence must never be web-served).
        /// </summary>
        public static void EnsureOutsideWebRoot(string storePath, string webRoot)
        {
            if (string.IsNullOrWhiteSpace(storePath)) throw new InvalidOperationException("An evidence storage folder is required.");
            if (string.IsNullOrWhiteSpace(webRoot)) return;
            var store = Path.GetFullPath(storePath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var root = Path.GetFullPath(webRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (store.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The evidence storage folder must be outside the web application folder.");
            }
        }
    }

    public sealed class EvidencePermissions
    {
        public bool CanManageRequests { get; set; }
        public bool CanUpload { get; set; }
        public bool CanReview { get; set; }
        public bool IsClientView { get; set; }
    }

    public sealed class EvidenceRequestSummary
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public string Reference { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string BranchName { get; set; }
        public DateTime? PeriodFrom { get; set; }
        public DateTime? PeriodTo { get; set; }
        public DateTime? DueDate { get; set; }
        public EvidenceRequestStatus Status { get; set; }
        public EvidenceDisplayStatus DisplayStatus { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public string AssignedClientName { get; set; }
        public int FileCount { get; set; }
        public int UnreadableFileCount { get; set; }
        public bool IsMissing { get; set; }
        public bool IsOverdue { get; set; }
    }

    public sealed class EvidenceFileView
    {
        public Guid Id { get; set; }
        public Guid DocumentKey { get; set; }
        public int Version { get; set; }
        public bool IsCurrentVersion { get; set; }
        public string OriginalFileName { get; set; }
        public EvidenceFileType DetectedType { get; set; }
        public long SizeBytes { get; set; }
        public string Sha256 { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public string Note { get; set; }
        public DateTime UploadedUtc { get; set; }
        public string UploadedByUserId { get; set; }
        public string UploadedByName { get; set; }
        public FileProcessingStatus ProcessingStatus { get; set; }
        public string ProcessingMessage { get; set; }
        public int? PageCount { get; set; }
        public int? SheetCount { get; set; }
        public int? RowCount { get; set; }
        public bool? HasTextLayer { get; set; }
        public MalwareScanStatus ScanStatus { get; set; }
        public string ScanEngine { get; set; }
        public Guid? DuplicateOfFileId { get; set; }
        public string DuplicateOfDescription { get; set; }
        public FileReviewStatus ReviewStatus { get; set; }
        public string ReviewComment { get; set; }
        public string ReviewedByName { get; set; }
        public bool IsDownloadable { get; set; }
    }

    public sealed class EvidenceWorkspace
    {
        public Guid EngagementId { get; set; }
        public Guid OrganisationId { get; set; }
        public string EngagementReference { get; set; }
        public string EngagementTitle { get; set; }
        public EngagementStatus EngagementStatus { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public EvidencePermissions Permissions { get; set; }
        public IReadOnlyList<EvidenceRequestSummary> Requests { get; set; }
        public IReadOnlyList<EvidenceRequestSummary> Missing { get; set; }

        /// <summary>Current file versions that are unreadable or quarantined (not rejected by review).</summary>
        public IReadOnlyList<EvidenceProblemFile> ProblemFiles { get; set; }
        public IReadOnlyDictionary<EvidenceDisplayStatus, int> CountsByStatus { get; set; }
        public IReadOnlyList<NamedOption> Branches { get; set; }
        public IReadOnlyList<NamedOption> ClientContributors { get; set; }
        public IReadOnlyList<NamedOption> Templates { get; set; }
        public string MalwareScanner { get; set; }
        public bool MalwareScannerConfigured { get; set; }
    }

    public sealed class EvidenceProblemFile
    {
        public Guid FileId { get; set; }
        public Guid RequestId { get; set; }
        public string RequestReference { get; set; }
        public string FileName { get; set; }
        public FileProcessingStatus ProcessingStatus { get; set; }
        public MalwareScanStatus ScanStatus { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public string Message { get; set; }
    }

    public sealed class NamedOption
    {
        public string Value { get; set; }
        public string Text { get; set; }
    }

    public sealed class EvidenceRequestDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public Guid OrganisationId { get; set; }
        public string EngagementReference { get; set; }
        public string EngagementTitle { get; set; }
        public string Reference { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public string BranchName { get; set; }
        public DateTime? PeriodFrom { get; set; }
        public DateTime? PeriodTo { get; set; }
        public DateTime? DueDate { get; set; }
        public string AssignedClientUserId { get; set; }
        public string AssignedClientName { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public EvidenceRequestStatus Status { get; set; }
        public EvidenceDisplayStatus DisplayStatus { get; set; }
        public string StatusReason { get; set; }
        public DateTime? RequestedUtc { get; set; }
        public string RequestedByName { get; set; }
        public DateTime? ReviewedUtc { get; set; }
        public string ReviewedByName { get; set; }
        public byte[] RowVersion { get; set; }
        public EvidencePermissions Permissions { get; set; }
        public bool AcceptsUploads { get; set; }
        public IReadOnlyList<EvidenceFileView> Files { get; set; }
        public IReadOnlyList<AuditEventView> History { get; set; }
        public IReadOnlyList<NamedOption> Branches { get; set; }
        public IReadOnlyList<NamedOption> ClientContributors { get; set; }
        public long MaxUploadBytes { get; set; }
    }

    public sealed class EvidenceRequestInput
    {
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public DateTime? PeriodFrom { get; set; }
        public DateTime? PeriodTo { get; set; }
        public DateTime? DueDate { get; set; }
        public string AssignedClientUserId { get; set; }
        public ConfidentialityClass Confidentiality { get; set; } = ConfidentialityClass.Confidential;
    }

    public sealed class EvidenceUpload
    {
        public Guid RequestId { get; set; }
        public string FileName { get; set; }
        public string DeclaredContentType { get; set; }
        public Stream Content { get; set; }
        public string Note { get; set; }

        /// <summary>Set to upload a new version of an existing file in the same request.</summary>
        public Guid? ReplacesFileId { get; set; }
    }

    public sealed class EvidenceUploadResult
    {
        public Guid FileId { get; set; }
        public int Version { get; set; }
        public string Sha256 { get; set; }
        public FileProcessingStatus ProcessingStatus { get; set; }
        public MalwareScanStatus ScanStatus { get; set; }
        public string Message { get; set; }
        public Guid? DuplicateOfFileId { get; set; }
    }

    public enum EvidenceRequestDecision
    {
        Accept = 1,
        PartiallyReceived = 2,
        Reject = 3
    }

    /// <summary>An evidence original opened for an authorised download. Dispose to release the stream.</summary>
    public sealed class EvidenceDownload : IDisposable
    {
        public string FileName { get; set; }
        public string ContentType { get; set; }
        public long SizeBytes { get; set; }
        public Stream Content { get; set; }

        public void Dispose() => Content?.Dispose();
    }

    public sealed class ChecklistTemplateSummary
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsActive { get; set; }
        public int ItemCount { get; set; }
    }

    public sealed class ChecklistTemplateDetail
    {
        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsActive { get; set; }
        public bool CanManage { get; set; }
        public IReadOnlyList<ChecklistItemView> Items { get; set; }
    }

    public sealed class ChecklistItemView
    {
        public Guid Id { get; set; }
        public int Sequence { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public ConfidentialityClass DefaultConfidentiality { get; set; }
    }
}
