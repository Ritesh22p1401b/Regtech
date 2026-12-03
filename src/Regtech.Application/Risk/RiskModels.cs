using System;
using System.Collections.Generic;
using Regtech.Domain.Entities;
using Regtech.Domain.Risk;

namespace Regtech.Application.Risk
{
    /// <summary>What the current user may do on one entity's risk pages (advisory for the UI; the service re-checks).</summary>
    public sealed class RiskPermissions
    {
        public bool CanPrepare { get; set; }
        public bool CanApprove { get; set; }
        public bool CanPublish { get; set; }
        public bool CanDraftMethodology { get; set; }
        public bool IsRiskManager { get; set; }
    }

    public sealed class RiskEntityOption
    {
        public Guid EntityId { get; set; }
        public string OrganisationName { get; set; }
        public string EntityName { get; set; }
        public EntityCategory Category { get; set; }
    }

    public sealed class RiskEntityHeader
    {
        public Guid EntityId { get; set; }
        public Guid OrganisationId { get; set; }
        public string EntityName { get; set; }
        public EntityCategory Category { get; set; }
        public bool RbiBasisApplies { get; set; }
        public string ApplicabilityNote { get; set; }
        public RiskPermissions Permissions { get; set; }
    }

    public sealed class UniverseRow
    {
        public Guid Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public UniverseItemKind Kind { get; set; }
        public string BusinessUnitName { get; set; }
        public string RiskOwner { get; set; }
        public bool IsActive { get; set; }
        public Guid? AssessmentId { get; set; }
        public OverallRating? Rating { get; set; }
        public string CellLabel { get; set; }
        public RiskTrend? Trend { get; set; }
        public bool Escalated { get; set; }
        public bool FullTesting { get; set; }
        public bool OverrideApplied { get; set; }
        public DateTime? AssessedOn { get; set; }
        public bool IsStale { get; set; }
        public DateTime? LastAudited { get; set; }
        public int? FrequencyMonths { get; set; }
        public DateTime? DueDate { get; set; }
        public bool IsOverdue { get; set; }
        public int OpenPriorFindings { get; set; }
        public bool HasOpenAssessment { get; set; }
    }

    public sealed class HeatCell
    {
        public RiskLevel Inherent { get; set; }
        public RiskLevel Control { get; set; }
        public string Label { get; set; }
        public OverallRating Rating { get; set; }
        public int Count { get; set; }
    }

    public sealed class PendingRiskItem
    {
        public string Kind { get; set; }
        public string Title { get; set; }
        public string Url { get; set; }
        public string By { get; set; }
        public DateTime? Since { get; set; }
    }

    public sealed class MethodologySummary
    {
        public Guid Id { get; set; }
        public int VersionNumber { get; set; }
        public string Name { get; set; }
        public MethodologyBasis Basis { get; set; }
        public MethodologyStatus Status { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string BoardApprovalReference { get; set; }
    }

    public sealed class PlanSummary
    {
        public Guid Id { get; set; }
        public string Title { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public PlanStatus Status { get; set; }
        public int IncludedItems { get; set; }
    }

    public sealed class RiskDashboard
    {
        public RiskEntityHeader Header { get; set; }
        public MethodologySummary CurrentMethodology { get; set; }
        public IReadOnlyList<MethodologySummary> Methodologies { get; set; }
        public int UniverseCount { get; set; }
        public int AssessedCount { get; set; }
        public int StaleCount { get; set; }
        public IReadOnlyList<UniverseRow> Unassessed { get; set; }
        public IReadOnlyList<UniverseRow> Overdue { get; set; }
        public IReadOnlyList<UniverseRow> Escalated { get; set; }
        public IReadOnlyDictionary<OverallRating, int> ByRating { get; set; }
        public IReadOnlyList<HeatCell> Heat { get; set; }
        public IReadOnlyList<PendingRiskItem> Pending { get; set; }
        public IReadOnlyList<PlanSummary> Plans { get; set; }
        public int ApprovedControls { get; set; }
        public int DraftControls { get; set; }
    }

    public sealed class UniverseView
    {
        public RiskEntityHeader Header { get; set; }
        public IReadOnlyList<UniverseRow> Items { get; set; }
        public IReadOnlyList<UnitOption> Units { get; set; }
        public int UnitsNotInUniverse { get; set; }
    }

    public sealed class UnitOption
    {
        public Guid Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public BusinessUnitType UnitType { get; set; }
    }

    public sealed class UniverseItemInput
    {
        public UniverseItemKind Kind { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public string RiskOwner { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class RiskEntryInput
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string RiskOwner { get; set; }
    }

    public sealed class RiskEntryView
    {
        public Guid Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string RiskOwner { get; set; }
        public RiskLevel? RmRating { get; set; }
        public string RmNote { get; set; }
        public DateTime? RmRatedUtc { get; set; }
        public string RmRatedBy { get; set; }
        public IReadOnlyList<ControlSummary> Controls { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class ControlSummary
    {
        public Guid Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public ControlStatus Status { get; set; }
    }

    public sealed class ControlInput
    {
        public string Code { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public ControlType ControlType { get; set; }
        public ControlNature Nature { get; set; }
        public string Frequency { get; set; }
        public string Owner { get; set; }
        public string SourceReference { get; set; }
    }

    public sealed class ControlView
    {
        public Guid Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public ControlType ControlType { get; set; }
        public ControlNature Nature { get; set; }
        public string Frequency { get; set; }
        public string Owner { get; set; }
        public string SourceReference { get; set; }
        public ControlStatus Status { get; set; }
        public string CreatedBy { get; set; }
        public string ApprovedBy { get; set; }
        public int LinkedRisks { get; set; }
        public bool CanApprove { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class ControlLibraryView
    {
        public RiskEntityHeader Header { get; set; }
        public IReadOnlyList<ControlView> Controls { get; set; }
    }

    public sealed class PriorFindingInput
    {
        public string Reference { get; set; }
        public string Title { get; set; }
        public FindingRating Rating { get; set; }
        public DateTime? ReportedOn { get; set; }
        public PriorFindingStatus Status { get; set; } = PriorFindingStatus.Open;
        public DateTime? ClosedOn { get; set; }
        public string Source { get; set; }
    }

    public sealed class PriorFindingView
    {
        public Guid Id { get; set; }
        public string Reference { get; set; }
        public string Title { get; set; }
        public FindingRating Rating { get; set; }
        public DateTime ReportedOn { get; set; }
        public PriorFindingStatus Status { get; set; }
        public DateTime? ClosedOn { get; set; }
        public string Source { get; set; }
    }

    public sealed class CoverageInput
    {
        public Guid? EngagementId { get; set; }
        public DateTime? PeriodFrom { get; set; }
        public DateTime? PeriodTo { get; set; }
        public DateTime? CompletedOn { get; set; }
        public string Note { get; set; }
    }

    public sealed class CoverageView
    {
        public Guid Id { get; set; }
        public Guid? EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public DateTime PeriodFrom { get; set; }
        public DateTime PeriodTo { get; set; }
        public DateTime CompletedOn { get; set; }
        public string Note { get; set; }
    }

    public sealed class AssessmentSummary
    {
        public Guid Id { get; set; }
        public AssessmentStatus Status { get; set; }
        public DateTime AsOfDate { get; set; }
        public int MethodologyVersion { get; set; }
        public OverallRating? CalculatedRating { get; set; }
        public OverallRating? EffectiveRating { get; set; }
        public string CellLabel { get; set; }
        public OverrideStatus OverrideStatus { get; set; }
        public string PreparedBy { get; set; }
        public string ApprovedBy { get; set; }
    }

    public sealed class EngagementOption
    {
        public Guid Id { get; set; }
        public string Reference { get; set; }
        public string Title { get; set; }
    }

    public sealed class UniverseItemDetail
    {
        public RiskEntityHeader Header { get; set; }
        public Guid Id { get; set; }
        public UniverseItemKind Kind { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public string RiskOwner { get; set; }
        public bool IsActive { get; set; }
        public byte[] RowVersion { get; set; }
        public UniverseRow Status { get; set; }
        public IReadOnlyList<RiskEntryView> Risks { get; set; }
        public IReadOnlyList<PriorFindingView> PriorFindings { get; set; }
        public IReadOnlyList<CoverageView> Coverage { get; set; }
        public IReadOnlyList<AssessmentSummary> Assessments { get; set; }
        public IReadOnlyList<ControlSummary> LinkableControls { get; set; }
        public IReadOnlyList<EngagementOption> Engagements { get; set; }
        public IReadOnlyList<UnitOption> Units { get; set; }
        public bool CanStartAssessment { get; set; }
        public string CannotStartReason { get; set; }
    }

    public sealed class MethodologySettingsInput
    {
        public string Name { get; set; }
        public string SourceReference { get; set; }
        public DateTime? SourceEffectiveFrom { get; set; }
        public decimal? InherentLowMax { get; set; }
        public decimal? InherentMediumMax { get; set; }
        public decimal? ControlLowMax { get; set; }
        public decimal? ControlMediumMax { get; set; }
        public int DesignWeight { get; set; }
        public int OperatingWeight { get; set; }
        public int UntestedOperatingScore { get; set; }
        public int? MaxIntervalMonths { get; set; }
        public int? FrequencyLowMonths { get; set; }
        public int? FrequencyMediumMonths { get; set; }
        public int? FrequencyHighMonths { get; set; }
        public int? FrequencyVeryHighMonths { get; set; }
        public int? FrequencyExtremelyHighMonths { get; set; }
    }

    public sealed class FactorInput
    {
        public string Name { get; set; }
        public string Guidance { get; set; }
        public int Weight { get; set; } = 1;
        public string SourceReference { get; set; }
    }

    public sealed class CellInput
    {
        public RiskLevel Inherent { get; set; }
        public RiskLevel Control { get; set; }
        public string Label { get; set; }
        public OverallRating Rating { get; set; }
        public bool FullTesting { get; set; }
        public bool EscalateOnIncreasingTrend { get; set; }
        public bool SurpriseTesting { get; set; }
    }

    public sealed class FactorView
    {
        public Guid Id { get; set; }
        public int Sequence { get; set; }
        public string Name { get; set; }
        public string Guidance { get; set; }
        public int Weight { get; set; }
        public string SourceReference { get; set; }
    }

    public sealed class CellView
    {
        public RiskLevel Inherent { get; set; }
        public RiskLevel Control { get; set; }
        public string Label { get; set; }
        public OverallRating Rating { get; set; }
        public string Explanation { get; set; }
        public bool FullTesting { get; set; }
        public bool EscalateOnIncreasingTrend { get; set; }
        public bool SurpriseTesting { get; set; }
    }

    public sealed class MethodologyDetail
    {
        public RiskEntityHeader Header { get; set; }
        public Guid Id { get; set; }
        public int VersionNumber { get; set; }
        public string Name { get; set; }
        public MethodologyBasis Basis { get; set; }
        public MethodologyStatus Status { get; set; }
        public string SourceReference { get; set; }
        public DateTime? SourceEffectiveFrom { get; set; }
        public MethodologySettingsInput Settings { get; set; }
        public IReadOnlyList<FactorView> Factors { get; set; }
        public IReadOnlyList<CellView> Cells { get; set; }
        public IReadOnlyList<string> Problems { get; set; }
        public string MethodologySha256 { get; set; }
        public string BoardApprovalReference { get; set; }
        public DateTime? BoardApprovalDate { get; set; }
        public string DecisionNote { get; set; }
        public string CreatedBy { get; set; }
        public string SubmittedBy { get; set; }
        public string ApprovedBy { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public bool CanEdit { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanDecide { get; set; }
        public bool CanCopy { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class FactorScoreInput
    {
        public int? Score { get; set; }
        public string Note { get; set; }
    }

    public sealed class AssessmentInput
    {
        public DateTime? AsOfDate { get; set; }
        public RiskTrend Trend { get; set; } = RiskTrend.Stable;
        public int? DesignScore { get; set; }
        public int? OperatingScore { get; set; }
        public string Rationale { get; set; }
        public IDictionary<Guid, FactorScoreInput> Scores { get; set; } = new Dictionary<Guid, FactorScoreInput>();
    }

    public sealed class FactorScoreView
    {
        public Guid FactorId { get; set; }
        public string Name { get; set; }
        public string Guidance { get; set; }
        public int Weight { get; set; }
        public string SourceReference { get; set; }
        public int? Score { get; set; }
        public string Note { get; set; }
    }

    public sealed class AssessmentDetail
    {
        public RiskEntityHeader Header { get; set; }
        public Guid Id { get; set; }
        public Guid UniverseItemId { get; set; }
        public string ItemCode { get; set; }
        public string ItemName { get; set; }
        public Guid MethodologyId { get; set; }
        public int MethodologyVersion { get; set; }
        public string MethodologyName { get; set; }
        public AssessmentStatus Status { get; set; }
        public DateTime AsOfDate { get; set; }
        public RiskTrend Trend { get; set; }
        public int? DesignScore { get; set; }
        public int? OperatingScore { get; set; }
        public string Rationale { get; set; }
        public IReadOnlyList<FactorScoreView> Scores { get; set; }
        public string EngineVersion { get; set; }
        public string MethodologySha256 { get; set; }
        public string InputsSha256 { get; set; }
        public decimal? InherentScore { get; set; }
        public RiskLevel? InherentLevel { get; set; }
        public decimal? ControlScore { get; set; }
        public RiskLevel? ControlLevel { get; set; }
        public string CellLabel { get; set; }
        public OverallRating? CalculatedRating { get; set; }
        public OverallRating? EffectiveRating { get; set; }
        public bool Escalated { get; set; }
        public bool FullTesting { get; set; }
        public IReadOnlyList<string> Explanation { get; set; }
        public OverallRating? OverrideRating { get; set; }
        public string OverrideReason { get; set; }
        public OverrideStatus OverrideStatus { get; set; }
        public string OverrideProposedBy { get; set; }
        public string OverrideDecidedBy { get; set; }
        public string OverrideDecisionNote { get; set; }
        public string ReturnNote { get; set; }
        public string PreparedBy { get; set; }
        public string SubmittedBy { get; set; }
        public string ApprovedBy { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public bool IsComplete { get; set; }
        public bool CanEdit { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanDecide { get; set; }
        public bool CanProposeOverride { get; set; }
        public bool CanDecideOverride { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class PlanInput
    {
        public string Title { get; set; }
        public DateTime? PeriodStart { get; set; }
        public DateTime? PeriodEnd { get; set; }
    }

    public sealed class PlanItemView
    {
        public Guid Id { get; set; }
        public Guid UniverseItemId { get; set; }
        public string ItemCode { get; set; }
        public string ItemName { get; set; }
        public OverallRating? Rating { get; set; }
        public string CellLabel { get; set; }
        public DateTime? DueDate { get; set; }
        public int Quarter { get; set; }
        public bool Included { get; set; }
        public string Rationale { get; set; }
        public string ChangeNote { get; set; }
    }

    public sealed class PlanDetail
    {
        public RiskEntityHeader Header { get; set; }
        public Guid Id { get; set; }
        public string Title { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public PlanStatus Status { get; set; }
        public int? MethodologyVersion { get; set; }
        public DateTime? GeneratedUtc { get; set; }
        public IReadOnlyList<PlanItemView> Items { get; set; }
        public IReadOnlyList<string> Gaps { get; set; }
        public string BoardApprovalReference { get; set; }
        public DateTime? BoardApprovalDate { get; set; }
        public string DecisionNote { get; set; }
        public string CreatedBy { get; set; }
        public string SubmittedBy { get; set; }
        public string PublishedBy { get; set; }
        public DateTime? PublishedUtc { get; set; }
        public bool CanEdit { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanPublish { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class ProgrammeStepInput
    {
        public string Area { get; set; }
        public string Procedure { get; set; }
        public string ExpectedEvidence { get; set; }
        public Guid? UniverseItemId { get; set; }
        public Guid? RiskEntryId { get; set; }
        public Guid? ControlId { get; set; }
        public IReadOnlyList<Guid> ClauseIds { get; set; } = new Guid[0];
    }

    public sealed class ProgrammeStepView
    {
        public Guid Id { get; set; }
        public int Sequence { get; set; }
        public string Area { get; set; }
        public string Procedure { get; set; }
        public string ExpectedEvidence { get; set; }
        public string UniverseItem { get; set; }
        public string Risk { get; set; }
        public string Control { get; set; }
        public IReadOnlyList<string> Citations { get; set; }
    }

    public sealed class ProgrammeView
    {
        public Guid Id { get; set; }
        public string Title { get; set; }
        public string Objectives { get; set; }
        public ProgrammeStatus Status { get; set; }
        public bool FromAgent { get; set; }
        public string CreatedBy { get; set; }
        public string ApprovedBy { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public IReadOnlyList<ProgrammeStepView> Steps { get; set; }
        public bool CanEdit { get; set; }
        public bool CanApprove { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class ProgrammeOption
    {
        public Guid Id { get; set; }
        public string Text { get; set; }
    }

    public sealed class ProgrammeWorkspace
    {
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public string EngagementTitle { get; set; }
        public IReadOnlyList<ProgrammeView> Programmes { get; set; }
        public bool CanCreate { get; set; }
        public IReadOnlyList<ProgrammeOption> UniverseItems { get; set; }
        public IReadOnlyList<ProgrammeOption> Risks { get; set; }
        public IReadOnlyList<ProgrammeOption> Controls { get; set; }
    }
}
