using System;
using System.Collections.Generic;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;

namespace Regtech.Application.Library
{
    public sealed class LibrarySearch
    {
        /// <summary>Matches title, reference number or (for verified clauses) clause text.</summary>
        public string Text { get; set; }
        public Issuer? Issuer { get; set; }
        public EntityCategory? Category { get; set; }

        /// <summary>Status is evaluated on this date (default: today).</summary>
        public DateTime? AsOf { get; set; }

        /// <summary>Only documents with a version in force on <see cref="AsOf"/>.</summary>
        public bool InForceOnly { get; set; }
    }

    public sealed class DocumentSummary
    {
        public Guid Id { get; set; }
        public Issuer Issuer { get; set; }
        public RegulatoryDocumentType DocumentType { get; set; }
        public string Title { get; set; }
        public string ReferenceNumber { get; set; }
        public DateTime? IssuedOn { get; set; }
        public DateTime? RepealedOn { get; set; }

        /// <summary>The published version in force on the as-of date, if any.</summary>
        public string InForceVersionLabel { get; set; }
        public LegalStatus? StatusOnDate { get; set; }
        public IReadOnlyList<EntityCategory> Categories { get; set; }
        public int VersionCount { get; set; }
        public int DraftVersionCount { get; set; }
        public int MatchingClauseCount { get; set; }
    }

    public sealed class VersionSummary
    {
        public Guid Id { get; set; }
        public Guid DocumentId { get; set; }
        public string VersionLabel { get; set; }
        public DateTime? PublicationDate { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public VersionStatus Status { get; set; }
        public LegalStatus StatusToday { get; set; }
        public IReadOnlyList<EntityCategory> Categories { get; set; }
        public int ClauseCount { get; set; }
        public int VerifiedClauseCount { get; set; }
        public int ApprovedObligationCount { get; set; }
    }

    public sealed class DocumentDetail
    {
        public Guid Id { get; set; }
        public Issuer Issuer { get; set; }
        public RegulatoryDocumentType DocumentType { get; set; }
        public string Title { get; set; }
        public string ReferenceNumber { get; set; }
        public string JurisdictionCode { get; set; }
        public DateTime? IssuedOn { get; set; }
        public DateTime? RepealedOn { get; set; }
        public string RepealReference { get; set; }
        public string RepealSourceUrl { get; set; }
        public string Notes { get; set; }
        public byte[] RowVersion { get; set; }
        public IReadOnlyList<VersionSummary> Versions { get; set; }
        public LibraryPermissions Permissions { get; set; }
    }

    public sealed class VersionDetail
    {
        public Guid Id { get; set; }
        public Guid DocumentId { get; set; }
        public string DocumentTitle { get; set; }
        public string DocumentReference { get; set; }
        public Issuer Issuer { get; set; }
        public DateTime? RepealedOn { get; set; }
        public string VersionLabel { get; set; }
        public DateTime? PublicationDate { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public string SourceUrl { get; set; }
        public string AmendmentReference { get; set; }
        public Guid? SupersedesVersionId { get; set; }
        public string SupersedesVersionLabel { get; set; }
        public string VerificationNote { get; set; }
        public VersionStatus Status { get; set; }
        public LegalStatus StatusToday { get; set; }
        public DateTime? PublishedUtc { get; set; }
        public string PublishedBy { get; set; }
        public string CreatedBy { get; set; }
        public IReadOnlyList<EntityCategory> Categories { get; set; }
        public string OriginalFileName { get; set; }
        public long? FileSizeBytes { get; set; }
        public string FileSha256 { get; set; }
        public ExtractionStatus ExtractionStatus { get; set; }
        public int? PageCount { get; set; }
        public byte[] RowVersion { get; set; }
        public IReadOnlyList<ClauseSummary> Clauses { get; set; }
        public IReadOnlyList<ObligationView> Obligations { get; set; }
        public IReadOnlyList<string> PublishGaps { get; set; }
        public LibraryPermissions Permissions { get; set; }
    }

    public sealed class ClauseSummary
    {
        public Guid Id { get; set; }
        public string Reference { get; set; }
        public string Heading { get; set; }
        public int? PageNumber { get; set; }
        public int Sequence { get; set; }
        public string Excerpt { get; set; }
        public ClauseStatus Status { get; set; }
        public ClauseTextSource TextSource { get; set; }
    }

    /// <summary>A clause with everything needed to cite it.</summary>
    public sealed class ClauseDetail
    {
        public Guid Id { get; set; }
        public Guid VersionId { get; set; }
        public Guid DocumentId { get; set; }
        public string DocumentTitle { get; set; }
        public string DocumentReference { get; set; }
        public Issuer Issuer { get; set; }
        public string VersionLabel { get; set; }
        public VersionStatus VersionStatus { get; set; }
        public string SourceUrl { get; set; }
        public string FileSha256 { get; set; }
        public string Reference { get; set; }
        public string Heading { get; set; }
        public int? PageNumber { get; set; }
        public int Sequence { get; set; }
        public string VerbatimText { get; set; }
        public string TextSha256 { get; set; }
        public ClauseTextSource TextSource { get; set; }
        public ClauseStatus Status { get; set; }
        public string VerifiedBy { get; set; }
        public DateTime? VerifiedUtc { get; set; }
        public string CreatedBy { get; set; }
        public byte[] RowVersion { get; set; }
        public IReadOnlyList<ObligationView> Obligations { get; set; }
        public LibraryPermissions Permissions { get; set; }

        /// <summary>Human-readable citation, for example "RBI/DoS/2026-27/413, version 'X', para 17, page 9".</summary>
        public string Citation { get; set; }
    }

    public sealed class CitationView
    {
        public Guid ClauseId { get; set; }
        public string Reference { get; set; }
        public int? PageNumber { get; set; }
    }

    public sealed class ObligationView
    {
        public Guid Id { get; set; }
        public Guid VersionId { get; set; }
        public string Statement { get; set; }
        public ObligationProvenance Provenance { get; set; }
        public string SuggestedBy { get; set; }
        public string ApplicabilityConditions { get; set; }
        public string RelatedRisks { get; set; }
        public string RelatedControls { get; set; }
        public string ExpectedEvidence { get; set; }
        public ObligationStatus Status { get; set; }
        public string ProposedBy { get; set; }
        public string ProposedByUserId { get; set; }
        public DateTime ProposedUtc { get; set; }
        public string ReviewedBy { get; set; }
        public DateTime? ReviewedUtc { get; set; }
        public string ReviewComment { get; set; }
        public IReadOnlyList<CitationView> Citations { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class ReviewQueue
    {
        public IReadOnlyList<ReviewItem> Clauses { get; set; }
        public IReadOnlyList<ReviewItem> Obligations { get; set; }
        public IReadOnlyList<ReviewItem> Versions { get; set; }
    }

    public sealed class ReviewItem
    {
        public Guid Id { get; set; }
        public string Title { get; set; }
        public string Context { get; set; }
        public DateTime CreatedUtc { get; set; }

        /// <summary>True when the current user prepared it and therefore cannot review it.</summary>
        public bool IsOwnWork { get; set; }
    }

    public sealed class LibraryPermissions
    {
        public bool IsLibrarian { get; set; }
        public bool IsReviewer { get; set; }
        public bool CanEdit { get; set; }
        public bool CanReview { get; set; }
    }

    public sealed class DocumentRequest
    {
        public Issuer Issuer { get; set; }
        public RegulatoryDocumentType DocumentType { get; set; }
        public string Title { get; set; }
        public string ReferenceNumber { get; set; }
        public string JurisdictionCode { get; set; }
        public DateTime? IssuedOn { get; set; }
        public string Notes { get; set; }
    }

    public sealed class VersionRequest
    {
        public string VersionLabel { get; set; }
        public DateTime? PublicationDate { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public string SourceUrl { get; set; }
        public string AmendmentReference { get; set; }
        public Guid? SupersedesVersionId { get; set; }
        public string VerificationNote { get; set; }
    }

    public sealed class ObligationRequest
    {
        public Guid VersionId { get; set; }
        public IReadOnlyList<Guid> ClauseIds { get; set; }
        public string Statement { get; set; }
        public ObligationProvenance Provenance { get; set; }

        /// <summary>Rule name or AI model id; required for any provenance other than HumanAuthored.</summary>
        public string SuggestedBy { get; set; }
        public string ApplicabilityConditions { get; set; }
        public string RelatedRisks { get; set; }
        public string RelatedControls { get; set; }
        public string ExpectedEvidence { get; set; }
    }

    public sealed class UploadResult
    {
        public ExtractionStatus ExtractionStatus { get; set; }
        public int PageCount { get; set; }
        public string FileSha256 { get; set; }
        public string Message { get; set; }
    }

    public sealed class LibraryRoleHolder
    {
        public string UserId { get; set; }
        public string DisplayName { get; set; }
        public string Email { get; set; }
        public string Role { get; set; }
    }

    /// <summary>One regulatory source applicable to an engagement for part or all of its period.</summary>
    public sealed class ApplicableSource
    {
        public Guid DocumentId { get; set; }
        public Guid VersionId { get; set; }
        public string Title { get; set; }
        public string ReferenceNumber { get; set; }
        public string VersionLabel { get; set; }
        public DateTime AppliesFrom { get; set; }
        public DateTime AppliesTo { get; set; }
        public bool CoversWholePeriod { get; set; }
        public int ApprovedObligationCount { get; set; }
    }

    /// <summary>A published source that exists in the library but does not cover the entity's category.</summary>
    public sealed class ExcludedSource
    {
        public Guid DocumentId { get; set; }
        public string Title { get; set; }
        public string VersionLabel { get; set; }
        public IReadOnlyList<EntityCategory> Categories { get; set; }
    }

    public sealed class EngagementApplicability
    {
        public Guid EngagementId { get; set; }
        public EntityCategory EntityCategory { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public IReadOnlyList<ApplicableSource> Applicable { get; set; }
        public IReadOnlyList<ExcludedSource> NotForThisCategory { get; set; }

        /// <summary>Shown when nothing applies, so absence is never mistaken for compliance.</summary>
        public string Warning { get; set; }
    }
}

namespace Regtech.Application.Library
{
    public sealed class SourceFile
    {
        public byte[] Content { get; set; }
        public string FileName { get; set; }
        public string ContentType { get; set; }
        public string Sha256 { get; set; }
    }

    public sealed class CitedClause
    {
        public System.Guid ClauseId { get; set; }
        public string Citation { get; set; }
        public string VerbatimText { get; set; }
        public Regtech.Domain.Regulatory.ClauseStatus Status { get; set; }
    }

    public sealed class ObligationDetail
    {
        public ObligationView Obligation { get; set; }
        public System.Guid DocumentId { get; set; }
        public string DocumentTitle { get; set; }
        public string VersionLabel { get; set; }
        public Regtech.Domain.Regulatory.VersionStatus VersionStatus { get; set; }
        public System.Collections.Generic.IReadOnlyList<CitedClause> CitedClauses { get; set; }
        public LibraryPermissions Permissions { get; set; }
        public bool IsOwnProposal { get; set; }
    }

    /// <summary>Library role names for the web tier (which does not reference Infrastructure).</summary>
    public static class LibraryRoleNames
    {
        public const string Librarian = Regtech.Infrastructure.Identity.PlatformRoles.RegulatoryLibrarian;
        public const string Reviewer = Regtech.Infrastructure.Identity.PlatformRoles.RegulatoryReviewer;
    }
}
