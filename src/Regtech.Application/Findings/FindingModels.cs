using System;
using System.Collections.Generic;
using Regtech.Domain.Engagements;
using Regtech.Domain.Findings;
using Regtech.Domain.Risk;

namespace Regtech.Application.Findings
{
    public sealed class FindingOption
    {
        public string Value { get; set; }
        public string Text { get; set; }
    }

    public sealed class FindingsOverview
    {
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public string EngagementTitle { get; set; }
        public AuditType AuditType { get; set; }
        public bool CanCreate { get; set; }
        public bool CanManage { get; set; }
        public int RetainedAiDrafts { get; set; }
        public IReadOnlyList<FindingSummary> Findings { get; set; }
        public IReadOnlyList<ReportSummary> Reports { get; set; }
        public IReadOnlyList<FindingOption> Units { get; set; }
    }

    public sealed class FindingSummary
    {
        public Guid Id { get; set; }
        public int Number { get; set; }
        public string Title { get; set; }
        public string Area { get; set; }
        public string Unit { get; set; }
        public FindingRating Rating { get; set; }
        public FindingStatus Status { get; set; }
        public ProvenanceLabel Label { get; set; }
        public string LabelText { get; set; }
        public bool Serious { get; set; }
        public bool SuspectedIrregularity { get; set; }
        public bool NeedsEscalation { get; set; }
        public ResponseStance? Response { get; set; }
        public bool ResponseOverdue { get; set; }
        public int OpenActions { get; set; }
        public int OverdueActions { get; set; }
    }

    public sealed class FindingInput
    {
        public string Title { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public string Area { get; set; }
        public string CriteriaNote { get; set; }
        public string Condition { get; set; }
        public string Cause { get; set; }
        public string CauseBasis { get; set; }
        public string Effect { get; set; }
        public string Recommendation { get; set; }
        public FindingRating Rating { get; set; } = FindingRating.Medium;
        public bool Serious { get; set; }
        public bool SuspectedIrregularity { get; set; }
        public Guid? RepeatOfFindingId { get; set; }
    }

    public sealed class FindingLinkView
    {
        public FindingLinkKind Kind { get; set; }
        public Guid TargetId { get; set; }
        public string Text { get; set; }
        public string Url { get; set; }
    }

    public sealed class FindingClauseView
    {
        public Guid ClauseId { get; set; }
        public string Citation { get; set; }
        public bool Valid { get; set; }
    }

    public sealed class FindingNoteView
    {
        public Guid Id { get; set; }
        public string Text { get; set; }
        public Regtech.Domain.Workpapers.ReviewNoteStatus Status { get; set; }
        public string RaisedBy { get; set; }
        public DateTime RaisedUtc { get; set; }
        public string Response { get; set; }
        public string RespondedBy { get; set; }
        public string ClearedBy { get; set; }
        public bool CanRespond { get; set; }
        public bool CanClear { get; set; }
    }

    public sealed class ResponseView
    {
        public Guid Id { get; set; }
        public ResponseStance Stance { get; set; }
        public string Text { get; set; }
        public ResponseSource Source { get; set; }
        public string ReceivedFrom { get; set; }
        public string RecordedBy { get; set; }
        public DateTime RecordedUtc { get; set; }
        public string SourceText => Source == ResponseSource.Management ? "Entered by management" : "Recorded by the audit team on management's behalf (" + ReceivedFrom + ")";
    }

    public sealed class ActionView
    {
        public Guid Id { get; set; }
        public int Sequence { get; set; }
        public string Description { get; set; }
        public string Owner { get; set; }
        public string OwnerRole { get; set; }
        public DateTime? TargetDate { get; set; }
        public RemediationStatus Status { get; set; }
        public bool Overdue { get; set; }
        public bool FromAi { get; set; }
        public string ImplementedNote { get; set; }
        public string ImplementedBy { get; set; }
        public string VerificationNote { get; set; }
        public string RiskAcceptanceReference { get; set; }
        public string ClosedBy { get; set; }
        public DateTime? ClosedUtc { get; set; }
        public bool CanUpdate { get; set; }
        public bool CanVerify { get; set; }
        public bool CanAcceptRisk { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class FindingDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public int Number { get; set; }
        public FindingInput Content { get; set; }
        public string Unit { get; set; }
        public string RepeatOf { get; set; }
        public FindingStatus Status { get; set; }
        public FindingOrigin Origin { get; set; }
        public ProvenanceLabel Label { get; set; }
        public string LabelText { get; set; }
        public bool EditedSinceAiDraft { get; set; }
        /// <summary>The AI draft as proposed (title, condition, rating, recommendation), for comparison. Null for human-authored findings.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> AiDraft { get; set; }
        public string AiConfirmedBy { get; set; }
        public DateTime? AiConfirmedUtc { get; set; }
        public string PreparedBy { get; set; }
        public string SubmittedBy { get; set; }
        public string ApprovedBy { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string ReturnNote { get; set; }
        public string IssuedBy { get; set; }
        public string Responder { get; set; }
        public DateTime? ResponseDueDate { get; set; }
        public bool ResponseOverdue { get; set; }
        public string EscalatedTo { get; set; }
        public DateTime? EscalatedOn { get; set; }
        public string EscalationReference { get; set; }
        public bool NeedsEscalation { get; set; }
        public string ClosedBy { get; set; }
        public string ClosureNote { get; set; }
        public string WithdrawnReason { get; set; }
        public IReadOnlyList<FindingLinkView> Links { get; set; }
        public IReadOnlyList<FindingClauseView> Clauses { get; set; }
        public IReadOnlyList<FindingNoteView> Notes { get; set; }
        public IReadOnlyList<ResponseView> Responses { get; set; }
        public IReadOnlyList<ActionView> Actions { get; set; }
        public IReadOnlyList<string> SubmissionProblems { get; set; }

        /// <summary>Link choices (kind → options), only for the team while the finding is a draft.</summary>
        public IDictionary<FindingLinkKind, IReadOnlyList<FindingOption>> LinkOptions { get; set; }
        public IReadOnlyList<FindingOption> Units { get; set; }
        public IReadOnlyList<FindingOption> PriorFindings { get; set; }
        public IReadOnlyList<FindingOption> ClientContributors { get; set; }

        public bool IsClientView { get; set; }
        public bool CanEdit { get; set; }
        public bool CanConfirm { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanWithdraw { get; set; }
        public bool CanRaiseNote { get; set; }
        public bool CanDecide { get; set; }
        public bool CanEscalate { get; set; }
        public bool CanIssue { get; set; }
        public bool CanRespond { get; set; }
        public bool RespondsAsTeam { get; set; }
        public bool CanAddAction { get; set; }
        public bool CanClose { get; set; }
        public string ClosureProblem { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class IssueInput
    {
        public string ResponderUserId { get; set; }
        public DateTime? ResponseDueDate { get; set; }
    }

    public sealed class EscalationInput
    {
        public string EscalatedTo { get; set; }
        public DateTime? EscalatedOn { get; set; }
        public string Reference { get; set; }
    }

    public sealed class ResponseInput
    {
        public ResponseStance Stance { get; set; }
        public string Text { get; set; }
        /// <summary>Team-recorded responses only: who in management gave it, how and when.</summary>
        public string ReceivedFrom { get; set; }
    }

    public sealed class ActionInput
    {
        public string Description { get; set; }
        public string Owner { get; set; }
        public string OwnerRole { get; set; }
        public DateTime? TargetDate { get; set; }
        public RemediationStatus Status { get; set; } = RemediationStatus.Open;
    }

    public sealed class MyFindingView
    {
        public Guid Id { get; set; }
        public string EngagementReference { get; set; }
        public int Number { get; set; }
        public string Title { get; set; }
        public FindingRating Rating { get; set; }
        public FindingStatus Status { get; set; }
        public DateTime? ResponseDueDate { get; set; }
        public bool ResponseOverdue { get; set; }
        public bool HasResponse { get; set; }
        public int OpenActions { get; set; }
        public int OverdueActions { get; set; }
    }

    public sealed class TrackerView
    {
        public Guid OrganisationId { get; set; }
        public string OrganisationName { get; set; }
        public IReadOnlyList<TrackerRow> Rows { get; set; }
    }

    public sealed class TrackerRow
    {
        public Guid FindingId { get; set; }
        public string EngagementReference { get; set; }
        public int Number { get; set; }
        public string Title { get; set; }
        public FindingRating Rating { get; set; }
        public string Item { get; set; }
        public string Owner { get; set; }
        public DateTime? DueDate { get; set; }
        public string Status { get; set; }
        public bool Overdue { get; set; }
    }

    public sealed class ReportSummary
    {
        public Guid Id { get; set; }
        public int Version { get; set; }
        public ReportTemplate Template { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime? GeneratedUtc { get; set; }
        public DateTime? SignedUtc { get; set; }
        public string SignedBy { get; set; }
    }

    public sealed class ReportDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public int Version { get; set; }
        public ReportTemplate Template { get; set; }
        public string TemplateName { get; set; }
        public ReportStatus Status { get; set; }
        /// <summary>Always shown above the content: DRAFT (not signed) or the signature line with the hash.</summary>
        public string Banner { get; set; }
        public bool IsDraft { get; set; }
        public string ExecutiveSummary { get; set; }
        public bool SummaryAdoptedFromAi { get; set; }
        public string AiDraftSummary { get; set; }
        public string Limitations { get; set; }
        public string ContentHtml { get; set; }
        public string ContentSha256 { get; set; }
        public bool HashVerified { get; set; }
        public int UnresolvedCount { get; set; }
        public string GeneratedBy { get; set; }
        public DateTime? GeneratedUtc { get; set; }
        public string SignedBy { get; set; }
        public DateTime? SignedUtc { get; set; }
        public string SignOffNote { get; set; }
        public bool CanEdit { get; set; }
        public bool CanSign { get; set; }
        public IReadOnlyList<string> SignProblems { get; set; }
        public byte[] RowVersion { get; set; }
    }
}
