using System;

namespace Regtech.Domain.Regulatory
{
    public enum ClauseTextSource
    {
        /// <summary>Extracted from the uploaded official file.</summary>
        ExtractedFromFile = 1,
        /// <summary>Typed or pasted by a librarian from the official source.</summary>
        TranscribedFromSource = 2
    }

    public enum ClauseStatus
    {
        Draft = 1,
        /// <summary>A reviewer has checked the verbatim text against the official source.</summary>
        Verified = 2
    }

    /// <summary>A citable unit of a version's text (usually a numbered paragraph). Text is verbatim.</summary>
    public class Clause
    {
        public const int ReferenceMaxLength = 50;
        public const int HeadingMaxLength = 400;

        public Guid Id { get; set; }
        public Guid VersionId { get; set; }
        public string Reference { get; set; }
        public string Heading { get; set; }
        public int? PageNumber { get; set; }
        public int Sequence { get; set; }
        public string VerbatimText { get; set; }
        public string TextSha256 { get; set; }
        public ClauseTextSource TextSource { get; set; }
        public ClauseStatus Status { get; set; }
        public DateTime? VerifiedUtc { get; set; }
        public string VerifiedByUserId { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public enum ObligationProvenance
    {
        /// <summary>Written by a person (a summary, not source text).</summary>
        HumanAuthored = 1,
        /// <summary>Verbatim sentence picked by the deterministic candidate rule.</summary>
        RuleBasedSuggestion = 2,
        /// <summary>Proposed by an AI model; a draft until a reviewer approves it.</summary>
        AiSuggestion = 3
    }

    public enum ObligationStatus
    {
        Proposed = 1,
        Approved = 2,
        Rejected = 3,
        Retired = 4
    }

    /// <summary>A candidate obligation derived from one or more verified clauses of one version.</summary>
    public class Obligation
    {
        public const int SuggestedByMaxLength = 200;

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
        public DateTime ProposedUtc { get; set; }
        public string ProposedByUserId { get; set; }
        public DateTime? ReviewedUtc { get; set; }
        public string ReviewedByUserId { get; set; }
        public string ReviewComment { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class ObligationCitation
    {
        public Guid ObligationId { get; set; }
        public Guid ClauseId { get; set; }
    }
}
