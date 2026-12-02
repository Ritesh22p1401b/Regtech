using System;
using System.Collections.Generic;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Workpapers;

namespace Regtech.Application.Workpapers
{
    public sealed class WorkOption
    {
        public Guid Id { get; set; }
        public string Text { get; set; }
    }

    // ---------------------------------------------------------------- procedures

    public sealed class ProcedureInput
    {
        public string Code { get; set; }
        public string Area { get; set; }
        public string Title { get; set; }
        public string Objective { get; set; }
        public string Criterion { get; set; }
        public string RequiredEvidence { get; set; }
        public string Population { get; set; }
        public SamplingMethod SamplingMethod { get; set; } = SamplingMethod.Random;
        public string TestSteps { get; set; }
        public string ExpectedResult { get; set; }
        public string ExceptionConditions { get; set; }
        public string Limitations { get; set; }
        public string SourceNote { get; set; }
        public IList<Guid> ClauseIds { get; set; } = new List<Guid>();
        public IList<AuditType> AuditTypes { get; set; } = new List<AuditType>();
        public IList<EntityCategory> EntityCategories { get; set; } = new List<EntityCategory>();
        public bool RequiresPhysicalVerification { get; set; }
        public decimal ValueTolerance { get; set; }
    }

    public sealed class ProcedureSummary
    {
        public Guid Id { get; set; }
        public string Code { get; set; }
        public int Version { get; set; }
        public string Area { get; set; }
        public string Title { get; set; }
        public ProcedureStatus Status { get; set; }
        public bool FromStarter { get; set; }
        public bool RequiresPhysicalVerification { get; set; }
        public string AuditTypes { get; set; }
        public string EntityCategories { get; set; }
        public bool Complete { get; set; }
    }

    public sealed class ProcedureLibrary
    {
        public Guid OrganisationId { get; set; }
        public string OrganisationName { get; set; }
        public bool CanDraft { get; set; }
        public bool CanApprove { get; set; }
        public IList<ProcedureSummary> Procedures { get; set; } = new List<ProcedureSummary>();
    }

    public sealed class ProcedureDetail
    {
        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public int Version { get; set; }
        public ProcedureStatus Status { get; set; }
        public bool FromStarter { get; set; }
        public ProcedureInput Values { get; set; }
        public IList<string> Citations { get; set; } = new List<string>();
        public IList<string> MissingForApproval { get; set; } = new List<string>();
        public string CreatedBy { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string ApprovedBy { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public bool CanEdit { get; set; }
        public bool CanApprove { get; set; }
        public bool CanRetire { get; set; }
        public bool CanNewVersion { get; set; }
        public IList<ProcedureSummary> Versions { get; set; } = new List<ProcedureSummary>();
        public byte[] RowVersion { get; set; }
    }

    // ---------------------------------------------------------------- workpapers

    public sealed class WorkpaperCreateInput
    {
        public Guid ProcedureId { get; set; }
        public Guid? ProgrammeStepId { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public string Title { get; set; }
    }

    public sealed class WorkpaperPopulationInput
    {
        public string PopulationDescription { get; set; }
        public string PopulationSource { get; set; }
        public int? PopulationSize { get; set; }
        public string CompletenessNote { get; set; }
        public SamplingMethod SamplingMethod { get; set; }
        public string SamplingRationale { get; set; }
    }

    public sealed class SampleResultInput
    {
        public string ItemReference { get; set; }
        public decimal? ExpectedAmount { get; set; }
        public decimal? ObservedAmount { get; set; }
        /// <summary>Ignored when both amounts are given: the comparison decides.</summary>
        public SampleResult Result { get; set; }
        public string Note { get; set; }
        public Guid? EvidenceFileId { get; set; }
    }

    public sealed class ExceptionInput
    {
        public Guid? SampleItemId { get; set; }
        public string Description { get; set; }
        public ExceptionSeverity Severity { get; set; } = ExceptionSeverity.Minor;
        public bool SuspectedIrregularity { get; set; }
    }

    public sealed class DispositionInput
    {
        public ExceptionDisposition Disposition { get; set; }
        public string Note { get; set; }
        public string Reference { get; set; }
        public DateTime? Date { get; set; }
    }

    public sealed class PhysicalVerificationInput
    {
        public DateTime PerformedOn { get; set; }
        public string Place { get; set; }
        public string Note { get; set; }
    }

    public sealed class WorkpaperSummary
    {
        public Guid Id { get; set; }
        public int Number { get; set; }
        public string Title { get; set; }
        public string Procedure { get; set; }
        public string Unit { get; set; }
        public WorkpaperStatus Status { get; set; }
        public WorkpaperOutcome Outcome { get; set; }
        public int Items { get; set; }
        public int Exceptions { get; set; }
        public int OpenExceptions { get; set; }
        public string PreparedBy { get; set; }
        public string ReviewedBy { get; set; }
    }

    public sealed class WorkpaperList
    {
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public string EngagementTitle { get; set; }
        public AuditType AuditType { get; set; }
        public EntityCategory Category { get; set; }
        public bool CanCreate { get; set; }
        public IList<WorkpaperSummary> Workpapers { get; set; } = new List<WorkpaperSummary>();
        /// <summary>Approved procedures applicable to this audit type and entity category.</summary>
        public IList<WorkOption> Procedures { get; set; } = new List<WorkOption>();
        public IList<WorkOption> ProgrammeSteps { get; set; } = new List<WorkOption>();
        public IList<WorkOption> Units { get; set; } = new List<WorkOption>();
    }

    public sealed class SampleItemView
    {
        public Guid Id { get; set; }
        public int Sequence { get; set; }
        public int? PopulationIndex { get; set; }
        public string ItemReference { get; set; }
        public decimal? ExpectedAmount { get; set; }
        public decimal? ObservedAmount { get; set; }
        public SampleResult Result { get; set; }
        public ResultSource? ResultSource { get; set; }
        public string Note { get; set; }
        public string EvidenceFile { get; set; }
        public string TestedBy { get; set; }
        public DateTime? TestedUtc { get; set; }
    }

    public sealed class ExceptionView
    {
        public Guid Id { get; set; }
        public int? SampleSequence { get; set; }
        public string Description { get; set; }
        public ExceptionSeverity Severity { get; set; }
        public bool SuspectedIrregularity { get; set; }
        public ExceptionDisposition Disposition { get; set; }
        public string DispositionNote { get; set; }
        public string DispositionReference { get; set; }
        public DateTime? DispositionDate { get; set; }
        public string DispositionBy { get; set; }
        public IList<string> Problems { get; set; } = new List<string>();
    }

    public sealed class ReviewNoteView
    {
        public Guid Id { get; set; }
        public string Text { get; set; }
        public ReviewNoteStatus Status { get; set; }
        public string RaisedBy { get; set; }
        public DateTime RaisedUtc { get; set; }
        public string Response { get; set; }
        public string RespondedBy { get; set; }
        public string ClearedBy { get; set; }
    }

    public sealed class WorkpaperDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public int Number { get; set; }
        public string Title { get; set; }
        public string Unit { get; set; }
        public string ProgrammeStep { get; set; }
        public WorkpaperStatus Status { get; set; }

        public ProcedureDetail Procedure { get; set; }
        /// <summary>The linked universe item's approved assessment requires 100 % testing (Phase 7).</summary>
        public bool FullTestingRequired { get; set; }
        public string FullTestingReason { get; set; }

        public WorkpaperPopulationInput Population { get; set; }
        public int? SampleSize { get; set; }
        public int? SampleSeed { get; set; }
        public string SamplingEngineVersion { get; set; }
        public DateTime? SampleDrawnUtc { get; set; }
        public string SampleDrawnBy { get; set; }
        public IList<SampleItemView> Items { get; set; } = new List<SampleItemView>();
        public IList<ExceptionView> Exceptions { get; set; } = new List<ExceptionView>();
        public IList<WorkOption> Evidence { get; set; } = new List<WorkOption>();
        public IList<WorkOption> AvailableEvidence { get; set; } = new List<WorkOption>();
        public IList<string> Citations { get; set; } = new List<string>();

        public string Narrative { get; set; }
        public bool NarrativeAdoptedFromAi { get; set; }
        public string AiDraftNarrative { get; set; }

        public bool PhysicalVerificationRequired { get; set; }
        public string PhysicalVerifiedBy { get; set; }
        public DateTime? PhysicalVerifiedOn { get; set; }
        public string PhysicalVerificationPlace { get; set; }
        public string PhysicalVerificationNote { get; set; }

        public Conclusion Conclusion { get; set; }
        public string StoredResultSha256 { get; set; }
        public IList<string> SubmissionProblems { get; set; } = new List<string>();
        public string ReturnNote { get; set; }
        public IList<ReviewNoteView> ReviewNotes { get; set; } = new List<ReviewNoteView>();

        public string PreparedBy { get; set; }
        public string SubmittedBy { get; set; }
        public DateTime? SubmittedUtc { get; set; }
        public string ReviewedBy { get; set; }
        public DateTime? ReviewedUtc { get; set; }

        public bool CanEdit { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanReview { get; set; }
        public bool CanSignOff { get; set; }
        public byte[] RowVersion { get; set; }
    }

    // ---------------------------------------------------------------- concurrent-auditor register

    public sealed class AuditorInput
    {
        public string Name { get; set; }
        public AuditorKind Kind { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public Guid? HomeBusinessUnitId { get; set; }
        public bool PartnerIsBankDirector { get; set; }
        public string Note { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class AssignmentInput
    {
        public Guid BusinessUnitId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string Note { get; set; }
    }

    public sealed class PolicyInput
    {
        public string PolicyReference { get; set; }
        public DateTime ApprovedOn { get; set; }
        public int TenureBreakMonths { get; set; }
        public string Note { get; set; }
    }

    public sealed class AssignmentView
    {
        public Guid Id { get; set; }
        public string Unit { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string Note { get; set; }
    }

    public sealed class AuditorView
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public AuditorKind Kind { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public string HomeUnit { get; set; }
        public bool PartnerIsBankDirector { get; set; }
        public string Note { get; set; }
        public bool IsActive { get; set; }
        public IList<AssignmentView> Assignments { get; set; } = new List<AssignmentView>();
        public IList<RuleResult> Results { get; set; } = new List<RuleResult>();
        public int Violations { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class AuditorRegister
    {
        public Guid EntityId { get; set; }
        public string EntityName { get; set; }
        public EntityCategory Category { get; set; }
        public bool RulesApply { get; set; }
        public string RulesSource { get; set; }
        public DateTime AsOf { get; set; }
        public PolicyInput Policy { get; set; }
        public string PolicyUpdatedBy { get; set; }
        public byte[] PolicyRowVersion { get; set; }
        public bool CanEdit { get; set; }
        public bool CanRecordPolicy { get; set; }
        public IList<AuditorView> Auditors { get; set; } = new List<AuditorView>();
        public IList<WorkOption> Units { get; set; } = new List<WorkOption>();
        public int Violations { get; set; }
    }
}
