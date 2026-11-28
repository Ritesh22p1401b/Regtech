namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class Phase3_RegulatoryLibrary : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "reg.Clauses",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        VersionId = c.Guid(nullable: false),
                        Reference = c.String(nullable: false, maxLength: 50),
                        Heading = c.String(maxLength: 400),
                        PageNumber = c.Int(),
                        Sequence = c.Int(nullable: false),
                        VerbatimText = c.String(nullable: false),
                        TextSha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        TextSource = c.Int(nullable: false),
                        Status = c.Int(nullable: false),
                        VerifiedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        VerifiedByUserId = c.String(maxLength: 128),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.VersionId, t.Sequence }, unique: true);
            
            CreateTable(
                "reg.DocumentVersions",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        DocumentId = c.Guid(nullable: false),
                        VersionLabel = c.String(nullable: false, maxLength: 200),
                        PublicationDate = c.DateTime(storeType: "date"),
                        EffectiveFrom = c.DateTime(storeType: "date"),
                        EffectiveTo = c.DateTime(storeType: "date"),
                        SourceUrl = c.String(maxLength: 1000),
                        AmendmentReference = c.String(maxLength: 300),
                        SupersedesVersionId = c.Guid(),
                        VerificationNote = c.String(maxLength: 4000),
                        Status = c.Int(nullable: false),
                        PublishedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        PublishedByUserId = c.String(maxLength: 128),
                        OriginalFileName = c.String(maxLength: 260),
                        StoredFileName = c.String(maxLength: 100),
                        ContentType = c.String(maxLength: 100),
                        FileSizeBytes = c.Long(),
                        FileSha256 = c.String(maxLength: 64, fixedLength: true),
                        ExtractionStatus = c.Int(nullable: false),
                        PageCount = c.Int(),
                        ExtractedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.DocumentId, t.VersionLabel }, unique: true);
            
            CreateTable(
                "reg.ObligationCitations",
                c => new
                    {
                        ObligationId = c.Guid(nullable: false),
                        ClauseId = c.Guid(nullable: false),
                    })
                .PrimaryKey(t => new { t.ObligationId, t.ClauseId });
            
            CreateTable(
                "reg.Obligations",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        VersionId = c.Guid(nullable: false),
                        Statement = c.String(nullable: false, maxLength: 4000),
                        Provenance = c.Int(nullable: false),
                        SuggestedBy = c.String(maxLength: 200),
                        ApplicabilityConditions = c.String(maxLength: 4000),
                        RelatedRisks = c.String(maxLength: 4000),
                        RelatedControls = c.String(maxLength: 4000),
                        ExpectedEvidence = c.String(maxLength: 4000),
                        Status = c.Int(nullable: false),
                        ProposedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        ProposedByUserId = c.String(nullable: false, maxLength: 128),
                        ReviewedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ReviewedByUserId = c.String(maxLength: 128),
                        ReviewComment = c.String(maxLength: 4000),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.VersionId, t.Status });
            
            CreateTable(
                "reg.RegulatoryDocuments",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        Issuer = c.Int(nullable: false),
                        DocumentType = c.Int(nullable: false),
                        Title = c.String(nullable: false, maxLength: 400),
                        ReferenceNumber = c.String(maxLength: 300),
                        JurisdictionCode = c.String(nullable: false, maxLength: 2, fixedLength: true),
                        IssuedOn = c.DateTime(storeType: "date"),
                        RepealedOn = c.DateTime(storeType: "date"),
                        RepealReference = c.String(maxLength: 300),
                        RepealSourceUrl = c.String(maxLength: 1000),
                        Notes = c.String(maxLength: 4000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.Issuer, t.Title }, unique: true);
            
            CreateTable(
                "reg.VersionEntityScopes",
                c => new
                    {
                        VersionId = c.Guid(nullable: false),
                        Category = c.Int(nullable: false),
                    })
                .PrimaryKey(t => new { t.VersionId, t.Category });
            
            CreateTable(
                "reg.VersionPages",
                c => new
                    {
                        VersionId = c.Guid(nullable: false),
                        PageNumber = c.Int(nullable: false),
                        Text = c.String(nullable: false),
                    })
                .PrimaryKey(t => new { t.VersionId, t.PageNumber });

            // ---- Hand-written: relational integrity (no cascades) and date/enum checks.
            AddForeignKey("reg.DocumentVersions", "DocumentId", "reg.RegulatoryDocuments", "Id", name: "FK_DocumentVersions_Documents");
            AddForeignKey("reg.DocumentVersions", "SupersedesVersionId", "reg.DocumentVersions", "Id", name: "FK_DocumentVersions_Supersedes");
            AddForeignKey("reg.VersionEntityScopes", "VersionId", "reg.DocumentVersions", "Id", name: "FK_VersionEntityScopes_Versions");
            AddForeignKey("reg.VersionPages", "VersionId", "reg.DocumentVersions", "Id", name: "FK_VersionPages_Versions");
            AddForeignKey("reg.Clauses", "VersionId", "reg.DocumentVersions", "Id", name: "FK_Clauses_Versions");
            AddForeignKey("reg.Obligations", "VersionId", "reg.DocumentVersions", "Id", name: "FK_Obligations_Versions");
            AddForeignKey("reg.ObligationCitations", "ObligationId", "reg.Obligations", "Id", name: "FK_ObligationCitations_Obligations");
            AddForeignKey("reg.ObligationCitations", "ClauseId", "reg.Clauses", "Id", name: "FK_ObligationCitations_Clauses");
            CreateIndex("reg.ObligationCitations", "ClauseId", name: "IX_ObligationCitations_ClauseId");
            CreateIndex("reg.DocumentVersions", "SupersedesVersionId", name: "IX_DocumentVersions_SupersedesVersionId");

            Sql("ALTER TABLE reg.DocumentVersions ADD CONSTRAINT CK_DocumentVersions_EffectiveRange CHECK (EffectiveTo IS NULL OR EffectiveFrom IS NULL OR EffectiveTo >= EffectiveFrom)");
            Sql("ALTER TABLE reg.DocumentVersions ADD CONSTRAINT CK_DocumentVersions_Status CHECK (Status IN (1, 2))");
            Sql("ALTER TABLE reg.DocumentVersions ADD CONSTRAINT CK_DocumentVersions_PublishedComplete CHECK (Status <> 2 OR (EffectiveFrom IS NOT NULL AND SourceUrl IS NOT NULL AND PublishedByUserId IS NOT NULL))");
            Sql("ALTER TABLE reg.Clauses ADD CONSTRAINT CK_Clauses_Status CHECK (Status IN (1, 2) AND (Status <> 2 OR VerifiedByUserId IS NOT NULL))");
            Sql("ALTER TABLE reg.Obligations ADD CONSTRAINT CK_Obligations_Review CHECK (Status = 1 OR (ReviewedByUserId IS NOT NULL AND ReviewedByUserId <> ProposedByUserId))");
            Sql("ALTER TABLE reg.RegulatoryDocuments ADD CONSTRAINT CK_RegulatoryDocuments_Jurisdiction CHECK (JurisdictionCode LIKE '[A-Z][A-Z]')");
        }

        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up().
            Sql("ALTER TABLE reg.RegulatoryDocuments DROP CONSTRAINT CK_RegulatoryDocuments_Jurisdiction");
            Sql("ALTER TABLE reg.Obligations DROP CONSTRAINT CK_Obligations_Review");
            Sql("ALTER TABLE reg.Clauses DROP CONSTRAINT CK_Clauses_Status");
            Sql("ALTER TABLE reg.DocumentVersions DROP CONSTRAINT CK_DocumentVersions_PublishedComplete");
            Sql("ALTER TABLE reg.DocumentVersions DROP CONSTRAINT CK_DocumentVersions_Status");
            Sql("ALTER TABLE reg.DocumentVersions DROP CONSTRAINT CK_DocumentVersions_EffectiveRange");
            DropIndex("reg.DocumentVersions", "IX_DocumentVersions_SupersedesVersionId");
            DropIndex("reg.ObligationCitations", "IX_ObligationCitations_ClauseId");
            DropForeignKey("reg.ObligationCitations", "FK_ObligationCitations_Clauses");
            DropForeignKey("reg.ObligationCitations", "FK_ObligationCitations_Obligations");
            DropForeignKey("reg.Obligations", "FK_Obligations_Versions");
            DropForeignKey("reg.Clauses", "FK_Clauses_Versions");
            DropForeignKey("reg.VersionPages", "FK_VersionPages_Versions");
            DropForeignKey("reg.VersionEntityScopes", "FK_VersionEntityScopes_Versions");
            DropForeignKey("reg.DocumentVersions", "FK_DocumentVersions_Supersedes");
            DropForeignKey("reg.DocumentVersions", "FK_DocumentVersions_Documents");

            DropIndex("reg.RegulatoryDocuments", new[] { "Issuer", "Title" });
            DropIndex("reg.Obligations", new[] { "VersionId", "Status" });
            DropIndex("reg.DocumentVersions", new[] { "DocumentId", "VersionLabel" });
            DropIndex("reg.Clauses", new[] { "VersionId", "Sequence" });
            DropTable("reg.VersionPages");
            DropTable("reg.VersionEntityScopes");
            DropTable("reg.RegulatoryDocuments");
            DropTable("reg.Obligations");
            DropTable("reg.ObligationCitations");
            DropTable("reg.DocumentVersions");
            DropTable("reg.Clauses");
        }
    }
}
