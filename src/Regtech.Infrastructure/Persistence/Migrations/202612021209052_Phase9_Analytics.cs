namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    using System.Linq;
    
    public partial class Phase9_Analytics : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "ana.Exceptions",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        RunId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        RuleCode = c.String(nullable: false, maxLength: 40),
                        RuleVersion = c.String(nullable: false, maxLength: 40),
                        Category = c.Int(nullable: false),
                        Severity = c.Int(nullable: false),
                        Title = c.String(nullable: false, maxLength: 400),
                        Rationale = c.String(nullable: false, maxLength: 4000),
                        Features = c.String(maxLength: 4000),
                        Disposition = c.Int(nullable: false),
                        DispositionNote = c.String(maxLength: 4000),
                        DispositionReference = c.String(maxLength: 300),
                        DispositionByUserId = c.String(maxLength: 128),
                        DispositionUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.EngagementId)
                .Index(t => new { t.RunId, t.Sequence }, unique: true);
            
            CreateTable(
                "ana.ExceptionSources",
                c => new
                    {
                        Id = c.Long(nullable: false, identity: true),
                        ExceptionId = c.Guid(nullable: false),
                        ImportId = c.Guid(nullable: false),
                        FileName = c.String(nullable: false, maxLength: 260),
                        Sheet = c.String(maxLength: 200),
                        RowNumber = c.Int(nullable: false),
                        TransactionKey = c.String(maxLength: 400),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.ExceptionId)
                .Index(t => new { t.ImportId, t.RowNumber });
            
            CreateTable(
                "ana.ImportRows",
                c => new
                    {
                        Id = c.Long(nullable: false, identity: true),
                        ImportId = c.Guid(nullable: false),
                        RowNumber = c.Int(nullable: false),
                        Accepted = c.Boolean(nullable: false),
                        Values = c.String(),
                        Raw = c.String(),
                        Reasons = c.String(maxLength: 2000),
                        TransactionKey = c.String(maxLength: 400),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.ImportId, t.RowNumber }, unique: true);
            
            CreateTable(
                "ana.Imports",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Number = c.Int(nullable: false),
                        Dataset = c.Int(nullable: false),
                        DatasetVersion = c.String(nullable: false, maxLength: 40),
                        EvidenceFileId = c.Guid(nullable: false),
                        FileName = c.String(nullable: false, maxLength: 260),
                        FileSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        FileKind = c.Int(nullable: false),
                        SourceSystem = c.String(maxLength: 200),
                        ExtractedOn = c.DateTime(storeType: "date"),
                        Timezone = c.String(maxLength: 200),
                        Currency = c.String(maxLength: 3, fixedLength: true),
                        Sheet = c.String(maxLength: 200),
                        HeaderRow = c.Int(nullable: false),
                        Delimiter = c.Int(nullable: false),
                        DateFormat = c.Int(nullable: false),
                        Headers = c.String(),
                        Mapping = c.String(maxLength: 2000),
                        Status = c.Int(nullable: false),
                        RowsRead = c.Int(nullable: false),
                        RowsAccepted = c.Int(nullable: false),
                        RowsRejected = c.Int(nullable: false),
                        AmountTotals = c.String(maxLength: 2000),
                        RowsSha256 = c.String(maxLength: 64, fixedLength: true),
                        ExpectedRowCount = c.Int(),
                        ExpectedTotalField = c.String(maxLength: 40),
                        ExpectedTotal = c.Decimal(precision: 19, scale: 4),
                        CompletenessNote = c.String(maxLength: 2000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        ValidatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ValidatedByUserId = c.String(maxLength: 128),
                        AcceptedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        AcceptedByUserId = c.String(maxLength: 128),
                        WithdrawnUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        WithdrawnByUserId = c.String(maxLength: 128),
                        WithdrawnReason = c.String(maxLength: 2000),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.Number }, unique: true)
                .Index(t => t.EvidenceFileId);
            
            CreateTable(
                "ana.ParameterSets",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        RuleCode = c.String(nullable: false, maxLength: 40),
                        Values = c.String(nullable: false, maxLength: 4000),
                        SourceReference = c.String(nullable: false, maxLength: 300),
                        UpdatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.RuleCode }, unique: true);
            
            CreateTable(
                "ana.RunInputs",
                c => new
                    {
                        RunId = c.Guid(nullable: false),
                        ImportId = c.Guid(nullable: false),
                        FileSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        RowsSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        RowsAccepted = c.Int(nullable: false),
                    })
                .PrimaryKey(t => new { t.RunId, t.ImportId });
            
            CreateTable(
                "ana.Runs",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Number = c.Int(nullable: false),
                        RuleCode = c.String(nullable: false, maxLength: 40),
                        RuleVersion = c.String(nullable: false, maxLength: 40),
                        EngineVersion = c.String(nullable: false, maxLength: 40),
                        DatasetVersion = c.String(nullable: false, maxLength: 40),
                        Status = c.Int(nullable: false),
                        Message = c.String(maxLength: 2000),
                        Parameters = c.String(maxLength: 4000),
                        ParameterSource = c.String(maxLength: 300),
                        ParametersSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        RowsEvaluated = c.Int(nullable: false),
                        RowsRejected = c.Int(nullable: false),
                        ExceptionCount = c.Int(nullable: false),
                        ResultSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        EvidenceSha256 = c.String(maxLength: 64, fixedLength: true),
                        StartedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CompletedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        RunByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.Number }, unique: true);
            
            CreateTable(
                "ana.SampleRows",
                c => new
                    {
                        SampleId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        RowNumber = c.Int(nullable: false),
                        Stratum = c.Int(nullable: false),
                        TransactionKey = c.String(maxLength: 400),
                        Amount = c.Decimal(precision: 19, scale: 4),
                    })
                .PrimaryKey(t => new { t.SampleId, t.Sequence });
            
            CreateTable(
                "ana.Samples",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Number = c.Int(nullable: false),
                        ImportId = c.Guid(nullable: false),
                        Method = c.Int(nullable: false),
                        AmountField = c.String(maxLength: 40),
                        DeMinimis = c.Decimal(precision: 19, scale: 4),
                        KeyItemThreshold = c.Decimal(precision: 19, scale: 4),
                        IncludeOpenExceptions = c.Boolean(nullable: false),
                        RandomSize = c.Int(nullable: false),
                        Seed = c.Int(nullable: false),
                        PopulationSize = c.Int(nullable: false),
                        ExcludedCount = c.Int(nullable: false),
                        KeyItemCount = c.Int(nullable: false),
                        SelectedCount = c.Int(nullable: false),
                        PopulationSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        SamplerVersion = c.String(nullable: false, maxLength: 40),
                        EngineVersion = c.String(nullable: false, maxLength: 40),
                        Rationale = c.String(nullable: false, maxLength: 2000),
                        DrawnUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        DrawnByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.Number }, unique: true);
            
            CreateTable(
                "ana.TriageSignals",
                c => new
                    {
                        Id = c.Long(nullable: false, identity: true),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        ImportId = c.Guid(nullable: false),
                        Version = c.String(nullable: false, maxLength: 40),
                        Sheet = c.String(maxLength: 200),
                        RowNumber = c.Int(nullable: false),
                        TransactionKey = c.String(maxLength: 400),
                        GroupKey = c.String(maxLength: 400),
                        Amount = c.Decimal(nullable: false, precision: 19, scale: 4),
                        Median = c.Decimal(nullable: false, precision: 19, scale: 4),
                        Mad = c.Decimal(nullable: false, precision: 19, scale: 4),
                        Score = c.Decimal(nullable: false, precision: 19, scale: 4),
                        ComputedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        ComputedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.ImportId);
            

            // ---- Hand-written: foreign keys (no cascades) and CHECK constraints that hold whatever the application does.
            foreach (var fk in ForeignKeys)
                AddForeignKey("ana." + fk[0], fk[1], fk[2], "Id", name: fk[3]);
            foreach (var ck in Checks)
                Sql("ALTER TABLE ana." + ck[0] + " ADD CONSTRAINT " + ck[1] + " CHECK (" + ck[2] + ")");
        }

        // table, column, principal table, constraint name
        private static readonly string[][] ForeignKeys =
        {
            new[] { "Imports", "OrganisationId", "org.Organisations", "FK_AnaImports_Organisations" },
            new[] { "Imports", "EngagementId", "audit.Engagements", "FK_AnaImports_Engagements" },
            new[] { "Imports", "EvidenceFileId", "evid.EvidenceFiles", "FK_AnaImports_EvidenceFiles" },
            new[] { "ImportRows", "ImportId", "ana.Imports", "FK_AnaImportRows_Imports" },
            new[] { "ParameterSets", "EngagementId", "audit.Engagements", "FK_AnaParameterSets_Engagements" },
            new[] { "Runs", "EngagementId", "audit.Engagements", "FK_AnaRuns_Engagements" },
            new[] { "RunInputs", "RunId", "ana.Runs", "FK_AnaRunInputs_Runs" },
            new[] { "RunInputs", "ImportId", "ana.Imports", "FK_AnaRunInputs_Imports" },
            new[] { "Exceptions", "RunId", "ana.Runs", "FK_AnaExceptions_Runs" },
            new[] { "Exceptions", "EngagementId", "audit.Engagements", "FK_AnaExceptions_Engagements" },
            new[] { "ExceptionSources", "ExceptionId", "ana.Exceptions", "FK_AnaExceptionSources_Exceptions" },
            new[] { "ExceptionSources", "ImportId", "ana.Imports", "FK_AnaExceptionSources_Imports" },
            new[] { "Samples", "EngagementId", "audit.Engagements", "FK_AnaSamples_Engagements" },
            new[] { "Samples", "ImportId", "ana.Imports", "FK_AnaSamples_Imports" },
            new[] { "SampleRows", "SampleId", "ana.Samples", "FK_AnaSampleRows_Samples" },
            new[] { "TriageSignals", "ImportId", "ana.Imports", "FK_AnaTriageSignals_Imports" },
        };

        // table, constraint name, condition
        private static readonly string[][] Checks =
        {
            new[] { "Imports", "CK_AnaImports_Values", "Number >= 1 AND Dataset BETWEEN 1 AND 12 AND Status BETWEEN 1 AND 4 AND FileKind IN (1, 2) AND HeaderRow BETWEEN 1 AND 100 AND Delimiter BETWEEN 1 AND 4 AND DateFormat BETWEEN 1 AND 5 AND RowsAccepted >= 0 AND RowsRejected >= 0 AND RowsAccepted + RowsRejected = RowsRead AND (ExpectedRowCount IS NULL OR ExpectedRowCount >= 0) AND (ExpectedTotal IS NULL OR ExpectedTotalField IS NOT NULL)" },
            // Completeness is never assumed: an accepted import has control totals or a completeness note, and a differing row count needs the note.
            new[] { "Imports", "CK_AnaImports_Accepted", "Status <> 3 OR (AcceptedByUserId IS NOT NULL AND RowsSha256 IS NOT NULL AND RowsAccepted > 0 AND (CompletenessNote IS NOT NULL OR ExpectedRowCount IS NOT NULL OR ExpectedTotal IS NOT NULL) AND (ExpectedRowCount IS NULL OR ExpectedRowCount = RowsAccepted OR CompletenessNote IS NOT NULL))" },
            new[] { "Imports", "CK_AnaImports_Withdrawn", "Status <> 4 OR (WithdrawnByUserId IS NOT NULL AND WithdrawnReason IS NOT NULL)" },
            new[] { "ImportRows", "CK_AnaImportRows_Values", "RowNumber >= 1 AND (Accepted = 0 OR [Values] IS NOT NULL)" },
            new[] { "Runs", "CK_AnaRuns_Values", "Number >= 1 AND Status BETWEEN 1 AND 4 AND RowsEvaluated >= 0 AND RowsRejected >= 0 AND ExceptionCount >= 0 AND CompletedUtc >= StartedUtc" },
            new[] { "Exceptions", "CK_AnaExceptions_Values", "Sequence >= 1 AND Category BETWEEN 1 AND 4 AND Severity BETWEEN 1 AND 3 AND Disposition BETWEEN 1 AND 5 AND (Disposition = 1 OR (DispositionByUserId IS NOT NULL AND DispositionUtc IS NOT NULL)) AND (Disposition NOT IN (3, 4) OR DispositionNote IS NOT NULL) AND (Disposition <> 5 OR DispositionReference IS NOT NULL)" },
            new[] { "ExceptionSources", "CK_AnaExceptionSources_Row", "RowNumber >= 1" },
            new[] { "Samples", "CK_AnaSamples_Values", "Number >= 1 AND Method IN (1, 2) AND RandomSize >= 0 AND PopulationSize >= 1 AND ExcludedCount >= 0 AND KeyItemCount >= 0 AND SelectedCount >= 1 AND SelectedCount = KeyItemCount + RandomSize AND (Method = 2 OR KeyItemCount = 0) AND (DeMinimis IS NULL OR DeMinimis >= 0) AND (KeyItemThreshold IS NULL OR KeyItemThreshold >= 0)" },
            new[] { "SampleRows", "CK_AnaSampleRows_Values", "Sequence >= 1 AND RowNumber >= 1 AND Stratum IN (1, 2)" },
            new[] { "TriageSignals", "CK_AnaTriageSignals_Values", "RowNumber >= 1 AND Mad > 0" },
        };

        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up().
            foreach (var ck in Enumerable.Reverse(Checks))
                Sql("ALTER TABLE ana." + ck[0] + " DROP CONSTRAINT " + ck[1]);
            foreach (var fk in Enumerable.Reverse(ForeignKeys))
                DropForeignKey("ana." + fk[0], fk[3]);
            DropIndex("ana.TriageSignals", new[] { "ImportId" });
            DropIndex("ana.Samples", new[] { "EngagementId", "Number" });
            DropIndex("ana.Runs", new[] { "EngagementId", "Number" });
            DropIndex("ana.ParameterSets", new[] { "EngagementId", "RuleCode" });
            DropIndex("ana.Imports", new[] { "EvidenceFileId" });
            DropIndex("ana.Imports", new[] { "EngagementId", "Number" });
            DropIndex("ana.ImportRows", new[] { "ImportId", "RowNumber" });
            DropIndex("ana.ExceptionSources", new[] { "ImportId", "RowNumber" });
            DropIndex("ana.ExceptionSources", new[] { "ExceptionId" });
            DropIndex("ana.Exceptions", new[] { "RunId", "Sequence" });
            DropIndex("ana.Exceptions", new[] { "EngagementId" });
            DropTable("ana.TriageSignals");
            DropTable("ana.Samples");
            DropTable("ana.SampleRows");
            DropTable("ana.Runs");
            DropTable("ana.RunInputs");
            DropTable("ana.ParameterSets");
            DropTable("ana.Imports");
            DropTable("ana.ImportRows");
            DropTable("ana.ExceptionSources");
            DropTable("ana.Exceptions");
        }
    }
}
