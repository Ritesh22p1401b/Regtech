using System;

namespace Regtech.Domain.Auditing
{
    /// <summary>
    /// Append-only, hash-chained record of a security-relevant or business action.
    /// <see cref="Details"/> holds identifiers and changed field names, never secrets or document content.
    /// </summary>
    public class AuditEvent
    {
        public const int ActionMaxLength = 100;
        public const int EntityTypeMaxLength = 100;
        public const int EntityIdMaxLength = 128;
        public const int DetailsMaxLength = 4000;
        public const int HashLength = 64;

        public long Id { get; set; }
        public DateTime OccurredUtc { get; set; }
        public Guid? OrganisationId { get; set; }
        public string ActorUserId { get; set; }
        public string Action { get; set; }
        public string EntityType { get; set; }
        public string EntityId { get; set; }
        public string Details { get; set; }
        public string PreviousHash { get; set; }
        public string Hash { get; set; }
    }

    public static class AuditActions
    {
        public const string OrganisationCreated = "OrganisationCreated";
        public const string UserCreated = "UserCreated";
        public const string MemberAdded = "MemberAdded";
        public const string MemberRolesChanged = "MemberRolesChanged";
        public const string MemberDeactivated = "MemberDeactivated";
        public const string RegulatedEntityCreated = "RegulatedEntityCreated";
        public const string RegulatedEntityUpdated = "RegulatedEntityUpdated";
        public const string BusinessUnitCreated = "BusinessUnitCreated";
        public const string EngagementCreated = "EngagementCreated";
        public const string EngagementUpdated = "EngagementUpdated";
        public const string EngagementScopeChanged = "EngagementScopeChanged";
        public const string TeamMemberAdded = "TeamMemberAdded";
        public const string TeamMemberRemoved = "TeamMemberRemoved";
        public const string EngagementStatusChanged = "EngagementStatusChanged";
        public const string AccessDenied = "AccessDenied";
        public const string SignInSucceeded = "SignInSucceeded";
        public const string SignInFailed = "SignInFailed";
        public const string SignedOut = "SignedOut";
        public const string PasswordChanged = "PasswordChanged";
        public const string PlatformAdministratorCreated = "PlatformAdministratorCreated";

        // Regulatory library (Phase 3)
        public const string LibraryRoleGranted = "LibraryRoleGranted";
        public const string LibraryRoleRevoked = "LibraryRoleRevoked";
        public const string RegulatoryDocumentCreated = "RegulatoryDocumentCreated";
        public const string RegulatoryDocumentUpdated = "RegulatoryDocumentUpdated";
        public const string RegulatoryDocumentRepealRecorded = "RegulatoryDocumentRepealRecorded";
        public const string DocumentVersionCreated = "DocumentVersionCreated";
        public const string DocumentVersionUpdated = "DocumentVersionUpdated";
        public const string DocumentVersionScopeChanged = "DocumentVersionScopeChanged";
        public const string DocumentVersionFileUploaded = "DocumentVersionFileUploaded";
        public const string DocumentVersionPublished = "DocumentVersionPublished";
        public const string ClausesSegmented = "ClausesSegmented";
        public const string ClauseCreated = "ClauseCreated";
        public const string ClauseUpdated = "ClauseUpdated";
        public const string ClauseVerified = "ClauseVerified";
        public const string ObligationProposed = "ObligationProposed";
        public const string ObligationUpdated = "ObligationUpdated";
        public const string ObligationApproved = "ObligationApproved";
        public const string ObligationRejected = "ObligationRejected";
        public const string StarterCatalogueImported = "StarterCatalogueImported";

        // Evidence workspace (Phase 4)
        public const string ChecklistTemplateCreated = "ChecklistTemplateCreated";
        public const string ChecklistTemplateUpdated = "ChecklistTemplateUpdated";
        public const string ChecklistTemplateApplied = "ChecklistTemplateApplied";
        public const string EvidenceRequestCreated = "EvidenceRequestCreated";
        public const string EvidenceRequestUpdated = "EvidenceRequestUpdated";
        public const string EvidenceRequestStatusChanged = "EvidenceRequestStatusChanged";
        public const string EvidenceFileUploaded = "EvidenceFileUploaded";
        public const string EvidenceUploadRejected = "EvidenceUploadRejected";
        public const string EvidenceFileProcessed = "EvidenceFileProcessed";
        public const string EvidenceFileQuarantined = "EvidenceFileQuarantined";
        public const string EvidenceFileReviewed = "EvidenceFileReviewed";
        public const string EvidenceFileDownloaded = "EvidenceFileDownloaded";
        public const string EvidenceIntegrityFailure = "EvidenceIntegrityFailure";

        // AI provider gateway (Phase 5). Details hold identifiers and settings, never secret values or prompts.
        public const string AiConnectionCreated = "AiConnectionCreated";
        public const string AiConnectionUpdated = "AiConnectionUpdated";
        public const string AiSecretSet = "AiSecretSet";
        public const string AiSecretCleared = "AiSecretCleared";
        public const string AiConnectionHealthChecked = "AiConnectionHealthChecked";
        public const string AiProfileCreated = "AiProfileCreated";
        public const string AiProfileUpdated = "AiProfileUpdated";
        public const string AiProfileTested = "AiProfileTested";

        // Agent workflows (Phase 6). Details hold identifiers and statuses, never document text or prompts.
        public const string AgentRunStarted = "AgentRunStarted";
        public const string AgentRunCompleted = "AgentRunCompleted";
        public const string AgentRunFailed = "AgentRunFailed";
        public const string AgentRunCancelled = "AgentRunCancelled";
        public const string AgentApprovalRequested = "AgentApprovalRequested";
        public const string AgentApprovalApproved = "AgentApprovalApproved";
        public const string AgentApprovalRejected = "AgentApprovalRejected";

        // RBIA risk and planning (Phase 7).
        public const string UniverseItemCreated = "UniverseItemCreated";
        public const string UniverseItemUpdated = "UniverseItemUpdated";
        public const string RiskEntryCreated = "RiskEntryCreated";
        public const string RiskEntryUpdated = "RiskEntryUpdated";
        public const string RiskManagementRatingSet = "RiskManagementRatingSet";
        public const string ControlCreated = "ControlCreated";
        public const string ControlUpdated = "ControlUpdated";
        public const string ControlApproved = "ControlApproved";
        public const string ControlRetired = "ControlRetired";
        public const string PriorFindingRecorded = "PriorFindingRecorded";
        public const string CoverageRecorded = "CoverageRecorded";
        public const string MethodologyCreated = "MethodologyCreated";
        public const string MethodologyUpdated = "MethodologyUpdated";
        public const string MethodologySubmitted = "MethodologySubmitted";
        public const string MethodologyApproved = "MethodologyApproved";
        public const string MethodologyReturned = "MethodologyReturned";
        public const string AssessmentCreated = "AssessmentCreated";
        public const string AssessmentUpdated = "AssessmentUpdated";
        public const string AssessmentSubmitted = "AssessmentSubmitted";
        public const string AssessmentApproved = "AssessmentApproved";
        public const string AssessmentReturned = "AssessmentReturned";
        public const string RiskOverrideProposed = "RiskOverrideProposed";
        public const string RiskOverrideApproved = "RiskOverrideApproved";
        public const string RiskOverrideRejected = "RiskOverrideRejected";
        public const string AuditPlanCreated = "AuditPlanCreated";
        public const string AuditPlanGenerated = "AuditPlanGenerated";
        public const string AuditPlanItemChanged = "AuditPlanItemChanged";
        public const string AuditPlanSubmitted = "AuditPlanSubmitted";
        public const string AuditPlanPublished = "AuditPlanPublished";
        public const string AuditPlanReturned = "AuditPlanReturned";
        public const string ProgrammeCreated = "ProgrammeCreated";
        public const string ProgrammeUpdated = "ProgrammeUpdated";
        public const string ProgrammeApproved = "ProgrammeApproved";

        // Phase 8: procedures, workpapers, concurrent-auditor register
        public const string ProcedureCreated = "ProcedureCreated";
        public const string ProcedureUpdated = "ProcedureUpdated";
        public const string ProcedureApproved = "ProcedureApproved";
        public const string ProcedureRetired = "ProcedureRetired";
        public const string ProcedureStarterAdded = "ProcedureStarterAdded";
        public const string WorkpaperCreated = "WorkpaperCreated";
        public const string WorkpaperUpdated = "WorkpaperUpdated";
        public const string WorkpaperSampleDrawn = "WorkpaperSampleDrawn";
        public const string WorkpaperResultRecorded = "WorkpaperResultRecorded";
        public const string WorkpaperExceptionRecorded = "WorkpaperExceptionRecorded";
        public const string WorkpaperExceptionDisposed = "WorkpaperExceptionDisposed";
        public const string WorkpaperEvidenceLinked = "WorkpaperEvidenceLinked";
        public const string WorkpaperPhysicalVerificationRecorded = "WorkpaperPhysicalVerificationRecorded";
        public const string WorkpaperAiDraftStored = "WorkpaperAiDraftStored";
        public const string WorkpaperAiDraftAdopted = "WorkpaperAiDraftAdopted";
        public const string WorkpaperSubmitted = "WorkpaperSubmitted";
        public const string WorkpaperReturned = "WorkpaperReturned";
        public const string WorkpaperReviewed = "WorkpaperReviewed";
        public const string ReviewNoteRaised = "ReviewNoteRaised";
        public const string ReviewNoteResponded = "ReviewNoteResponded";
        public const string ReviewNoteCleared = "ReviewNoteCleared";
        public const string ConcurrentAuditPolicyRecorded = "ConcurrentAuditPolicyRecorded";
        public const string ConcurrentAuditorSaved = "ConcurrentAuditorSaved";
        public const string AuditorAssignmentAdded = "AuditorAssignmentAdded";
        public const string AuditorAssignmentRemoved = "AuditorAssignmentRemoved";

        // Phase 9: transaction imports, analytics and sampling
        public const string AnalyticsImportCreated = "AnalyticsImportCreated";
        public const string AnalyticsImportConfigured = "AnalyticsImportConfigured";
        public const string AnalyticsImportValidated = "AnalyticsImportValidated";
        public const string AnalyticsControlTotalsRecorded = "AnalyticsControlTotalsRecorded";
        public const string AnalyticsImportAccepted = "AnalyticsImportAccepted";
        public const string AnalyticsImportWithdrawn = "AnalyticsImportWithdrawn";
        public const string AnalyticsParametersRecorded = "AnalyticsParametersRecorded";
        public const string AnalyticsRuleRun = "AnalyticsRuleRun";
        public const string AnalyticsExceptionDisposed = "AnalyticsExceptionDisposed";
        public const string AnalyticsSampleDrawn = "AnalyticsSampleDrawn";
        public const string AnalyticsTriageComputed = "AnalyticsTriageComputed";

        // Phase 10: findings, remediation and reports
        public const string FindingCreated = "FindingCreated";
        public const string FindingUpdated = "FindingUpdated";
        public const string FindingAiConfirmed = "FindingAiConfirmed";
        public const string FindingSubmitted = "FindingSubmitted";
        public const string FindingReturned = "FindingReturned";
        public const string FindingApproved = "FindingApproved";
        public const string FindingEscalationRecorded = "FindingEscalationRecorded";
        public const string FindingIssued = "FindingIssued";
        public const string FindingResponseRecorded = "FindingResponseRecorded";
        public const string FindingClosed = "FindingClosed";
        public const string FindingWithdrawn = "FindingWithdrawn";
        public const string FindingReviewNote = "FindingReviewNote";
        public const string RemediationActionChanged = "RemediationActionChanged";
        public const string RemediationActionClosed = "RemediationActionClosed";
        public const string ReportDraftChanged = "ReportDraftChanged";
        public const string ReportGenerated = "ReportGenerated";
        public const string ReportSigned = "ReportSigned";

        // Phase 12: multi-factor authentication and security operations
        public const string MfaEnrolmentStarted = "MfaEnrolmentStarted";
        public const string MfaEnabled = "MfaEnabled";
        public const string MfaDisabled = "MfaDisabled";
        public const string MfaReset = "MfaReset";
        public const string MfaFailed = "MfaFailed";
        public const string RecoveryCodeUsed = "RecoveryCodeUsed";
        public const string AuditChainVerified = "AuditChainVerified";
    }
}
