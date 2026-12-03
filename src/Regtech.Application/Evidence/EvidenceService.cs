using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Evidence;
using Regtech.Domain.Organisations;
using Regtech.Infrastructure.Evidence;
using Regtech.Infrastructure.Logging;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Evidence
{
    /// <summary>
    /// Evidence requests (PBC checklist), secure upload, processing, review and authorised download.
    /// Every method re-checks engagement access; client contributors reach only requests assigned to them.
    /// </summary>
    public sealed partial class EvidenceService : ServiceBase
    {
        private const OrganisationRole TemplateManagers =
            OrganisationRole.OrganisationAdministrator | OrganisationRole.EngagementPartner | OrganisationRole.AuditManager;

        private readonly IEvidenceStore _store;
        private readonly IMalwareScanner _scanner;
        private readonly EvidenceSettings _settings;

        internal EvidenceService(ReguAuditDbContext db, AccessControl access, IEvidenceStore store, IMalwareScanner scanner, EvidenceSettings settings)
            : base(db, access)
        {
            _store = store;
            _scanner = scanner;
            _settings = settings;
        }

        /// <summary>Today's date for overdue calculations (tests may substitute it).</summary>
        internal Func<DateTime> Today { get; set; } = () => DateTime.Today;

        public string MalwareScannerName => _scanner.Name;
        public bool MalwareScannerConfigured => _scanner.IsConfigured;

        // ================================================================ access

        private sealed class RequestAccess
        {
            public EvidenceRequest Request;
            public EngagementAccess Engagement;
            public bool IsClient;

            public bool IsTeam => Engagement.CanView;
            public bool CanManage => IsTeam && Engagement.CanEdit;
            public bool CanUpload => (Engagement.CanUploadAsTeam || (IsClient && Engagement.IsActive)) && EvidenceRules.AcceptsUploads(Request.Status);
            public bool CanReview => IsTeam && Engagement.CanReviewEvidence;

            public EvidencePermissions Permissions => new EvidencePermissions
            {
                CanManageRequests = CanManage,
                CanUpload = CanUpload,
                CanReview = CanReview,
                IsClientView = !IsTeam
            };
        }

        private RequestAccess LoadRequest(Guid requestId, string operation, bool tracking = false)
        {
            var query = tracking ? Db.EvidenceRequests : Db.EvidenceRequests.AsNoTracking();
            var request = query.SingleOrDefault(r => r.Id == requestId);
            if (request == null) throw Access.Deny(null, "EvidenceRequest", requestId, operation + ": not found");

            var engagement = Access.EngagementAccessFor(request.EngagementId);
            var userId = Access.CurrentUserId;
            var isClient = engagement != null && !engagement.CanView && engagement.Member != null &&
                           engagement.Member.Roles.HasAny(OrganisationRole.ClientContributor) &&
                           userId != null && request.AssignedClientUserId == userId &&
                           request.Status != EvidenceRequestStatus.NotRequested;
            if (engagement == null || (!engagement.CanView && !isClient))
            {
                throw Access.Deny(request.OrganisationId, "EvidenceRequest", requestId, operation + ": no access");
            }
            return new RequestAccess { Request = request, Engagement = engagement, IsClient = isClient };
        }

        private RequestAccess RequireManage(Guid requestId, string operation, bool tracking = true)
        {
            var access = LoadRequest(requestId, operation, tracking);
            if (!access.CanManage) throw Access.Deny(access.Request.OrganisationId, "EvidenceRequest", requestId, operation + ": requires engagement lead or partner on an open engagement");
            return access;
        }

        private RequestAccess RequireReview(Guid requestId, string operation, bool tracking = true)
        {
            var access = LoadRequest(requestId, operation, tracking);
            if (!access.CanReview) throw Access.Deny(access.Request.OrganisationId, "EvidenceRequest", requestId, operation + ": requires lead, reviewer or partner");
            return access;
        }

        private EngagementAccess RequireEngagementManage(Guid engagementId, string operation)
        {
            var access = Access.LoadEngagement(engagementId, operation);
            if (!access.CanEdit) throw Access.Deny(access.Engagement.OrganisationId, "Engagement", engagementId, operation + ": requires engagement lead or partner on an open engagement");
            return access;
        }

        // ================================================================ queries

        public EvidenceWorkspace GetWorkspace(Guid engagementId)
        {
            var access = Access.LoadEngagement(engagementId, "GetEvidenceWorkspace");
            var engagement = access.Engagement;
            var today = Today();

            var requests = SummariesQuery(Db.EvidenceRequests.AsNoTracking().Where(r => r.EngagementId == engagementId), today);
            var problems = ProblemFiles(engagementId);
            var counts = requests.GroupBy(r => r.DisplayStatus).ToDictionary(g => g.Key, g => g.Count());

            var orgId = engagement.OrganisationId;
            var templates = Db.ChecklistTemplates.AsNoTracking()
                .Where(t => t.OrganisationId == orgId && t.IsActive)
                .OrderBy(t => t.Name)
                .Select(t => new { t.Id, t.Name }).ToList()
                .Select(t => new NamedOption { Value = t.Id.ToString(), Text = t.Name }).ToList();

            return new EvidenceWorkspace
            {
                EngagementId = engagement.Id,
                OrganisationId = orgId,
                EngagementReference = engagement.Reference,
                EngagementTitle = engagement.Title,
                EngagementStatus = engagement.Status,
                PeriodStart = engagement.PeriodStart,
                PeriodEnd = engagement.PeriodEnd,
                Permissions = new EvidencePermissions
                {
                    CanManageRequests = access.CanEdit,
                    CanUpload = access.CanUploadAsTeam,
                    CanReview = access.CanReviewEvidence
                },
                Requests = requests,
                Missing = requests.Where(r => r.IsMissing).ToList(),
                ProblemFiles = problems,
                CountsByStatus = counts,
                Branches = Branches(engagementId),
                ClientContributors = ClientContributors(orgId),
                Templates = templates,
                MalwareScanner = _scanner.Name,
                MalwareScannerConfigured = _scanner.IsConfigured
            };
        }

        /// <summary>Requests assigned to the signed-in client contributor, across their organisations.</summary>
        public IReadOnlyList<EvidenceRequestSummary> GetMyRequests()
        {
            var userId = Access.CurrentUserId;
            if (userId == null) return new List<EvidenceRequestSummary>();
            var client = OrganisationRole.ClientContributor;
            var query = from r in Db.EvidenceRequests.AsNoTracking()
                        where r.AssignedClientUserId == userId && r.Status != EvidenceRequestStatus.NotRequested
                        where Db.OrganisationMembers.Any(m => m.OrganisationId == r.OrganisationId && m.UserId == userId && m.IsActive && (m.Roles & client) == client)
                        where Db.Organisations.Any(o => o.Id == r.OrganisationId && o.IsActive)
                        select r;
            return SummariesQuery(query, Today());
        }

        private List<EvidenceRequestSummary> SummariesQuery(IQueryable<EvidenceRequest> source, DateTime today)
        {
            var rows = (from r in source
                        join e in Db.Engagements.AsNoTracking() on r.EngagementId equals e.Id
                        join b in Db.BusinessUnits.AsNoTracking() on r.BusinessUnitId equals (Guid?)b.Id into branches
                        from b in branches.DefaultIfEmpty()
                        join u in Db.Users.AsNoTracking() on r.AssignedClientUserId equals u.Id into clients
                        from u in clients.DefaultIfEmpty()
                        orderby e.Reference, r.Number
                        select new
                        {
                            Request = r,
                            EngagementReference = e.Reference,
                            BranchName = b == null ? null : b.Code + " " + b.Name,
                            ClientName = u == null ? null : u.DisplayName
                        }).ToList();

            var ids = rows.Select(x => x.Request.Id).ToList();
            var files = Db.EvidenceFiles.AsNoTracking().Where(f => ids.Contains(f.RequestId)).ToList();

            return rows.Select(x =>
            {
                var current = EvidenceRules.CurrentVersions(files.Where(f => f.RequestId == x.Request.Id)).ToList();
                return new EvidenceRequestSummary
                {
                    Id = x.Request.Id,
                    EngagementId = x.Request.EngagementId,
                    EngagementReference = x.EngagementReference,
                    Reference = x.Request.Reference,
                    Category = x.Request.Category,
                    Title = x.Request.Title,
                    BranchName = x.BranchName,
                    PeriodFrom = x.Request.PeriodFrom,
                    PeriodTo = x.Request.PeriodTo,
                    DueDate = x.Request.DueDate,
                    Status = x.Request.Status,
                    DisplayStatus = EvidenceRules.DisplayStatus(x.Request, today),
                    Confidentiality = x.Request.Confidentiality,
                    AssignedClientName = x.ClientName,
                    FileCount = current.Count,
                    UnreadableFileCount = current.Count(IsProblem),
                    IsMissing = EvidenceRules.IsMissing(x.Request.Status),
                    IsOverdue = EvidenceRules.IsOverdue(x.Request, today)
                };
            }).ToList();
        }

        private static bool IsProblem(EvidenceFile f) =>
            f.ReviewStatus != FileReviewStatus.Rejected &&
            (f.ProcessingStatus == FileProcessingStatus.Unreadable || f.ProcessingStatus == FileProcessingStatus.Quarantined);

        private List<EvidenceProblemFile> ProblemFiles(Guid engagementId)
        {
            var files = Db.EvidenceFiles.AsNoTracking().Where(f => f.EngagementId == engagementId).ToList();
            var numbers = Db.EvidenceRequests.AsNoTracking().Where(r => r.EngagementId == engagementId)
                .Select(r => new { r.Id, r.Number }).ToList().ToDictionary(r => r.Id, r => "R-" + r.Number.ToString("000"));
            return EvidenceRules.CurrentVersions(files).Where(IsProblem)
                .OrderBy(f => numbers[f.RequestId]).ThenBy(f => f.UploadedUtc)
                .Select(f => new EvidenceProblemFile
                {
                    FileId = f.Id,
                    RequestId = f.RequestId,
                    RequestReference = numbers[f.RequestId],
                    FileName = f.OriginalFileName,
                    ProcessingStatus = f.ProcessingStatus,
                    ScanStatus = f.ScanStatus,
                    Confidentiality = f.Confidentiality,
                    Message = f.ProcessingMessage
                }).ToList();
        }

        private List<NamedOption> Branches(Guid engagementId) =>
            (from s in Db.EngagementScopeUnits.AsNoTracking()
             join b in Db.BusinessUnits.AsNoTracking() on s.BusinessUnitId equals b.Id
             where s.EngagementId == engagementId
             orderby b.Code
             select new { b.Id, b.Code, b.Name }).ToList()
            .Select(b => new NamedOption { Value = b.Id.ToString(), Text = b.Code + " " + b.Name }).ToList();

        private List<NamedOption> ClientContributors(Guid organisationId)
        {
            var client = OrganisationRole.ClientContributor;
            return (from m in Db.OrganisationMembers.AsNoTracking()
                    join u in Db.Users.AsNoTracking() on m.UserId equals u.Id
                    where m.OrganisationId == organisationId && m.IsActive && (m.Roles & client) == client
                    orderby u.DisplayName
                    select new { u.Id, u.DisplayName, u.Email }).ToList()
                .Select(u => new NamedOption { Value = u.Id, Text = u.DisplayName + " (" + u.Email + ")" }).ToList();
        }

        public EvidenceRequestDetail GetRequest(Guid requestId)
        {
            var access = LoadRequest(requestId, "GetEvidenceRequest");
            var r = access.Request;
            var engagement = access.Engagement.Engagement;

            var files = Db.EvidenceFiles.AsNoTracking().Where(f => f.RequestId == requestId).ToList();
            var currentIds = new HashSet<Guid>(EvidenceRules.CurrentVersions(files).Select(f => f.Id));
            var userIds = files.Select(f => f.UploadedByUserId).Concat(files.Select(f => f.ReviewedByUserId))
                .Concat(new[] { r.AssignedClientUserId, r.RequestedByUserId, r.ReviewedByUserId })
                .Where(id => id != null).Distinct().ToList();
            var names = Db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, u.DisplayName }).ToList()
                .ToDictionary(u => u.Id, u => u.DisplayName);
            string NameOf(string id) => id != null && names.TryGetValue(id, out var n) ? n : null;

            var duplicateIds = files.Where(f => f.DuplicateOfFileId.HasValue).Select(f => f.DuplicateOfFileId.Value).Distinct().ToList();
            var duplicates = access.IsTeam
                ? (from f in Db.EvidenceFiles.AsNoTracking()
                   join q in Db.EvidenceRequests.AsNoTracking() on f.RequestId equals q.Id
                   where duplicateIds.Contains(f.Id)
                   select new { f.Id, f.OriginalFileName, f.Version, q.Number }).ToList()
                    .ToDictionary(d => d.Id, d => "R-" + d.Number.ToString("000") + ": " + d.OriginalFileName + " (v" + d.Version + ")")
                : new Dictionary<Guid, string>();

            string branch = null;
            if (r.BusinessUnitId.HasValue)
            {
                var unitId = r.BusinessUnitId.Value;
                branch = Db.BusinessUnits.AsNoTracking().Where(b => b.Id == unitId).Select(b => b.Code + " " + b.Name).SingleOrDefault();
            }

            return new EvidenceRequestDetail
            {
                Id = r.Id,
                EngagementId = r.EngagementId,
                OrganisationId = r.OrganisationId,
                EngagementReference = engagement.Reference,
                EngagementTitle = engagement.Title,
                Reference = r.Reference,
                Category = r.Category,
                Title = r.Title,
                Description = r.Description,
                BusinessUnitId = r.BusinessUnitId,
                BranchName = branch,
                PeriodFrom = r.PeriodFrom,
                PeriodTo = r.PeriodTo,
                DueDate = r.DueDate,
                AssignedClientUserId = r.AssignedClientUserId,
                AssignedClientName = NameOf(r.AssignedClientUserId),
                Confidentiality = r.Confidentiality,
                Status = r.Status,
                DisplayStatus = EvidenceRules.DisplayStatus(r, Today()),
                StatusReason = r.StatusReason,
                RequestedUtc = r.RequestedUtc,
                RequestedByName = NameOf(r.RequestedByUserId),
                ReviewedUtc = r.ReviewedUtc,
                ReviewedByName = NameOf(r.ReviewedByUserId),
                RowVersion = r.RowVersion,
                Permissions = access.Permissions,
                AcceptsUploads = EvidenceRules.AcceptsUploads(r.Status),
                Files = files.OrderBy(f => f.UploadedUtc).ThenBy(f => f.Version).Select(f => new EvidenceFileView
                {
                    Id = f.Id,
                    DocumentKey = f.DocumentKey,
                    Version = f.Version,
                    IsCurrentVersion = currentIds.Contains(f.Id),
                    OriginalFileName = f.OriginalFileName,
                    DetectedType = f.DetectedType,
                    SizeBytes = f.SizeBytes,
                    Sha256 = f.Sha256,
                    Confidentiality = f.Confidentiality,
                    Note = f.Note,
                    UploadedUtc = f.UploadedUtc,
                    UploadedByUserId = f.UploadedByUserId,
                    UploadedByName = NameOf(f.UploadedByUserId),
                    ProcessingStatus = f.ProcessingStatus,
                    ProcessingMessage = f.ProcessingMessage,
                    PageCount = f.PageCount,
                    SheetCount = f.SheetCount,
                    RowCount = f.RowCount,
                    HasTextLayer = f.HasTextLayer,
                    ScanStatus = f.ScanStatus,
                    ScanEngine = f.ScanEngine,
                    DuplicateOfFileId = f.DuplicateOfFileId,
                    DuplicateOfDescription = f.DuplicateOfFileId.HasValue
                        ? (duplicates.TryGetValue(f.DuplicateOfFileId.Value, out var d) ? d : "an earlier upload")
                        : null,
                    ReviewStatus = f.ReviewStatus,
                    ReviewComment = f.ReviewComment,
                    ReviewedByName = NameOf(f.ReviewedByUserId),
                    IsDownloadable = EvidenceRules.IsDownloadable(f)
                }).ToList(),
                History = access.IsTeam ? History(r.Id, files.Select(f => f.Id)) : new List<AuditEventView>(),
                Branches = access.IsTeam ? Branches(r.EngagementId) : new List<NamedOption>(),
                ClientContributors = access.IsTeam ? ClientContributors(r.OrganisationId) : new List<NamedOption>(),
                MaxUploadBytes = _settings.MaxUploadBytes
            };
        }

        private List<AuditEventView> History(Guid requestId, IEnumerable<Guid> fileIds)
        {
            var id = requestId.ToString();
            var ids = fileIds.Select(f => f.ToString()).ToList();
            return (from ev in Db.AuditEvents.AsNoTracking()
                    join u in Db.Users.AsNoTracking() on ev.ActorUserId equals u.Id into actors
                    from u in actors.DefaultIfEmpty()
                    where (ev.EntityType == "EvidenceRequest" && ev.EntityId == id) || (ev.EntityType == "EvidenceFile" && ids.Contains(ev.EntityId))
                    orderby ev.Id descending
                    select new AuditEventView
                    {
                        Id = ev.Id,
                        OccurredUtc = ev.OccurredUtc,
                        ActorDisplayName = u.DisplayName,
                        Action = ev.Action,
                        Details = ev.Details
                    }).ToList();
        }

        // ================================================================ requests

        public Guid CreateRequest(Guid engagementId, EvidenceRequestInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var access = RequireEngagementManage(engagementId, "CreateEvidenceRequest");
            var engagement = access.Engagement;

            var request = new EvidenceRequest
            {
                Id = Guid.NewGuid(),
                OrganisationId = engagement.OrganisationId,
                EngagementId = engagementId,
                Status = EvidenceRequestStatus.NotRequested,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
            Apply(request, input);

            return InTransaction(() =>
            {
                request.Number = NextNumber(engagementId);
                Db.EvidenceRequests.Add(request);
                Db.SaveChanges();
                Audit(AuditActions.EvidenceRequestCreated, request.OrganisationId, "EvidenceRequest", request.Id,
                    "Engagement=" + engagement.Reference + "; Request=" + request.Reference + "; Category=" + request.Category);
                return request.Id;
            }, "Another request was created at the same time. Try again.");
        }

        private int NextNumber(Guid engagementId) =>
            (Db.EvidenceRequests.Where(r => r.EngagementId == engagementId).Max(r => (int?)r.Number) ?? 0) + 1;

        public void UpdateRequest(Guid requestId, EvidenceRequestInput input, byte[] rowVersion)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var access = RequireManage(requestId, "UpdateEvidenceRequest");
            var request = access.Request;
            if (request.Status == EvidenceRequestStatus.Accepted || request.Status == EvidenceRequestStatus.NotApplicable)
            {
                throw new ValidationFailedException("Accepted or not-applicable requests cannot be edited. Reopen the request first.");
            }
            if (rowVersion != null) Db.Entry(request).Property(r => r.RowVersion).OriginalValue = rowVersion;

            var before = Snapshot(request);
            Apply(request, input);
            var changed = before.Where(kv => !Equals(kv.Value, Snapshot(request)[kv.Key])).Select(kv => kv.Key).ToList();
            if (changed.Count == 0) return;

            request.UpdatedUtc = DateTime.UtcNow;
            request.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.EvidenceRequestUpdated, request.OrganisationId, "EvidenceRequest", request.Id,
                    "Request=" + request.Reference + "; Changed=" + string.Join(",", changed));
            });
        }

        private static Dictionary<string, object> Snapshot(EvidenceRequest r) => new Dictionary<string, object>
        {
            { "Category", r.Category }, { "Title", r.Title }, { "Description", r.Description },
            { "Branch", r.BusinessUnitId }, { "PeriodFrom", r.PeriodFrom }, { "PeriodTo", r.PeriodTo },
            { "DueDate", r.DueDate }, { "AssignedClient", r.AssignedClientUserId }, { "Confidentiality", r.Confidentiality }
        };

        private void Apply(EvidenceRequest request, EvidenceRequestInput input)
        {
            var category = Validation.Clean(input.Category);
            var title = Validation.Clean(input.Title);
            var description = Validation.Clean(input.Description);
            var client = Validation.Clean(input.AssignedClientUserId);
            var engagementId = request.EngagementId;
            var orgId = request.OrganisationId;

            var branchOk = true;
            if (input.BusinessUnitId.HasValue)
            {
                var unitId = input.BusinessUnitId.Value;
                branchOk = Db.EngagementScopeUnits.Any(s => s.EngagementId == engagementId && s.BusinessUnitId == unitId);
            }
            var clientOk = true;
            if (client != null)
            {
                var role = OrganisationRole.ClientContributor;
                clientOk = Db.OrganisationMembers.Any(m => m.OrganisationId == orgId && m.UserId == client && m.IsActive && (m.Roles & role) == role);
            }

            new Validation()
                .Required(category, "Category", ChecklistTemplateItem.CategoryMaxLength)
                .Required(title, "Title", ChecklistTemplateItem.TitleMaxLength)
                .Optional(description, "Description", ChecklistTemplate.TextMaxLength)
                .Defined(input.Confidentiality, "Confidentiality")
                .Check(!input.PeriodFrom.HasValue || !input.PeriodTo.HasValue || input.PeriodTo.Value.Date >= input.PeriodFrom.Value.Date,
                    "The period end must be on or after the period start.")
                .Check(branchOk, "The branch must be one of the units in the engagement scope.")
                .Check(clientOk, "The assigned person must be an active client contributor of this organisation.")
                .ThrowIfInvalid();

            request.Category = category;
            request.Title = title;
            request.Description = description;
            request.BusinessUnitId = input.BusinessUnitId;
            request.PeriodFrom = input.PeriodFrom?.Date;
            request.PeriodTo = input.PeriodTo?.Date;
            request.DueDate = input.DueDate?.Date;
            request.AssignedClientUserId = client;
            request.Confidentiality = input.Confidentiality;
        }

        /// <summary>Not Requested → Requested.</summary>
        public void SendRequest(Guid requestId)
        {
            var access = RequireManage(requestId, "SendEvidenceRequest");
            var request = access.Request;
            if (request.Status != EvidenceRequestStatus.NotRequested) throw new ValidationFailedException("Only requests that have not been sent can be sent.");
            InTransaction(() =>
            {
                MarkRequested(request);
                Db.SaveChanges();
            });
        }

        /// <summary>Sends every Not Requested item of the engagement. Returns how many were sent.</summary>
        public int SendAllUnsent(Guid engagementId)
        {
            RequireEngagementManage(engagementId, "SendEvidenceRequests");
            return InTransaction(() =>
            {
                var pending = Db.EvidenceRequests.Where(r => r.EngagementId == engagementId && r.Status == EvidenceRequestStatus.NotRequested)
                    .OrderBy(r => r.Number).ToList();
                foreach (var request in pending) MarkRequested(request);
                Db.SaveChanges();
                return pending.Count;
            });
        }

        private void MarkRequested(EvidenceRequest request)
        {
            request.Status = EvidenceRequestStatus.Requested;
            request.RequestedUtc = DateTime.UtcNow;
            request.RequestedByUserId = Access.CurrentUserId;
            request.UpdatedUtc = request.RequestedUtc;
            request.UpdatedByUserId = Access.CurrentUserId;
            Audit(AuditActions.EvidenceRequestStatusChanged, request.OrganisationId, "EvidenceRequest", request.Id,
                "Request=" + request.Reference + "; From=NotRequested; To=Requested" +
                (request.DueDate.HasValue ? "; Due=" + request.DueDate.Value.ToString("yyyy-MM-dd") : ""));
        }

        public void MarkNotApplicable(Guid requestId, string reason)
        {
            var access = RequireManage(requestId, "MarkEvidenceNotApplicable");
            var request = access.Request;
            reason = Validation.Clean(reason);
            new Validation()
                .Required(reason, "Reason", EvidenceRequest.ReasonMaxLength)
                .Check(request.Status != EvidenceRequestStatus.Accepted && request.Status != EvidenceRequestStatus.NotApplicable,
                    "Accepted or already not-applicable requests cannot be marked not applicable.")
                .ThrowIfInvalid();
            ChangeStatus(request, EvidenceRequestStatus.NotApplicable, reason, reviewed: false);
        }

        /// <summary>Not Applicable → Not Requested; Accepted → Requested (more evidence needed). Lead or partner.</summary>
        public void ReopenRequest(Guid requestId, string reason)
        {
            var access = RequireManage(requestId, "ReopenEvidenceRequest");
            var request = access.Request;
            reason = Validation.Clean(reason);
            new Validation()
                .Required(reason, "Reason", EvidenceRequest.ReasonMaxLength)
                .Check(request.Status == EvidenceRequestStatus.Accepted || request.Status == EvidenceRequestStatus.NotApplicable,
                    "Only accepted or not-applicable requests can be reopened.")
                .ThrowIfInvalid();
            var target = request.Status == EvidenceRequestStatus.NotApplicable ? EvidenceRequestStatus.NotRequested : EvidenceRequestStatus.Requested;
            if (target == EvidenceRequestStatus.NotRequested)
            {
                request.ReviewedUtc = null;
                request.ReviewedByUserId = null;
            }
            ChangeStatus(request, target, reason, reviewed: false);
        }

        /// <summary>Reviewer decision on a request whose files have been reviewed.</summary>
        public void DecideRequest(Guid requestId, EvidenceRequestDecision decision, string reason, byte[] rowVersion)
        {
            var access = RequireReview(requestId, "DecideEvidenceRequest");
            var request = access.Request;
            if (rowVersion != null) Db.Entry(request).Property(r => r.RowVersion).OriginalValue = rowVersion;
            reason = Validation.Clean(reason);

            var files = EvidenceRules.CurrentVersions(Db.EvidenceFiles.AsNoTracking().Where(f => f.RequestId == requestId).ToList()).ToList();
            var validation = new Validation()
                .Defined(decision, "Decision")
                .Optional(reason, "Reason", EvidenceRequest.ReasonMaxLength);
            EvidenceRequestStatus target;
            switch (decision)
            {
                case EvidenceRequestDecision.Accept:
                    target = EvidenceRequestStatus.Accepted;
                    validation
                        .Check(request.Status == EvidenceRequestStatus.NeedsReview, "Only requests that need review can be accepted.")
                        .Check(files.Any(f => f.ReviewStatus == FileReviewStatus.Accepted), "Accept at least one file before accepting the request.")
                        .Check(!files.Any(f => f.ReviewStatus == FileReviewStatus.Pending && f.ProcessingStatus == FileProcessingStatus.Readable),
                            "Review every readable file before accepting the request.");
                    break;
                case EvidenceRequestDecision.PartiallyReceived:
                    target = EvidenceRequestStatus.PartiallyReceived;
                    validation
                        .Check(request.Status == EvidenceRequestStatus.NeedsReview, "Only requests that need review can be marked partially received.")
                        .Check(reason != null, "Say what is still missing.");
                    break;
                default:
                    target = EvidenceRequestStatus.Rejected;
                    validation
                        .Check(request.Status == EvidenceRequestStatus.NeedsReview || request.Status == EvidenceRequestStatus.Unreadable,
                            "Only requests that need review or are unreadable can be rejected.")
                        .Check(reason != null, "Give the reason for rejecting the evidence.");
                    break;
            }
            validation.ThrowIfInvalid();
            ChangeStatus(request, target, reason, reviewed: true);
        }

        private void ChangeStatus(EvidenceRequest request, EvidenceRequestStatus target, string reason, bool reviewed)
        {
            var from = request.Status;
            request.Status = target;
            request.StatusReason = reason;
            request.UpdatedUtc = DateTime.UtcNow;
            request.UpdatedByUserId = Access.CurrentUserId;
            if (reviewed)
            {
                request.ReviewedUtc = request.UpdatedUtc;
                request.ReviewedByUserId = Access.CurrentUserId;
            }
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.EvidenceRequestStatusChanged, request.OrganisationId, "EvidenceRequest", request.Id,
                    "Request=" + request.Reference + "; From=" + from + "; To=" + target + (reason != null ? "; Reason given" : ""));
            });
        }

        // ================================================================ upload and processing

        public EvidenceUploadResult Upload(EvidenceUpload upload)
        {
            if (upload == null) throw new ArgumentNullException(nameof(upload));
            var access = LoadRequest(upload.RequestId, "UploadEvidence");
            var request = access.Request;
            var canUploadHere = access.Engagement.CanUploadAsTeam || (access.IsClient && access.Engagement.IsActive);
            if (!canUploadHere) throw Access.Deny(request.OrganisationId, "EvidenceRequest", request.Id, "UploadEvidence: not permitted");
            if (!EvidenceRules.AcceptsUploads(request.Status))
            {
                throw new ValidationFailedException("This request is not accepting evidence (status: " + request.Status + ").");
            }
            if (_settings.RequireMalwareScan && !_scanner.IsConfigured)
            {
                throw new ValidationFailedException("Uploads are disabled: no malware scanner is configured on this server.");
            }

            var fileName = SafeFileName(upload.FileName);
            var note = Validation.Clean(upload.Note);
            new Validation()
                .Check(upload.Content != null, "Choose a file to upload.")
                .Required(fileName, "File name", EvidenceFile.FileNameMaxLength)
                .Optional(note, "Note", EvidenceFile.MessageMaxLength)
                .ThrowIfInvalid();

            if (!EvidenceFileInspector.AllowedExtensions.TryGetValue(Path.GetExtension(fileName) ?? "", out var type))
            {
                RejectUpload(request, fileName, "File type not accepted. Upload PDF, DOCX, XLSX, XLS, CSV, PNG or JPEG files.");
            }

            // New version of an existing document in the same request?
            var documentKey = Guid.NewGuid();
            var version = 1;
            if (upload.ReplacesFileId.HasValue)
            {
                var replacedId = upload.ReplacesFileId.Value;
                var replaced = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == replacedId);
                if (replaced == null || replaced.RequestId != request.Id)
                {
                    throw Access.Deny(request.OrganisationId, "EvidenceFile", replacedId, "UploadEvidence: replaced file not in this request");
                }
                documentKey = replaced.DocumentKey;
                version = Db.EvidenceFiles.Where(f => f.DocumentKey == documentKey).Max(f => f.Version) + 1;
            }

            StoredObject stored;
            try
            {
                stored = _store.Save(request.OrganisationId, upload.Content, _settings.MaxUploadBytes);
            }
            catch (EvidenceTooLargeException ex)
            {
                RejectUpload(request, fileName, ex.Message);
                throw; // unreachable: RejectUpload throws
            }

            var error = stored.SizeBytes == 0 ? "The file is empty." : CheckContent(type, stored.Key);
            if (error != null)
            {
                _store.DiscardUnrecorded(stored.Key);
                RejectUpload(request, fileName, error);
            }

            var engagementId = request.EngagementId;
            var sha = stored.Sha256;
            var duplicateOf = Db.EvidenceFiles.AsNoTracking()
                .Where(f => f.EngagementId == engagementId && f.Sha256 == sha)
                .OrderBy(f => f.UploadedUtc).Select(f => (Guid?)f.Id).FirstOrDefault();

            var file = new EvidenceFile
            {
                Id = Guid.NewGuid(),
                OrganisationId = request.OrganisationId,
                EngagementId = engagementId,
                RequestId = request.Id,
                DocumentKey = documentKey,
                Version = version,
                OriginalFileName = fileName,
                DeclaredContentType = Truncate(Validation.Clean(upload.DeclaredContentType), 200),
                DetectedType = type,
                StorageKey = stored.Key,
                SizeBytes = stored.SizeBytes,
                Sha256 = sha,
                Confidentiality = request.Confidentiality,
                Note = note,
                UploadedUtc = DateTime.UtcNow,
                UploadedByUserId = Access.CurrentUserId,
                ProcessingStatus = FileProcessingStatus.Received,
                ScanStatus = MalwareScanStatus.NotScanned,
                DuplicateOfFileId = duplicateOf,
                ReviewStatus = FileReviewStatus.Pending
            };

            try
            {
                InTransaction(() =>
                {
                    var tracked = Db.EvidenceRequests.Single(r => r.Id == file.RequestId);
                    var from = tracked.Status;
                    tracked.Status = EvidenceRequestStatus.Received;
                    tracked.UpdatedUtc = file.UploadedUtc;
                    tracked.UpdatedByUserId = Access.CurrentUserId;
                    Db.EvidenceFiles.Add(file);
                    Db.SaveChanges();
                    Audit(AuditActions.EvidenceFileUploaded, file.OrganisationId, "EvidenceFile", file.Id,
                        "Request=" + tracked.Reference + "; File=" + fileName + "; Type=" + type + "; Size=" + file.SizeBytes +
                        "; Sha256=" + sha + "; Version=" + version + "; Store=" + _store.Name +
                        (access.IsClient ? "; By=ClientContributor" : "") +
                        (duplicateOf.HasValue ? "; DuplicateOf=" + duplicateOf.Value : ""));
                    if (from != EvidenceRequestStatus.Received)
                    {
                        Audit(AuditActions.EvidenceRequestStatusChanged, file.OrganisationId, "EvidenceRequest", tracked.Id,
                            "Request=" + tracked.Reference + "; From=" + from + "; To=Received");
                    }
                });
            }
            catch
            {
                _store.DiscardUnrecorded(stored.Key);
                throw;
            }

            var processed = Process(file.Id);
            return new EvidenceUploadResult
            {
                FileId = file.Id,
                Version = version,
                Sha256 = sha,
                ProcessingStatus = processed.ProcessingStatus,
                ScanStatus = processed.ScanStatus,
                Message = processed.ProcessingMessage,
                DuplicateOfFileId = duplicateOf
            };
        }

        private string CheckContent(EvidenceFileType type, string key)
        {
            using (var stream = _store.OpenRead(key))
            {
                var header = new byte[512];
                var length = 0;
                int read;
                while (length < header.Length && (read = stream.Read(header, length, header.Length - length)) > 0) length += read;
                var error = EvidenceFileInspector.CheckSignature(type, header, length);
                if (error != null) return error;
                stream.Position = 0;
                return EvidenceFileInspector.CheckStructure(type, stream);
            }
        }

        private void RejectUpload(EvidenceRequest request, string fileName, string reason)
        {
            InTransaction(() => Audit(AuditActions.EvidenceUploadRejected, request.OrganisationId, "EvidenceRequest", request.Id,
                "Request=" + request.Reference + "; File=" + (fileName ?? "(none)") + "; Reason=" + reason));
            throw new ValidationFailedException(reason);
        }

        internal static string SafeFileName(string name)
        {
            if (name == null) return null;
            var n = name.Replace('\\', '/');
            n = n.Substring(n.LastIndexOf('/') + 1);
            var invalid = Path.GetInvalidFileNameChars();
            n = new string(n.Where(c => !char.IsControl(c)).Select(c => invalid.Contains(c) ? '_' : c).ToArray());
            n = n.Trim().TrimEnd('.', ' ');
            return n.Length == 0 ? null : n;
        }

        private static string Truncate(string value, int max) => value == null || value.Length <= max ? value : value.Substring(0, max);

        /// <summary>Re-runs scanning and the readability check (for example after a scanner outage). Lead, reviewer or partner.</summary>
        public EvidenceUploadResult Reprocess(Guid fileId)
        {
            var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == fileId);
            if (file == null) throw Access.Deny(null, "EvidenceFile", fileId, "ReprocessEvidence: not found");
            var access = LoadRequest(file.RequestId, "ReprocessEvidence");
            if (!access.CanManage && !access.CanReview) throw Access.Deny(file.OrganisationId, "EvidenceFile", fileId, "ReprocessEvidence: not permitted");

            var files = Db.EvidenceFiles.AsNoTracking().Where(f => f.RequestId == file.RequestId).ToList();
            new Validation()
                .Check(EvidenceRules.CurrentVersions(files).Any(f => f.Id == fileId), "Only the current version of a file can be reprocessed.")
                .Check(file.ScanStatus != MalwareScanStatus.Infected, "Files in which a threat was detected stay quarantined.")
                .Check(file.ProcessingStatus != FileProcessingStatus.Readable, "The file has already been processed successfully.")
                .Check(EvidenceRules.AcceptsUploads(access.Request.Status), "The request is closed for evidence.")
                .ThrowIfInvalid();
            var processed = Process(fileId);
            return new EvidenceUploadResult
            {
                FileId = processed.Id,
                Version = processed.Version,
                Sha256 = processed.Sha256,
                ProcessingStatus = processed.ProcessingStatus,
                ScanStatus = processed.ScanStatus,
                Message = processed.ProcessingMessage,
                DuplicateOfFileId = processed.DuplicateOfFileId
            };
        }

        /// <summary>
        /// Processing → (malware scan, integrity re-check, readability check) → Readable / Unreadable / Quarantined.
        /// Each step commits separately, so a failure part-way leaves a visible Processing state that can be reprocessed.
        /// </summary>
        private EvidenceFile Process(Guid fileId)
        {
            EvidenceFile file = null;
            InTransaction(() =>
            {
                file = Db.EvidenceFiles.Single(f => f.Id == fileId);
                var request = Db.EvidenceRequests.Single(r => r.Id == file.RequestId);
                file.ProcessingStatus = FileProcessingStatus.Processing;
                file.ProcessingMessage = null;
                request.Status = EvidenceRequestStatus.Processing;
                Db.SaveChanges();
            });

            var scan = Scan(file);
            InspectionResult inspection = null;
            string integrityError = null;
            if (scan.Status != MalwareScanStatus.Infected && scan.Status != MalwareScanStatus.ScanFailed)
            {
                try
                {
                    using (var stream = _store.OpenRead(file.StorageKey))
                    {
                        if (LocalFileEvidenceStore.HashOf(stream) != file.Sha256) integrityError = "The stored file no longer matches its recorded SHA-256.";
                        else
                        {
                            stream.Position = 0;
                            inspection = EvidenceFileInspector.Inspect(file.DetectedType, stream);
                        }
                    }
                }
                catch (IOException)
                {
                    integrityError = "The stored file could not be read.";
                }
                catch (UnauthorizedAccessException)
                {
                    integrityError = "The stored file could not be read.";
                }
            }

            InTransaction(() =>
            {
                file.ScanStatus = scan.Status;
                file.ScanEngine = Truncate(scan.Engine, 100);
                file.ScannedUtc = scan.Status == MalwareScanStatus.NotScanned ? (DateTime?)null : DateTime.UtcNow;
                file.ProcessedUtc = DateTime.UtcNow;
                string outcome;
                if (scan.Status == MalwareScanStatus.Infected || scan.Status == MalwareScanStatus.ScanFailed)
                {
                    file.ProcessingStatus = FileProcessingStatus.Quarantined;
                    file.ProcessingMessage = scan.Status == MalwareScanStatus.Infected
                        ? "Quarantined: the malware scanner reported a threat. The file cannot be downloaded. " + scan.Detail
                        : "Held: the malware scan failed (" + scan.Detail + "). Reprocess once the scanner is available.";
                    outcome = scan.Status.ToString();
                }
                else if (integrityError != null)
                {
                    file.ProcessingStatus = FileProcessingStatus.Unreadable;
                    file.ProcessingMessage = integrityError;
                    outcome = "IntegrityFailure";
                }
                else
                {
                    file.ProcessingStatus = inspection.Readable ? FileProcessingStatus.Readable : FileProcessingStatus.Unreadable;
                    file.ProcessingMessage = Truncate(Join(inspection.Message, scan.Status == MalwareScanStatus.NotScanned ? "Not scanned for malware (no scanner configured)." : null), EvidenceFile.MessageMaxLength);
                    file.PageCount = inspection.PageCount;
                    file.SheetCount = inspection.SheetCount;
                    file.RowCount = inspection.RowCount;
                    file.HasTextLayer = inspection.HasTextLayer;
                    outcome = file.ProcessingStatus.ToString();
                }

                var request = Db.EvidenceRequests.Single(r => r.Id == file.RequestId);
                var siblings = Db.EvidenceFiles.Where(f => f.RequestId == request.Id).ToList();
                request.Status = EvidenceRules.AfterProcessing(EvidenceRules.CurrentVersions(siblings));
                Db.SaveChanges();

                Audit(file.ProcessingStatus == FileProcessingStatus.Quarantined ? AuditActions.EvidenceFileQuarantined : AuditActions.EvidenceFileProcessed,
                    file.OrganisationId, "EvidenceFile", file.Id,
                    "Request=" + request.Reference + "; Outcome=" + outcome + "; Scan=" + scan.Status + " (" + (scan.Engine ?? "none") + ")" +
                    "; RequestStatus=" + request.Status);
                if (integrityError != null)
                {
                    Audit(AuditActions.EvidenceIntegrityFailure, file.OrganisationId, "EvidenceFile", file.Id, "Stage=Processing; " + integrityError);
                }
            });
            return file;
        }

        private MalwareScanResult Scan(EvidenceFile file)
        {
            if (!_scanner.IsConfigured) return new NoMalwareScanner().Scan(null);
            var path = _store.GetLocalPath(file.StorageKey);
            if (path == null) return new MalwareScanResult { Status = MalwareScanStatus.ScanFailed, Engine = _scanner.Name, Detail = "The store has no local file to scan." };
            try
            {
                return _scanner.Scan(path);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                AppLog.Error(ex, "Malware scan failed for evidence file {FileId}", file.Id);
                return new MalwareScanResult { Status = MalwareScanStatus.ScanFailed, Engine = _scanner.Name, Detail = "Scanner error." };
            }
        }

        private static string Join(string a, string b) => a == null ? b : b == null ? a : a + " " + b;

        // ================================================================ review

        public void ReviewFile(Guid fileId, bool accept, string comment)
        {
            var file = Db.EvidenceFiles.SingleOrDefault(f => f.Id == fileId);
            if (file == null) throw Access.Deny(null, "EvidenceFile", fileId, "ReviewEvidenceFile: not found");
            var access = RequireReview(file.RequestId, "ReviewEvidenceFile", tracking: false);
            comment = Validation.Clean(comment);

            var files = Db.EvidenceFiles.AsNoTracking().Where(f => f.RequestId == file.RequestId).ToList();
            new Validation()
                .Check(file.UploadedByUserId != Access.CurrentUserId, "You cannot review a file you uploaded yourself.")
                .Check(file.ProcessingStatus == FileProcessingStatus.Readable, "Only readable files can be accepted or rejected; reject the request instead.")
                .Check(file.ReviewStatus == FileReviewStatus.Pending, "This file has already been reviewed.")
                .Check(EvidenceRules.CurrentVersions(files).Any(f => f.Id == fileId), "Only the current version of a file can be reviewed.")
                .Check(access.Request.Status == EvidenceRequestStatus.NeedsReview, "The request is not awaiting review.")
                .Check(accept || comment != null, "Give the reason for rejecting the file.")
                .Optional(comment, "Comment", EvidenceFile.MessageMaxLength)
                .ThrowIfInvalid();

            file.ReviewStatus = accept ? FileReviewStatus.Accepted : FileReviewStatus.Rejected;
            file.ReviewComment = comment;
            file.ReviewedUtc = DateTime.UtcNow;
            file.ReviewedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.EvidenceFileReviewed, file.OrganisationId, "EvidenceFile", file.Id,
                    "Request=" + access.Request.Reference + "; File=" + file.OriginalFileName + " (v" + file.Version + "); Decision=" + file.ReviewStatus);
            });
        }

        // ================================================================ download

        /// <summary>
        /// Opens an original for download after access, quarantine and integrity checks. Every download is audited.
        /// </summary>
        public EvidenceDownload OpenDownload(Guid fileId)
        {
            var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == fileId);
            if (file == null) throw Access.Deny(null, "EvidenceFile", fileId, "DownloadEvidence: not found");
            var access = LoadRequest(file.RequestId, "DownloadEvidence");

            if (!EvidenceRules.IsDownloadable(file))
            {
                Access.Deny(file.OrganisationId, "EvidenceFile", fileId, "DownloadEvidence: file is quarantined or held (" + file.ScanStatus + ")");
                throw new ValidationFailedException("This file is quarantined or held by the malware scan and cannot be downloaded.");
            }

            string actual;
            try
            {
                using (var check = _store.OpenRead(file.StorageKey)) actual = LocalFileEvidenceStore.HashOf(check);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                actual = null;
            }
            if (actual != file.Sha256)
            {
                InTransaction(() => Audit(AuditActions.EvidenceIntegrityFailure, file.OrganisationId, "EvidenceFile", file.Id,
                    "Stage=Download; " + (actual == null ? "Stored file missing or unreadable" : "SHA-256 mismatch")));
                throw new ValidationFailedException("The stored file failed its integrity check and cannot be downloaded. The event has been logged.");
            }

            InTransaction(() => Audit(AuditActions.EvidenceFileDownloaded, file.OrganisationId, "EvidenceFile", file.Id,
                "Request=" + access.Request.Reference + "; File=" + file.OriginalFileName + " (v" + file.Version + "); Sha256=" + file.Sha256 +
                (access.IsClient ? "; By=ClientContributor" : "")));

            return new EvidenceDownload
            {
                FileName = file.OriginalFileName,
                ContentType = EvidenceFileInspector.ContentTypeOf(file.DetectedType),
                SizeBytes = file.SizeBytes,
                Content = _store.OpenRead(file.StorageKey)
            };
        }

        // ================================================================ checklist templates

        public IReadOnlyList<ChecklistTemplateSummary> ListTemplates(Guid organisationId)
        {
            Access.RequireRole(organisationId, OrganisationRole.None, "Organisation", organisationId, "ListChecklistTemplates");
            return Db.ChecklistTemplates.AsNoTracking()
                .Where(t => t.OrganisationId == organisationId)
                .OrderByDescending(t => t.IsActive).ThenBy(t => t.Name)
                .Select(t => new ChecklistTemplateSummary
                {
                    Id = t.Id,
                    Name = t.Name,
                    Description = t.Description,
                    IsActive = t.IsActive,
                    ItemCount = Db.ChecklistTemplateItems.Count(i => i.TemplateId == t.Id)
                }).ToList();
        }

        public bool CanManageTemplates(Guid organisationId)
        {
            var member = Access.Membership(organisationId);
            return member != null && member.Roles.HasAny(TemplateManagers);
        }

        public ChecklistTemplateDetail GetTemplate(Guid templateId)
        {
            var template = LoadTemplate(templateId, "GetChecklistTemplate", manage: false);
            return new ChecklistTemplateDetail
            {
                Id = template.Id,
                OrganisationId = template.OrganisationId,
                Name = template.Name,
                Description = template.Description,
                IsActive = template.IsActive,
                CanManage = CanManageTemplates(template.OrganisationId),
                Items = Db.ChecklistTemplateItems.AsNoTracking().Where(i => i.TemplateId == templateId).OrderBy(i => i.Sequence)
                    .Select(i => new ChecklistItemView
                    {
                        Id = i.Id,
                        Sequence = i.Sequence,
                        Category = i.Category,
                        Title = i.Title,
                        Description = i.Description,
                        DefaultConfidentiality = i.DefaultConfidentiality
                    }).ToList()
            };
        }

        private ChecklistTemplate LoadTemplate(Guid templateId, string operation, bool manage)
        {
            var template = Db.ChecklistTemplates.SingleOrDefault(t => t.Id == templateId);
            if (template == null) throw Access.Deny(null, "ChecklistTemplate", templateId, operation + ": not found");
            Access.RequireRole(template.OrganisationId, manage ? TemplateManagers : OrganisationRole.None, "ChecklistTemplate", templateId, operation);
            return template;
        }

        public Guid CreateTemplate(Guid organisationId, string name, string description)
        {
            Access.RequireRole(organisationId, TemplateManagers, "Organisation", organisationId, "CreateChecklistTemplate");
            var template = NewTemplate(organisationId, name, description);
            return InTransaction(() =>
            {
                Db.ChecklistTemplates.Add(template);
                Db.SaveChanges();
                Audit(AuditActions.ChecklistTemplateCreated, organisationId, "ChecklistTemplate", template.Id, "Name=" + template.Name);
                return template.Id;
            }, "A checklist with this name already exists.");
        }

        private ChecklistTemplate NewTemplate(Guid organisationId, string name, string description)
        {
            name = Validation.Clean(name);
            description = Validation.Clean(description);
            new Validation()
                .Required(name, "Name", ChecklistTemplate.NameMaxLength)
                .Optional(description, "Description", ChecklistTemplate.TextMaxLength)
                .ThrowIfInvalid();
            return new ChecklistTemplate
            {
                Id = Guid.NewGuid(),
                OrganisationId = organisationId,
                Name = name,
                Description = description,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
        }

        /// <summary>
        /// Creates a checklist whose categories are the 14 concurrent-audit areas named in the Phase 0 research.
        /// Each item is generic ("evidence for this area"); the documents themselves are for the engagement team to specify.
        /// </summary>
        public Guid CreateConcurrentAuditStarterTemplate(Guid organisationId)
        {
            Access.RequireRole(organisationId, TemplateManagers, "Organisation", organisationId, "CreateChecklistTemplate");
            var template = NewTemplate(organisationId, "Concurrent audit areas (starter)",
                "Categories: " + ConcurrentAuditAreas.Source + ". Items are placeholders: edit each request to name the documents needed before sending.");
            return InTransaction(() =>
            {
                Db.ChecklistTemplates.Add(template);
                var sequence = 0;
                foreach (var area in ConcurrentAuditAreas.Names)
                {
                    Db.ChecklistTemplateItems.Add(new ChecklistTemplateItem
                    {
                        Id = Guid.NewGuid(),
                        TemplateId = template.Id,
                        Sequence = ++sequence,
                        Category = area,
                        Title = "Evidence for the period: " + area,
                        Description = "Placeholder from the starter checklist. Specify the documents, registers or reports required.",
                        DefaultConfidentiality = ConfidentialityClass.Confidential
                    });
                }
                Db.SaveChanges();
                Audit(AuditActions.ChecklistTemplateCreated, organisationId, "ChecklistTemplate", template.Id,
                    "Name=" + template.Name + "; Items=" + sequence + "; Starter=ConcurrentAuditAreas");
                return template.Id;
            }, "A checklist with this name already exists.");
        }

        public Guid AddTemplateItem(Guid templateId, string category, string title, string description, ConfidentialityClass defaultConfidentiality)
        {
            var template = LoadTemplate(templateId, "AddChecklistItem", manage: true);
            category = Validation.Clean(category);
            title = Validation.Clean(title);
            description = Validation.Clean(description);
            new Validation()
                .Required(category, "Category", ChecklistTemplateItem.CategoryMaxLength)
                .Required(title, "Title", ChecklistTemplateItem.TitleMaxLength)
                .Optional(description, "Description", ChecklistTemplate.TextMaxLength)
                .Defined(defaultConfidentiality, "Confidentiality")
                .ThrowIfInvalid();
            return InTransaction(() =>
            {
                var item = new ChecklistTemplateItem
                {
                    Id = Guid.NewGuid(),
                    TemplateId = templateId,
                    Sequence = (Db.ChecklistTemplateItems.Where(i => i.TemplateId == templateId).Max(i => (int?)i.Sequence) ?? 0) + 1,
                    Category = category,
                    Title = title,
                    Description = description,
                    DefaultConfidentiality = defaultConfidentiality
                };
                Db.ChecklistTemplateItems.Add(item);
                Db.SaveChanges();
                Audit(AuditActions.ChecklistTemplateUpdated, template.OrganisationId, "ChecklistTemplate", templateId,
                    "ItemAdded=" + item.Sequence + "; Category=" + category);
                return item.Id;
            });
        }

        public void RemoveTemplateItem(Guid itemId)
        {
            var item = Db.ChecklistTemplateItems.SingleOrDefault(i => i.Id == itemId);
            if (item == null) throw Access.Deny(null, "ChecklistTemplateItem", itemId, "RemoveChecklistItem: not found");
            var template = LoadTemplate(item.TemplateId, "RemoveChecklistItem", manage: true);
            InTransaction(() =>
            {
                Db.ChecklistTemplateItems.Remove(item);
                Db.SaveChanges();
                Audit(AuditActions.ChecklistTemplateUpdated, template.OrganisationId, "ChecklistTemplate", template.Id,
                    "ItemRemoved=" + item.Sequence + "; Category=" + item.Category);
            });
        }

        public void SetTemplateActive(Guid templateId, bool active)
        {
            var template = LoadTemplate(templateId, "SetChecklistActive", manage: true);
            if (template.IsActive == active) return;
            template.IsActive = active;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ChecklistTemplateUpdated, template.OrganisationId, "ChecklistTemplate", templateId, "IsActive=" + active);
            });
        }

        /// <summary>Creates Not Requested items from a checklist; items already applied to the engagement are skipped. Returns how many were created.</summary>
        public int ApplyTemplate(Guid engagementId, Guid templateId, DateTime? dueDate)
        {
            var access = RequireEngagementManage(engagementId, "ApplyChecklistTemplate");
            var engagement = access.Engagement;
            var template = Db.ChecklistTemplates.AsNoTracking().SingleOrDefault(t => t.Id == templateId);
            if (template == null || template.OrganisationId != engagement.OrganisationId)
            {
                throw Access.Deny(engagement.OrganisationId, "ChecklistTemplate", templateId, "ApplyChecklistTemplate: not in organisation");
            }
            if (!template.IsActive) throw new ValidationFailedException("This checklist is inactive.");

            return InTransaction(() =>
            {
                var items = Db.ChecklistTemplateItems.AsNoTracking().Where(i => i.TemplateId == templateId).OrderBy(i => i.Sequence).ToList();
                var applied = new HashSet<Guid>(Db.EvidenceRequests.Where(r => r.EngagementId == engagementId && r.SourceTemplateItemId.HasValue)
                    .Select(r => r.SourceTemplateItemId.Value).ToList());
                var number = NextNumber(engagementId);
                var created = new List<EvidenceRequest>();
                foreach (var item in items.Where(i => !applied.Contains(i.Id)))
                {
                    var request = new EvidenceRequest
                    {
                        Id = Guid.NewGuid(),
                        OrganisationId = engagement.OrganisationId,
                        EngagementId = engagementId,
                        Number = number++,
                        Category = item.Category,
                        Title = item.Title,
                        Description = item.Description,
                        PeriodFrom = engagement.PeriodStart,
                        PeriodTo = engagement.PeriodEnd,
                        DueDate = dueDate?.Date,
                        Confidentiality = item.DefaultConfidentiality,
                        Status = EvidenceRequestStatus.NotRequested,
                        SourceTemplateItemId = item.Id,
                        CreatedUtc = DateTime.UtcNow,
                        CreatedByUserId = Access.CurrentUserId
                    };
                    Db.EvidenceRequests.Add(request);
                    created.Add(request);
                }
                Db.SaveChanges();
                foreach (var request in created)
                {
                    Audit(AuditActions.EvidenceRequestCreated, request.OrganisationId, "EvidenceRequest", request.Id,
                        "Engagement=" + engagement.Reference + "; Request=" + request.Reference + "; Category=" + request.Category + "; FromTemplate=" + templateId);
                }
                Audit(AuditActions.ChecklistTemplateApplied, engagement.OrganisationId, "Engagement", engagementId,
                    "Template=" + template.Name + "; Created=" + created.Count + "; Skipped=" + (items.Count - created.Count));
                return created.Count;
            }, "Another request was created at the same time. Try again.");
        }
    }
}
