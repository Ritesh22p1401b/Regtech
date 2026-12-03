using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Evidence;
using Regtech.Domain.Regulatory;
using Regtech.Infrastructure.Documents;
using Regtech.Infrastructure.Evidence;

namespace Regtech.Application.Evidence
{
    /// <summary>Received evidence file as an agent tool sees it (no storage keys or uploader identities).</summary>
    internal sealed class AgentEvidenceFile
    {
        public Guid FileId { get; set; }
        public string RequestReference { get; set; }
        public string RequestTitle { get; set; }
        public string FileName { get; set; }
        public EvidenceFileType Type { get; set; }
        public int Version { get; set; }
        public FileProcessingStatus ProcessingStatus { get; set; }
        public FileReviewStatus ReviewStatus { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public int? PageCount { get; set; }
    }

    internal sealed class EvidenceExtract
    {
        public Guid FileId { get; set; }
        public string FileName { get; set; }
        public ConfidentialityClass Confidentiality { get; set; }
        public bool Extracted { get; set; }
        public string Message { get; set; }
        public int PageCount { get; set; }
        public int? Page { get; set; }
        public string Text { get; set; }
    }

    public sealed partial class EvidenceService
    {
        /// <summary>Current versions of received files on the engagement. Team access only.</summary>
        internal IReadOnlyList<AgentEvidenceFile> ListFilesForAgent(Guid engagementId)
        {
            Access.LoadEngagement(engagementId, "AgentListEvidenceFiles");
            var files = Db.EvidenceFiles.AsNoTracking().Where(f => f.EngagementId == engagementId).ToList();
            var requests = Db.EvidenceRequests.AsNoTracking().Where(r => r.EngagementId == engagementId)
                .Select(r => new { r.Id, r.Number, r.Title }).ToList().ToDictionary(r => r.Id);
            return EvidenceRules.CurrentVersions(files)
                .OrderBy(f => requests[f.RequestId].Number).ThenBy(f => f.UploadedUtc)
                .Select(f => new AgentEvidenceFile
                {
                    FileId = f.Id,
                    RequestReference = "R-" + requests[f.RequestId].Number.ToString("000"),
                    RequestTitle = requests[f.RequestId].Title,
                    FileName = f.OriginalFileName,
                    Type = f.DetectedType,
                    Version = f.Version,
                    ProcessingStatus = f.ProcessingStatus,
                    ReviewStatus = f.ReviewStatus,
                    Confidentiality = f.Confidentiality,
                    PageCount = f.PageCount
                }).ToList();
        }

        /// <summary>Confidentiality of a file the caller can reach, without reading it (lets the caller withhold content first).</summary>
        internal ConfidentialityClass ConfidentialityForAgent(Guid fileId)
        {
            var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == fileId);
            if (file == null) throw Access.Deny(null, "EvidenceFile", fileId, "AgentInspectEvidence: not found");
            var access = LoadRequest(file.RequestId, "AgentInspectEvidence");
            if (!access.IsTeam) throw Access.Deny(file.OrganisationId, "EvidenceFile", fileId, "AgentInspectEvidence: team only");
            return file.Confidentiality;
        }

        /// <summary>
        /// Extracts text from a file on the engagement after the same access, quarantine and integrity checks as a
        /// download. Audited as a read by the agent run. Returns at most <paramref name="maxCharacters"/> characters.
        /// </summary>
        internal EvidenceExtract ExtractForAgent(Guid engagementId, Guid fileId, int? page, int maxCharacters, Guid runId)
        {
            var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == fileId);
            if (file == null) throw Access.Deny(null, "EvidenceFile", fileId, "AgentInspectEvidence: not found");
            var access = LoadRequest(file.RequestId, "AgentInspectEvidence");
            if (!access.IsTeam || file.EngagementId != engagementId)
            {
                throw Access.Deny(file.OrganisationId, "EvidenceFile", fileId, "AgentInspectEvidence: not on this engagement's team");
            }

            var result = new EvidenceExtract { FileId = file.Id, FileName = file.OriginalFileName, Confidentiality = file.Confidentiality, Page = page };
            if (!EvidenceRules.IsDownloadable(file) || file.ProcessingStatus == FileProcessingStatus.Unreadable)
            {
                result.Message = "The file is quarantined, held by the malware scan or unreadable; its content is not available.";
                return result;
            }
            if (!EvidenceTextExtractor.Supports(file.DetectedType))
            {
                result.Message = EvidenceTextExtractor.Extract(file.DetectedType, new byte[0]).Message;
                return result;
            }

            byte[] content;
            try
            {
                using (var stream = _store.OpenRead(file.StorageKey))
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    content = copy.ToArray();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                content = null;
            }
            string actual;
            using (var check = new MemoryStream(content ?? new byte[0], false)) actual = content == null ? null : LocalFileEvidenceStore.HashOf(check);
            if (actual != file.Sha256)
            {
                InTransaction(() => Audit(AuditActions.EvidenceIntegrityFailure, file.OrganisationId, "EvidenceFile", file.Id,
                    "Stage=AgentInspection; " + (actual == null ? "Stored file missing or unreadable" : "SHA-256 mismatch")));
                result.Message = "The stored file failed its integrity check; its content is not available. The event has been logged.";
                return result;
            }

            var extraction = EvidenceTextExtractor.Extract(file.DetectedType, content);
            result.PageCount = extraction.PageCount;
            if (extraction.Status != ExtractionStatus.Extracted)
            {
                result.Message = extraction.Message ?? "No text could be extracted.";
                return result;
            }

            var pages = page.HasValue ? extraction.Pages.Where(p => p.PageNumber == page.Value).ToList() : extraction.Pages.ToList();
            if (pages.Count == 0)
            {
                result.Message = "The document has no page " + page + " (it has " + extraction.PageCount + ").";
                return result;
            }
            var text = string.Join("\n\n", pages.Select(p => (extraction.PageCount > 1 ? "[page " + p.PageNumber + "]\n" : string.Empty) + p.Text));
            result.Extracted = true;
            result.Text = text.Length > maxCharacters ? text.Substring(0, maxCharacters) : text;

            InTransaction(() => Audit(AuditActions.EvidenceFileDownloaded, file.OrganisationId, "EvidenceFile", file.Id,
                "Request=" + access.Request.Reference + "; File=" + file.OriginalFileName + " (v" + file.Version + "); Sha256=" + file.Sha256 +
                "; By=AgentRun " + runId + (page.HasValue ? "; Page=" + page : "")));
            return result;
        }
    }
}
