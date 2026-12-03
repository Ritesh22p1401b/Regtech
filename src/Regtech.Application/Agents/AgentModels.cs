using System;
using System.Collections.Generic;
using Regtech.Domain.Agents;
using Regtech.Domain.Ai;

namespace Regtech.Application.Agents
{
    public sealed class AgentToolView
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsWrite { get; set; }
        public bool IsAvailable { get; set; }
        public int? AvailableFromPhase { get; set; }
    }

    public sealed class AgentCatalogueItem
    {
        public AgentKind Kind { get; set; }
        public string Key { get; set; }
        public string Name { get; set; }
        public string Mission { get; set; }
        public string Limitation { get; set; }
        public string PromptVersion { get; set; }
        public IReadOnlyList<AgentToolView> Tools { get; set; }
    }

    /// <summary>A model profile an agent run can use: enabled, structured output, allowed to receive Confidential data.</summary>
    public sealed class AgentProfileOption
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public AiProviderKind ProviderKind { get; set; }
        public string ModelId { get; set; }
        public bool IsDefault { get; set; }
        public bool AllowsRestricted { get; set; }
    }

    public sealed class StartAgentRunInput
    {
        public Guid EngagementId { get; set; }
        public AgentKind Agent { get; set; }
        public string Task { get; set; }
        /// <summary>Null uses the default Chat profile.</summary>
        public Guid? ProfileId { get; set; }
    }

    public sealed class AgentRunSummary
    {
        public Guid Id { get; set; }
        public Guid? ParentRunId { get; set; }
        public AgentKind Agent { get; set; }
        public string AgentName { get; set; }
        public string TaskExcerpt { get; set; }
        public AgentRunStatus Status { get; set; }
        public string StatusReason { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime? CompletedUtc { get; set; }
        public string InitiatedByName { get; set; }
        public int StepCount { get; set; }
        public int StepBudget { get; set; }
        public int PendingApprovals { get; set; }
        public bool InjectionSuspected { get; set; }
    }

    public sealed class AgentStepView
    {
        public int Sequence { get; set; }
        public AgentStepKind Kind { get; set; }
        public string ToolName { get; set; }
        public AgentStepOutcome Outcome { get; set; }
        public string Reason { get; set; }
        public string ArgumentsJson { get; set; }
        public string ResultText { get; set; }
        public bool InjectionSuspected { get; set; }
        public Guid? ExecutionLogId { get; set; }
        public Guid? ChildRunId { get; set; }
        public Guid? ApprovalId { get; set; }
        public DateTime CreatedUtc { get; set; }
    }

    public sealed class AgentCitationView
    {
        public Guid ClauseId { get; set; }
        public string CitationText { get; set; }
    }

    public sealed class AgentApprovalView
    {
        public Guid Id { get; set; }
        public Guid RunId { get; set; }
        public string AgentName { get; set; }
        public AgentApprovalKind Kind { get; set; }
        public AgentApprovalStatus Status { get; set; }
        public string Summary { get; set; }
        public string PayloadJson { get; set; }
        public bool InjectionSuspected { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string DecidedByName { get; set; }
        public DateTime? DecidedUtc { get; set; }
        public string DecisionNote { get; set; }
        public Guid? CreatedEntityId { get; set; }
        /// <summary>The draft is retained on the approval because its module does not exist yet (programmes Phase 7, findings Phase 10).</summary>
        public string RetainedNote { get; set; }
        public bool CanDecide { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class AgentWorkspace
    {
        public Guid EngagementId { get; set; }
        public Guid OrganisationId { get; set; }
        public string EngagementReference { get; set; }
        public string EngagementTitle { get; set; }
        public bool CanStart { get; set; }
        public string CannotStartReason { get; set; }
        public IReadOnlyList<AgentCatalogueItem> Agents { get; set; }
        public IReadOnlyList<AgentProfileOption> Profiles { get; set; }
        public IReadOnlyList<AgentRunSummary> Runs { get; set; }
        public IReadOnlyList<AgentApprovalView> PendingApprovals { get; set; }
    }

    public sealed class AgentRunDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public Guid? ParentRunId { get; set; }
        public AgentKind Agent { get; set; }
        public string AgentName { get; set; }
        public string Task { get; set; }
        public AgentRunStatus Status { get; set; }
        public string StatusReason { get; set; }
        public string InitiatedByName { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime? CompletedUtc { get; set; }
        public string ProfileName { get; set; }
        public AiProviderKind ProviderKind { get; set; }
        public string ModelId { get; set; }
        public string PromptVersion { get; set; }
        public string PromptSha256 { get; set; }
        public int StepCount { get; set; }
        public int StepBudget { get; set; }
        public AiDataClassifications HighestClassification { get; set; }
        public string FinalSummary { get; set; }
        public int RejectedCitationCount { get; set; }
        public bool InjectionSuspected { get; set; }
        public bool CanContinue { get; set; }
        public bool CanCancel { get; set; }
        public byte[] RowVersion { get; set; }
        public IReadOnlyList<AgentStepView> Steps { get; set; }
        public IReadOnlyList<AgentCitationView> Citations { get; set; }
        public IReadOnlyList<AgentApprovalView> Approvals { get; set; }
        public IReadOnlyList<AgentRunSummary> Children { get; set; }
    }
}
