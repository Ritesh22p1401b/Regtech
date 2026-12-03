namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class Phase6_AgentWorkflows : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "agent.Approvals",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        RunId = c.Guid(nullable: false),
                        StepId = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Kind = c.Int(nullable: false),
                        Status = c.Int(nullable: false),
                        PayloadJson = c.String(nullable: false),
                        Summary = c.String(nullable: false, maxLength: 1000),
                        InjectionSuspected = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        DecidedByUserId = c.String(maxLength: 128),
                        DecidedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        DecisionNote = c.String(maxLength: 1000),
                        CreatedEntityId = c.Guid(),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.RunId)
                .Index(t => new { t.EngagementId, t.Status });
            
            CreateTable(
                "agent.Citations",
                c => new
                    {
                        RunId = c.Guid(nullable: false),
                        ClauseId = c.Guid(nullable: false),
                        CitationText = c.String(nullable: false, maxLength: 500),
                    })
                .PrimaryKey(t => new { t.RunId, t.ClauseId });
            
            CreateTable(
                "agent.Runs",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        ParentRunId = c.Guid(),
                        Agent = c.Int(nullable: false),
                        Task = c.String(nullable: false, maxLength: 2000),
                        Status = c.Int(nullable: false),
                        StatusReason = c.String(maxLength: 500),
                        InitiatedByUserId = c.String(nullable: false, maxLength: 128),
                        StartedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CompletedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        RunningSinceUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ProfileId = c.Guid(nullable: false),
                        ConnectionId = c.Guid(nullable: false),
                        ProviderKind = c.Int(nullable: false),
                        ModelId = c.String(maxLength: 200),
                        PromptVersion = c.String(nullable: false, maxLength: 64),
                        PromptSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        StepCount = c.Int(nullable: false),
                        StepBudget = c.Int(nullable: false),
                        HighestClassification = c.Int(nullable: false),
                        FinalSummary = c.String(),
                        RejectedCitationCount = c.Int(nullable: false),
                        InjectionSuspected = c.Boolean(nullable: false),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.StartedUtc })
                .Index(t => t.ParentRunId);
            
            CreateTable(
                "agent.Steps",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        RunId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        Kind = c.Int(nullable: false),
                        ToolName = c.String(maxLength: 64),
                        ModelOutput = c.String(maxLength: 4000),
                        ArgumentsJson = c.String(maxLength: 2000),
                        Reason = c.String(maxLength: 500),
                        Outcome = c.Int(nullable: false),
                        ResultText = c.String(),
                        SurfacedReferences = c.String(maxLength: 4000),
                        ExecutionLogId = c.Guid(),
                        ChildRunId = c.Guid(),
                        ApprovalId = c.Guid(),
                        InjectionSuspected = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.RunId, t.Sequence }, unique: true);

            // ---- Hand-written: foreign keys (the POCOs have no navigation properties), FK indexes and checks.
            // No cascades. Steps.ApprovalId has no FK (Approvals.StepId points the other way; inserts stay ordered).
            AddForeignKey("agent.Runs", "OrganisationId", "org.Organisations", "Id", name: "FK_AgentRuns_Organisations");
            AddForeignKey("agent.Runs", "EngagementId", "audit.Engagements", "Id", name: "FK_AgentRuns_Engagements");
            AddForeignKey("agent.Runs", "ParentRunId", "agent.Runs", "Id", name: "FK_AgentRuns_Parent");
            AddForeignKey("agent.Runs", "ProfileId", "ai.ModelProfiles", "Id", name: "FK_AgentRuns_Profiles");
            AddForeignKey("agent.Runs", "ConnectionId", "ai.ProviderConnections", "Id", name: "FK_AgentRuns_Connections");
            AddForeignKey("agent.Steps", "RunId", "agent.Runs", "Id", name: "FK_AgentSteps_Runs");
            AddForeignKey("agent.Steps", "ChildRunId", "agent.Runs", "Id", name: "FK_AgentSteps_ChildRuns");
            AddForeignKey("agent.Steps", "ExecutionLogId", "ai.ExecutionLogs", "Id", name: "FK_AgentSteps_ExecutionLogs");
            AddForeignKey("agent.Approvals", "RunId", "agent.Runs", "Id", name: "FK_AgentApprovals_Runs");
            AddForeignKey("agent.Approvals", "StepId", "agent.Steps", "Id", name: "FK_AgentApprovals_Steps");
            AddForeignKey("agent.Approvals", "OrganisationId", "org.Organisations", "Id", name: "FK_AgentApprovals_Organisations");
            AddForeignKey("agent.Approvals", "EngagementId", "audit.Engagements", "Id", name: "FK_AgentApprovals_Engagements");
            AddForeignKey("agent.Citations", "RunId", "agent.Runs", "Id", name: "FK_AgentCitations_Runs");
            AddForeignKey("agent.Citations", "ClauseId", "reg.Clauses", "Id", name: "FK_AgentCitations_Clauses");
            CreateIndex("agent.Runs", "ProfileId", name: "IX_AgentRuns_ProfileId");
            CreateIndex("agent.Runs", "ConnectionId", name: "IX_AgentRuns_ConnectionId");
            CreateIndex("agent.Steps", "ChildRunId", name: "IX_AgentSteps_ChildRunId");
            CreateIndex("agent.Steps", "ExecutionLogId", name: "IX_AgentSteps_ExecutionLogId");
            CreateIndex("agent.Approvals", "StepId", name: "IX_AgentApprovals_StepId");
            CreateIndex("agent.Citations", "ClauseId", name: "IX_AgentCitations_ClauseId");

            Sql("ALTER TABLE agent.Runs ADD CONSTRAINT CK_AgentRuns_Values CHECK (Agent BETWEEN 1 AND 11 AND Status BETWEEN 1 AND 6 AND ProviderKind BETWEEN 1 AND 5 AND StepBudget BETWEEN 1 AND 16 AND StepCount BETWEEN 0 AND StepBudget AND HighestClassification IN (0, 1, 2, 4, 8, 16) AND RejectedCitationCount >= 0)");
            Sql("ALTER TABLE agent.Runs ADD CONSTRAINT CK_AgentRuns_Completion CHECK ((Status IN (4, 5, 6) AND CompletedUtc IS NOT NULL) OR (Status IN (1, 2, 3) AND CompletedUtc IS NULL))");
            Sql("ALTER TABLE agent.Runs ADD CONSTRAINT CK_AgentRuns_PromptHash CHECK (LEN(PromptSha256) = 64 AND PromptSha256 NOT LIKE '%[^0-9a-f]%')");
            Sql("ALTER TABLE agent.Steps ADD CONSTRAINT CK_AgentSteps_Values CHECK (Sequence >= 1 AND Kind BETWEEN 1 AND 5 AND Outcome BETWEEN 1 AND 7)");
            Sql("ALTER TABLE agent.Steps ADD CONSTRAINT CK_AgentSteps_ResultLength CHECK (ResultText IS NULL OR LEN(ResultText) <= 6000)");
            Sql("ALTER TABLE agent.Runs ADD CONSTRAINT CK_AgentRuns_SummaryLength CHECK (FinalSummary IS NULL OR LEN(FinalSummary) <= 8000)");
            Sql("ALTER TABLE agent.Approvals ADD CONSTRAINT CK_AgentApprovals_Values CHECK (Kind BETWEEN 1 AND 4 AND Status BETWEEN 1 AND 4 AND LEN(PayloadJson) <= 8000)");
            Sql("ALTER TABLE agent.Approvals ADD CONSTRAINT CK_AgentApprovals_Decision CHECK ((Status = 1 AND DecidedUtc IS NULL AND DecidedByUserId IS NULL) OR (Status IN (2, 3) AND DecidedUtc IS NOT NULL AND DecidedByUserId IS NOT NULL) OR (Status = 4 AND DecidedUtc IS NOT NULL))");
            
        }
        
        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up().
            Sql("ALTER TABLE agent.Approvals DROP CONSTRAINT CK_AgentApprovals_Decision");
            Sql("ALTER TABLE agent.Approvals DROP CONSTRAINT CK_AgentApprovals_Values");
            Sql("ALTER TABLE agent.Runs DROP CONSTRAINT CK_AgentRuns_SummaryLength");
            Sql("ALTER TABLE agent.Steps DROP CONSTRAINT CK_AgentSteps_ResultLength");
            Sql("ALTER TABLE agent.Steps DROP CONSTRAINT CK_AgentSteps_Values");
            Sql("ALTER TABLE agent.Runs DROP CONSTRAINT CK_AgentRuns_PromptHash");
            Sql("ALTER TABLE agent.Runs DROP CONSTRAINT CK_AgentRuns_Completion");
            Sql("ALTER TABLE agent.Runs DROP CONSTRAINT CK_AgentRuns_Values");
            DropIndex("agent.Citations", "IX_AgentCitations_ClauseId");
            DropIndex("agent.Approvals", "IX_AgentApprovals_StepId");
            DropIndex("agent.Steps", "IX_AgentSteps_ExecutionLogId");
            DropIndex("agent.Steps", "IX_AgentSteps_ChildRunId");
            DropIndex("agent.Runs", "IX_AgentRuns_ConnectionId");
            DropIndex("agent.Runs", "IX_AgentRuns_ProfileId");
            DropForeignKey("agent.Citations", "FK_AgentCitations_Clauses");
            DropForeignKey("agent.Citations", "FK_AgentCitations_Runs");
            DropForeignKey("agent.Approvals", "FK_AgentApprovals_Engagements");
            DropForeignKey("agent.Approvals", "FK_AgentApprovals_Organisations");
            DropForeignKey("agent.Approvals", "FK_AgentApprovals_Steps");
            DropForeignKey("agent.Approvals", "FK_AgentApprovals_Runs");
            DropForeignKey("agent.Steps", "FK_AgentSteps_ExecutionLogs");
            DropForeignKey("agent.Steps", "FK_AgentSteps_ChildRuns");
            DropForeignKey("agent.Steps", "FK_AgentSteps_Runs");
            DropForeignKey("agent.Runs", "FK_AgentRuns_Connections");
            DropForeignKey("agent.Runs", "FK_AgentRuns_Profiles");
            DropForeignKey("agent.Runs", "FK_AgentRuns_Parent");
            DropForeignKey("agent.Runs", "FK_AgentRuns_Engagements");
            DropForeignKey("agent.Runs", "FK_AgentRuns_Organisations");

            // ---- Scaffolded.
            DropIndex("agent.Steps", new[] { "RunId", "Sequence" });
            DropIndex("agent.Runs", new[] { "ParentRunId" });
            DropIndex("agent.Runs", new[] { "EngagementId", "StartedUtc" });
            DropIndex("agent.Approvals", new[] { "EngagementId", "Status" });
            DropIndex("agent.Approvals", new[] { "RunId" });
            DropTable("agent.Steps");
            DropTable("agent.Runs");
            DropTable("agent.Citations");
            DropTable("agent.Approvals");
        }
    }
}
