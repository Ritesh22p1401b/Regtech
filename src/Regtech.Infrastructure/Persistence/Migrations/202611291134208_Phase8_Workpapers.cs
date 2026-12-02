namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    using System.Linq;

    public partial class Phase8_Workpapers : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "wp.AuditorAssignments",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        AuditorId = c.Guid(nullable: false),
                        BusinessUnitId = c.Guid(nullable: false),
                        StartDate = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        EndDate = c.DateTime(precision: 7, storeType: "datetime2"),
                        Note = c.String(maxLength: 1000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.AuditorId);
            
            CreateTable(
                "wp.ConcurrentAuditors",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        Name = c.String(nullable: false, maxLength: 200),
                        Kind = c.Int(nullable: false),
                        DateOfBirth = c.DateTime(precision: 7, storeType: "datetime2"),
                        HomeBusinessUnitId = c.Guid(),
                        PartnerIsBankDirector = c.Boolean(nullable: false),
                        Note = c.String(maxLength: 1000),
                        IsActive = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.RegulatedEntityId);
            
            CreateTable(
                "wp.ConcurrentAuditPolicies",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        PolicyReference = c.String(nullable: false, maxLength: 300),
                        ApprovedOn = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        TenureBreakMonths = c.Int(nullable: false),
                        Note = c.String(maxLength: 2000),
                        UpdatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.RegulatedEntityId, unique: true);
            
            CreateTable(
                "wp.Procedures",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        Code = c.String(nullable: false, maxLength: 30),
                        Version = c.Int(nullable: false),
                        Area = c.String(nullable: false, maxLength: 200),
                        Title = c.String(nullable: false, maxLength: 300),
                        Objective = c.String(maxLength: 4000),
                        Criterion = c.String(maxLength: 4000),
                        RequiredEvidence = c.String(maxLength: 4000),
                        Population = c.String(maxLength: 4000),
                        SamplingMethod = c.Int(nullable: false),
                        TestSteps = c.String(maxLength: 4000),
                        ExpectedResult = c.String(maxLength: 4000),
                        ExceptionConditions = c.String(maxLength: 4000),
                        Limitations = c.String(maxLength: 4000),
                        SourceNote = c.String(maxLength: 1000),
                        ClauseIds = c.String(maxLength: 400),
                        AuditTypes = c.String(maxLength: 100),
                        EntityCategories = c.String(maxLength: 100),
                        RequiresPhysicalVerification = c.Boolean(nullable: false),
                        ValueTolerance = c.Decimal(nullable: false, precision: 19, scale: 4),
                        Status = c.Int(nullable: false),
                        FromStarter = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        ApprovedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ApprovedByUserId = c.String(maxLength: 128),
                        RetiredUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        RetiredByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.OrganisationId, t.Code, t.Version }, unique: true);
            
            CreateTable(
                "wp.ReviewNotes",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        WorkpaperId = c.Guid(nullable: false),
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
                .Index(t => t.WorkpaperId);
            
            CreateTable(
                "wp.SampleItems",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        WorkpaperId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        PopulationIndex = c.Int(),
                        ItemReference = c.String(maxLength: 100),
                        ExpectedAmount = c.Decimal(precision: 19, scale: 4),
                        ObservedAmount = c.Decimal(precision: 19, scale: 4),
                        Result = c.Int(nullable: false),
                        ResultSource = c.Int(),
                        Note = c.String(maxLength: 1000),
                        EvidenceFileId = c.Guid(),
                        TestedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        TestedByUserId = c.String(maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.WorkpaperId, t.Sequence }, unique: true);
            
            CreateTable(
                "wp.WorkpaperEvidence",
                c => new
                    {
                        WorkpaperId = c.Guid(nullable: false),
                        EvidenceFileId = c.Guid(nullable: false),
                        LinkedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        LinkedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => new { t.WorkpaperId, t.EvidenceFileId });
            
            CreateTable(
                "wp.Exceptions",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        WorkpaperId = c.Guid(nullable: false),
                        SampleItemId = c.Guid(),
                        Description = c.String(nullable: false, maxLength: 2000),
                        Severity = c.Int(nullable: false),
                        SuspectedIrregularity = c.Boolean(nullable: false),
                        Disposition = c.Int(nullable: false),
                        DispositionNote = c.String(maxLength: 2000),
                        DispositionReference = c.String(maxLength: 200),
                        DispositionDate = c.DateTime(precision: 7, storeType: "datetime2"),
                        DispositionByUserId = c.String(maxLength: 128),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.WorkpaperId);
            
            CreateTable(
                "wp.Workpapers",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Number = c.Int(nullable: false),
                        ProcedureId = c.Guid(nullable: false),
                        ProgrammeStepId = c.Guid(),
                        BusinessUnitId = c.Guid(),
                        Title = c.String(nullable: false, maxLength: 300),
                        PopulationDescription = c.String(maxLength: 4000),
                        PopulationSource = c.String(maxLength: 500),
                        PopulationSize = c.Int(),
                        CompletenessNote = c.String(maxLength: 4000),
                        SamplingMethod = c.Int(nullable: false),
                        SampleSize = c.Int(),
                        SampleSeed = c.Int(),
                        SamplingEngineVersion = c.String(maxLength: 40),
                        SamplingRationale = c.String(maxLength: 4000),
                        SampleDrawnUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SampleDrawnByUserId = c.String(maxLength: 128),
                        ClauseIds = c.String(maxLength: 400),
                        Narrative = c.String(),
                        NarrativeAdoptedFromAi = c.Boolean(nullable: false),
                        AiDraftNarrative = c.String(),
                        AiDraftApprovalId = c.Guid(),
                        PhysicalVerifiedByUserId = c.String(maxLength: 128),
                        PhysicalVerifiedOn = c.DateTime(precision: 7, storeType: "datetime2"),
                        PhysicalVerificationPlace = c.String(maxLength: 500),
                        PhysicalVerificationNote = c.String(maxLength: 4000),
                        PhysicalVerificationRecordedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        Status = c.Int(nullable: false),
                        Outcome = c.Int(nullable: false),
                        TestedCount = c.Int(),
                        ExceptionCount = c.Int(),
                        ResultSha256 = c.String(maxLength: 64, fixedLength: true),
                        ReturnNote = c.String(maxLength: 4000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        SubmittedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SubmittedByUserId = c.String(maxLength: 128),
                        ReviewedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ReviewedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.Number }, unique: true);

            // ---- Hand-written: foreign keys (no cascades) and CHECK constraints that hold whatever the application does.
            foreach (var fk in ForeignKeys)
                AddForeignKey("wp." + fk[0], fk[1], fk[2], "Id", name: fk[3]);
            foreach (var ck in Checks)
                Sql("ALTER TABLE wp." + ck[0] + " ADD CONSTRAINT " + ck[1] + " CHECK (" + ck[2] + ")");

            // Agent approvals gain kind 5 (workpaper narrative). The constraint is replaced; no row changes.
            Sql("ALTER TABLE agent.Approvals DROP CONSTRAINT CK_AgentApprovals_Values");
            Sql("ALTER TABLE agent.Approvals ADD CONSTRAINT CK_AgentApprovals_Values CHECK (Kind BETWEEN 1 AND 5 AND Status BETWEEN 1 AND 4 AND LEN(PayloadJson) <= 8000)");
        }

        // table, column, principal table, constraint name
        private static readonly string[][] ForeignKeys =
        {
            new[] { "Procedures", "OrganisationId", "org.Organisations", "FK_Procedures_Organisations" },
            new[] { "Workpapers", "OrganisationId", "org.Organisations", "FK_Workpapers_Organisations" },
            new[] { "Workpapers", "EngagementId", "audit.Engagements", "FK_Workpapers_Engagements" },
            new[] { "Workpapers", "ProcedureId", "wp.Procedures", "FK_Workpapers_Procedures" },
            new[] { "Workpapers", "ProgrammeStepId", "risk.ProgrammeSteps", "FK_Workpapers_ProgrammeSteps" },
            new[] { "Workpapers", "BusinessUnitId", "org.BusinessUnits", "FK_Workpapers_BusinessUnits" },
            new[] { "Workpapers", "AiDraftApprovalId", "agent.Approvals", "FK_Workpapers_AgentApprovals" },
            new[] { "SampleItems", "WorkpaperId", "wp.Workpapers", "FK_SampleItems_Workpapers" },
            new[] { "SampleItems", "EvidenceFileId", "evid.EvidenceFiles", "FK_SampleItems_EvidenceFiles" },
            new[] { "Exceptions", "WorkpaperId", "wp.Workpapers", "FK_Exceptions_Workpapers" },
            new[] { "Exceptions", "SampleItemId", "wp.SampleItems", "FK_Exceptions_SampleItems" },
            new[] { "WorkpaperEvidence", "WorkpaperId", "wp.Workpapers", "FK_WorkpaperEvidence_Workpapers" },
            new[] { "WorkpaperEvidence", "EvidenceFileId", "evid.EvidenceFiles", "FK_WorkpaperEvidence_EvidenceFiles" },
            new[] { "ReviewNotes", "WorkpaperId", "wp.Workpapers", "FK_ReviewNotes_Workpapers" },
            new[] { "ConcurrentAuditPolicies", "OrganisationId", "org.Organisations", "FK_ConcurrentAuditPolicies_Organisations" },
            new[] { "ConcurrentAuditPolicies", "RegulatedEntityId", "org.RegulatedEntities", "FK_ConcurrentAuditPolicies_Entities" },
            new[] { "ConcurrentAuditors", "OrganisationId", "org.Organisations", "FK_ConcurrentAuditors_Organisations" },
            new[] { "ConcurrentAuditors", "RegulatedEntityId", "org.RegulatedEntities", "FK_ConcurrentAuditors_Entities" },
            new[] { "ConcurrentAuditors", "HomeBusinessUnitId", "org.BusinessUnits", "FK_ConcurrentAuditors_BusinessUnits" },
            new[] { "AuditorAssignments", "AuditorId", "wp.ConcurrentAuditors", "FK_AuditorAssignments_Auditors" },
            new[] { "AuditorAssignments", "BusinessUnitId", "org.BusinessUnits", "FK_AuditorAssignments_BusinessUnits" },
        };

        // table, constraint name, condition
        private static readonly string[][] Checks =
        {
            new[] { "Procedures", "CK_Procedures_Values", "Version >= 1 AND Status BETWEEN 1 AND 3 AND SamplingMethod BETWEEN 1 AND 4 AND ValueTolerance >= 0" },
            new[] { "Procedures", "CK_Procedures_Approved", "Status = 1 OR (ApprovedByUserId IS NOT NULL AND ApprovedByUserId <> CreatedByUserId AND ApprovedByUserId <> ISNULL(UpdatedByUserId, N'') AND Objective IS NOT NULL AND Criterion IS NOT NULL AND RequiredEvidence IS NOT NULL AND Population IS NOT NULL AND TestSteps IS NOT NULL AND ExpectedResult IS NOT NULL AND ExceptionConditions IS NOT NULL AND Limitations IS NOT NULL AND AuditTypes IS NOT NULL AND EntityCategories IS NOT NULL)" },
            new[] { "Workpapers", "CK_Workpapers_Values", "Number >= 1 AND Status BETWEEN 1 AND 3 AND SamplingMethod BETWEEN 1 AND 4 AND Outcome BETWEEN 0 AND 2 AND (PopulationSize IS NULL OR PopulationSize >= 1) AND (SampleSize IS NULL OR SampleSize >= 1)" },
            new[] { "Workpapers", "CK_Workpapers_Submitted", "Status = 1 OR (SubmittedByUserId IS NOT NULL AND ResultSha256 IS NOT NULL AND Outcome IN (1, 2) AND Narrative IS NOT NULL)" },
            new[] { "Workpapers", "CK_Workpapers_Reviewed", "Status <> 3 OR (ReviewedByUserId IS NOT NULL AND ReviewedByUserId <> SubmittedByUserId AND ReviewedByUserId <> CreatedByUserId)" },
            new[] { "Workpapers", "CK_Workpapers_Physical", "PhysicalVerifiedByUserId IS NULL OR (PhysicalVerifiedOn IS NOT NULL AND PhysicalVerificationPlace IS NOT NULL)" },
            new[] { "SampleItems", "CK_SampleItems_Values", "Sequence >= 1 AND Result BETWEEN 0 AND 3 AND (PopulationIndex IS NULL OR PopulationIndex >= 1) AND (ResultSource IS NULL OR ResultSource IN (1, 2)) AND (Result = 0 OR TestedByUserId IS NOT NULL)" },
            new[] { "Exceptions", "CK_Exceptions_Values", "Severity IN (1, 2) AND Disposition BETWEEN 0 AND 4 AND (SuspectedIrregularity = 0 OR Disposition IN (0, 3)) AND (Disposition <> 1 OR Severity = 1)" },
            new[] { "ReviewNotes", "CK_ReviewNotes_Values", "Status BETWEEN 1 AND 3 AND (Status <> 3 OR (ClearedByUserId IS NOT NULL AND ClearedByUserId <> ISNULL(RespondedByUserId, '')))" },
            new[] { "ConcurrentAuditPolicies", "CK_ConcurrentAuditPolicies_Break", "TenureBreakMonths BETWEEN 1 AND 120" },
            new[] { "ConcurrentAuditors", "CK_ConcurrentAuditors_Values", "Kind BETWEEN 1 AND 3 AND (Kind = 1 OR PartnerIsBankDirector = 0) AND (Kind = 2 OR HomeBusinessUnitId IS NULL)" },
            new[] { "AuditorAssignments", "CK_AuditorAssignments_Period", "EndDate IS NULL OR EndDate >= StartDate" },
        };

        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up(). Restoring the Phase 6 constraint fails while kind-5 approvals exist
            // (deliberately: Down never deletes data).
            Sql("ALTER TABLE agent.Approvals DROP CONSTRAINT CK_AgentApprovals_Values");
            Sql("ALTER TABLE agent.Approvals ADD CONSTRAINT CK_AgentApprovals_Values CHECK (Kind BETWEEN 1 AND 4 AND Status BETWEEN 1 AND 4 AND LEN(PayloadJson) <= 8000)");
            foreach (var ck in Enumerable.Reverse(Checks))
                Sql("ALTER TABLE wp." + ck[0] + " DROP CONSTRAINT " + ck[1]);
            foreach (var fk in Enumerable.Reverse(ForeignKeys))
                DropForeignKey("wp." + fk[0], fk[3]);
            DropIndex("wp.Workpapers", new[] { "EngagementId", "Number" });
            DropIndex("wp.Exceptions", new[] { "WorkpaperId" });
            DropIndex("wp.SampleItems", new[] { "WorkpaperId", "Sequence" });
            DropIndex("wp.ReviewNotes", new[] { "WorkpaperId" });
            DropIndex("wp.Procedures", new[] { "OrganisationId", "Code", "Version" });
            DropIndex("wp.ConcurrentAuditPolicies", new[] { "RegulatedEntityId" });
            DropIndex("wp.ConcurrentAuditors", new[] { "RegulatedEntityId" });
            DropIndex("wp.AuditorAssignments", new[] { "AuditorId" });
            DropTable("wp.Workpapers");
            DropTable("wp.Exceptions");
            DropTable("wp.WorkpaperEvidence");
            DropTable("wp.SampleItems");
            DropTable("wp.ReviewNotes");
            DropTable("wp.Procedures");
            DropTable("wp.ConcurrentAuditPolicies");
            DropTable("wp.ConcurrentAuditors");
            DropTable("wp.AuditorAssignments");
        }
    }
}
