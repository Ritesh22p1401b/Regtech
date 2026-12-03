using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNet.Identity;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;
using Regtech.Infrastructure.Documents;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Library
{
    /// <summary>
    /// Platform-wide regulatory library: documents, versions, verbatim clauses, candidate obligations,
    /// review and applicability. The service stores and dates what sources say; it never interprets them.
    /// </summary>
    public sealed partial class RegulatoryLibraryService : ServiceBase
    {
        public const long MaxFileBytes = 25L * 1024 * 1024;
        private const string Librarian = PlatformRoles.RegulatoryLibrarian;
        private const string Reviewer = PlatformRoles.RegulatoryReviewer;
        private readonly FileSystemDocumentStore _store;
        private readonly ReguAuditUserManager _users;

        internal RegulatoryLibraryService(ReguAuditDbContext db, AccessControl access, ReguAuditUserManager users, FileSystemDocumentStore store)
            : base(db, access)
        {
            _users = users;
            _store = store;
        }

        // ================================================================ library roles (platform administrator)

        public IReadOnlyList<LibraryRoleHolder> ListLibraryRoleHolders()
        {
            Access.RequirePlatformAdministrator("ListLibraryRoleHolders");
            var holders = (from r in Db.Roles.AsNoTracking()
                           where PlatformRoles.LibraryRoles.Contains(r.Name)
                           from ur in r.Users
                           join u in Db.Users.AsNoTracking() on ur.UserId equals u.Id
                           select new LibraryRoleHolder { UserId = u.Id, DisplayName = u.DisplayName, Email = u.Email, Role = r.Name }).ToList();
            return holders.OrderBy(h => h.Role).ThenBy(h => h.DisplayName).ToList();
        }

        /// <summary>Grants a library role to an existing user, identified by email address.</summary>
        public void GrantLibraryRole(string email, string role)
        {
            Access.RequirePlatformAdministrator("GrantLibraryRole");
            email = Validation.Clean(email);
            new Validation()
                .Check(PlatformRoles.LibraryRoles.Contains(role), "Choose a library role.")
                .Required(email, "Email", 256)
                .ThrowIfInvalid();
            var user = Db.Users.SingleOrDefault(u => u.Email == email);
            if (user == null) throw new ValidationFailedException("No user has that email address. Add them to an organisation first.");

            InTransaction(() =>
            {
                if (!Db.Roles.Any(r => r.Name == role))
                {
                    Db.Roles.Add(new Microsoft.AspNet.Identity.EntityFramework.IdentityRole(role));
                    Db.SaveChanges();
                }
                if (_users.IsInRole(user.Id, role)) return;
                var result = _users.AddToRole(user.Id, role);
                if (!result.Succeeded) throw new ValidationFailedException(result.Errors);
                Audit(AuditActions.LibraryRoleGranted, null, "User", user.Id, "Role=" + role);
            });
        }

        public void RevokeLibraryRole(string userId, string role)
        {
            Access.RequirePlatformAdministrator("RevokeLibraryRole");
            if (!PlatformRoles.LibraryRoles.Contains(role)) throw new ValidationFailedException("Choose a library role.");
            InTransaction(() =>
            {
                if (string.IsNullOrEmpty(userId) || !_users.IsInRole(userId, role)) return;
                var result = _users.RemoveFromRole(userId, role);
                if (!result.Succeeded) throw new ValidationFailedException(result.Errors);
                Audit(AuditActions.LibraryRoleRevoked, null, "User", userId, "Role=" + role);
            });
        }

        // ================================================================ permissions

        public LibraryPermissions GetPermissions()
        {
            var librarian = Access.HasPlatformRole(Librarian);
            var reviewer = Access.HasPlatformRole(Reviewer);
            return new LibraryPermissions { IsLibrarian = librarian, IsReviewer = reviewer, CanEdit = librarian, CanReview = reviewer };
        }

        private LibraryPermissions RequireReader(string entityType, object entityId, string operation)
        {
            var permissions = GetPermissions();
            if (!permissions.IsLibrarian && !permissions.IsReviewer && !Access.IsActiveMemberOfAnyOrganisation())
            {
                throw Access.Deny(null, entityType, entityId, operation + ": not a library reader");
            }
            return permissions;
        }

        private static bool IsCurator(LibraryPermissions p) => p.IsLibrarian || p.IsReviewer;

        // ================================================================ search and read

        public IReadOnlyList<DocumentSummary> Search(LibrarySearch search)
        {
            search = search ?? new LibrarySearch();
            var permissions = RequireReader("RegulatoryLibrary", null, "Search");
            var curator = IsCurator(permissions);
            var asOf = (search.AsOf ?? DateTime.UtcNow).Date;
            var text = Validation.Clean(search.Text);

            var documents = Db.RegulatoryDocuments.AsNoTracking().ToList();
            var versions = Db.DocumentVersions.AsNoTracking()
                .Where(v => curator || v.Status == VersionStatus.Published).ToList();
            var versionIds = versions.Select(v => v.Id).ToList();
            var scopes = Db.VersionEntityScopes.AsNoTracking().Where(s => versionIds.Contains(s.VersionId)).ToList();

            var clauseMatches = new Dictionary<Guid, int>();
            if (text != null)
            {
                clauseMatches = Db.Clauses.AsNoTracking()
                    .Where(c => versionIds.Contains(c.VersionId) && (curator || c.Status == ClauseStatus.Verified) && c.VerbatimText.Contains(text))
                    .GroupBy(c => c.VersionId)
                    .Select(g => new { g.Key, Count = g.Count() })
                    .ToList()
                    .ToDictionary(x => x.Key, x => x.Count);
            }

            var results = new List<DocumentSummary>();
            foreach (var doc in documents)
            {
                var docVersions = versions.Where(v => v.DocumentId == doc.Id).ToList();
                if (docVersions.Count == 0 && !curator) continue;
                if (search.Issuer.HasValue && doc.Issuer != search.Issuer.Value) continue;

                var categories = scopes.Where(s => docVersions.Any(v => v.Id == s.VersionId)).Select(s => s.Category).Distinct().OrderBy(c => c).ToList();
                if (search.Category.HasValue && !categories.Contains(search.Category.Value)) continue;

                var inForce = docVersions.FirstOrDefault(v => RegulatoryRules.IsInForce(v, doc, asOf));
                if (search.InForceOnly && inForce == null) continue;

                var matchingClauses = docVersions.Sum(v => clauseMatches.TryGetValue(v.Id, out var n) ? n : 0);
                if (text != null && matchingClauses == 0 &&
                    doc.Title.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (doc.ReferenceNumber ?? string.Empty).IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var latestPublished = docVersions.Where(v => v.Status == VersionStatus.Published)
                    .OrderByDescending(v => v.EffectiveFrom).FirstOrDefault();
                results.Add(new DocumentSummary
                {
                    Id = doc.Id,
                    Issuer = doc.Issuer,
                    DocumentType = doc.DocumentType,
                    Title = doc.Title,
                    ReferenceNumber = doc.ReferenceNumber,
                    IssuedOn = doc.IssuedOn,
                    RepealedOn = doc.RepealedOn,
                    InForceVersionLabel = inForce?.VersionLabel,
                    StatusOnDate = inForce != null ? LegalStatus.InForce
                        : latestPublished != null ? RegulatoryRules.StatusOn(latestPublished, doc, asOf) : (LegalStatus?)null,
                    Categories = categories,
                    VersionCount = docVersions.Count,
                    DraftVersionCount = docVersions.Count(v => v.Status == VersionStatus.Draft),
                    MatchingClauseCount = matchingClauses
                });
            }
            return results.OrderBy(r => r.Issuer).ThenBy(r => r.Title).ToList();
        }

        public DocumentDetail GetDocument(Guid documentId)
        {
            var permissions = RequireReader("RegulatoryDocument", documentId, "GetDocument");
            var doc = Db.RegulatoryDocuments.AsNoTracking().SingleOrDefault(d => d.Id == documentId);
            if (doc == null) throw Access.Deny(null, "RegulatoryDocument", documentId, "GetDocument: not found");

            var versions = VisibleVersions(permissions).Where(v => v.DocumentId == documentId).ToList();
            if (versions.Count == 0 && !IsCurator(permissions)) throw Access.Deny(null, "RegulatoryDocument", documentId, "GetDocument: no published version");

            return new DocumentDetail
            {
                Id = doc.Id,
                Issuer = doc.Issuer,
                DocumentType = doc.DocumentType,
                Title = doc.Title,
                ReferenceNumber = doc.ReferenceNumber,
                JurisdictionCode = doc.JurisdictionCode,
                IssuedOn = doc.IssuedOn,
                RepealedOn = doc.RepealedOn,
                RepealReference = doc.RepealReference,
                RepealSourceUrl = doc.RepealSourceUrl,
                Notes = doc.Notes,
                RowVersion = doc.RowVersion,
                Versions = VersionSummaries(doc, versions),
                Permissions = permissions
            };
        }

        public VersionDetail GetVersion(Guid versionId)
        {
            var permissions = RequireReader("DocumentVersion", versionId, "GetVersion");
            var version = LoadVisibleVersion(versionId, permissions, "GetVersion");
            var curator = IsCurator(permissions);
            var doc = Db.RegulatoryDocuments.AsNoTracking().Single(d => d.Id == version.DocumentId);
            var clauses = Db.Clauses.AsNoTracking().Where(c => c.VersionId == versionId)
                .Where(c => curator || c.Status == ClauseStatus.Verified)
                .OrderBy(c => c.Sequence).ToList();
            var scopes = Db.VersionEntityScopes.AsNoTracking().Where(s => s.VersionId == versionId).Select(s => s.Category).OrderBy(c => c).ToList();
            var others = Db.DocumentVersions.AsNoTracking()
                .Where(v => v.DocumentId == version.DocumentId && v.Id != versionId && v.Status == VersionStatus.Published).ToList();
            var names = Names(version.CreatedByUserId, version.PublishedByUserId);

            return new VersionDetail
            {
                Id = version.Id,
                DocumentId = doc.Id,
                DocumentTitle = doc.Title,
                DocumentReference = doc.ReferenceNumber,
                Issuer = doc.Issuer,
                RepealedOn = doc.RepealedOn,
                VersionLabel = version.VersionLabel,
                PublicationDate = version.PublicationDate,
                EffectiveFrom = version.EffectiveFrom,
                EffectiveTo = version.EffectiveTo,
                SourceUrl = version.SourceUrl,
                AmendmentReference = version.AmendmentReference,
                SupersedesVersionId = version.SupersedesVersionId,
                SupersedesVersionLabel = version.SupersedesVersionId == null ? null
                    : Db.DocumentVersions.AsNoTracking().Where(v => v.Id == version.SupersedesVersionId).Select(v => v.VersionLabel).FirstOrDefault(),
                VerificationNote = version.VerificationNote,
                Status = version.Status,
                StatusToday = RegulatoryRules.StatusOn(version, doc, DateTime.UtcNow),
                PublishedUtc = version.PublishedUtc,
                PublishedBy = Name(names, version.PublishedByUserId),
                CreatedBy = Name(names, version.CreatedByUserId),
                Categories = scopes,
                OriginalFileName = version.OriginalFileName,
                FileSizeBytes = version.FileSizeBytes,
                FileSha256 = version.FileSha256,
                ExtractionStatus = version.ExtractionStatus,
                PageCount = version.PageCount,
                RowVersion = version.RowVersion,
                Clauses = clauses.Select(c => new ClauseSummary
                {
                    Id = c.Id,
                    Reference = c.Reference,
                    Heading = c.Heading,
                    PageNumber = c.PageNumber,
                    Sequence = c.Sequence,
                    Excerpt = Excerpt(c.VerbatimText),
                    Status = c.Status,
                    TextSource = c.TextSource
                }).ToList(),
                Obligations = ObligationViews(Db.Obligations.AsNoTracking().Where(o => o.VersionId == versionId), permissions),
                PublishGaps = version.Status == VersionStatus.Draft ? PublishGaps(version, scopes, clauses, others) : new string[0],
                Permissions = permissions
            };
        }

        public ClauseDetail GetClause(Guid clauseId)
        {
            var permissions = RequireReader("Clause", clauseId, "GetClause");
            var clause = Db.Clauses.AsNoTracking().SingleOrDefault(c => c.Id == clauseId);
            if (clause == null) throw Access.Deny(null, "Clause", clauseId, "GetClause: not found");
            var version = LoadVisibleVersion(clause.VersionId, permissions, "GetClause");
            if (clause.Status != ClauseStatus.Verified && !IsCurator(permissions)) throw Access.Deny(null, "Clause", clauseId, "GetClause: unverified");
            var doc = Db.RegulatoryDocuments.AsNoTracking().Single(d => d.Id == version.DocumentId);
            var names = Names(clause.CreatedByUserId, clause.VerifiedByUserId);
            var obligationIds = Db.ObligationCitations.AsNoTracking().Where(c => c.ClauseId == clauseId).Select(c => c.ObligationId);

            return new ClauseDetail
            {
                Id = clause.Id,
                VersionId = version.Id,
                DocumentId = doc.Id,
                DocumentTitle = doc.Title,
                DocumentReference = doc.ReferenceNumber,
                Issuer = doc.Issuer,
                VersionLabel = version.VersionLabel,
                VersionStatus = version.Status,
                SourceUrl = version.SourceUrl,
                FileSha256 = version.FileSha256,
                Reference = clause.Reference,
                Heading = clause.Heading,
                PageNumber = clause.PageNumber,
                Sequence = clause.Sequence,
                VerbatimText = clause.VerbatimText,
                TextSha256 = clause.TextSha256,
                TextSource = clause.TextSource,
                Status = clause.Status,
                VerifiedBy = Name(names, clause.VerifiedByUserId),
                VerifiedUtc = clause.VerifiedUtc,
                CreatedBy = Name(names, clause.CreatedByUserId),
                RowVersion = clause.RowVersion,
                Obligations = ObligationViews(Db.Obligations.AsNoTracking().Where(o => obligationIds.Contains(o.Id)), permissions),
                Permissions = permissions,
                Citation = Cite(doc, version, clause)
            };
        }

        /// <summary>The stored source file, for readers of the version.</summary>
        public SourceFile GetSourceFile(Guid versionId)
        {
            var permissions = RequireReader("DocumentVersion", versionId, "GetSourceFile");
            var version = LoadVisibleVersion(versionId, permissions, "GetSourceFile");
            if (version.StoredFileName == null) throw Access.Deny(null, "DocumentVersion", versionId, "GetSourceFile: no file");
            return new SourceFile
            {
                Content = _store.Read(version.StoredFileName),
                FileName = version.OriginalFileName,
                ContentType = version.ContentType,
                Sha256 = version.FileSha256
            };
        }

        public ObligationDetail GetObligation(Guid obligationId)
        {
            var permissions = RequireReader("Obligation", obligationId, "GetObligation");
            var curator = IsCurator(permissions);
            var query = Db.Obligations.AsNoTracking().Where(o => o.Id == obligationId);
            var view = ObligationViews(query, permissions).SingleOrDefault();
            if (view == null) throw Access.Deny(null, "Obligation", obligationId, curator ? "GetObligation: not found" : "GetObligation: not found or not approved");
            var version = LoadVisibleVersion(view.VersionId, permissions, "GetObligation");
            var doc = Db.RegulatoryDocuments.AsNoTracking().Single(d => d.Id == version.DocumentId);
            var clauseIds = view.Citations.Select(c => c.ClauseId).ToList();
            var clauses = Db.Clauses.AsNoTracking().Where(c => clauseIds.Contains(c.Id)).OrderBy(c => c.Sequence).ToList();
            return new ObligationDetail
            {
                Obligation = view,
                DocumentId = doc.Id,
                DocumentTitle = doc.Title,
                VersionLabel = version.VersionLabel,
                VersionStatus = version.Status,
                CitedClauses = clauses.Select(c => new CitedClause
                {
                    ClauseId = c.Id,
                    Citation = Cite(doc, version, c),
                    VerbatimText = c.VerbatimText,
                    Status = c.Status
                }).ToList(),
                Permissions = permissions,
                IsOwnProposal = view.ProposedByUserId == Access.CurrentUserId
            };
        }

        public ReviewQueue GetReviewQueue()
        {
            var permissions = GetPermissions();
            if (!IsCurator(permissions)) throw Access.Deny(null, "RegulatoryLibrary", null, "GetReviewQueue: not a curator");
            var me = Access.CurrentUserId;

            var docs = Db.RegulatoryDocuments.AsNoTracking().ToDictionary(d => d.Id);
            var versions = Db.DocumentVersions.AsNoTracking().ToDictionary(v => v.Id);
            string VersionTitle(Guid versionId) => versions.TryGetValue(versionId, out var v) && docs.TryGetValue(v.DocumentId, out var d)
                ? d.Title + " - " + v.VersionLabel : versionId.ToString();

            return new ReviewQueue
            {
                Clauses = Db.Clauses.AsNoTracking().Where(c => c.Status == ClauseStatus.Draft).OrderBy(c => c.VersionId).ThenBy(c => c.Sequence).Take(500).ToList()
                    .Select(c => new ReviewItem { Id = c.Id, Title = "Para " + c.Reference, Context = VersionTitle(c.VersionId), CreatedUtc = c.CreatedUtc, IsOwnWork = c.CreatedByUserId == me || c.UpdatedByUserId == me })
                    .ToList(),
                Obligations = Db.Obligations.AsNoTracking().Where(o => o.Status == ObligationStatus.Proposed).OrderBy(o => o.ProposedUtc).Take(500).ToList()
                    .Select(o => new ReviewItem { Id = o.Id, Title = Excerpt(o.Statement), Context = VersionTitle(o.VersionId), CreatedUtc = o.ProposedUtc, IsOwnWork = o.ProposedByUserId == me })
                    .ToList(),
                Versions = versions.Values.Where(v => v.Status == VersionStatus.Draft).OrderBy(v => v.CreatedUtc)
                    .Select(v => new ReviewItem { Id = v.Id, Title = VersionTitle(v.Id), Context = docs[v.DocumentId].ReferenceNumber, CreatedUtc = v.CreatedUtc, IsOwnWork = v.CreatedByUserId == me })
                    .ToList()
            };
        }

        // ================================================================ documents

        public Guid CreateDocument(DocumentRequest request)
        {
            Access.RequirePlatformRole(Librarian, "RegulatoryDocument", null, "CreateDocument");
            var doc = new RegulatoryDocument
            {
                Id = Guid.NewGuid(),
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
            ApplyDocument(doc, request);
            return InTransaction(() =>
            {
                Db.RegulatoryDocuments.Add(doc);
                Db.SaveChanges();
                Audit(AuditActions.RegulatoryDocumentCreated, null, "RegulatoryDocument", doc.Id,
                    "Issuer=" + doc.Issuer + "; Reference=" + doc.ReferenceNumber + "; Title=" + doc.Title);
                return doc.Id;
            }, "A document with this issuer and title already exists.");
        }

        public void UpdateDocument(Guid documentId, byte[] rowVersion, DocumentRequest request)
        {
            Access.RequirePlatformRole(Librarian, "RegulatoryDocument", documentId, "UpdateDocument");
            var doc = Db.RegulatoryDocuments.SingleOrDefault(d => d.Id == documentId);
            if (doc == null) throw Access.Deny(null, "RegulatoryDocument", documentId, "UpdateDocument: not found");
            Db.Entry(doc).Property(d => d.RowVersion).OriginalValue = rowVersion;
            ApplyDocument(doc, request);
            doc.UpdatedUtc = DateTime.UtcNow;
            doc.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                var changed = Organisations.OrganisationService.ChangedProperties(Db.Entry(doc)).ToList();
                if (changed.Count == 0) return;
                Db.SaveChanges();
                Audit(AuditActions.RegulatoryDocumentUpdated, null, "RegulatoryDocument", doc.Id, "Fields=" + string.Join(",", changed));
            }, "A document with this issuer and title already exists.");
        }

        /// <summary>Records a repeal as stated by the repealing instrument. Reviewer only; changes applicability.</summary>
        public void RecordRepeal(Guid documentId, byte[] rowVersion, DateTime repealedOn, string repealReference, string repealSourceUrl)
        {
            Access.RequirePlatformRole(Reviewer, "RegulatoryDocument", documentId, "RecordRepeal");
            var doc = Db.RegulatoryDocuments.SingleOrDefault(d => d.Id == documentId);
            if (doc == null) throw Access.Deny(null, "RegulatoryDocument", documentId, "RecordRepeal: not found");

            repealReference = Validation.Clean(repealReference);
            repealSourceUrl = Validation.Clean(repealSourceUrl);
            new Validation()
                .Check(repealedOn != default(DateTime), "The repeal date is required.")
                .Required(repealReference, "Repealing instrument reference", RegulatoryDocument.ReferenceMaxLength)
                .Required(repealSourceUrl, "Repealing instrument source link", RegulatoryDocument.UrlMaxLength)
                .Check(repealSourceUrl == null || RegulatoryRules.IsOfficialSource(doc.Issuer, repealSourceUrl), OfficialSourceMessage(doc.Issuer))
                .ThrowIfInvalid();

            Db.Entry(doc).Property(d => d.RowVersion).OriginalValue = rowVersion;
            doc.RepealedOn = repealedOn.Date;
            doc.RepealReference = repealReference;
            doc.RepealSourceUrl = repealSourceUrl;
            doc.UpdatedUtc = DateTime.UtcNow;
            doc.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.RegulatoryDocumentRepealRecorded, null, "RegulatoryDocument", doc.Id,
                    "RepealedOn=" + doc.RepealedOn.Value.ToString("yyyy-MM-dd") + "; By=" + repealReference + "; Source=" + repealSourceUrl);
            });
        }

        private static void ApplyDocument(RegulatoryDocument doc, DocumentRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var title = Validation.Clean(request.Title);
            var reference = Validation.Clean(request.ReferenceNumber);
            var jurisdiction = Validation.Clean(request.JurisdictionCode)?.ToUpperInvariant();
            var notes = Validation.Clean(request.Notes);
            new Validation()
                .Defined(request.Issuer, "Issuer")
                .Defined(request.DocumentType, "Document type")
                .Required(title, "Title", RegulatoryDocument.TitleMaxLength)
                .Optional(reference, "Reference number", RegulatoryDocument.ReferenceMaxLength)
                .JurisdictionCode(jurisdiction)
                .Optional(notes, "Notes", RegulatoryDocument.TextMaxLength)
                .ThrowIfInvalid();
            doc.Issuer = request.Issuer;
            doc.DocumentType = request.DocumentType;
            doc.Title = title;
            doc.ReferenceNumber = reference;
            doc.JurisdictionCode = jurisdiction;
            doc.IssuedOn = request.IssuedOn?.Date;
            doc.Notes = notes;
        }

        // ================================================================ versions

        public Guid CreateVersion(Guid documentId, VersionRequest request)
        {
            Access.RequirePlatformRole(Librarian, "RegulatoryDocument", documentId, "CreateVersion");
            var doc = Db.RegulatoryDocuments.AsNoTracking().SingleOrDefault(d => d.Id == documentId);
            if (doc == null) throw Access.Deny(null, "RegulatoryDocument", documentId, "CreateVersion: not found");

            var version = new DocumentVersion
            {
                Id = Guid.NewGuid(),
                DocumentId = documentId,
                Status = VersionStatus.Draft,
                ExtractionStatus = ExtractionStatus.NotStarted,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
            ApplyVersion(version, doc, request);
            return InTransaction(() =>
            {
                Db.DocumentVersions.Add(version);
                Db.SaveChanges();
                Audit(AuditActions.DocumentVersionCreated, null, "DocumentVersion", version.Id,
                    "DocumentId=" + documentId + "; Label=" + version.VersionLabel + "; Effective=" + Range(version));
                return version.Id;
            }, "This document already has a version with that label.");
        }

        public void UpdateVersion(Guid versionId, byte[] rowVersion, VersionRequest request)
        {
            var version = RequireDraftVersionForEdit(versionId, "UpdateVersion");
            var doc = Db.RegulatoryDocuments.AsNoTracking().Single(d => d.Id == version.DocumentId);
            Db.Entry(version).Property(v => v.RowVersion).OriginalValue = rowVersion;
            ApplyVersion(version, doc, request);
            version.UpdatedUtc = DateTime.UtcNow;
            version.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                var changed = Organisations.OrganisationService.ChangedProperties(Db.Entry(version)).ToList();
                if (changed.Count == 0) return;
                Db.SaveChanges();
                Audit(AuditActions.DocumentVersionUpdated, null, "DocumentVersion", version.Id,
                    "Fields=" + string.Join(",", changed) + "; Effective=" + Range(version));
            }, "This document already has a version with that label.");
        }

        public void SetVersionScope(Guid versionId, IEnumerable<EntityCategory> categories)
        {
            var version = RequireDraftVersionForEdit(versionId, "SetVersionScope");
            var requested = (categories ?? Enumerable.Empty<EntityCategory>()).Distinct().ToList();
            if (requested.Any(c => !Enum.IsDefined(typeof(EntityCategory), c))) throw new ValidationFailedException("An entity category is not valid.");

            InTransaction(() =>
            {
                var current = Db.VersionEntityScopes.Where(s => s.VersionId == versionId).ToList();
                var removed = current.Where(s => !requested.Contains(s.Category)).ToList();
                var added = requested.Where(c => current.All(s => s.Category != c)).ToList();
                if (removed.Count == 0 && added.Count == 0) return;
                Db.VersionEntityScopes.RemoveRange(removed);
                foreach (var category in added) Db.VersionEntityScopes.Add(new VersionEntityScope { VersionId = versionId, Category = category });
                Db.SaveChanges();
                Audit(AuditActions.DocumentVersionScopeChanged, null, "DocumentVersion", version.Id,
                    "Added=" + string.Join(",", added) + "; Removed=" + string.Join(",", removed.Select(r => r.Category)));
            });
        }

        /// <summary>
        /// Stores the official source file (PDF or UTF-8 text) and extracts its text by page.
        /// Allowed on draft versions before clauses exist.
        /// </summary>
        public UploadResult UploadSourceFile(Guid versionId, string originalFileName, byte[] content)
        {
            var version = RequireDraftVersionForEdit(versionId, "UploadSourceFile");
            var fileName = Path.GetFileName(Validation.Clean(originalFileName) ?? string.Empty);
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            var isPdf = FileSignature.IsPdf(content);
            new Validation()
                .Check(content != null && content.Length > 0, "Choose a file to upload.")
                .Check(content == null || content.Length <= MaxFileBytes, "The file is larger than " + (MaxFileBytes / 1024 / 1024) + " MB.")
                .Check(fileName.Length > 0 && fileName.Length <= DocumentVersion.FileNameMaxLength, "The file name is missing or too long.")
                .Check((extension == ".pdf" && isPdf) || (extension == ".txt" && !isPdf && FileSignature.IsPlainText(content)),
                    "Only PDF files (.pdf) and UTF-8 text files (.txt) are accepted, and the content must match the extension.")
                .Check(!Db.Clauses.Any(c => c.VersionId == versionId), "Clauses already exist for this version. Create a new version to use a different file.")
                .ThrowIfInvalid();

            var extraction = isPdf ? PdfTextExtractor.Extract(content) : PdfTextExtractor.FromPlainText(content);
            var hash = Sha256(content);
            var storedName = _store.Save(content, extension);

            InTransaction(() =>
            {
                Db.VersionPages.RemoveRange(Db.VersionPages.Where(p => p.VersionId == versionId));
                foreach (var page in extraction.Pages)
                {
                    Db.VersionPages.Add(new VersionPage { VersionId = versionId, PageNumber = page.PageNumber, Text = page.Text });
                }
                version.OriginalFileName = fileName;
                version.StoredFileName = storedName;
                version.ContentType = isPdf ? "application/pdf" : "text/plain";
                version.FileSizeBytes = content.Length;
                version.FileSha256 = hash;
                version.ExtractionStatus = extraction.Status;
                version.PageCount = extraction.PageCount;
                version.ExtractedUtc = DateTime.UtcNow;
                version.UpdatedUtc = DateTime.UtcNow;
                version.UpdatedByUserId = Access.CurrentUserId;
                Db.SaveChanges();
                Audit(AuditActions.DocumentVersionFileUploaded, null, "DocumentVersion", versionId,
                    "File=" + fileName + "; Bytes=" + content.Length + "; SHA256=" + hash + "; Extraction=" + extraction.Status + "; Pages=" + extraction.PageCount);
            });

            return new UploadResult { ExtractionStatus = extraction.Status, PageCount = extraction.PageCount, FileSha256 = hash, Message = extraction.Message };
        }

        /// <summary>Creates draft clauses from the extracted pages (deterministic segmentation).</summary>
        public int SegmentClauses(Guid versionId)
        {
            var version = RequireDraftVersionForEdit(versionId, "SegmentClauses");
            var pages = Db.VersionPages.AsNoTracking().Where(p => p.VersionId == versionId).OrderBy(p => p.PageNumber).ToList();
            new Validation()
                .Check(pages.Count > 0, "There is no extracted text. Upload a text-based PDF or a text file, or add clauses manually.")
                .Check(!Db.Clauses.Any(c => c.VersionId == versionId), "Clauses already exist for this version.")
                .ThrowIfInvalid();

            var candidates = ClauseSegmenter.Segment(pages.Select(p => new PageText(p.PageNumber, p.Text)));
            if (candidates.Count == 0) throw new ValidationFailedException("No paragraphs were found in the extracted text. Add clauses manually.");

            return InTransaction(() =>
            {
                foreach (var candidate in candidates)
                {
                    Db.Clauses.Add(NewClause(versionId, candidate.Reference, Truncate(candidate.Heading, Clause.HeadingMaxLength),
                        candidate.PageNumber, candidate.Sequence, candidate.Text, ClauseTextSource.ExtractedFromFile));
                }
                version.UpdatedUtc = DateTime.UtcNow;
                version.UpdatedByUserId = Access.CurrentUserId;
                Db.SaveChanges();
                Audit(AuditActions.ClausesSegmented, null, "DocumentVersion", versionId,
                    "Clauses=" + candidates.Count + "; Rule=numbered-paragraphs/v1; FileSHA256=" + version.FileSha256);
                return candidates.Count;
            });
        }

        /// <summary>Adds a clause transcribed from the official source (for sources without extractable text).</summary>
        public Guid AddClause(Guid versionId, string reference, string heading, int? pageNumber, string verbatimText)
        {
            RequireDraftVersionForEdit(versionId, "AddClause");
            ValidateClause(ref reference, ref heading, pageNumber, ref verbatimText);
            var sequence = (Db.Clauses.Where(c => c.VersionId == versionId).Max(c => (int?)c.Sequence) ?? 0) + 1;
            var clause = NewClause(versionId, reference, heading, pageNumber, sequence, verbatimText, ClauseTextSource.TranscribedFromSource);
            return InTransaction(() =>
            {
                Db.Clauses.Add(clause);
                Db.SaveChanges();
                Audit(AuditActions.ClauseCreated, null, "Clause", clause.Id,
                    "VersionId=" + versionId + "; Reference=" + reference + "; Page=" + pageNumber + "; TextSHA256=" + clause.TextSha256);
                return clause.Id;
            });
        }

        public void UpdateClause(Guid clauseId, byte[] rowVersion, string reference, string heading, int? pageNumber, string verbatimText)
        {
            Access.RequirePlatformRole(Librarian, "Clause", clauseId, "UpdateClause");
            var clause = Db.Clauses.SingleOrDefault(c => c.Id == clauseId);
            if (clause == null) throw Access.Deny(null, "Clause", clauseId, "UpdateClause: not found");
            RequireDraftVersionForEdit(clause.VersionId, "UpdateClause");
            if (clause.Status != ClauseStatus.Draft) throw new ValidationFailedException("A verified clause cannot be changed. Create a new version instead.");
            ValidateClause(ref reference, ref heading, pageNumber, ref verbatimText);

            var previousHash = clause.TextSha256;
            Db.Entry(clause).Property(c => c.RowVersion).OriginalValue = rowVersion;
            clause.Reference = reference;
            clause.Heading = heading;
            clause.PageNumber = pageNumber;
            clause.VerbatimText = verbatimText;
            clause.TextSha256 = Sha256(Encoding.UTF8.GetBytes(verbatimText));
            clause.UpdatedUtc = DateTime.UtcNow;
            clause.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                var changed = Organisations.OrganisationService.ChangedProperties(Db.Entry(clause)).ToList();
                if (changed.Count == 0) return;
                Db.SaveChanges();
                Audit(AuditActions.ClauseUpdated, null, "Clause", clause.Id,
                    "Fields=" + string.Join(",", changed) + "; TextSHA256 " + previousHash + "->" + clause.TextSha256);
            });
        }

        /// <summary>Reviewer confirms the verbatim text matches the official source. Not allowed on one's own extraction or edit.</summary>
        public void VerifyClause(Guid clauseId, byte[] rowVersion)
        {
            Access.RequirePlatformRole(Reviewer, "Clause", clauseId, "VerifyClause");
            var clause = Db.Clauses.SingleOrDefault(c => c.Id == clauseId);
            if (clause == null) throw Access.Deny(null, "Clause", clauseId, "VerifyClause: not found");
            var me = Access.CurrentUserId;
            if (clause.Status != ClauseStatus.Draft) throw new ValidationFailedException("This clause is already verified.");
            if (clause.CreatedByUserId == me || clause.UpdatedByUserId == me)
            {
                throw Access.Deny(null, "Clause", clauseId, "VerifyClause: reviewer prepared this clause");
            }

            Db.Entry(clause).Property(c => c.RowVersion).OriginalValue = rowVersion;
            clause.Status = ClauseStatus.Verified;
            clause.VerifiedByUserId = me;
            clause.VerifiedUtc = DateTime.UtcNow;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ClauseVerified, null, "Clause", clause.Id, "TextSHA256=" + clause.TextSha256);
            });
        }

        public void PublishVersion(Guid versionId, byte[] rowVersion)
        {
            Access.RequirePlatformRole(Reviewer, "DocumentVersion", versionId, "PublishVersion");
            var version = Db.DocumentVersions.SingleOrDefault(v => v.Id == versionId);
            if (version == null) throw Access.Deny(null, "DocumentVersion", versionId, "PublishVersion: not found");
            if (version.Status != VersionStatus.Draft) throw new ValidationFailedException("This version is already published.");
            if (version.CreatedByUserId == Access.CurrentUserId)
            {
                throw Access.Deny(null, "DocumentVersion", versionId, "PublishVersion: reviewer created this version");
            }

            var scopes = Db.VersionEntityScopes.AsNoTracking().Where(s => s.VersionId == versionId).Select(s => s.Category).ToList();
            var clauses = Db.Clauses.AsNoTracking().Where(c => c.VersionId == versionId).ToList();
            var others = Db.DocumentVersions.AsNoTracking()
                .Where(v => v.DocumentId == version.DocumentId && v.Id != versionId && v.Status == VersionStatus.Published).ToList();
            var gaps = PublishGaps(version, scopes, clauses, others);
            if (gaps.Count > 0) throw new ValidationFailedException(gaps);

            Db.Entry(version).Property(v => v.RowVersion).OriginalValue = rowVersion;
            version.Status = VersionStatus.Published;
            version.PublishedUtc = DateTime.UtcNow;
            version.PublishedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.DocumentVersionPublished, null, "DocumentVersion", versionId,
                    "Effective=" + Range(version) + "; Categories=" + string.Join(",", scopes.OrderBy(s => s)) +
                    "; Clauses=" + clauses.Count + "; FileSHA256=" + version.FileSha256);
            });
        }

        internal static IReadOnlyList<string> PublishGaps(DocumentVersion version, IReadOnlyCollection<EntityCategory> scopes,
            IReadOnlyCollection<Clause> clauses, IEnumerable<DocumentVersion> otherPublished)
        {
            var gaps = new List<string>();
            if (!version.EffectiveFrom.HasValue) gaps.Add("An effective-from date stated by the source is required.");
            if (string.IsNullOrEmpty(version.SourceUrl)) gaps.Add("An official source link is required.");
            if (scopes.Count == 0) gaps.Add("At least one entity category must be in scope (the source's stated applicability).");
            if (clauses.Count == 0) gaps.Add("At least one clause is required.");
            var unverified = clauses.Count(c => c.Status != ClauseStatus.Verified);
            if (unverified > 0) gaps.Add(unverified + " clause(s) are not yet verified against the source.");
            if (version.EffectiveFrom.HasValue)
            {
                foreach (var other in otherPublished.Where(o => o.EffectiveFrom.HasValue))
                {
                    if (RegulatoryRules.RangesOverlap(version.EffectiveFrom.Value, version.EffectiveTo, other.EffectiveFrom.Value, other.EffectiveTo))
                    {
                        gaps.Add("The effective dates overlap published version '" + other.VersionLabel + "'. Set an end date on one of them.");
                    }
                }
            }
            return gaps;
        }

        private void ApplyVersion(DocumentVersion version, RegulatoryDocument doc, VersionRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var label = Validation.Clean(request.VersionLabel);
            var url = Validation.Clean(request.SourceUrl);
            var amendment = Validation.Clean(request.AmendmentReference);
            var note = Validation.Clean(request.VerificationNote);
            var validation = new Validation()
                .Required(label, "Version label", DocumentVersion.LabelMaxLength)
                .Optional(url, "Source link", RegulatoryDocument.UrlMaxLength)
                .Check(url == null || RegulatoryRules.IsOfficialSource(doc.Issuer, url), OfficialSourceMessage(doc.Issuer))
                .Optional(amendment, "Amendment reference", RegulatoryDocument.ReferenceMaxLength)
                .Optional(note, "Verification note", RegulatoryDocument.TextMaxLength)
                .Check(!(request.EffectiveFrom.HasValue && request.EffectiveTo.HasValue) || request.EffectiveTo.Value.Date >= request.EffectiveFrom.Value.Date,
                    "The effective-to date must be on or after the effective-from date.")
                .Check(!request.EffectiveTo.HasValue || request.EffectiveFrom.HasValue, "An effective-to date needs an effective-from date.");
            if (request.SupersedesVersionId.HasValue)
            {
                validation.Check(request.SupersedesVersionId != version.Id &&
                                 Db.DocumentVersions.Any(v => v.Id == request.SupersedesVersionId && v.DocumentId == doc.Id),
                    "The superseded version must be another version of the same document.");
            }
            validation.ThrowIfInvalid();

            version.VersionLabel = label;
            version.PublicationDate = request.PublicationDate?.Date;
            version.EffectiveFrom = request.EffectiveFrom?.Date;
            version.EffectiveTo = request.EffectiveTo?.Date;
            version.SourceUrl = url;
            version.AmendmentReference = amendment;
            version.SupersedesVersionId = request.SupersedesVersionId;
            version.VerificationNote = note;
        }

        private DocumentVersion RequireDraftVersionForEdit(Guid versionId, string operation)
        {
            Access.RequirePlatformRole(Librarian, "DocumentVersion", versionId, operation);
            var version = Db.DocumentVersions.SingleOrDefault(v => v.Id == versionId);
            if (version == null) throw Access.Deny(null, "DocumentVersion", versionId, operation + ": not found");
            if (version.Status != VersionStatus.Draft) throw new ValidationFailedException("A published version cannot be changed. Create a new version instead.");
            return version;
        }

        private static void ValidateClause(ref string reference, ref string heading, int? pageNumber, ref string verbatimText)
        {
            reference = Validation.Clean(reference);
            heading = Validation.Clean(heading);
            verbatimText = verbatimText?.Replace("\r\n", "\n").Trim();
            if (string.IsNullOrEmpty(verbatimText)) verbatimText = null;
            new Validation()
                .Required(reference, "Clause reference", Clause.ReferenceMaxLength)
                .Optional(heading, "Heading", Clause.HeadingMaxLength)
                .Check(pageNumber == null || pageNumber > 0, "The page number must be positive.")
                .Check(verbatimText != null, "The verbatim text is required.")
                .ThrowIfInvalid();
        }

        private Clause NewClause(Guid versionId, string reference, string heading, int? page, int sequence, string text, ClauseTextSource source) => new Clause
        {
            Id = Guid.NewGuid(),
            VersionId = versionId,
            Reference = Truncate(reference, Clause.ReferenceMaxLength),
            Heading = heading,
            PageNumber = page,
            Sequence = sequence,
            VerbatimText = text,
            TextSha256 = Sha256(Encoding.UTF8.GetBytes(text)),
            TextSource = source,
            Status = ClauseStatus.Draft,
            CreatedUtc = DateTime.UtcNow,
            CreatedByUserId = Access.CurrentUserId
        };

        // ================================================================ obligations

        public Guid ProposeObligation(ObligationRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            Access.RequirePlatformRole(Librarian, "DocumentVersion", request.VersionId, "ProposeObligation");
            var version = Db.DocumentVersions.AsNoTracking().SingleOrDefault(v => v.Id == request.VersionId);
            if (version == null) throw Access.Deny(null, "DocumentVersion", request.VersionId, "ProposeObligation: not found");

            var clauseIds = (request.ClauseIds ?? new Guid[0]).Distinct().ToList();
            var cited = Db.Clauses.AsNoTracking().Where(c => clauseIds.Contains(c.Id)).ToList();
            var obligation = new Obligation
            {
                Id = Guid.NewGuid(),
                VersionId = version.Id,
                Status = ObligationStatus.Proposed,
                ProposedUtc = DateTime.UtcNow,
                ProposedByUserId = Access.CurrentUserId,
                Provenance = request.Provenance,
                SuggestedBy = Validation.Clean(request.SuggestedBy)
            };
            new Validation()
                .Defined(request.Provenance, "Provenance")
                .Check(clauseIds.Count > 0, "Cite at least one source clause.")
                .Check(cited.Count == clauseIds.Count && cited.All(c => c.VersionId == version.Id),
                    "Every cited clause must belong to this version.")
                .Check(cited.All(c => c.Status == ClauseStatus.Verified), "Only verified clauses can be cited.")
                .Check(request.Provenance == ObligationProvenance.HumanAuthored || obligation.SuggestedBy != null,
                    "Suggestions must record the rule or model that produced them.")
                .Optional(obligation.SuggestedBy, "Suggested by", Obligation.SuggestedByMaxLength)
                .ThrowIfInvalid();
            ApplyObligationText(obligation, request.Statement, request.ApplicabilityConditions, request.RelatedRisks, request.RelatedControls, request.ExpectedEvidence);

            return InTransaction(() =>
            {
                Db.Obligations.Add(obligation);
                foreach (var clauseId in clauseIds) Db.ObligationCitations.Add(new ObligationCitation { ObligationId = obligation.Id, ClauseId = clauseId });
                Db.SaveChanges();
                Audit(AuditActions.ObligationProposed, null, "Obligation", obligation.Id,
                    "VersionId=" + version.Id + "; Provenance=" + obligation.Provenance + "; SuggestedBy=" + obligation.SuggestedBy +
                    "; Clauses=" + string.Join(",", clauseIds));
                return obligation.Id;
            });
        }

        /// <summary>Proposes the clause's modal-verb sentences, verbatim, as candidate obligations. Returns how many were added.</summary>
        public int SuggestObligations(Guid clauseId)
        {
            Access.RequirePlatformRole(Librarian, "Clause", clauseId, "SuggestObligations");
            var clause = Db.Clauses.AsNoTracking().SingleOrDefault(c => c.Id == clauseId);
            if (clause == null) throw Access.Deny(null, "Clause", clauseId, "SuggestObligations: not found");
            if (clause.Status != ClauseStatus.Verified) throw new ValidationFailedException("Verify the clause before generating suggestions from it.");

            var existing = new HashSet<string>(
                from o in Db.Obligations.AsNoTracking()
                join c in Db.ObligationCitations.AsNoTracking() on o.Id equals c.ObligationId
                where c.ClauseId == clauseId
                select o.Statement, StringComparer.Ordinal);
            var created = 0;
            foreach (var sentence in ObligationCandidateFinder.Find(clause.VerbatimText).Where(s => !existing.Contains(s)))
            {
                ProposeObligation(new ObligationRequest
                {
                    VersionId = clause.VersionId,
                    ClauseIds = new[] { clauseId },
                    Statement = sentence.Length > RegulatoryDocument.TextMaxLength ? sentence.Substring(0, RegulatoryDocument.TextMaxLength) : sentence,
                    Provenance = ObligationProvenance.RuleBasedSuggestion,
                    SuggestedBy = ObligationCandidateFinder.RuleName
                });
                created++;
            }
            return created;
        }

        /// <summary>Edits a proposed obligation's supporting fields. Only human-authored statements may be reworded.</summary>
        public void UpdateObligation(Guid obligationId, byte[] rowVersion, string statement, string applicabilityConditions,
            string relatedRisks, string relatedControls, string expectedEvidence)
        {
            Access.RequirePlatformRole(Librarian, "Obligation", obligationId, "UpdateObligation");
            var obligation = Db.Obligations.SingleOrDefault(o => o.Id == obligationId);
            if (obligation == null) throw Access.Deny(null, "Obligation", obligationId, "UpdateObligation: not found");
            if (obligation.Status != ObligationStatus.Proposed) throw new ValidationFailedException("Only proposed obligations can be edited.");
            if (obligation.Provenance != ObligationProvenance.HumanAuthored && Validation.Clean(statement) != obligation.Statement)
            {
                throw new ValidationFailedException("A suggestion's statement is source text and cannot be reworded. Propose a human-authored obligation instead.");
            }

            Db.Entry(obligation).Property(o => o.RowVersion).OriginalValue = rowVersion;
            ApplyObligationText(obligation, statement, applicabilityConditions, relatedRisks, relatedControls, expectedEvidence);
            InTransaction(() =>
            {
                var changed = Organisations.OrganisationService.ChangedProperties(Db.Entry(obligation)).ToList();
                if (changed.Count == 0) return;
                Db.SaveChanges();
                Audit(AuditActions.ObligationUpdated, null, "Obligation", obligation.Id, "Fields=" + string.Join(",", changed));
            });
        }

        public void ReviewObligation(Guid obligationId, byte[] rowVersion, bool approve, string comment)
        {
            Access.RequirePlatformRole(Reviewer, "Obligation", obligationId, "ReviewObligation");
            var obligation = Db.Obligations.SingleOrDefault(o => o.Id == obligationId);
            if (obligation == null) throw Access.Deny(null, "Obligation", obligationId, "ReviewObligation: not found");
            if (obligation.ProposedByUserId == Access.CurrentUserId)
            {
                throw Access.Deny(null, "Obligation", obligationId, "ReviewObligation: reviewer proposed this obligation");
            }

            comment = Validation.Clean(comment);
            var citedIds = Db.ObligationCitations.Where(c => c.ObligationId == obligationId).Select(c => c.ClauseId).ToList();
            new Validation()
                .Check(obligation.Status == ObligationStatus.Proposed, "This obligation has already been reviewed.")
                .Check(approve || comment != null, "Give a reason when rejecting.")
                .Optional(comment, "Comment", RegulatoryDocument.TextMaxLength)
                .Check(citedIds.Count > 0 && Db.Clauses.Count(c => citedIds.Contains(c.Id) && c.Status == ClauseStatus.Verified) == citedIds.Count,
                    "Every cited clause must be verified before approval.")
                .ThrowIfInvalid();

            Db.Entry(obligation).Property(o => o.RowVersion).OriginalValue = rowVersion;
            obligation.Status = approve ? ObligationStatus.Approved : ObligationStatus.Rejected;
            obligation.ReviewedByUserId = Access.CurrentUserId;
            obligation.ReviewedUtc = DateTime.UtcNow;
            obligation.ReviewComment = comment;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(approve ? AuditActions.ObligationApproved : AuditActions.ObligationRejected, null, "Obligation", obligation.Id,
                    "Provenance=" + obligation.Provenance + (comment == null ? "" : "; Comment=" + comment));
            });
        }

        private static void ApplyObligationText(Obligation obligation, string statement, string conditions, string risks, string controls, string evidence)
        {
            statement = Validation.Clean(statement);
            conditions = Validation.Clean(conditions);
            risks = Validation.Clean(risks);
            controls = Validation.Clean(controls);
            evidence = Validation.Clean(evidence);
            new Validation()
                .Required(statement, "Statement", RegulatoryDocument.TextMaxLength)
                .Optional(conditions, "Applicability conditions", RegulatoryDocument.TextMaxLength)
                .Optional(risks, "Related risks", RegulatoryDocument.TextMaxLength)
                .Optional(controls, "Related controls", RegulatoryDocument.TextMaxLength)
                .Optional(evidence, "Expected evidence", RegulatoryDocument.TextMaxLength)
                .ThrowIfInvalid();
            obligation.Statement = statement;
            obligation.ApplicabilityConditions = conditions;
            obligation.RelatedRisks = risks;
            obligation.RelatedControls = controls;
            obligation.ExpectedEvidence = evidence;
        }

        // ================================================================ applicability

        /// <summary>
        /// Published sources whose stated scope includes the engagement entity's category and whose effective
        /// dates overlap the engagement period. Sources for other categories are listed separately, never applied.
        /// </summary>
        public EngagementApplicability GetEngagementApplicability(Guid engagementId)
        {
            var engagement = Access.LoadEngagement(engagementId, "GetEngagementApplicability").Engagement;
            var category = Db.RegulatedEntities.AsNoTracking().Where(e => e.Id == engagement.RegulatedEntityId).Select(e => e.Category).Single();

            var docs = Db.RegulatoryDocuments.AsNoTracking().ToDictionary(d => d.Id);
            var published = Db.DocumentVersions.AsNoTracking().Where(v => v.Status == VersionStatus.Published).ToList();
            var ids = published.Select(v => v.Id).ToList();
            var scopes = Db.VersionEntityScopes.AsNoTracking().Where(s => ids.Contains(s.VersionId)).ToList()
                .GroupBy(s => s.VersionId).ToDictionary(g => g.Key, g => g.Select(s => s.Category).OrderBy(c => c).ToList());
            var approvedCounts = Db.Obligations.AsNoTracking().Where(o => o.Status == ObligationStatus.Approved && ids.Contains(o.VersionId))
                .GroupBy(o => o.VersionId).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);

            var applicable = new List<ApplicableSource>();
            var excluded = new List<ExcludedSource>();
            foreach (var version in published)
            {
                var doc = docs[version.DocumentId];
                var overlap = RegulatoryRules.OverlapWithPeriod(version, doc, engagement.PeriodStart, engagement.PeriodEnd);
                if (overlap == null) continue;
                scopes.TryGetValue(version.Id, out var categories);
                categories = categories ?? new List<EntityCategory>();
                if (RegulatoryRules.AppliesToCategory(categories, category))
                {
                    applicable.Add(new ApplicableSource
                    {
                        DocumentId = doc.Id,
                        VersionId = version.Id,
                        Title = doc.Title,
                        ReferenceNumber = doc.ReferenceNumber,
                        VersionLabel = version.VersionLabel,
                        AppliesFrom = overlap.Value.From,
                        AppliesTo = overlap.Value.To,
                        CoversWholePeriod = overlap.Value.From == engagement.PeriodStart.Date && overlap.Value.To == engagement.PeriodEnd.Date,
                        ApprovedObligationCount = approvedCounts.TryGetValue(version.Id, out var n) ? n : 0
                    });
                }
                else
                {
                    excluded.Add(new ExcludedSource { DocumentId = doc.Id, Title = doc.Title, VersionLabel = version.VersionLabel, Categories = categories });
                }
            }

            return new EngagementApplicability
            {
                EngagementId = engagementId,
                EntityCategory = category,
                PeriodStart = engagement.PeriodStart,
                PeriodEnd = engagement.PeriodEnd,
                Applicable = applicable.OrderBy(a => a.Title).ThenBy(a => a.AppliesFrom).ToList(),
                NotForThisCategory = excluded.OrderBy(e => e.Title).ToList(),
                Warning = applicable.Count == 0
                    ? "No published library source states that it applies to this entity category for this period. This does not mean no requirements apply; the library may not yet hold them."
                    : null
            };
        }

        // ================================================================ starter catalogue

        /// <summary>Imports the Phase 0 catalogue (metadata only, all Draft). Skips documents that already exist.</summary>
        public int ImportStarterCatalogue()
        {
            Access.RequirePlatformRole(Librarian, "RegulatoryLibrary", null, "ImportStarterCatalogue");
            var created = 0;
            InTransaction(() =>
            {
                foreach (var entry in StarterCatalogue.Entries)
                {
                    if (Db.RegulatoryDocuments.Any(d => d.Issuer == entry.Document.Issuer && d.Title == entry.Document.Title)) continue;
                    var doc = new RegulatoryDocument { Id = Guid.NewGuid(), CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId };
                    ApplyDocument(doc, entry.Document);
                    Db.RegulatoryDocuments.Add(doc);
                    Db.SaveChanges();

                    DocumentVersion previous = null;
                    foreach (var v in entry.Versions)
                    {
                        var version = new DocumentVersion
                        {
                            Id = Guid.NewGuid(),
                            DocumentId = doc.Id,
                            Status = VersionStatus.Draft,
                            ExtractionStatus = ExtractionStatus.NotStarted,
                            CreatedUtc = DateTime.UtcNow,
                            CreatedByUserId = Access.CurrentUserId
                        };
                        v.Request.SupersedesVersionId = v.SupersedesPrevious ? previous?.Id : null;
                        ApplyVersion(version, doc, v.Request);
                        Db.DocumentVersions.Add(version);
                        foreach (var category in v.Categories) Db.VersionEntityScopes.Add(new VersionEntityScope { VersionId = version.Id, Category = category });
                        Db.SaveChanges();
                        previous = version;
                    }
                    created++;
                }
                Audit(AuditActions.StarterCatalogueImported, null, "RegulatoryLibrary", null,
                    "Source=docs/RESEARCH/REGULATORY_RESEARCH.md (2026-11-28); DocumentsCreated=" + created);
            });
            return created;
        }

        // ================================================================ helpers


        private IQueryable<DocumentVersion> VisibleVersions(LibraryPermissions permissions)
        {
            var curator = IsCurator(permissions);
            return Db.DocumentVersions.AsNoTracking().Where(v => curator || v.Status == VersionStatus.Published);
        }

        private DocumentVersion LoadVisibleVersion(Guid versionId, LibraryPermissions permissions, string operation)
        {
            var version = VisibleVersions(permissions).SingleOrDefault(v => v.Id == versionId);
            if (version == null) throw Access.Deny(null, "DocumentVersion", versionId, operation + ": not found or not published");
            return version;
        }

        private List<VersionSummary> VersionSummaries(RegulatoryDocument doc, List<DocumentVersion> versions)
        {
            var ids = versions.Select(v => v.Id).ToList();
            var scopes = Db.VersionEntityScopes.AsNoTracking().Where(s => ids.Contains(s.VersionId)).ToList();
            var clauses = Db.Clauses.AsNoTracking().Where(c => ids.Contains(c.VersionId))
                .GroupBy(c => c.VersionId)
                .Select(g => new { g.Key, Total = g.Count(), Verified = g.Count(c => c.Status == ClauseStatus.Verified) })
                .ToList().ToDictionary(x => x.Key);
            var approved = Db.Obligations.AsNoTracking().Where(o => ids.Contains(o.VersionId) && o.Status == ObligationStatus.Approved)
                .GroupBy(o => o.VersionId).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var today = DateTime.UtcNow.Date;
            return versions.OrderByDescending(v => v.EffectiveFrom ?? DateTime.MaxValue).ThenBy(v => v.VersionLabel).Select(v => new VersionSummary
            {
                Id = v.Id,
                DocumentId = v.DocumentId,
                VersionLabel = v.VersionLabel,
                PublicationDate = v.PublicationDate,
                EffectiveFrom = v.EffectiveFrom,
                EffectiveTo = v.EffectiveTo,
                Status = v.Status,
                StatusToday = RegulatoryRules.StatusOn(v, doc, today),
                Categories = scopes.Where(s => s.VersionId == v.Id).Select(s => s.Category).OrderBy(c => c).ToList(),
                ClauseCount = clauses.TryGetValue(v.Id, out var c) ? c.Total : 0,
                VerifiedClauseCount = clauses.TryGetValue(v.Id, out var c2) ? c2.Verified : 0,
                ApprovedObligationCount = approved.TryGetValue(v.Id, out var n) ? n : 0
            }).ToList();
        }

        private IReadOnlyList<ObligationView> ObligationViews(IQueryable<Obligation> query, LibraryPermissions permissions)
        {
            var curator = IsCurator(permissions);
            var obligations = query.Where(o => curator || o.Status == ObligationStatus.Approved).OrderBy(o => o.ProposedUtc).ToList();
            var ids = obligations.Select(o => o.Id).ToList();
            var citations = (from c in Db.ObligationCitations.AsNoTracking()
                             join cl in Db.Clauses.AsNoTracking() on c.ClauseId equals cl.Id
                             where ids.Contains(c.ObligationId)
                             select new { c.ObligationId, cl.Id, cl.Reference, cl.PageNumber, cl.Sequence }).ToList();
            var names = Names(obligations.SelectMany(o => new[] { o.ProposedByUserId, o.ReviewedByUserId }).ToArray());
            return obligations.Select(o => new ObligationView
            {
                Id = o.Id,
                VersionId = o.VersionId,
                Statement = o.Statement,
                Provenance = o.Provenance,
                SuggestedBy = o.SuggestedBy,
                ApplicabilityConditions = o.ApplicabilityConditions,
                RelatedRisks = o.RelatedRisks,
                RelatedControls = o.RelatedControls,
                ExpectedEvidence = o.ExpectedEvidence,
                Status = o.Status,
                ProposedBy = Name(names, o.ProposedByUserId),
                ProposedByUserId = o.ProposedByUserId,
                ProposedUtc = o.ProposedUtc,
                ReviewedBy = Name(names, o.ReviewedByUserId),
                ReviewedUtc = o.ReviewedUtc,
                ReviewComment = o.ReviewComment,
                RowVersion = o.RowVersion,
                Citations = citations.Where(c => c.ObligationId == o.Id).OrderBy(c => c.Sequence)
                    .Select(c => new CitationView { ClauseId = c.Id, Reference = c.Reference, PageNumber = c.PageNumber }).ToList()
            }).ToList();
        }

        private Dictionary<string, string> Names(params string[] userIds)
        {
            var ids = userIds.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
            return Db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionary(u => u.Id, u => u.DisplayName);
        }

        private static string Name(Dictionary<string, string> names, string userId) =>
            userId != null && names.TryGetValue(userId, out var name) ? name : null;

        internal static string Cite(RegulatoryDocument doc, DocumentVersion version, Clause clause)
        {
            var reference = string.IsNullOrEmpty(doc.ReferenceNumber) ? doc.Title : doc.ReferenceNumber;
            var para = clause.Reference == ClauseSegmenter.PreambleReference ? "preamble" : "para " + clause.Reference;
            return reference + ", version '" + version.VersionLabel + "', " + para + (clause.PageNumber.HasValue ? ", page " + clause.PageNumber : "");
        }

        private static string Excerpt(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var flat = text.Replace('\n', ' ');
            return flat.Length <= 160 ? flat : flat.Substring(0, 157) + "...";
        }

        private static string Range(DocumentVersion v) =>
            (v.EffectiveFrom?.ToString("yyyy-MM-dd") ?? "?") + ".." + (v.EffectiveTo?.ToString("yyyy-MM-dd") ?? "");

        private static string OfficialSourceMessage(Issuer issuer)
        {
            switch (issuer)
            {
                case Issuer.ReserveBankOfIndia: return "The source link must be an https address on rbi.org.in.";
                case Issuer.Icai: return "The source link must be an https address on icai.org.";
                default: return "The source link must be an https address.";
            }
        }

        private static string Truncate(string value, int max) => value == null || value.Length <= max ? value : value.Substring(0, max);

        internal static string Sha256(byte[] content)
        {
            using (var sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(content).Select(b => b.ToString("x2")));
            }
        }
    }
}
