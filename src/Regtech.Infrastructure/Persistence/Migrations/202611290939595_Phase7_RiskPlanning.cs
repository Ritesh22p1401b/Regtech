namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    using System.Linq;
    
    public partial class Phase7_RiskPlanning : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "risk.AssessmentScores",
                c => new
                    {
                        AssessmentId = c.Guid(nullable: false),
                        FactorId = c.Guid(nullable: false),
                        Score = c.Int(nullable: false),
                        Note = c.String(maxLength: 1000),
                    })
                .PrimaryKey(t => new { t.AssessmentId, t.FactorId });
            
            CreateTable(
                "risk.PlanItems",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        PlanId = c.Guid(nullable: false),
                        UniverseItemId = c.Guid(nullable: false),
                        AssessmentId = c.Guid(),
                        Sequence = c.Int(nullable: false),
                        Rating = c.Int(),
                        CellLabel = c.String(maxLength: 4),
                        DueDate = c.DateTime(precision: 7, storeType: "datetime2"),
                        Quarter = c.Int(nullable: false),
                        Included = c.Boolean(nullable: false),
                        Rationale = c.String(nullable: false, maxLength: 1000),
                        ChangeNote = c.String(maxLength: 500),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.PlanId, t.UniverseItemId }, unique: true);
            
            CreateTable(
                "risk.Plans",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        Title = c.String(nullable: false, maxLength: 200),
                        PeriodStart = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        PeriodEnd = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        Status = c.Int(nullable: false),
                        MethodologyId = c.Guid(),
                        GeneratedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        BoardApprovalReference = c.String(maxLength: 300),
                        BoardApprovalDate = c.DateTime(precision: 7, storeType: "datetime2"),
                        DecisionNote = c.String(maxLength: 2000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        SubmittedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SubmittedByUserId = c.String(maxLength: 128),
                        PublishedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        PublishedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.RegulatedEntityId, t.PeriodStart });
            
            CreateTable(
                "risk.Controls",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        Code = c.String(nullable: false, maxLength: 50),
                        Title = c.String(nullable: false, maxLength: 200),
                        Description = c.String(maxLength: 2000),
                        ControlType = c.Int(nullable: false),
                        Nature = c.Int(nullable: false),
                        Frequency = c.String(maxLength: 200),
                        Owner = c.String(maxLength: 200),
                        SourceReference = c.String(maxLength: 200),
                        Status = c.Int(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        ApprovedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ApprovedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.RegulatedEntityId, t.Code }, unique: true);
            
            CreateTable(
                "risk.Coverage",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        UniverseItemId = c.Guid(nullable: false),
                        EngagementId = c.Guid(),
                        PeriodFrom = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        PeriodTo = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CompletedOn = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        Note = c.String(maxLength: 500),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.UniverseItemId, t.CompletedOn });
            
            CreateTable(
                "risk.MatrixCells",
                c => new
                    {
                        MethodologyId = c.Guid(nullable: false),
                        Inherent = c.Int(nullable: false),
                        Control = c.Int(nullable: false),
                        Label = c.String(nullable: false, maxLength: 4),
                        Rating = c.Int(nullable: false),
                        Explanation = c.String(maxLength: 500),
                        FullTesting = c.Boolean(nullable: false),
                        EscalateOnIncreasingTrend = c.Boolean(nullable: false),
                        SurpriseTesting = c.Boolean(nullable: false),
                    })
                .PrimaryKey(t => new { t.MethodologyId, t.Inherent, t.Control });
            
            CreateTable(
                "risk.MethodologyFactors",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        MethodologyId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        Name = c.String(nullable: false, maxLength: 200),
                        Guidance = c.String(maxLength: 1000),
                        Weight = c.Int(nullable: false),
                        SourceReference = c.String(maxLength: 300),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.MethodologyId, t.Sequence }, unique: true);
            
            CreateTable(
                "risk.PriorFindings",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        UniverseItemId = c.Guid(nullable: false),
                        Reference = c.String(nullable: false, maxLength: 100),
                        Title = c.String(nullable: false, maxLength: 300),
                        Rating = c.Int(nullable: false),
                        ReportedOn = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        Status = c.Int(nullable: false),
                        ClosedOn = c.DateTime(precision: 7, storeType: "datetime2"),
                        Source = c.String(maxLength: 300),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.UniverseItemId);
            
            CreateTable(
                "risk.Programmes",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Title = c.String(nullable: false, maxLength: 200),
                        Objectives = c.String(maxLength: 4000),
                        Status = c.Int(nullable: false),
                        SourceAgentApprovalId = c.Guid(),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        ApprovedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ApprovedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.EngagementId);
            
            CreateTable(
                "risk.ProgrammeSteps",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        ProgrammeId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        Area = c.String(nullable: false, maxLength: 200),
                        Procedure = c.String(nullable: false, maxLength: 2000),
                        ExpectedEvidence = c.String(maxLength: 1000),
                        UniverseItemId = c.Guid(),
                        RiskEntryId = c.Guid(),
                        ControlId = c.Guid(),
                        ClauseIds = c.String(maxLength: 400),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.ProgrammeId, t.Sequence }, unique: true);
            
            CreateTable(
                "risk.Assessments",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        UniverseItemId = c.Guid(nullable: false),
                        MethodologyId = c.Guid(nullable: false),
                        Status = c.Int(nullable: false),
                        AsOfDate = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        Trend = c.Int(nullable: false),
                        DesignScore = c.Int(),
                        OperatingScore = c.Int(),
                        Rationale = c.String(maxLength: 4000),
                        EngineVersion = c.String(maxLength: 40),
                        MethodologySha256 = c.String(maxLength: 64, fixedLength: true),
                        InputsSha256 = c.String(maxLength: 64, fixedLength: true),
                        InherentScore = c.Decimal(precision: 5, scale: 2),
                        InherentLevel = c.Int(),
                        ControlScore = c.Decimal(precision: 5, scale: 2),
                        ControlLevel = c.Int(),
                        CellLabel = c.String(maxLength: 4),
                        CalculatedRating = c.Int(),
                        Escalated = c.Boolean(nullable: false),
                        FullTesting = c.Boolean(nullable: false),
                        Explanation = c.String(),
                        OverrideRating = c.Int(),
                        OverrideReason = c.String(maxLength: 2000),
                        OverrideStatus = c.Int(nullable: false),
                        OverrideProposedByUserId = c.String(maxLength: 128),
                        OverrideDecidedByUserId = c.String(maxLength: 128),
                        OverrideDecidedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        OverrideDecisionNote = c.String(maxLength: 2000),
                        ReturnNote = c.String(maxLength: 2000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        SubmittedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SubmittedByUserId = c.String(maxLength: 128),
                        ApprovedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ApprovedByUserId = c.String(maxLength: 128),
                        SupersededByAssessmentId = c.Guid(),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.RegulatedEntityId, t.Status })
                .Index(t => new { t.UniverseItemId, t.Status });
            
            CreateTable(
                "risk.RiskControls",
                c => new
                    {
                        RiskEntryId = c.Guid(nullable: false),
                        ControlId = c.Guid(nullable: false),
                    })
                .PrimaryKey(t => new { t.RiskEntryId, t.ControlId });
            
            CreateTable(
                "risk.RiskEntries",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        UniverseItemId = c.Guid(nullable: false),
                        Title = c.String(nullable: false, maxLength: 200),
                        Description = c.String(maxLength: 2000),
                        Category = c.String(maxLength: 100),
                        RiskOwner = c.String(maxLength: 200),
                        RmRating = c.Int(),
                        RmNote = c.String(maxLength: 2000),
                        RmRatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        RmRatedByUserId = c.String(maxLength: 128),
                        IsActive = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.UniverseItemId);
            
            CreateTable(
                "risk.Methodologies",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        VersionNumber = c.Int(nullable: false),
                        Name = c.String(nullable: false, maxLength: 200),
                        Basis = c.Int(nullable: false),
                        SourceReference = c.String(maxLength: 1000),
                        SourceEffectiveFrom = c.DateTime(precision: 7, storeType: "datetime2"),
                        InherentLowMax = c.Decimal(precision: 5, scale: 2),
                        InherentMediumMax = c.Decimal(precision: 5, scale: 2),
                        ControlLowMax = c.Decimal(precision: 5, scale: 2),
                        ControlMediumMax = c.Decimal(precision: 5, scale: 2),
                        DesignWeight = c.Int(nullable: false),
                        OperatingWeight = c.Int(nullable: false),
                        UntestedOperatingScore = c.Int(nullable: false),
                        MaxIntervalMonths = c.Int(),
                        FrequencyLowMonths = c.Int(),
                        FrequencyMediumMonths = c.Int(),
                        FrequencyHighMonths = c.Int(),
                        FrequencyVeryHighMonths = c.Int(),
                        FrequencyExtremelyHighMonths = c.Int(),
                        Status = c.Int(nullable: false),
                        MethodologySha256 = c.String(maxLength: 64, fixedLength: true),
                        BoardApprovalReference = c.String(maxLength: 300),
                        BoardApprovalDate = c.DateTime(precision: 7, storeType: "datetime2"),
                        DecisionNote = c.String(maxLength: 2000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        SubmittedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SubmittedByUserId = c.String(maxLength: 128),
                        ApprovedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ApprovedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.RegulatedEntityId, t.VersionNumber }, unique: true);
            
            CreateTable(
                "risk.UniverseItems",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        BusinessUnitId = c.Guid(),
                        Kind = c.Int(nullable: false),
                        Code = c.String(nullable: false, maxLength: 50),
                        Name = c.String(nullable: false, maxLength: 200),
                        Description = c.String(maxLength: 2000),
                        RiskOwner = c.String(maxLength: 200),
                        IsActive = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.RegulatedEntityId, t.Code }, unique: true);

            // ---- Hand-written: foreign keys (no cascades) and CHECK constraints that hold whatever the application does.
            foreach (var fk in ForeignKeys)
                AddForeignKey("risk." + fk[0], fk[1], fk[2], "Id", name: fk[3]);
            foreach (var ck in Checks)
                Sql("ALTER TABLE risk." + ck[0] + " ADD CONSTRAINT " + ck[1] + " CHECK (" + ck[2] + ")");
        }

        // table, column, principal table, constraint name
        private static readonly string[][] ForeignKeys =
        {
            new[] { "Methodologies", "OrganisationId", "org.Organisations", "FK_RiskMethodologies_Organisations" },
            new[] { "Methodologies", "RegulatedEntityId", "org.RegulatedEntities", "FK_RiskMethodologies_Entities" },
            new[] { "MethodologyFactors", "MethodologyId", "risk.Methodologies", "FK_MethodologyFactors_Methodologies" },
            new[] { "MatrixCells", "MethodologyId", "risk.Methodologies", "FK_MatrixCells_Methodologies" },
            new[] { "UniverseItems", "OrganisationId", "org.Organisations", "FK_UniverseItems_Organisations" },
            new[] { "UniverseItems", "RegulatedEntityId", "org.RegulatedEntities", "FK_UniverseItems_Entities" },
            new[] { "UniverseItems", "BusinessUnitId", "org.BusinessUnits", "FK_UniverseItems_BusinessUnits" },
            new[] { "RiskEntries", "OrganisationId", "org.Organisations", "FK_RiskEntries_Organisations" },
            new[] { "RiskEntries", "RegulatedEntityId", "org.RegulatedEntities", "FK_RiskEntries_Entities" },
            new[] { "RiskEntries", "UniverseItemId", "risk.UniverseItems", "FK_RiskEntries_UniverseItems" },
            new[] { "Controls", "OrganisationId", "org.Organisations", "FK_Controls_Organisations" },
            new[] { "Controls", "RegulatedEntityId", "org.RegulatedEntities", "FK_Controls_Entities" },
            new[] { "RiskControls", "RiskEntryId", "risk.RiskEntries", "FK_RiskControls_RiskEntries" },
            new[] { "RiskControls", "ControlId", "risk.Controls", "FK_RiskControls_Controls" },
            new[] { "PriorFindings", "OrganisationId", "org.Organisations", "FK_PriorFindings_Organisations" },
            new[] { "PriorFindings", "UniverseItemId", "risk.UniverseItems", "FK_PriorFindings_UniverseItems" },
            new[] { "Coverage", "OrganisationId", "org.Organisations", "FK_Coverage_Organisations" },
            new[] { "Coverage", "UniverseItemId", "risk.UniverseItems", "FK_Coverage_UniverseItems" },
            new[] { "Coverage", "EngagementId", "audit.Engagements", "FK_Coverage_Engagements" },
            new[] { "Assessments", "OrganisationId", "org.Organisations", "FK_Assessments_Organisations" },
            new[] { "Assessments", "RegulatedEntityId", "org.RegulatedEntities", "FK_Assessments_Entities" },
            new[] { "Assessments", "UniverseItemId", "risk.UniverseItems", "FK_Assessments_UniverseItems" },
            new[] { "Assessments", "MethodologyId", "risk.Methodologies", "FK_Assessments_Methodologies" },
            new[] { "Assessments", "SupersededByAssessmentId", "risk.Assessments", "FK_Assessments_SupersededBy" },
            new[] { "AssessmentScores", "AssessmentId", "risk.Assessments", "FK_AssessmentScores_Assessments" },
            new[] { "AssessmentScores", "FactorId", "risk.MethodologyFactors", "FK_AssessmentScores_Factors" },
            new[] { "Plans", "OrganisationId", "org.Organisations", "FK_Plans_Organisations" },
            new[] { "Plans", "RegulatedEntityId", "org.RegulatedEntities", "FK_Plans_Entities" },
            new[] { "Plans", "MethodologyId", "risk.Methodologies", "FK_Plans_Methodologies" },
            new[] { "PlanItems", "PlanId", "risk.Plans", "FK_PlanItems_Plans" },
            new[] { "PlanItems", "UniverseItemId", "risk.UniverseItems", "FK_PlanItems_UniverseItems" },
            new[] { "PlanItems", "AssessmentId", "risk.Assessments", "FK_PlanItems_Assessments" },
            new[] { "Programmes", "OrganisationId", "org.Organisations", "FK_Programmes_Organisations" },
            new[] { "Programmes", "EngagementId", "audit.Engagements", "FK_Programmes_Engagements" },
            new[] { "Programmes", "SourceAgentApprovalId", "agent.Approvals", "FK_Programmes_AgentApprovals" },
            new[] { "ProgrammeSteps", "ProgrammeId", "risk.Programmes", "FK_ProgrammeSteps_Programmes" },
            new[] { "ProgrammeSteps", "UniverseItemId", "risk.UniverseItems", "FK_ProgrammeSteps_UniverseItems" },
            new[] { "ProgrammeSteps", "RiskEntryId", "risk.RiskEntries", "FK_ProgrammeSteps_RiskEntries" },
            new[] { "ProgrammeSteps", "ControlId", "risk.Controls", "FK_ProgrammeSteps_Controls" },
        };

        // table, constraint name, condition
        private static readonly string[][] Checks =
        {
            new[] { "Methodologies", "CK_RiskMethodologies_Values", "Basis IN (1, 2) AND Status BETWEEN 1 AND 4 AND VersionNumber >= 1 AND DesignWeight BETWEEN 0 AND 10 AND OperatingWeight BETWEEN 0 AND 10 AND DesignWeight + OperatingWeight > 0 AND UntestedOperatingScore BETWEEN 1 AND 5" },
            new[] { "Methodologies", "CK_RiskMethodologies_Approved", "Status IN (1, 2) OR (MethodologySha256 IS NOT NULL AND ApprovedByUserId IS NOT NULL AND BoardApprovalReference IS NOT NULL AND BoardApprovalDate IS NOT NULL AND ApprovedByUserId <> SubmittedByUserId)" },
            new[] { "MethodologyFactors", "CK_MethodologyFactors_Weight", "Weight BETWEEN 1 AND 10 AND Sequence >= 1" },
            new[] { "MatrixCells", "CK_MatrixCells_Values", "Inherent BETWEEN 1 AND 3 AND Control BETWEEN 1 AND 3 AND Rating BETWEEN 1 AND 5" },
            new[] { "UniverseItems", "CK_UniverseItems_Kind", "Kind BETWEEN 1 AND 6" },
            new[] { "RiskEntries", "CK_RiskEntries_RmRating", "RmRating IS NULL OR RmRating BETWEEN 1 AND 3" },
            new[] { "Controls", "CK_Controls_Values", "ControlType BETWEEN 1 AND 3 AND Nature BETWEEN 1 AND 3 AND Status BETWEEN 1 AND 3 AND (ApprovedByUserId IS NULL OR ApprovedByUserId <> CreatedByUserId)" },
            new[] { "PriorFindings", "CK_PriorFindings_Values", "Rating BETWEEN 1 AND 3 AND Status IN (1, 2) AND (Status = 1 OR ClosedOn IS NOT NULL)" },
            new[] { "Coverage", "CK_Coverage_Period", "PeriodTo >= PeriodFrom" },
            new[] { "Assessments", "CK_Assessments_Values", "Status BETWEEN 1 AND 4 AND Trend BETWEEN 1 AND 3 AND (DesignScore IS NULL OR DesignScore BETWEEN 1 AND 5) AND (OperatingScore IS NULL OR OperatingScore BETWEEN 1 AND 5) AND (CalculatedRating IS NULL OR CalculatedRating BETWEEN 1 AND 5) AND (OverrideRating IS NULL OR OverrideRating BETWEEN 1 AND 5) AND OverrideStatus BETWEEN 0 AND 3" },
            new[] { "Assessments", "CK_Assessments_Approved", "Status IN (1, 2) OR (CalculatedRating IS NOT NULL AND InputsSha256 IS NOT NULL AND ApprovedByUserId IS NOT NULL AND ApprovedByUserId <> CreatedByUserId AND ApprovedByUserId <> SubmittedByUserId)" },
            new[] { "Assessments", "CK_Assessments_Override", "(OverrideStatus = 0 OR (OverrideRating IS NOT NULL AND OverrideReason IS NOT NULL AND OverrideProposedByUserId IS NOT NULL)) AND (OverrideStatus IN (0, 1) OR (OverrideDecidedByUserId IS NOT NULL AND OverrideDecidedByUserId <> OverrideProposedByUserId))" },
            new[] { "AssessmentScores", "CK_AssessmentScores_Score", "Score BETWEEN 1 AND 5" },
            new[] { "Plans", "CK_Plans_Values", "Status BETWEEN 1 AND 3 AND PeriodEnd > PeriodStart" },
            new[] { "Plans", "CK_Plans_Published", "Status <> 3 OR (BoardApprovalReference IS NOT NULL AND BoardApprovalDate IS NOT NULL AND PublishedByUserId IS NOT NULL AND PublishedByUserId <> SubmittedByUserId)" },
            new[] { "PlanItems", "CK_PlanItems_Values", "Quarter BETWEEN 1 AND 4 AND (Rating IS NULL OR Rating BETWEEN 1 AND 5)" },
            new[] { "Programmes", "CK_Programmes_Approved", "Status = 1 OR (Status = 2 AND ApprovedByUserId IS NOT NULL AND ApprovedByUserId <> CreatedByUserId)" },
        };

        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up().
            foreach (var ck in Enumerable.Reverse(Checks))
                Sql("ALTER TABLE risk." + ck[0] + " DROP CONSTRAINT " + ck[1]);
            foreach (var fk in Enumerable.Reverse(ForeignKeys))
                DropForeignKey("risk." + fk[0], fk[3]);
            DropIndex("risk.UniverseItems", new[] { "RegulatedEntityId", "Code" });
            DropIndex("risk.Methodologies", new[] { "RegulatedEntityId", "VersionNumber" });
            DropIndex("risk.RiskEntries", new[] { "UniverseItemId" });
            DropIndex("risk.Assessments", new[] { "UniverseItemId", "Status" });
            DropIndex("risk.Assessments", new[] { "RegulatedEntityId", "Status" });
            DropIndex("risk.ProgrammeSteps", new[] { "ProgrammeId", "Sequence" });
            DropIndex("risk.Programmes", new[] { "EngagementId" });
            DropIndex("risk.PriorFindings", new[] { "UniverseItemId" });
            DropIndex("risk.MethodologyFactors", new[] { "MethodologyId", "Sequence" });
            DropIndex("risk.Coverage", new[] { "UniverseItemId", "CompletedOn" });
            DropIndex("risk.Controls", new[] { "RegulatedEntityId", "Code" });
            DropIndex("risk.Plans", new[] { "RegulatedEntityId", "PeriodStart" });
            DropIndex("risk.PlanItems", new[] { "PlanId", "UniverseItemId" });
            DropTable("risk.UniverseItems");
            DropTable("risk.Methodologies");
            DropTable("risk.RiskEntries");
            DropTable("risk.RiskControls");
            DropTable("risk.Assessments");
            DropTable("risk.ProgrammeSteps");
            DropTable("risk.Programmes");
            DropTable("risk.PriorFindings");
            DropTable("risk.MethodologyFactors");
            DropTable("risk.MatrixCells");
            DropTable("risk.Coverage");
            DropTable("risk.Controls");
            DropTable("risk.Plans");
            DropTable("risk.PlanItems");
            DropTable("risk.AssessmentScores");
        }
    }
}
