using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Regtech.Domain.Risk;

namespace Regtech.Domain.Findings
{
    // ====================================================================== enums

    public enum FindingStatus { Draft = 1, InReview = 2, Approved = 3, Issued = 4, Responded = 5, Closed = 6, Withdrawn = 7 }

    public enum FindingOrigin { HumanAuthored = 1, AiSuggestion = 2 }

    /// <summary>How far a finding's content has been taken on by humans (§20.11 item 11; prompt: suggestions vs confirmed facts vs final judgements).</summary>
    public enum ProvenanceLabel { AiSuggestion = 1, AuditorDraft = 2, AuditorConfirmed = 3, Final = 4 }

    public enum FindingLinkKind { EvidenceFile = 1, Workpaper = 2, WorkpaperException = 3, AnalyticsException = 4, Control = 5 }

    public enum ResponseStance { Agreed = 1, PartiallyAgreed = 2, NotAgreed = 3 }

    public enum ResponseSource { Management = 1, RecordedByTeam = 2 }

    public enum RemediationStatus { Open = 1, InProgress = 2, Implemented = 3, Closed = 4, RiskAccepted = 5 }

    public enum ReportStatus { Draft = 1, Signed = 2, Superseded = 3 }

    public enum ReportTemplate { InternalAudit = 1, ConcurrentAudit = 2 }

    // ====================================================================== entities (schema fnd)

    public class Finding
    {
        public const int TitleMaxLength = 300;
        public const int AreaMaxLength = 200;
        public const int TextMaxLength = 4000;
        public const int ShortMaxLength = 500;
        public const int AiDraftMaxLength = 8000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public int Number { get; set; }
        public string Title { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public string Area { get; set; }

        /// <summary>Criteria not held as library clauses (bank policy, procedure), as text. Cited clauses are in FindingClauses.</summary>
        public string CriteriaNote { get; set; }
        public string Condition { get; set; }
        /// <summary>Null means "not established". Recorded only together with <see cref="CauseBasis"/>.</summary>
        public string Cause { get; set; }
        public string CauseBasis { get; set; }
        public string Effect { get; set; }
        public string Recommendation { get; set; }
        public FindingRating Rating { get; set; }
        /// <summary>A serious deficiency (IAF para 28) or major irregularity (CA para 22): reported as soon as identified.</summary>
        public bool Serious { get; set; }
        /// <summary>A suspected irregularity to be referred (CA para 24). The system never labels it fraud.</summary>
        public bool SuspectedIrregularity { get; set; }
        public Guid? RepeatOfFindingId { get; set; }

        public FindingOrigin Origin { get; set; }
        public Guid? AiApprovalId { get; set; }
        /// <summary>The approved AI draft as proposed (JSON), kept read-only for comparison.</summary>
        public string AiDraftJson { get; set; }
        public string AiConfirmedByUserId { get; set; }
        public DateTime? AiConfirmedUtc { get; set; }
        public bool EditedSinceAiDraft { get; set; }

        public FindingStatus Status { get; set; }
        /// <summary>The person who prepared the content (creator, or the agent run's initiator for AI suggestions).</summary>
        public string PreparedByUserId { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public DateTime? SubmittedUtc { get; set; }
        public string SubmittedByUserId { get; set; }
        public string ReturnNote { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string ApprovedByUserId { get; set; }

        public DateTime? IssuedUtc { get; set; }
        public string IssuedByUserId { get; set; }
        public string ResponderUserId { get; set; }
        public DateTime? ResponseDueDate { get; set; }

        public string EscalatedTo { get; set; }
        public DateTime? EscalatedOn { get; set; }
        public string EscalationReference { get; set; }
        public string EscalationRecordedByUserId { get; set; }

        public DateTime? ClosedUtc { get; set; }
        public string ClosedByUserId { get; set; }
        public string ClosureNote { get; set; }
        public DateTime? WithdrawnUtc { get; set; }
        public string WithdrawnByUserId { get; set; }
        public string WithdrawnReason { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class FindingLink
    {
        public Guid FindingId { get; set; }
        public FindingLinkKind Kind { get; set; }
        public Guid TargetId { get; set; }
        public DateTime LinkedUtc { get; set; }
        public string LinkedByUserId { get; set; }
    }

    public class FindingClause
    {
        public Guid FindingId { get; set; }
        public Guid ClauseId { get; set; }
    }

    public class FindingReviewNote
    {
        public const int TextMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid FindingId { get; set; }
        public string Text { get; set; }
        public Workpapers.ReviewNoteStatus Status { get; set; }
        public DateTime RaisedUtc { get; set; }
        public string RaisedByUserId { get; set; }
        public string Response { get; set; }
        public DateTime? RespondedUtc { get; set; }
        public string RespondedByUserId { get; set; }
        public DateTime? ClearedUtc { get; set; }
        public string ClearedByUserId { get; set; }
    }

    /// <summary>A management response. Never written by AI; recorded by management, or by the team on management's behalf.</summary>
    public class FindingResponse
    {
        public const int TextMaxLength = 4000;
        public const int ShortMaxLength = 300;

        public Guid Id { get; set; }
        public Guid FindingId { get; set; }
        public ResponseStance Stance { get; set; }
        public string Text { get; set; }
        public ResponseSource Source { get; set; }
        /// <summary>For team-recorded responses: who in management gave it, how and when (text).</summary>
        public string ReceivedFrom { get; set; }
        public DateTime RecordedUtc { get; set; }
        public string RecordedByUserId { get; set; }
    }

    public class RemediationAction
    {
        public const int TextMaxLength = 2000;
        public const int ShortMaxLength = 200;

        public Guid Id { get; set; }
        public Guid FindingId { get; set; }
        public int Sequence { get; set; }
        public string Description { get; set; }
        public string Owner { get; set; }
        public string OwnerRole { get; set; }
        public DateTime? TargetDate { get; set; }
        public RemediationStatus Status { get; set; }
        public bool FromAi { get; set; }
        public Guid? AiApprovalId { get; set; }
        public string ImplementedNote { get; set; }
        public DateTime? ImplementedUtc { get; set; }
        public string ImplementedByUserId { get; set; }
        public string VerificationNote { get; set; }
        public Guid? VerificationEvidenceFileId { get; set; }
        public string RiskAcceptanceReference { get; set; }
        public DateTime? ClosedUtc { get; set; }
        public string ClosedByUserId { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class AuditReport
    {
        public const int TextMaxLength = 8000;
        public const int NoteMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public int Version { get; set; }
        public ReportTemplate Template { get; set; }
        public ReportStatus Status { get; set; }
        public string ExecutiveSummary { get; set; }
        public bool SummaryAdoptedFromAi { get; set; }
        /// <summary>An approved AI draft summary. Never part of the report until a human adopts it.</summary>
        public string AiDraftSummary { get; set; }
        public Guid? AiDraftApprovalId { get; set; }
        public string Limitations { get; set; }
        /// <summary>The generated report body (HTML, every value encoded when built). Null until generated or after an edit.</summary>
        public string ContentHtml { get; set; }
        public string ContentSha256 { get; set; }
        public int UnresolvedCount { get; set; }
        public DateTime? GeneratedUtc { get; set; }
        public string GeneratedByUserId { get; set; }
        public DateTime? SignedUtc { get; set; }
        public string SignedByUserId { get; set; }
        public string SignOffNote { get; set; }
        public DateTime? SupersededUtc { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    // ====================================================================== rules

    /// <summary>Pure rules for findings, responses and remediation (§9, §14.2; CA paras 21–25; IAF para 28).</summary>
    public static class FindingRules
    {
        public const string Version = "finding-rules-1";

        public static ProvenanceLabel Label(Finding f)
        {
            if (f.Status == FindingStatus.Approved || f.Status == FindingStatus.Issued || f.Status == FindingStatus.Responded || f.Status == FindingStatus.Closed)
                return ProvenanceLabel.Final;
            if (f.Origin == FindingOrigin.AiSuggestion && f.AiConfirmedUtc == null) return ProvenanceLabel.AiSuggestion;
            if (f.Origin == FindingOrigin.AiSuggestion || f.Status == FindingStatus.InReview) return ProvenanceLabel.AuditorConfirmed;
            return ProvenanceLabel.AuditorDraft;
        }

        public static string LabelText(ProvenanceLabel label)
        {
            switch (label)
            {
                case ProvenanceLabel.AiSuggestion: return "AI suggestion – not confirmed";
                case ProvenanceLabel.AuditorDraft: return "Auditor draft";
                case ProvenanceLabel.AuditorConfirmed: return "Auditor-confirmed, awaiting approval";
                default: return "Final (approved)";
            }
        }

        public static bool IsEditable(FindingStatus s) => s == FindingStatus.Draft;

        public static bool IsFinal(FindingStatus s) =>
            s == FindingStatus.Approved || s == FindingStatus.Issued || s == FindingStatus.Responded || s == FindingStatus.Closed;

        public static bool NeedsEscalation(Finding f) => (f.Serious || f.SuspectedIrregularity) && f.EscalatedOn == null;

        /// <summary>What still blocks submission for review. Empty means it may be submitted.</summary>
        public static IReadOnlyList<string> SubmissionProblems(Finding f, int linkCount, int clauseCount, int openNotes)
        {
            var p = new List<string>();
            if (string.IsNullOrWhiteSpace(f.Title)) p.Add("Title");
            if (string.IsNullOrWhiteSpace(f.Condition)) p.Add("Condition (what was found)");
            if (clauseCount == 0 && string.IsNullOrWhiteSpace(f.CriteriaNote)) p.Add("Criteria (a cited clause or a criteria source note)");
            if (string.IsNullOrWhiteSpace(f.Effect)) p.Add("Effect / risk");
            if (string.IsNullOrWhiteSpace(f.Recommendation)) p.Add("Recommendation");
            if (linkCount == 0) p.Add("Evidence (at least one evidence file, workpaper or exception)");
            if (f.Cause != null && string.IsNullOrWhiteSpace(f.CauseBasis)) p.Add("Basis for the cause (or leave the cause as not established)");
            if (f.Origin == FindingOrigin.AiSuggestion && f.AiConfirmedUtc == null) p.Add("Confirmation of the AI suggestion against the evidence");
            if (openNotes > 0) p.Add("Open review notes (" + openNotes + ")");
            return p;
        }

        public static bool IsResponseOverdue(Finding f, bool hasResponse, DateTime today) =>
            f.Status == FindingStatus.Issued && !hasResponse && f.ResponseDueDate.HasValue && f.ResponseDueDate.Value.Date < today.Date;

        public static bool IsTerminal(RemediationStatus s) => s == RemediationStatus.Closed || s == RemediationStatus.RiskAccepted;

        public static bool IsOverdue(RemediationAction a, DateTime today) =>
            !IsTerminal(a.Status) && a.Status != RemediationStatus.Implemented && a.TargetDate.HasValue && a.TargetDate.Value.Date < today.Date;

        /// <summary>Why the finding cannot be closed yet, or null.</summary>
        public static string ClosureProblem(Finding f, bool hasResponse, IReadOnlyCollection<RemediationAction> actions, bool closerIsPartner, string note)
        {
            if (f.Status != FindingStatus.Responded) return "Only a finding with a management response can be closed.";
            if (!hasResponse) return "A management response is needed first.";
            if (actions.Any(a => !IsTerminal(a.Status))) return "Every remediation action must be closed (verified) or risk-accepted first.";
            if (actions.Count == 0 && (!closerIsPartner || string.IsNullOrWhiteSpace(note)))
                return "A finding without remediation actions can be closed only by a partner, with a closure note.";
            return null;
        }

        private static readonly Regex Forbidden = new Regex(@"\bfraud(ulent|ster|s)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>AI-drafted text may never use the words fraud/fraudulent (§7.2); the wording is "irregularity" or "requires investigation".</summary>
        public static bool UsesForbiddenWording(string text) => text != null && Forbidden.IsMatch(text);
    }

    /// <summary>The built-in report templates. RBI prescribes no report layout; para 21 leaves the format to the bank.</summary>
    public static class ReportTemplates
    {
        public const string Version = "report-templates-1";

        public static string Name(ReportTemplate t) =>
            t == ReportTemplate.ConcurrentAudit ? "Concurrent audit report" : "Internal audit report";

        /// <summary>Section headings in order. The concurrent-audit template adds paras 22 and 24 listings.</summary>
        public static IReadOnlyList<string> Sections(ReportTemplate t)
        {
            var s = new List<string>
            {
                "1. Engagement, scope and period", "2. Executive summary", "3. Methodology", "4. Populations and samples",
                "5. Findings", "6. Management responses and remediation", "7. Limitations", "8. Unresolved items"
            };
            if (t == ReportTemplate.ConcurrentAudit)
            {
                s.Insert(5, "5a. Minor irregularities rectified on the spot (para 22)");
                s.Insert(6, "5b. Items referred for investigation (para 24)");
            }
            return s;
        }
    }
}
