using System;
using System.Data.Entity;
using System.Data.Entity.ModelConfiguration.Conventions;
using Microsoft.AspNet.Identity.EntityFramework;
using Regtech.Domain.Agents;
using Regtech.Domain.Ai;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Regulatory;
using Regtech.Domain.Evidence;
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
