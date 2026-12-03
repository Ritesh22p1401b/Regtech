namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    using System.Linq;
    
    public partial class Phase10_Findings : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "fnd.Reports",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Version = c.Int(nullable: false),
                        Template = c.Int(nullable: false),
                        Status = c.Int(nullable: false),
                        ExecutiveSummary = c.String(),
                        SummaryAdoptedFromAi = c.Boolean(nullable: false),
                        AiDraftSummary = c.String(),
                        AiDraftApprovalId = c.Guid(),
                        Limitations = c.String(),
                        ContentHtml = c.String(),
                        ContentSha256 = c.String(maxLength: 64, fixedLength: true),
                        UnresolvedCount = c.Int(nullable: false),
                        GeneratedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        GeneratedByUserId = c.String(maxLength: 128),
                        SignedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SignedByUserId = c.String(maxLength: 128),
                        SignOffNote = c.String(maxLength: 2000),
                        SupersededUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.Version }, unique: true);
            
            CreateTable(
                "fnd.FindingClauses",
                c => new
                    {
                        FindingId = c.Guid(nullable: false),
                        ClauseId = c.Guid(nullable: false),
                    })
                .PrimaryKey(t => new { t.FindingId, t.ClauseId });
            
            CreateTable(
                "fnd.FindingLinks",
                c => new
                    {
                        FindingId = c.Guid(nullable: false),
                        Kind = c.Int(nullable: false),
                        TargetId = c.Guid(nullable: false),
                        LinkedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        LinkedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => new { t.FindingId, t.Kind, t.TargetId });
            
            CreateTable(
                "fnd.Responses",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        FindingId = c.Guid(nullable: false),
                        Stance = c.Int(nullable: false),
                        Text = c.String(nullable: false, maxLength: 4000),
                        Source = c.Int(nullable: false),
                        ReceivedFrom = c.String(maxLength: 300),
                        RecordedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        RecordedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.FindingId);
            
            CreateTable(
                "fnd.ReviewNotes",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        FindingId = c.Guid(nullable: false),
                        Text = c.String(nullable: false, maxLength: 2000),
                        Status = c.Int(nullable: false),
                        RaisedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        RaisedByUserId = c.String(nullable: false, maxLength: 128),
                        Response = c.String(maxLength: 2000),
                        RespondedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        RespondedByUserId = c.String(maxLength: 128),
                        ClearedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ClearedByUserId = c.String(maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.FindingId);
            
            CreateTable(
                "fnd.Findings",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Number = c.Int(nullable: false),
                        Title = c.String(nullable: false, maxLength: 300),
                        BusinessUnitId = c.Guid(),
                        Area = c.String(maxLength: 200),
                        CriteriaNote = c.String(maxLength: 4000),
                        Condition = c.String(nullable: false, maxLength: 4000),
                        Cause = c.String(maxLength: 4000),
                        CauseBasis = c.String(maxLength: 4000),
                        Effect = c.String(maxLength: 4000),
                        Recommendation = c.String(maxLength: 4000),
                        Rating = c.Int(nullable: false),
                        Serious = c.Boolean(nullable: false),
                        SuspectedIrregularity = c.Boolean(nullable: false),
                        RepeatOfFindingId = c.Guid(),
                        Origin = c.Int(nullable: false),
                        AiApprovalId = c.Guid(),
                        AiDraftJson = c.String(),
                        AiConfirmedByUserId = c.String(maxLength: 128),
                        AiConfirmedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        EditedSinceAiDraft = c.Boolean(nullable: false),
                        Status = c.Int(nullable: false),
                        PreparedByUserId = c.String(nullable: false, maxLength: 128),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        SubmittedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SubmittedByUserId = c.String(maxLength: 128),
                        ReturnNote = c.String(maxLength: 4000),
                        ApprovedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ApprovedByUserId = c.String(maxLength: 128),
                        IssuedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        IssuedByUserId = c.String(maxLength: 128),
                        ResponderUserId = c.String(maxLength: 128),
                        ResponseDueDate = c.DateTime(storeType: "date"),
                        EscalatedTo = c.String(maxLength: 500),
                        EscalatedOn = c.DateTime(storeType: "date"),
                        EscalationReference = c.String(maxLength: 500),
                        EscalationRecordedByUserId = c.String(maxLength: 128),
                        ClosedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ClosedByUserId = c.String(maxLength: 128),
                        ClosureNote = c.String(maxLength: 4000),
                        WithdrawnUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        WithdrawnByUserId = c.String(maxLength: 128),
                        WithdrawnReason = c.String(maxLength: 4000),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.Number }, unique: true)
                .Index(t => t.ResponderUserId);
            
            CreateTable(
                "fnd.RemediationActions",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        FindingId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        Description = c.String(nullable: false, maxLength: 2000),
                        Owner = c.String(maxLength: 200),
                        OwnerRole = c.String(maxLength: 200),
                        TargetDate = c.DateTime(storeType: "date"),
                        Status = c.Int(nullable: false),
                        FromAi = c.Boolean(nullable: false),
                        AiApprovalId = c.Guid(),
                        ImplementedNote = c.String(maxLength: 2000),
                        ImplementedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ImplementedByUserId = c.String(maxLength: 128),
                        VerificationNote = c.String(maxLength: 2000),
                        VerificationEvidenceFileId = c.Guid(),
                        RiskAcceptanceReference = c.String(maxLength: 200),
                        ClosedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ClosedByUserId = c.String(maxLength: 128),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.FindingId, t.Sequence }, unique: true);

            // ---- Hand-written: foreign keys (no cascades) and CHECK constraints that hold whatever the application does.
            foreach (var fk in ForeignKeys)
                AddForeignKey("fnd." + fk[0], fk[1], fk[2], "Id", name: fk[3]);
            foreach (var ck in Checks)
                Sql("ALTER TABLE fnd." + ck[0] + " ADD CONSTRAINT " + ck[1] + " CHECK (" + ck[2] + ")");

            // Agent approvals gain kinds 6 (report summary) and 7 (remediation action). The constraint is replaced; no row changes.
            Sql("ALTER TABLE agent.Approvals DROP CONSTRAINT CK_AgentApprovals_Values");
            Sql("ALTER TABLE agent.Approvals ADD CONSTRAINT CK_AgentApprovals_Values CHECK (Kind BETWEEN 1 AND 7 AND Status BETWEEN 1 AND 4 AND LEN(PayloadJson) <= 8000)");
        }

        // table, column, principal table, constraint name. FindingLinks.TargetId is polymorphic and checked by the service.
        private static readonly string[][] ForeignKeys =
        {
            new[] { "Findings", "OrganisationId", "org.Organisations", "FK_Findings_Organisations" },
            new[] { "Findings", "EngagementId", "audit.Engagements", "FK_Findings_Engagements" },
            new[] { "Findings", "BusinessUnitId", "org.BusinessUnits", "FK_Findings_BusinessUnits" },
            new[] { "Findings", "RepeatOfFindingId", "fnd.Findings", "FK_Findings_RepeatOf" },
            new[] { "Findings", "AiApprovalId", "agent.Approvals", "FK_Findings_AgentApprovals" },
            new[] { "FindingLinks", "FindingId", "fnd.Findings", "FK_FindingLinks_Findings" },
            new[] { "FindingClauses", "FindingId", "fnd.Findings", "FK_FindingClauses_Findings" },
            new[] { "FindingClauses", "ClauseId", "reg.Clauses", "FK_FindingClauses_Clauses" },
            new[] { "ReviewNotes", "FindingId", "fnd.Findings", "FK_FindingReviewNotes_Findings" },
            new[] { "Responses", "FindingId", "fnd.Findings", "FK_Responses_Findings" },
            new[] { "RemediationActions", "FindingId", "fnd.Findings", "FK_RemediationActions_Findings" },
            new[] { "RemediationActions", "AiApprovalId", "agent.Approvals", "FK_RemediationActions_AgentApprovals" },
            new[] { "RemediationActions", "VerificationEvidenceFileId", "evid.EvidenceFiles", "FK_RemediationActions_EvidenceFiles" },
            new[] { "Reports", "OrganisationId", "org.Organisations", "FK_Reports_Organisations" },
            new[] { "Reports", "EngagementId", "audit.Engagements", "FK_Reports_Engagements" },
        };

        // table, constraint name, condition
        private static readonly string[][] Checks =
        {
            new[] { "Findings", "CK_Findings_Values", "Number >= 1 AND Status BETWEEN 1 AND 7 AND Origin IN (1, 2) AND Rating BETWEEN 1 AND 3 AND (Cause IS NULL OR CauseBasis IS NOT NULL) AND (Origin = 1 OR (AiDraftJson IS NOT NULL AND AiApprovalId IS NOT NULL))" },
            // Final judgement: approved by someone other than the preparer, the submitter and the person who confirmed an AI suggestion.
            new[] { "Findings", "CK_Findings_Approved", "Status IN (1, 2, 7) OR (ApprovedByUserId IS NOT NULL AND ApprovedByUserId <> PreparedByUserId AND ApprovedByUserId <> ISNULL(SubmittedByUserId, N'') AND ApprovedByUserId <> ISNULL(AiConfirmedByUserId, N'') AND (Origin = 1 OR AiConfirmedByUserId IS NOT NULL))" },
            // Issued only with a responder and due date, and serious / suspected-irregularity findings only after escalation is recorded.
            new[] { "Findings", "CK_Findings_Issued", "Status NOT IN (4, 5, 6) OR (IssuedByUserId IS NOT NULL AND ResponderUserId IS NOT NULL AND ResponseDueDate IS NOT NULL AND ((Serious = 0 AND SuspectedIrregularity = 0) OR (EscalatedOn IS NOT NULL AND EscalatedTo IS NOT NULL)))" },
            new[] { "Findings", "CK_Findings_Closed", "Status <> 6 OR ClosedByUserId IS NOT NULL" },
            new[] { "Findings", "CK_Findings_Withdrawn", "Status <> 7 OR (WithdrawnByUserId IS NOT NULL AND WithdrawnReason IS NOT NULL)" },
            new[] { "FindingLinks", "CK_FindingLinks_Kind", "Kind BETWEEN 1 AND 5" },
            new[] { "ReviewNotes", "CK_FindingReviewNotes_Values", "Status BETWEEN 1 AND 3 AND (Status <> 3 OR (ClearedByUserId IS NOT NULL AND ClearedByUserId <> ISNULL(RespondedByUserId, N'')))" },
            new[] { "Responses", "CK_Responses_Values", "Stance BETWEEN 1 AND 3 AND Source IN (1, 2) AND (Source = 1 OR ReceivedFrom IS NOT NULL)" },
            // Closure is verified by someone other than the person who marked it implemented; risk acceptance needs a reference.
            new[] { "RemediationActions", "CK_RemediationActions_Values", "Sequence >= 1 AND Status BETWEEN 1 AND 5 AND (FromAi = 0 OR AiApprovalId IS NOT NULL)" +
                " AND (Status <> 4 OR (ClosedByUserId IS NOT NULL AND VerificationNote IS NOT NULL AND ClosedByUserId <> ISNULL(ImplementedByUserId, N'')))" +
                " AND (Status <> 5 OR (ClosedByUserId IS NOT NULL AND RiskAcceptanceReference IS NOT NULL))" },
            new[] { "Reports", "CK_Reports_Values", "Version >= 1 AND Template IN (1, 2) AND Status BETWEEN 1 AND 3" },
            // Signed by someone other than the person who generated the content, with the required sections present.
            new[] { "Reports", "CK_Reports_Signed", "Status = 1 OR (SignedByUserId IS NOT NULL AND SignedUtc IS NOT NULL AND ContentHtml IS NOT NULL AND ContentSha256 IS NOT NULL AND Limitations IS NOT NULL AND ExecutiveSummary IS NOT NULL AND SignedByUserId <> ISNULL(GeneratedByUserId, N''))" },
        };

        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up(). Restoring the Phase 8 constraint fails while kind 6/7 approvals exist
            // (deliberately: Down never deletes data).
            Sql("ALTER TABLE agent.Approvals DROP CONSTRAINT CK_AgentApprovals_Values");
            Sql("ALTER TABLE agent.Approvals ADD CONSTRAINT CK_AgentApprovals_Values CHECK (Kind BETWEEN 1 AND 5 AND Status BETWEEN 1 AND 4 AND LEN(PayloadJson) <= 8000)");
            foreach (var ck in Enumerable.Reverse(Checks))
                Sql("ALTER TABLE fnd." + ck[0] + " DROP CONSTRAINT " + ck[1]);
            foreach (var fk in Enumerable.Reverse(ForeignKeys))
                DropForeignKey("fnd." + fk[0], fk[3]);

            DropIndex("fnd.RemediationActions", new[] { "FindingId", "Sequence" });
            DropIndex("fnd.Findings", new[] { "ResponderUserId" });
            DropIndex("fnd.Findings", new[] { "EngagementId", "Number" });
            DropIndex("fnd.ReviewNotes", new[] { "FindingId" });
            DropIndex("fnd.Responses", new[] { "FindingId" });
            DropIndex("fnd.Reports", new[] { "EngagementId", "Version" });
            DropTable("fnd.RemediationActions");
            DropTable("fnd.Findings");
            DropTable("fnd.ReviewNotes");
            DropTable("fnd.Responses");
            DropTable("fnd.FindingLinks");
            DropTable("fnd.FindingClauses");
            DropTable("fnd.Reports");
        }
    }
}
