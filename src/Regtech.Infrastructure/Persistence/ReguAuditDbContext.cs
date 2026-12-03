using System;
using System.Data.Entity;
using System.Data.Entity.ModelConfiguration.Conventions;
using Microsoft.AspNet.Identity.EntityFramework;
using Regtech.Domain.Agents;
using Regtech.Domain.Analytics;
using Regtech.Domain.Ai;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Regulatory;
using Regtech.Domain.Evidence;
using Regtech.Domain.Findings;
using Regtech.Domain.Risk;
using Regtech.Domain.Workpapers;
using Regtech.Infrastructure.Identity;

namespace Regtech.Infrastructure.Persistence
{
    /// <summary>
    /// Authoritative relational store for ReguAudit AI, including ASP.NET Identity tables.
    /// Schema changes are made only through explicit, source-controlled migrations: the database
    /// initializer is disabled so the application never creates or alters the schema on its own.
    /// </summary>
    public class ReguAuditDbContext : IdentityDbContext<ApplicationUser>
    {
        public const string ConnectionStringName = "ReguAudit";

        static ReguAuditDbContext()
        {
            Database.SetInitializer<ReguAuditDbContext>(null);
        }

        public ReguAuditDbContext()
            : this("name=" + ConnectionStringName)
        {
        }

        public ReguAuditDbContext(string nameOrConnectionString)
            : base(nameOrConnectionString, throwIfV1Schema: false)
        {
            // Explicit loading only: no lazy-loading surprises across tenant boundaries.
            Configuration.LazyLoadingEnabled = false;
            Configuration.ProxyCreationEnabled = false;
        }

        public DbSet<Organisation> Organisations { get; set; }
        public DbSet<OrganisationMember> OrganisationMembers { get; set; }
        public DbSet<RegulatedEntity> RegulatedEntities { get; set; }
        public DbSet<BusinessUnit> BusinessUnits { get; set; }
        public DbSet<Engagement> Engagements { get; set; }
        public DbSet<EngagementScopeUnit> EngagementScopeUnits { get; set; }
        public DbSet<EngagementTeamMember> EngagementTeamMembers { get; set; }
        public DbSet<AuditEvent> AuditEvents { get; set; }
        public DbSet<RegulatoryDocument> RegulatoryDocuments { get; set; }
        public DbSet<DocumentVersion> DocumentVersions { get; set; }
        public DbSet<VersionEntityScope> VersionEntityScopes { get; set; }
        public DbSet<VersionPage> VersionPages { get; set; }
        public DbSet<Clause> Clauses { get; set; }
        public DbSet<Obligation> Obligations { get; set; }
        public DbSet<ObligationCitation> ObligationCitations { get; set; }
        public DbSet<ChecklistTemplate> ChecklistTemplates { get; set; }
        public DbSet<ChecklistTemplateItem> ChecklistTemplateItems { get; set; }
        public DbSet<EvidenceRequest> EvidenceRequests { get; set; }
        public DbSet<EvidenceFile> EvidenceFiles { get; set; }
        public DbSet<AiProviderConnection> AiProviderConnections { get; set; }
        public DbSet<AiModelProfile> AiModelProfiles { get; set; }
        public DbSet<AiExecutionLog> AiExecutionLogs { get; set; }
        public DbSet<AgentRun> AgentRuns { get; set; }
        public DbSet<AgentStep> AgentSteps { get; set; }
        public DbSet<AgentApproval> AgentApprovals { get; set; }
        public DbSet<AgentCitation> AgentCitations { get; set; }

        public DbSet<RiskMethodology> RiskMethodologies { get; set; }
        public DbSet<MethodologyFactor> MethodologyFactors { get; set; }
        public DbSet<MatrixCell> MatrixCells { get; set; }
        public DbSet<AuditUniverseItem> UniverseItems { get; set; }
        public DbSet<RiskRegisterEntry> RiskEntries { get; set; }
        public DbSet<ControlDefinition> Controls { get; set; }
        public DbSet<RiskControlLink> RiskControls { get; set; }
        public DbSet<PriorFinding> PriorFindings { get; set; }
        public DbSet<AuditCoverage> Coverage { get; set; }
        public DbSet<RiskAssessment> RiskAssessments { get; set; }
        public DbSet<AssessmentScore> AssessmentScores { get; set; }
        public DbSet<AuditPlan> AuditPlans { get; set; }
        public DbSet<AuditPlanItem> AuditPlanItems { get; set; }
        public DbSet<AuditProgramme> Programmes { get; set; }
        public DbSet<AuditProgrammeStep> ProgrammeSteps { get; set; }

        public DbSet<AuditProcedure> Procedures { get; set; }
        public DbSet<Workpaper> Workpapers { get; set; }
        public DbSet<WorkpaperSampleItem> SampleItems { get; set; }
        public DbSet<WorkpaperException> WorkpaperExceptions { get; set; }
        public DbSet<WorkpaperEvidenceLink> WorkpaperEvidence { get; set; }
        public DbSet<WorkpaperReviewNote> ReviewNotes { get; set; }
        public DbSet<ConcurrentAuditPolicy> ConcurrentAuditPolicies { get; set; }
        public DbSet<ConcurrentAuditor> ConcurrentAuditors { get; set; }
        public DbSet<AuditorAssignment> AuditorAssignments { get; set; }

        public DbSet<AnalyticsImport> AnalyticsImports { get; set; }
        public DbSet<AnalyticsImportRow> AnalyticsImportRows { get; set; }
        public DbSet<AnalyticsParameterSet> AnalyticsParameterSets { get; set; }
        public DbSet<AnalyticsRun> AnalyticsRuns { get; set; }
        public DbSet<AnalyticsRunInput> AnalyticsRunInputs { get; set; }
        public DbSet<AnalyticsException> AnalyticsExceptions { get; set; }
        public DbSet<AnalyticsExceptionSource> AnalyticsExceptionSources { get; set; }
        public DbSet<AnalyticsSample> AnalyticsSamples { get; set; }
        public DbSet<AnalyticsSampleRow> AnalyticsSampleRows { get; set; }
        public DbSet<AnalyticsTriageSignal> AnalyticsTriageSignals { get; set; }

        public DbSet<Finding> Findings { get; set; }
        public DbSet<FindingLink> FindingLinks { get; set; }
        public DbSet<FindingClause> FindingClauses { get; set; }
        public DbSet<FindingReviewNote> FindingReviewNotes { get; set; }
        public DbSet<FindingResponse> FindingResponses { get; set; }
        public DbSet<RemediationAction> RemediationActions { get; set; }
        public DbSet<AuditReport> AuditReports { get; set; }
        public DbSet<UserAuthenticator> UserAuthenticators { get; set; }
        public DbSet<UserRecoveryCode> UserRecoveryCodes { get; set; }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder); // Identity tables

            modelBuilder.Conventions.Remove<PluralizingTableNameConvention>();
            modelBuilder.Properties<DateTime>().Configure(p => p.HasColumnType("datetime2"));
            modelBuilder.Properties<decimal>().Configure(p => p.HasPrecision(19, 4));

            modelBuilder.Entity<ApplicationUser>().Property(u => u.DisplayName).HasMaxLength(ApplicationUser.DisplayNameMaxLength).IsRequired();

            MapOrganisations(modelBuilder);
            MapEntities(modelBuilder);
            MapEngagements(modelBuilder);
            MapAudit(modelBuilder);
            MapRegulatory(modelBuilder);
            MapEvidence(modelBuilder);
            MapAi(modelBuilder);
            MapAgents(modelBuilder);
            MapRisk(modelBuilder);
            MapWorkpapers(modelBuilder);
            MapAnalytics(modelBuilder);
            MapFindings(modelBuilder);
            MapSecurity(modelBuilder);
        }

        private static void MapSecurity(DbModelBuilder mb)
        {
            // Phase 12: TOTP authenticators and recovery codes (foreign keys to AspNetUsers are added in the migration).
            var auth = mb.Entity<UserAuthenticator>().ToTable("UserAuthenticators", "sec");
            auth.HasKey(a => a.UserId);
            auth.Property(a => a.UserId).HasMaxLength(128);
            auth.Property(a => a.ProtectedKey).HasMaxLength(UserAuthenticator.ProtectedKeyMaxLength).IsRequired();

            var code = mb.Entity<UserRecoveryCode>().ToTable("UserRecoveryCodes", "sec");
            code.Property(c => c.UserId).HasMaxLength(128).IsRequired();
            code.Property(c => c.CodeHash).HasMaxLength(UserRecoveryCode.CodeHashMaxLength).IsRequired();
            code.HasIndex(c => c.UserId);
        }

        private static void MapOrganisations(DbModelBuilder mb)
        {
            var org = mb.Entity<Organisation>().ToTable("Organisations", "org");
            org.Property(o => o.Name).HasMaxLength(Organisation.NameMaxLength).IsRequired();
            org.Property(o => o.JurisdictionCode).HasMaxLength(2).IsFixedLength().IsRequired();
            org.Property(o => o.CreatedByUserId).HasMaxLength(128).IsRequired();
            org.Property(o => o.RowVersion).IsRowVersion();
            org.HasIndex(o => o.Name).IsUnique();

            var member = mb.Entity<OrganisationMember>().ToTable("OrganisationMembers", "org");
            member.Property(m => m.UserId).HasMaxLength(128).IsRequired();
            member.Property(m => m.AddedByUserId).HasMaxLength(128).IsRequired();
            member.Property(m => m.RowVersion).IsRowVersion();
            member.HasIndex(m => new { m.OrganisationId, m.UserId }).IsUnique();
        }

        private static void MapEntities(DbModelBuilder mb)
        {
            var entity = mb.Entity<RegulatedEntity>().ToTable("RegulatedEntities", "org");
            entity.Property(e => e.LegalName).HasMaxLength(RegulatedEntity.LegalNameMaxLength).IsRequired();
            entity.Property(e => e.ShortName).HasMaxLength(RegulatedEntity.ShortNameMaxLength);
            entity.Property(e => e.JurisdictionCode).HasMaxLength(2).IsFixedLength().IsRequired();
            entity.Property(e => e.RegistrationReference).HasMaxLength(RegulatedEntity.RegistrationReferenceMaxLength);
            entity.Property(e => e.CreatedByUserId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.UpdatedByUserId).HasMaxLength(128);
            entity.Property(e => e.RowVersion).IsRowVersion();
            entity.HasIndex(e => new { e.OrganisationId, e.LegalName }).IsUnique();

            var unit = mb.Entity<BusinessUnit>().ToTable("BusinessUnits", "org");
            unit.Property(u => u.Code).HasMaxLength(BusinessUnit.CodeMaxLength).IsRequired();
            unit.Property(u => u.Name).HasMaxLength(BusinessUnit.NameMaxLength).IsRequired();
            unit.Property(u => u.Location).HasMaxLength(BusinessUnit.LocationMaxLength);
            unit.Property(u => u.CreatedByUserId).HasMaxLength(128).IsRequired();
            unit.Property(u => u.RowVersion).IsRowVersion();
            unit.HasIndex(u => new { u.RegulatedEntityId, u.Code }).IsUnique();
            unit.HasIndex(u => u.OrganisationId);
        }

        private static void MapEngagements(DbModelBuilder mb)
        {
            var eng = mb.Entity<Engagement>().ToTable("Engagements", "audit");
            eng.Property(e => e.Reference).HasMaxLength(Engagement.ReferenceMaxLength).IsRequired();
            eng.Property(e => e.Title).HasMaxLength(Engagement.TitleMaxLength).IsRequired();
            eng.Property(e => e.PeriodStart).HasColumnType("date");
            eng.Property(e => e.PeriodEnd).HasColumnType("date");
            eng.Property(e => e.Objectives).HasMaxLength(Engagement.TextMaxLength);
            eng.Property(e => e.Scope).HasMaxLength(Engagement.TextMaxLength);
            eng.Property(e => e.PriorAuditReference).HasMaxLength(Engagement.PriorAuditReferenceMaxLength);
            eng.Property(e => e.CancellationReason).HasMaxLength(Engagement.TextMaxLength);
            eng.Property(e => e.CreatedByUserId).HasMaxLength(128).IsRequired();
            eng.Property(e => e.UpdatedByUserId).HasMaxLength(128);
            eng.Property(e => e.RowVersion).IsRowVersion();
            eng.Ignore(e => e.IsOpenForEditing);
            eng.HasIndex(e => new { e.OrganisationId, e.Reference }).IsUnique();

            var scope = mb.Entity<EngagementScopeUnit>().ToTable("EngagementScopeUnits", "audit");
            scope.HasKey(s => new { s.EngagementId, s.BusinessUnitId });
            scope.Property(s => s.AddedByUserId).HasMaxLength(128).IsRequired();

            var team = mb.Entity<EngagementTeamMember>().ToTable("EngagementTeamMembers", "audit");
            team.Property(t => t.UserId).HasMaxLength(128).IsRequired();
            team.Property(t => t.AddedByUserId).HasMaxLength(128).IsRequired();
            team.HasIndex(t => new { t.EngagementId, t.UserId, t.Role }).IsUnique();
        }

        private static void MapRegulatory(DbModelBuilder mb)
        {
            var doc = mb.Entity<RegulatoryDocument>().ToTable("RegulatoryDocuments", "reg");
            doc.Property(d => d.Title).HasMaxLength(RegulatoryDocument.TitleMaxLength).IsRequired();
            doc.Property(d => d.ReferenceNumber).HasMaxLength(RegulatoryDocument.ReferenceMaxLength);
            doc.Property(d => d.JurisdictionCode).HasMaxLength(2).IsFixedLength().IsRequired();
            doc.Property(d => d.IssuedOn).HasColumnType("date");
            doc.Property(d => d.RepealedOn).HasColumnType("date");
            doc.Property(d => d.RepealReference).HasMaxLength(RegulatoryDocument.ReferenceMaxLength);
            doc.Property(d => d.RepealSourceUrl).HasMaxLength(RegulatoryDocument.UrlMaxLength);
            doc.Property(d => d.Notes).HasMaxLength(RegulatoryDocument.TextMaxLength);
            doc.Property(d => d.CreatedByUserId).HasMaxLength(128).IsRequired();
            doc.Property(d => d.UpdatedByUserId).HasMaxLength(128);
            doc.Property(d => d.RowVersion).IsRowVersion();
            doc.HasIndex(d => new { d.Issuer, d.Title }).IsUnique();

            var ver = mb.Entity<DocumentVersion>().ToTable("DocumentVersions", "reg");
            ver.Property(v => v.VersionLabel).HasMaxLength(DocumentVersion.LabelMaxLength).IsRequired();
            ver.Property(v => v.PublicationDate).HasColumnType("date");
            ver.Property(v => v.EffectiveFrom).HasColumnType("date");
            ver.Property(v => v.EffectiveTo).HasColumnType("date");
            ver.Property(v => v.SourceUrl).HasMaxLength(RegulatoryDocument.UrlMaxLength);
            ver.Property(v => v.AmendmentReference).HasMaxLength(RegulatoryDocument.ReferenceMaxLength);
            ver.Property(v => v.VerificationNote).HasMaxLength(RegulatoryDocument.TextMaxLength);
            ver.Property(v => v.PublishedByUserId).HasMaxLength(128);
            ver.Property(v => v.OriginalFileName).HasMaxLength(DocumentVersion.FileNameMaxLength);
            ver.Property(v => v.StoredFileName).HasMaxLength(DocumentVersion.StoredNameMaxLength);
            ver.Property(v => v.ContentType).HasMaxLength(DocumentVersion.ContentTypeMaxLength);
            ver.Property(v => v.FileSha256).HasMaxLength(64).IsFixedLength();
            ver.Property(v => v.CreatedByUserId).HasMaxLength(128).IsRequired();
            ver.Property(v => v.UpdatedByUserId).HasMaxLength(128);
            ver.Property(v => v.RowVersion).IsRowVersion();
            ver.HasIndex(v => new { v.DocumentId, v.VersionLabel }).IsUnique();

            var scope = mb.Entity<VersionEntityScope>().ToTable("VersionEntityScopes", "reg");
            scope.HasKey(s => new { s.VersionId, s.Category });

            var page = mb.Entity<VersionPage>().ToTable("VersionPages", "reg");
            page.HasKey(p => new { p.VersionId, p.PageNumber });
            page.Property(p => p.Text).IsMaxLength().IsRequired();

            var clause = mb.Entity<Clause>().ToTable("Clauses", "reg");
            clause.Property(c => c.Reference).HasMaxLength(Clause.ReferenceMaxLength).IsRequired();
            clause.Property(c => c.Heading).HasMaxLength(Clause.HeadingMaxLength);
            clause.Property(c => c.VerbatimText).IsMaxLength().IsRequired();
            clause.Property(c => c.TextSha256).HasMaxLength(64).IsFixedLength().IsRequired();
            clause.Property(c => c.VerifiedByUserId).HasMaxLength(128);
            clause.Property(c => c.CreatedByUserId).HasMaxLength(128).IsRequired();
            clause.Property(c => c.UpdatedByUserId).HasMaxLength(128);
            clause.Property(c => c.RowVersion).IsRowVersion();
            clause.HasIndex(c => new { c.VersionId, c.Sequence }).IsUnique();

            var ob = mb.Entity<Obligation>().ToTable("Obligations", "reg");
            ob.Property(o => o.Statement).HasMaxLength(RegulatoryDocument.TextMaxLength).IsRequired();
            ob.Property(o => o.SuggestedBy).HasMaxLength(Obligation.SuggestedByMaxLength);
            ob.Property(o => o.ApplicabilityConditions).HasMaxLength(RegulatoryDocument.TextMaxLength);
            ob.Property(o => o.RelatedRisks).HasMaxLength(RegulatoryDocument.TextMaxLength);
            ob.Property(o => o.RelatedControls).HasMaxLength(RegulatoryDocument.TextMaxLength);
            ob.Property(o => o.ExpectedEvidence).HasMaxLength(RegulatoryDocument.TextMaxLength);
            ob.Property(o => o.ReviewComment).HasMaxLength(RegulatoryDocument.TextMaxLength);
            ob.Property(o => o.ProposedByUserId).HasMaxLength(128).IsRequired();
            ob.Property(o => o.ReviewedByUserId).HasMaxLength(128);
            ob.Property(o => o.RowVersion).IsRowVersion();
            ob.HasIndex(o => new { o.VersionId, o.Status });

            var cite = mb.Entity<ObligationCitation>().ToTable("ObligationCitations", "reg");
            cite.HasKey(c => new { c.ObligationId, c.ClauseId });
        }

        private static void MapEvidence(DbModelBuilder mb)
        {
            var tpl = mb.Entity<ChecklistTemplate>().ToTable("ChecklistTemplates", "evid");
            tpl.Property(t => t.Name).HasMaxLength(ChecklistTemplate.NameMaxLength).IsRequired();
            tpl.Property(t => t.Description).HasMaxLength(ChecklistTemplate.TextMaxLength);
            tpl.Property(t => t.CreatedByUserId).HasMaxLength(128).IsRequired();
            tpl.Property(t => t.RowVersion).IsRowVersion();
            tpl.HasIndex(t => new { t.OrganisationId, t.Name }).IsUnique();

            var item = mb.Entity<ChecklistTemplateItem>().ToTable("ChecklistTemplateItems", "evid");
            item.Property(i => i.Category).HasMaxLength(ChecklistTemplateItem.CategoryMaxLength).IsRequired();
            item.Property(i => i.Title).HasMaxLength(ChecklistTemplateItem.TitleMaxLength).IsRequired();
            item.Property(i => i.Description).HasMaxLength(ChecklistTemplate.TextMaxLength);
            item.HasIndex(i => new { i.TemplateId, i.Sequence }).IsUnique();

            var req = mb.Entity<EvidenceRequest>().ToTable("EvidenceRequests", "evid");
            req.Ignore(r => r.Reference);
            req.Property(r => r.Category).HasMaxLength(ChecklistTemplateItem.CategoryMaxLength).IsRequired();
            req.Property(r => r.Title).HasMaxLength(ChecklistTemplateItem.TitleMaxLength).IsRequired();
            req.Property(r => r.Description).HasMaxLength(ChecklistTemplate.TextMaxLength);
            req.Property(r => r.PeriodFrom).HasColumnType("date");
            req.Property(r => r.PeriodTo).HasColumnType("date");
            req.Property(r => r.DueDate).HasColumnType("date");
            req.Property(r => r.AssignedClientUserId).HasMaxLength(128);
            req.Property(r => r.StatusReason).HasMaxLength(EvidenceRequest.ReasonMaxLength);
            req.Property(r => r.RequestedByUserId).HasMaxLength(128);
            req.Property(r => r.ReviewedByUserId).HasMaxLength(128);
            req.Property(r => r.CreatedByUserId).HasMaxLength(128).IsRequired();
            req.Property(r => r.UpdatedByUserId).HasMaxLength(128);
            req.Property(r => r.RowVersion).IsRowVersion();
            req.HasIndex(r => new { r.EngagementId, r.Number }).IsUnique();
            req.HasIndex(r => r.OrganisationId);

            var file = mb.Entity<EvidenceFile>().ToTable("EvidenceFiles", "evid");
            file.Property(f => f.OriginalFileName).HasMaxLength(EvidenceFile.FileNameMaxLength).IsRequired();
            file.Property(f => f.DeclaredContentType).HasMaxLength(200);
            file.Property(f => f.StorageKey).HasMaxLength(EvidenceFile.StorageKeyMaxLength).IsRequired();
            file.Property(f => f.Sha256).HasMaxLength(64).IsFixedLength().IsRequired();
            file.Property(f => f.Note).HasMaxLength(EvidenceFile.MessageMaxLength);
            file.Property(f => f.UploadedByUserId).HasMaxLength(128).IsRequired();
            file.Property(f => f.ProcessingMessage).HasMaxLength(EvidenceFile.MessageMaxLength);
            file.Property(f => f.ScanEngine).HasMaxLength(100);
            file.Property(f => f.ReviewComment).HasMaxLength(EvidenceFile.MessageMaxLength);
            file.Property(f => f.ReviewedByUserId).HasMaxLength(128);
            file.Property(f => f.RowVersion).IsRowVersion();
            file.HasIndex(f => f.StorageKey).IsUnique();
            file.HasIndex(f => new { f.DocumentKey, f.Version }).IsUnique();
            file.HasIndex(f => new { f.EngagementId, f.Sha256 });
            file.HasIndex(f => f.RequestId);
        }

        private static void MapAi(DbModelBuilder mb)
        {
            var conn = mb.Entity<AiProviderConnection>().ToTable("ProviderConnections", "ai");
            conn.Property(c => c.Name).HasMaxLength(AiProviderConnection.NameMaxLength).IsRequired();
            conn.Property(c => c.Endpoint).HasMaxLength(AiProviderConnection.EndpointMaxLength);
            conn.Property(c => c.ApiKeyHeaderName).HasMaxLength(AiProviderConnection.HeaderNameMaxLength);
            conn.Property(c => c.SecretReference).HasMaxLength(AiProviderConnection.SecretReferenceMaxLength).IsRequired();
            conn.Property(c => c.SecretSetByUserId).HasMaxLength(128);
            conn.Property(c => c.LastHealthDetail).HasMaxLength(AiProviderConnection.DetailMaxLength);
            conn.Property(c => c.CreatedByUserId).HasMaxLength(128).IsRequired();
            conn.Property(c => c.UpdatedByUserId).HasMaxLength(128);
            conn.Property(c => c.RowVersion).IsRowVersion();
            conn.HasIndex(c => c.Name).IsUnique();
            conn.HasIndex(c => c.SecretReference).IsUnique();

            var profile = mb.Entity<AiModelProfile>().ToTable("ModelProfiles", "ai");
            profile.Property(p => p.Name).HasMaxLength(AiModelProfile.NameMaxLength).IsRequired();
            profile.Property(p => p.ModelId).HasMaxLength(AiModelProfile.ModelIdMaxLength).IsRequired();
            profile.Property(p => p.Temperature).HasPrecision(3, 2);
            profile.Property(p => p.CreatedByUserId).HasMaxLength(128).IsRequired();
            profile.Property(p => p.UpdatedByUserId).HasMaxLength(128);
            profile.Property(p => p.RowVersion).IsRowVersion();
            profile.HasIndex(p => p.Name).IsUnique();
            profile.HasIndex(p => p.ConnectionId);
            // At most one default per purpose: filtered unique index, created in the migration (EF6 cannot express filters).

            var log = mb.Entity<AiExecutionLog>().ToTable("ExecutionLogs", "ai");
            log.Property(l => l.UserId).HasMaxLength(128);
            log.Property(l => l.ModelId).HasMaxLength(AiModelProfile.ModelIdMaxLength);
            log.Property(l => l.Purpose).HasMaxLength(AiExecutionLog.PurposeMaxLength).IsRequired();
            log.Property(l => l.FinishReason).HasMaxLength(AiExecutionLog.FinishReasonMaxLength);
            log.Property(l => l.RequestSha256).HasMaxLength(64).IsFixedLength();
            log.Property(l => l.ResponseSha256).HasMaxLength(64).IsFixedLength();
            log.Property(l => l.ErrorCategory).HasMaxLength(AiExecutionLog.ErrorCategoryMaxLength);
            log.Property(l => l.ErrorMessage).HasMaxLength(AiExecutionLog.ErrorMessageMaxLength);
            log.HasIndex(l => l.StartedUtc);
            log.HasIndex(l => new { l.ConnectionId, l.StartedUtc });
        }

        private static void MapAgents(DbModelBuilder mb)
        {
            var run = mb.Entity<AgentRun>().ToTable("Runs", "agent");
            run.Property(r => r.Task).HasMaxLength(AgentRun.TaskMaxLength).IsRequired();
            run.Property(r => r.StatusReason).HasMaxLength(AgentRun.ReasonMaxLength);
            run.Property(r => r.InitiatedByUserId).HasMaxLength(128).IsRequired();
            run.Property(r => r.ModelId).HasMaxLength(AgentRun.ModelIdMaxLength);
            run.Property(r => r.PromptVersion).HasMaxLength(AgentRun.PromptVersionMaxLength).IsRequired();
            run.Property(r => r.PromptSha256).HasMaxLength(64).IsFixedLength().IsRequired();
            run.Property(r => r.FinalSummary).HasMaxLength(AgentRun.FinalSummaryMaxLength);
            run.Property(r => r.RowVersion).IsRowVersion();
            run.HasIndex(r => new { r.EngagementId, r.StartedUtc });
            run.HasIndex(r => r.ParentRunId);

            var step = mb.Entity<AgentStep>().ToTable("Steps", "agent");
            step.Property(s => s.ToolName).HasMaxLength(AgentStep.ToolNameMaxLength);
            step.Property(s => s.ModelOutput).HasMaxLength(AgentStep.ModelOutputMaxLength);
            step.Property(s => s.ArgumentsJson).HasMaxLength(AgentStep.ArgumentsMaxLength);
            step.Property(s => s.Reason).HasMaxLength(AgentStep.ReasonMaxLength);
            step.Property(s => s.ResultText).HasMaxLength(AgentStep.ResultMaxLength);
            step.Property(s => s.SurfacedReferences).HasMaxLength(AgentStep.SurfacedMaxLength);
            step.HasIndex(s => new { s.RunId, s.Sequence }).IsUnique();

            var approval = mb.Entity<AgentApproval>().ToTable("Approvals", "agent");
            approval.Property(a => a.PayloadJson).HasMaxLength(AgentApproval.PayloadMaxLength).IsRequired();
            approval.Property(a => a.Summary).HasMaxLength(AgentApproval.QuestionMaxLength).IsRequired();
            approval.Property(a => a.DecidedByUserId).HasMaxLength(128);
            approval.Property(a => a.DecisionNote).HasMaxLength(AgentApproval.NoteMaxLength);
            approval.Property(a => a.RowVersion).IsRowVersion();
            approval.HasIndex(a => new { a.EngagementId, a.Status });
            approval.HasIndex(a => a.RunId);

            var citation = mb.Entity<AgentCitation>().ToTable("Citations", "agent");
            citation.HasKey(c => new { c.RunId, c.ClauseId });
            citation.Property(c => c.CitationText).HasMaxLength(AgentCitation.CitationMaxLength).IsRequired();
        }

        private static void MapRisk(DbModelBuilder mb)
        {
            var m = mb.Entity<RiskMethodology>().ToTable("Methodologies", "risk");
            m.Property(x => x.Name).HasMaxLength(RiskMethodology.NameMaxLength).IsRequired();
            m.Property(x => x.SourceReference).HasMaxLength(RiskMethodology.SourceMaxLength);
            m.Property(x => x.InherentLowMax).HasPrecision(5, 2);
            m.Property(x => x.InherentMediumMax).HasPrecision(5, 2);
            m.Property(x => x.ControlLowMax).HasPrecision(5, 2);
            m.Property(x => x.ControlMediumMax).HasPrecision(5, 2);
            m.Property(x => x.MethodologySha256).HasMaxLength(64).IsFixedLength();
            m.Property(x => x.BoardApprovalReference).HasMaxLength(RiskMethodology.ReferenceMaxLength);
            m.Property(x => x.DecisionNote).HasMaxLength(RiskMethodology.NoteMaxLength);
            m.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            m.Property(x => x.SubmittedByUserId).HasMaxLength(128);
            m.Property(x => x.ApprovedByUserId).HasMaxLength(128);
            m.Property(x => x.RowVersion).IsRowVersion();
            m.HasIndex(x => new { x.RegulatedEntityId, x.VersionNumber }).IsUnique();

            var f = mb.Entity<MethodologyFactor>().ToTable("MethodologyFactors", "risk");
            f.Property(x => x.Name).HasMaxLength(MethodologyFactor.NameMaxLength).IsRequired();
            f.Property(x => x.Guidance).HasMaxLength(MethodologyFactor.GuidanceMaxLength);
            f.Property(x => x.SourceReference).HasMaxLength(MethodologyFactor.SourceMaxLength);
            f.HasIndex(x => new { x.MethodologyId, x.Sequence }).IsUnique();

            var cell = mb.Entity<MatrixCell>().ToTable("MatrixCells", "risk");
            cell.HasKey(x => new { x.MethodologyId, x.Inherent, x.Control });
            cell.Property(x => x.Label).HasMaxLength(MatrixCell.LabelMaxLength).IsRequired();
            cell.Property(x => x.Explanation).HasMaxLength(MatrixCell.ExplanationMaxLength);

            var u = mb.Entity<AuditUniverseItem>().ToTable("UniverseItems", "risk");
            u.Property(x => x.Code).HasMaxLength(AuditUniverseItem.CodeMaxLength).IsRequired();
            u.Property(x => x.Name).HasMaxLength(AuditUniverseItem.NameMaxLength).IsRequired();
            u.Property(x => x.Description).HasMaxLength(AuditUniverseItem.DescriptionMaxLength);
            u.Property(x => x.RiskOwner).HasMaxLength(AuditUniverseItem.OwnerMaxLength);
            u.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            u.Property(x => x.UpdatedByUserId).HasMaxLength(128);
            u.Property(x => x.RowVersion).IsRowVersion();
            u.HasIndex(x => new { x.RegulatedEntityId, x.Code }).IsUnique();

            var r = mb.Entity<RiskRegisterEntry>().ToTable("RiskEntries", "risk");
            r.Property(x => x.Title).HasMaxLength(RiskRegisterEntry.TitleMaxLength).IsRequired();
            r.Property(x => x.Description).HasMaxLength(RiskRegisterEntry.TextMaxLength);
            r.Property(x => x.Category).HasMaxLength(RiskRegisterEntry.CategoryMaxLength);
            r.Property(x => x.RiskOwner).HasMaxLength(RiskRegisterEntry.OwnerMaxLength);
            r.Property(x => x.RmNote).HasMaxLength(RiskRegisterEntry.TextMaxLength);
            r.Property(x => x.RmRatedByUserId).HasMaxLength(128);
            r.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            r.Property(x => x.RowVersion).IsRowVersion();
            r.HasIndex(x => x.UniverseItemId);

            var c = mb.Entity<ControlDefinition>().ToTable("Controls", "risk");
            c.Property(x => x.Code).HasMaxLength(ControlDefinition.CodeMaxLength).IsRequired();
            c.Property(x => x.Title).HasMaxLength(ControlDefinition.TitleMaxLength).IsRequired();
            c.Property(x => x.Description).HasMaxLength(ControlDefinition.TextMaxLength);
            c.Property(x => x.Frequency).HasMaxLength(ControlDefinition.ShortMaxLength);
            c.Property(x => x.Owner).HasMaxLength(ControlDefinition.ShortMaxLength);
            c.Property(x => x.SourceReference).HasMaxLength(ControlDefinition.ShortMaxLength);
            c.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            c.Property(x => x.ApprovedByUserId).HasMaxLength(128);
            c.Property(x => x.RowVersion).IsRowVersion();
            c.HasIndex(x => new { x.RegulatedEntityId, x.Code }).IsUnique();

            mb.Entity<RiskControlLink>().ToTable("RiskControls", "risk").HasKey(x => new { x.RiskEntryId, x.ControlId });

            var pf = mb.Entity<PriorFinding>().ToTable("PriorFindings", "risk");
            pf.Property(x => x.Reference).HasMaxLength(PriorFinding.ReferenceMaxLength).IsRequired();
            pf.Property(x => x.Title).HasMaxLength(PriorFinding.TitleMaxLength).IsRequired();
            pf.Property(x => x.Source).HasMaxLength(PriorFinding.SourceMaxLength);
            pf.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            pf.HasIndex(x => x.UniverseItemId);

            var cov = mb.Entity<AuditCoverage>().ToTable("Coverage", "risk");
            cov.Property(x => x.Note).HasMaxLength(AuditCoverage.NoteMaxLength);
            cov.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            cov.HasIndex(x => new { x.UniverseItemId, x.CompletedOn });

            var a = mb.Entity<RiskAssessment>().ToTable("Assessments", "risk");
            a.Ignore(x => x.EffectiveRating);
            a.Property(x => x.Rationale).HasMaxLength(RiskAssessment.TextMaxLength);
            a.Property(x => x.EngineVersion).HasMaxLength(40);
            a.Property(x => x.MethodologySha256).HasMaxLength(64).IsFixedLength();
            a.Property(x => x.InputsSha256).HasMaxLength(64).IsFixedLength();
            a.Property(x => x.InherentScore).HasPrecision(5, 2);
            a.Property(x => x.ControlScore).HasPrecision(5, 2);
            a.Property(x => x.CellLabel).HasMaxLength(MatrixCell.LabelMaxLength);
            a.Property(x => x.Explanation).HasMaxLength(RiskAssessment.ExplanationMaxLength);
            a.Property(x => x.OverrideReason).HasMaxLength(RiskAssessment.ReasonMaxLength);
            a.Property(x => x.OverrideProposedByUserId).HasMaxLength(128);
            a.Property(x => x.OverrideDecidedByUserId).HasMaxLength(128);
            a.Property(x => x.OverrideDecisionNote).HasMaxLength(RiskAssessment.ReasonMaxLength);
            a.Property(x => x.ReturnNote).HasMaxLength(RiskAssessment.ReasonMaxLength);
            a.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            a.Property(x => x.SubmittedByUserId).HasMaxLength(128);
            a.Property(x => x.ApprovedByUserId).HasMaxLength(128);
            a.Property(x => x.RowVersion).IsRowVersion();
            a.HasIndex(x => new { x.UniverseItemId, x.Status });
            a.HasIndex(x => new { x.RegulatedEntityId, x.Status });

            var s = mb.Entity<AssessmentScore>().ToTable("AssessmentScores", "risk");
            s.HasKey(x => new { x.AssessmentId, x.FactorId });
            s.Property(x => x.Note).HasMaxLength(AssessmentScore.NoteMaxLength);

            var p = mb.Entity<AuditPlan>().ToTable("Plans", "risk");
            p.Property(x => x.Title).HasMaxLength(AuditPlan.TitleMaxLength).IsRequired();
            p.Property(x => x.BoardApprovalReference).HasMaxLength(AuditPlan.ReferenceMaxLength);
            p.Property(x => x.DecisionNote).HasMaxLength(AuditPlan.NoteMaxLength);
            p.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            p.Property(x => x.SubmittedByUserId).HasMaxLength(128);
            p.Property(x => x.PublishedByUserId).HasMaxLength(128);
            p.Property(x => x.RowVersion).IsRowVersion();
            p.HasIndex(x => new { x.RegulatedEntityId, x.PeriodStart });

            var pi = mb.Entity<AuditPlanItem>().ToTable("PlanItems", "risk");
            pi.Property(x => x.CellLabel).HasMaxLength(MatrixCell.LabelMaxLength);
            pi.Property(x => x.Rationale).HasMaxLength(AuditPlanItem.RationaleMaxLength).IsRequired();
            pi.Property(x => x.ChangeNote).HasMaxLength(AuditPlanItem.NoteMaxLength);
            pi.HasIndex(x => new { x.PlanId, x.UniverseItemId }).IsUnique();

            var g = mb.Entity<AuditProgramme>().ToTable("Programmes", "risk");
            g.Property(x => x.Title).HasMaxLength(AuditProgramme.TitleMaxLength).IsRequired();
            g.Property(x => x.Objectives).HasMaxLength(AuditProgramme.TextMaxLength);
            g.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            g.Property(x => x.ApprovedByUserId).HasMaxLength(128);
            g.Property(x => x.RowVersion).IsRowVersion();
            g.HasIndex(x => x.EngagementId);

            var gs = mb.Entity<AuditProgrammeStep>().ToTable("ProgrammeSteps", "risk");
            gs.Property(x => x.Area).HasMaxLength(AuditProgrammeStep.AreaMaxLength).IsRequired();
            gs.Property(x => x.Procedure).HasMaxLength(AuditProgrammeStep.ProcedureMaxLength).IsRequired();
            gs.Property(x => x.ExpectedEvidence).HasMaxLength(AuditProgrammeStep.EvidenceMaxLength);
            gs.Property(x => x.ClauseIds).HasMaxLength(AuditProgrammeStep.ClauseIdsMaxLength);
            gs.HasIndex(x => new { x.ProgrammeId, x.Sequence }).IsUnique();
        }

        private static void MapWorkpapers(DbModelBuilder mb)
        {
            var p = mb.Entity<AuditProcedure>().ToTable("Procedures", "wp");
            p.Property(x => x.Code).HasMaxLength(AuditProcedure.CodeMaxLength).IsRequired();
            p.Property(x => x.Area).HasMaxLength(AuditProcedure.AreaMaxLength).IsRequired();
            p.Property(x => x.Title).HasMaxLength(AuditProcedure.TitleMaxLength).IsRequired();
            p.Property(x => x.Objective).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.Criterion).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.RequiredEvidence).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.Population).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.TestSteps).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.ExpectedResult).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.ExceptionConditions).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.Limitations).HasMaxLength(AuditProcedure.TextMaxLength);
            p.Property(x => x.SourceNote).HasMaxLength(AuditProcedure.SourceMaxLength);
            p.Property(x => x.ClauseIds).HasMaxLength(AuditProcedure.ClauseIdsMaxLength);
            p.Property(x => x.AuditTypes).HasMaxLength(AuditProcedure.ListMaxLength);
            p.Property(x => x.EntityCategories).HasMaxLength(AuditProcedure.ListMaxLength);
            p.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            p.Property(x => x.UpdatedByUserId).HasMaxLength(128);
            p.Property(x => x.ApprovedByUserId).HasMaxLength(128);
            p.Property(x => x.RetiredByUserId).HasMaxLength(128);
            p.Property(x => x.RowVersion).IsRowVersion();
            p.HasIndex(x => new { x.OrganisationId, x.Code, x.Version }).IsUnique();

            var w = mb.Entity<Workpaper>().ToTable("Workpapers", "wp");
            w.Property(x => x.Title).HasMaxLength(Workpaper.TitleMaxLength).IsRequired();
            w.Property(x => x.PopulationDescription).HasMaxLength(Workpaper.TextMaxLength);
            w.Property(x => x.PopulationSource).HasMaxLength(Workpaper.ShortMaxLength);
            w.Property(x => x.CompletenessNote).HasMaxLength(Workpaper.TextMaxLength);
            w.Property(x => x.SamplingEngineVersion).HasMaxLength(40);
            w.Property(x => x.SamplingRationale).HasMaxLength(Workpaper.TextMaxLength);
            w.Property(x => x.SampleDrawnByUserId).HasMaxLength(128);
            w.Property(x => x.ClauseIds).HasMaxLength(Workpaper.ClauseIdsMaxLength);
            w.Property(x => x.Narrative).HasMaxLength(Workpaper.NarrativeMaxLength);
            w.Property(x => x.AiDraftNarrative).HasMaxLength(Workpaper.NarrativeMaxLength);
            w.Property(x => x.PhysicalVerifiedByUserId).HasMaxLength(128);
            w.Property(x => x.PhysicalVerificationPlace).HasMaxLength(Workpaper.ShortMaxLength);
            w.Property(x => x.PhysicalVerificationNote).HasMaxLength(Workpaper.TextMaxLength);
            w.Property(x => x.ResultSha256).HasMaxLength(64).IsFixedLength();
            w.Property(x => x.ReturnNote).HasMaxLength(Workpaper.TextMaxLength);
            w.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            w.Property(x => x.UpdatedByUserId).HasMaxLength(128);
            w.Property(x => x.SubmittedByUserId).HasMaxLength(128);
            w.Property(x => x.ReviewedByUserId).HasMaxLength(128);
            w.Property(x => x.RowVersion).IsRowVersion();
            w.HasIndex(x => new { x.EngagementId, x.Number }).IsUnique();

            var s = mb.Entity<WorkpaperSampleItem>().ToTable("SampleItems", "wp");
            s.Property(x => x.ItemReference).HasMaxLength(WorkpaperSampleItem.ReferenceMaxLength);
            s.Property(x => x.Note).HasMaxLength(WorkpaperSampleItem.NoteMaxLength);
            s.Property(x => x.TestedByUserId).HasMaxLength(128);
            s.HasIndex(x => new { x.WorkpaperId, x.Sequence }).IsUnique();

            var e = mb.Entity<WorkpaperException>().ToTable("Exceptions", "wp");
            e.Property(x => x.Description).HasMaxLength(WorkpaperException.TextMaxLength).IsRequired();
            e.Property(x => x.DispositionNote).HasMaxLength(WorkpaperException.TextMaxLength);
            e.Property(x => x.DispositionReference).HasMaxLength(WorkpaperException.ReferenceMaxLength);
            e.Property(x => x.DispositionByUserId).HasMaxLength(128);
            e.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            e.HasIndex(x => x.WorkpaperId);

            var l = mb.Entity<WorkpaperEvidenceLink>().ToTable("WorkpaperEvidence", "wp").HasKey(x => new { x.WorkpaperId, x.EvidenceFileId });
            l.Property(x => x.LinkedByUserId).HasMaxLength(128).IsRequired();

            var n = mb.Entity<WorkpaperReviewNote>().ToTable("ReviewNotes", "wp");
            n.Property(x => x.Text).HasMaxLength(WorkpaperReviewNote.TextMaxLength).IsRequired();
            n.Property(x => x.Response).HasMaxLength(WorkpaperReviewNote.TextMaxLength);
            n.Property(x => x.RaisedByUserId).HasMaxLength(128).IsRequired();
            n.Property(x => x.RespondedByUserId).HasMaxLength(128);
            n.Property(x => x.ClearedByUserId).HasMaxLength(128);
            n.HasIndex(x => x.WorkpaperId);

            var cp = mb.Entity<ConcurrentAuditPolicy>().ToTable("ConcurrentAuditPolicies", "wp");
            cp.Property(x => x.PolicyReference).HasMaxLength(ConcurrentAuditPolicy.ReferenceMaxLength).IsRequired();
            cp.Property(x => x.Note).HasMaxLength(ConcurrentAuditPolicy.NoteMaxLength);
            cp.Property(x => x.UpdatedByUserId).HasMaxLength(128).IsRequired();
            cp.Property(x => x.RowVersion).IsRowVersion();
            cp.HasIndex(x => x.RegulatedEntityId).IsUnique();

            var ca = mb.Entity<ConcurrentAuditor>().ToTable("ConcurrentAuditors", "wp");
            ca.Property(x => x.Name).HasMaxLength(ConcurrentAuditor.NameMaxLength).IsRequired();
            ca.Property(x => x.Note).HasMaxLength(ConcurrentAuditor.NoteMaxLength);
            ca.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            ca.Property(x => x.UpdatedByUserId).HasMaxLength(128);
            ca.Property(x => x.RowVersion).IsRowVersion();
            ca.HasIndex(x => x.RegulatedEntityId);

            var aa = mb.Entity<AuditorAssignment>().ToTable("AuditorAssignments", "wp");
            aa.Property(x => x.Note).HasMaxLength(AuditorAssignment.NoteMaxLength);
            aa.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            aa.HasIndex(x => x.AuditorId);
        }

        private static void MapAnalytics(DbModelBuilder mb)
        {
            var i = mb.Entity<AnalyticsImport>().ToTable("Imports", "ana");
            i.Property(x => x.DatasetVersion).HasMaxLength(40).IsRequired();
            i.Property(x => x.FileName).HasMaxLength(AnalyticsImport.NameMaxLength).IsRequired();
            i.Property(x => x.FileSha256).HasMaxLength(64).IsFixedLength().IsRequired();
            i.Property(x => x.SourceSystem).HasMaxLength(AnalyticsImport.ShortMaxLength);
            i.Property(x => x.ExtractedOn).HasColumnType("date");
            i.Property(x => x.Timezone).HasMaxLength(AnalyticsImport.ShortMaxLength);
            i.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
            i.Property(x => x.Sheet).HasMaxLength(AnalyticsImport.ShortMaxLength);
            i.Property(x => x.Headers).HasMaxLength(AnalyticsImport.HeadersMaxLength);
            i.Property(x => x.Mapping).HasMaxLength(AnalyticsImport.MappingMaxLength);
            i.Property(x => x.AmountTotals).HasMaxLength(AnalyticsImport.MappingMaxLength);
            i.Property(x => x.RowsSha256).HasMaxLength(64).IsFixedLength();
            i.Property(x => x.ExpectedTotalField).HasMaxLength(40);
            i.Property(x => x.CompletenessNote).HasMaxLength(AnalyticsImport.NoteMaxLength);
            i.Property(x => x.WithdrawnReason).HasMaxLength(AnalyticsImport.NoteMaxLength);
            i.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            i.Property(x => x.ValidatedByUserId).HasMaxLength(128);
            i.Property(x => x.AcceptedByUserId).HasMaxLength(128);
            i.Property(x => x.WithdrawnByUserId).HasMaxLength(128);
            i.Property(x => x.RowVersion).IsRowVersion();
            i.HasIndex(x => new { x.EngagementId, x.Number }).IsUnique();
            i.HasIndex(x => x.EvidenceFileId);

            var r = mb.Entity<AnalyticsImportRow>().ToTable("ImportRows", "ana");
            r.Property(x => x.Reasons).HasMaxLength(AnalyticsImportRow.ReasonsMaxLength);
            r.Property(x => x.TransactionKey).HasMaxLength(AnalyticsImportRow.KeyMaxLength);
            r.HasIndex(x => new { x.ImportId, x.RowNumber }).IsUnique();

            var p = mb.Entity<AnalyticsParameterSet>().ToTable("ParameterSets", "ana");
            p.Property(x => x.RuleCode).HasMaxLength(40).IsRequired();
            p.Property(x => x.Values).HasMaxLength(AnalyticsParameterSet.ValuesMaxLength).IsRequired();
            p.Property(x => x.SourceReference).HasMaxLength(AnalyticsParameterSet.ReferenceMaxLength).IsRequired();
            p.Property(x => x.UpdatedByUserId).HasMaxLength(128).IsRequired();
            p.Property(x => x.RowVersion).IsRowVersion();
            p.HasIndex(x => new { x.EngagementId, x.RuleCode }).IsUnique();

            var run = mb.Entity<AnalyticsRun>().ToTable("Runs", "ana");
            run.Property(x => x.RuleCode).HasMaxLength(40).IsRequired();
            run.Property(x => x.RuleVersion).HasMaxLength(40).IsRequired();
            run.Property(x => x.EngineVersion).HasMaxLength(40).IsRequired();
            run.Property(x => x.DatasetVersion).HasMaxLength(40).IsRequired();
            run.Property(x => x.Message).HasMaxLength(AnalyticsRun.MessageMaxLength);
            run.Property(x => x.Parameters).HasMaxLength(AnalyticsRun.ParametersMaxLength);
            run.Property(x => x.ParameterSource).HasMaxLength(AnalyticsParameterSet.ReferenceMaxLength);
            run.Property(x => x.ParametersSha256).HasMaxLength(64).IsFixedLength().IsRequired();
            run.Property(x => x.ResultSha256).HasMaxLength(64).IsFixedLength().IsRequired();
            run.Property(x => x.EvidenceSha256).HasMaxLength(64).IsFixedLength();
            run.Property(x => x.RunByUserId).HasMaxLength(128).IsRequired();
            run.HasIndex(x => new { x.EngagementId, x.Number }).IsUnique();

            var ri = mb.Entity<AnalyticsRunInput>().ToTable("RunInputs", "ana").HasKey(x => new { x.RunId, x.ImportId });
            ri.Property(x => x.FileSha256).HasMaxLength(64).IsFixedLength().IsRequired();
            ri.Property(x => x.RowsSha256).HasMaxLength(64).IsFixedLength().IsRequired();

            var e = mb.Entity<AnalyticsException>().ToTable("Exceptions", "ana");
            e.Property(x => x.RuleCode).HasMaxLength(40).IsRequired();
            e.Property(x => x.RuleVersion).HasMaxLength(40).IsRequired();
            e.Property(x => x.Title).HasMaxLength(AnalyticsException.TitleMaxLength).IsRequired();
            e.Property(x => x.Rationale).HasMaxLength(AnalyticsException.TextMaxLength).IsRequired();
            e.Property(x => x.Features).HasMaxLength(AnalyticsException.TextMaxLength);
            e.Property(x => x.DispositionNote).HasMaxLength(AnalyticsException.TextMaxLength);
            e.Property(x => x.DispositionReference).HasMaxLength(AnalyticsException.ReferenceMaxLength);
            e.Property(x => x.DispositionByUserId).HasMaxLength(128);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.RunId, x.Sequence }).IsUnique();
            e.HasIndex(x => x.EngagementId);

            var es = mb.Entity<AnalyticsExceptionSource>().ToTable("ExceptionSources", "ana");
            es.Property(x => x.FileName).HasMaxLength(AnalyticsImport.NameMaxLength).IsRequired();
            es.Property(x => x.Sheet).HasMaxLength(AnalyticsImport.ShortMaxLength);
            es.Property(x => x.TransactionKey).HasMaxLength(AnalyticsImportRow.KeyMaxLength);
            es.HasIndex(x => x.ExceptionId);
            es.HasIndex(x => new { x.ImportId, x.RowNumber });

            var s = mb.Entity<AnalyticsSample>().ToTable("Samples", "ana");
            s.Property(x => x.AmountField).HasMaxLength(40);
            s.Property(x => x.PopulationSha256).HasMaxLength(64).IsFixedLength().IsRequired();
            s.Property(x => x.SamplerVersion).HasMaxLength(40).IsRequired();
            s.Property(x => x.EngineVersion).HasMaxLength(40).IsRequired();
            s.Property(x => x.Rationale).HasMaxLength(AnalyticsSample.TextMaxLength).IsRequired();
            s.Property(x => x.DrawnByUserId).HasMaxLength(128).IsRequired();
            s.HasIndex(x => new { x.EngagementId, x.Number }).IsUnique();

            var sr = mb.Entity<AnalyticsSampleRow>().ToTable("SampleRows", "ana").HasKey(x => new { x.SampleId, x.Sequence });
            sr.Property(x => x.TransactionKey).HasMaxLength(AnalyticsImportRow.KeyMaxLength);

            var t = mb.Entity<AnalyticsTriageSignal>().ToTable("TriageSignals", "ana");
            t.Property(x => x.Version).HasMaxLength(40).IsRequired();
            t.Property(x => x.Sheet).HasMaxLength(AnalyticsImport.ShortMaxLength);
            t.Property(x => x.TransactionKey).HasMaxLength(AnalyticsImportRow.KeyMaxLength);
            t.Property(x => x.GroupKey).HasMaxLength(AnalyticsImportRow.KeyMaxLength);
            t.Property(x => x.ComputedByUserId).HasMaxLength(128).IsRequired();
            t.HasIndex(x => x.ImportId);
        }

        private static void MapFindings(DbModelBuilder mb)
        {
            var f = mb.Entity<Finding>().ToTable("Findings", "fnd");
            f.Property(x => x.Title).HasMaxLength(Finding.TitleMaxLength).IsRequired();
            f.Property(x => x.Area).HasMaxLength(Finding.AreaMaxLength);
            f.Property(x => x.CriteriaNote).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.Condition).HasMaxLength(Finding.TextMaxLength).IsRequired();
            f.Property(x => x.Cause).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.CauseBasis).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.Effect).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.Recommendation).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.AiDraftJson).HasMaxLength(Finding.AiDraftMaxLength);
            f.Property(x => x.AiConfirmedByUserId).HasMaxLength(128);
            f.Property(x => x.PreparedByUserId).HasMaxLength(128).IsRequired();
            f.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            f.Property(x => x.UpdatedByUserId).HasMaxLength(128);
            f.Property(x => x.SubmittedByUserId).HasMaxLength(128);
            f.Property(x => x.ReturnNote).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.ApprovedByUserId).HasMaxLength(128);
            f.Property(x => x.IssuedByUserId).HasMaxLength(128);
            f.Property(x => x.ResponderUserId).HasMaxLength(128);
            f.Property(x => x.ResponseDueDate).HasColumnType("date");
            f.Property(x => x.EscalatedTo).HasMaxLength(Finding.ShortMaxLength);
            f.Property(x => x.EscalatedOn).HasColumnType("date");
            f.Property(x => x.EscalationReference).HasMaxLength(Finding.ShortMaxLength);
            f.Property(x => x.EscalationRecordedByUserId).HasMaxLength(128);
            f.Property(x => x.ClosedByUserId).HasMaxLength(128);
            f.Property(x => x.ClosureNote).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.WithdrawnByUserId).HasMaxLength(128);
            f.Property(x => x.WithdrawnReason).HasMaxLength(Finding.TextMaxLength);
            f.Property(x => x.RowVersion).IsRowVersion();
            f.HasIndex(x => new { x.EngagementId, x.Number }).IsUnique();
            f.HasIndex(x => x.ResponderUserId);

            var l = mb.Entity<FindingLink>().ToTable("FindingLinks", "fnd").HasKey(x => new { x.FindingId, x.Kind, x.TargetId });
            l.Property(x => x.LinkedByUserId).HasMaxLength(128).IsRequired();

            mb.Entity<FindingClause>().ToTable("FindingClauses", "fnd").HasKey(x => new { x.FindingId, x.ClauseId });

            var n = mb.Entity<FindingReviewNote>().ToTable("ReviewNotes", "fnd");
            n.Property(x => x.Text).HasMaxLength(FindingReviewNote.TextMaxLength).IsRequired();
            n.Property(x => x.RaisedByUserId).HasMaxLength(128).IsRequired();
            n.Property(x => x.Response).HasMaxLength(FindingReviewNote.TextMaxLength);
            n.Property(x => x.RespondedByUserId).HasMaxLength(128);
            n.Property(x => x.ClearedByUserId).HasMaxLength(128);
            n.HasIndex(x => x.FindingId);

            var r = mb.Entity<FindingResponse>().ToTable("Responses", "fnd");
            r.Property(x => x.Text).HasMaxLength(FindingResponse.TextMaxLength).IsRequired();
            r.Property(x => x.ReceivedFrom).HasMaxLength(FindingResponse.ShortMaxLength);
            r.Property(x => x.RecordedByUserId).HasMaxLength(128).IsRequired();
            r.HasIndex(x => x.FindingId);

            var a = mb.Entity<RemediationAction>().ToTable("RemediationActions", "fnd");
            a.Property(x => x.Description).HasMaxLength(RemediationAction.TextMaxLength).IsRequired();
            a.Property(x => x.Owner).HasMaxLength(RemediationAction.ShortMaxLength);
            a.Property(x => x.OwnerRole).HasMaxLength(RemediationAction.ShortMaxLength);
            a.Property(x => x.TargetDate).HasColumnType("date");
            a.Property(x => x.ImplementedNote).HasMaxLength(RemediationAction.TextMaxLength);
            a.Property(x => x.ImplementedByUserId).HasMaxLength(128);
            a.Property(x => x.VerificationNote).HasMaxLength(RemediationAction.TextMaxLength);
            a.Property(x => x.RiskAcceptanceReference).HasMaxLength(RemediationAction.ShortMaxLength);
            a.Property(x => x.ClosedByUserId).HasMaxLength(128);
            a.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            a.Property(x => x.UpdatedByUserId).HasMaxLength(128);
            a.Property(x => x.RowVersion).IsRowVersion();
            a.HasIndex(x => new { x.FindingId, x.Sequence }).IsUnique();

            var rp = mb.Entity<AuditReport>().ToTable("Reports", "fnd");
            rp.Property(x => x.ExecutiveSummary).HasMaxLength(AuditReport.TextMaxLength);
            rp.Property(x => x.AiDraftSummary).HasMaxLength(AuditReport.TextMaxLength);
            rp.Property(x => x.Limitations).HasMaxLength(AuditReport.TextMaxLength);
            rp.Property(x => x.ContentHtml).IsMaxLength();
            rp.Property(x => x.ContentSha256).HasMaxLength(64).IsFixedLength();
            rp.Property(x => x.GeneratedByUserId).HasMaxLength(128);
            rp.Property(x => x.SignedByUserId).HasMaxLength(128);
            rp.Property(x => x.SignOffNote).HasMaxLength(AuditReport.NoteMaxLength);
            rp.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            rp.Property(x => x.RowVersion).IsRowVersion();
            rp.HasIndex(x => new { x.EngagementId, x.Version }).IsUnique();
        }

        private static void MapAudit(DbModelBuilder mb)
        {
            var ev = mb.Entity<AuditEvent>().ToTable("AuditEvents", "sec");
            ev.Property(e => e.Action).HasMaxLength(AuditEvent.ActionMaxLength).IsRequired();
            ev.Property(e => e.EntityType).HasMaxLength(AuditEvent.EntityTypeMaxLength);
            ev.Property(e => e.EntityId).HasMaxLength(AuditEvent.EntityIdMaxLength);
            ev.Property(e => e.ActorUserId).HasMaxLength(128);
            ev.Property(e => e.Details).HasMaxLength(AuditEvent.DetailsMaxLength);
            ev.Property(e => e.PreviousHash).HasMaxLength(AuditEvent.HashLength).IsFixedLength();
            ev.Property(e => e.Hash).HasMaxLength(AuditEvent.HashLength).IsFixedLength().IsRequired();
            ev.HasIndex(e => new { e.OrganisationId, e.EntityType, e.EntityId });
            // Deliberately no foreign keys: the audit trail must outlive and never block the rows it describes.
            // (Foreign keys for the other tables are declared in migrations with AddForeignKey, because the
            // domain POCOs have no navigation properties.)
        }
    }
}
