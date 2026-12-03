namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class Phase4_EvidenceWorkspace : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "evid.ChecklistTemplateItems",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        TemplateId = c.Guid(nullable: false),
                        Sequence = c.Int(nullable: false),
                        Category = c.String(nullable: false, maxLength: 100),
                        Title = c.String(nullable: false, maxLength: 300),
                        Description = c.String(maxLength: 2000),
                        DefaultConfidentiality = c.Int(nullable: false),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.TemplateId, t.Sequence }, unique: true);
            
            CreateTable(
                "evid.ChecklistTemplates",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        Name = c.String(nullable: false, maxLength: 200),
                        Description = c.String(maxLength: 2000),
                        IsActive = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.OrganisationId, t.Name }, unique: true);
            
            CreateTable(
                "evid.EvidenceFiles",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        RequestId = c.Guid(nullable: false),
                        DocumentKey = c.Guid(nullable: false),
                        Version = c.Int(nullable: false),
                        OriginalFileName = c.String(nullable: false, maxLength: 260),
                        DeclaredContentType = c.String(maxLength: 200),
                        DetectedType = c.Int(nullable: false),
                        StorageKey = c.String(nullable: false, maxLength: 200),
                        SizeBytes = c.Long(nullable: false),
                        Sha256 = c.String(nullable: false, maxLength: 64, fixedLength: true),
                        Confidentiality = c.Int(nullable: false),
                        Note = c.String(maxLength: 1000),
                        UploadedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        UploadedByUserId = c.String(nullable: false, maxLength: 128),
                        ProcessingStatus = c.Int(nullable: false),
                        ProcessingMessage = c.String(maxLength: 1000),
                        ProcessedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        PageCount = c.Int(),
                        SheetCount = c.Int(),
                        RowCount = c.Int(),
                        HasTextLayer = c.Boolean(),
                        ScanStatus = c.Int(nullable: false),
                        ScanEngine = c.String(maxLength: 100),
                        ScannedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        DuplicateOfFileId = c.Guid(),
                        ReviewStatus = c.Int(nullable: false),
                        ReviewComment = c.String(maxLength: 1000),
                        ReviewedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ReviewedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.Sha256 })
                .Index(t => t.RequestId)
                .Index(t => new { t.DocumentKey, t.Version }, unique: true)
                .Index(t => t.StorageKey, unique: true);
            
            CreateTable(
                "evid.EvidenceRequests",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        Number = c.Int(nullable: false),
                        Category = c.String(nullable: false, maxLength: 100),
                        Title = c.String(nullable: false, maxLength: 300),
                        Description = c.String(maxLength: 2000),
                        BusinessUnitId = c.Guid(),
                        PeriodFrom = c.DateTime(storeType: "date"),
                        PeriodTo = c.DateTime(storeType: "date"),
                        DueDate = c.DateTime(storeType: "date"),
                        AssignedClientUserId = c.String(maxLength: 128),
                        Confidentiality = c.Int(nullable: false),
                        Status = c.Int(nullable: false),
                        StatusReason = c.String(maxLength: 2000),
                        RequestedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        RequestedByUserId = c.String(maxLength: 128),
                        ReviewedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        ReviewedByUserId = c.String(maxLength: 128),
                        SourceTemplateItemId = c.Guid(),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.OrganisationId)
                .Index(t => new { t.EngagementId, t.Number }, unique: true);
            
            // ---- Hand-written: relational integrity (no cascades) and enum/state checks.
            AddForeignKey("evid.ChecklistTemplates", "OrganisationId", "org.Organisations", "Id", name: "FK_ChecklistTemplates_Organisations");
            AddForeignKey("evid.ChecklistTemplateItems", "TemplateId", "evid.ChecklistTemplates", "Id", name: "FK_ChecklistTemplateItems_Templates");
            AddForeignKey("evid.EvidenceRequests", "OrganisationId", "org.Organisations", "Id", name: "FK_EvidenceRequests_Organisations");
            AddForeignKey("evid.EvidenceRequests", "EngagementId", "audit.Engagements", "Id", name: "FK_EvidenceRequests_Engagements");
            AddForeignKey("evid.EvidenceRequests", "BusinessUnitId", "org.BusinessUnits", "Id", name: "FK_EvidenceRequests_BusinessUnits");
            AddForeignKey("evid.EvidenceFiles", "RequestId", "evid.EvidenceRequests", "Id", name: "FK_EvidenceFiles_Requests");
            AddForeignKey("evid.EvidenceFiles", "EngagementId", "audit.Engagements", "Id", name: "FK_EvidenceFiles_Engagements");
            AddForeignKey("evid.EvidenceFiles", "DuplicateOfFileId", "evid.EvidenceFiles", "Id", name: "FK_EvidenceFiles_DuplicateOf");
            CreateIndex("evid.EvidenceRequests", "BusinessUnitId", name: "IX_EvidenceRequests_BusinessUnitId");
            CreateIndex("evid.EvidenceFiles", "DuplicateOfFileId", name: "IX_EvidenceFiles_DuplicateOfFileId");

            Sql("ALTER TABLE evid.ChecklistTemplateItems ADD CONSTRAINT CK_ChecklistTemplateItems_Confidentiality CHECK (DefaultConfidentiality IN (1, 2, 3))");
            Sql("ALTER TABLE evid.EvidenceRequests ADD CONSTRAINT CK_EvidenceRequests_Status CHECK (Status BETWEEN 1 AND 10 AND Confidentiality IN (1, 2, 3))");
            Sql("ALTER TABLE evid.EvidenceRequests ADD CONSTRAINT CK_EvidenceRequests_Period CHECK (PeriodTo IS NULL OR PeriodFrom IS NULL OR PeriodTo >= PeriodFrom)");
            Sql("ALTER TABLE evid.EvidenceRequests ADD CONSTRAINT CK_EvidenceRequests_Accepted CHECK (Status <> 7 OR ReviewedByUserId IS NOT NULL)");
            Sql("ALTER TABLE evid.EvidenceFiles ADD CONSTRAINT CK_EvidenceFiles_States CHECK (ProcessingStatus BETWEEN 1 AND 5 AND ScanStatus BETWEEN 0 AND 3 AND ReviewStatus BETWEEN 1 AND 3 AND Confidentiality IN (1, 2, 3) AND DetectedType BETWEEN 1 AND 7)");
            Sql("ALTER TABLE evid.EvidenceFiles ADD CONSTRAINT CK_EvidenceFiles_Integrity CHECK (Version >= 1 AND SizeBytes >= 0 AND LEN(Sha256) = 64 AND Sha256 NOT LIKE '%[^0-9a-f]%')");
            Sql("ALTER TABLE evid.EvidenceFiles ADD CONSTRAINT CK_EvidenceFiles_InfectedQuarantined CHECK (ScanStatus <> 2 OR ProcessingStatus = 5)");
            Sql("ALTER TABLE evid.EvidenceFiles ADD CONSTRAINT CK_EvidenceFiles_Review CHECK (ReviewStatus = 1 OR (ReviewedByUserId IS NOT NULL AND ReviewedByUserId <> UploadedByUserId))");
        }
        
        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up().
            Sql("ALTER TABLE evid.EvidenceFiles DROP CONSTRAINT CK_EvidenceFiles_Review");
            Sql("ALTER TABLE evid.EvidenceFiles DROP CONSTRAINT CK_EvidenceFiles_InfectedQuarantined");
            Sql("ALTER TABLE evid.EvidenceFiles DROP CONSTRAINT CK_EvidenceFiles_Integrity");
            Sql("ALTER TABLE evid.EvidenceFiles DROP CONSTRAINT CK_EvidenceFiles_States");
            Sql("ALTER TABLE evid.EvidenceRequests DROP CONSTRAINT CK_EvidenceRequests_Accepted");
            Sql("ALTER TABLE evid.EvidenceRequests DROP CONSTRAINT CK_EvidenceRequests_Period");
            Sql("ALTER TABLE evid.EvidenceRequests DROP CONSTRAINT CK_EvidenceRequests_Status");
            Sql("ALTER TABLE evid.ChecklistTemplateItems DROP CONSTRAINT CK_ChecklistTemplateItems_Confidentiality");
            DropIndex("evid.EvidenceFiles", "IX_EvidenceFiles_DuplicateOfFileId");
            DropIndex("evid.EvidenceRequests", "IX_EvidenceRequests_BusinessUnitId");
            DropForeignKey("evid.EvidenceFiles", "FK_EvidenceFiles_DuplicateOf");
            DropForeignKey("evid.EvidenceFiles", "FK_EvidenceFiles_Engagements");
            DropForeignKey("evid.EvidenceFiles", "FK_EvidenceFiles_Requests");
            DropForeignKey("evid.EvidenceRequests", "FK_EvidenceRequests_BusinessUnits");
            DropForeignKey("evid.EvidenceRequests", "FK_EvidenceRequests_Engagements");
            DropForeignKey("evid.EvidenceRequests", "FK_EvidenceRequests_Organisations");
            DropForeignKey("evid.ChecklistTemplateItems", "FK_ChecklistTemplateItems_Templates");
            DropForeignKey("evid.ChecklistTemplates", "FK_ChecklistTemplates_Organisations");

            // ---- Scaffolded.
            DropIndex("evid.EvidenceRequests", new[] { "EngagementId", "Number" });
            DropIndex("evid.EvidenceRequests", new[] { "OrganisationId" });
            DropIndex("evid.EvidenceFiles", new[] { "StorageKey" });
            DropIndex("evid.EvidenceFiles", new[] { "DocumentKey", "Version" });
            DropIndex("evid.EvidenceFiles", new[] { "RequestId" });
            DropIndex("evid.EvidenceFiles", new[] { "EngagementId", "Sha256" });
            DropIndex("evid.ChecklistTemplates", new[] { "OrganisationId", "Name" });
            DropIndex("evid.ChecklistTemplateItems", new[] { "TemplateId", "Sequence" });
            DropTable("evid.EvidenceFiles");
            DropTable("evid.EvidenceRequests");
            DropTable("evid.ChecklistTemplateItems");
            DropTable("evid.ChecklistTemplates");
        }
    }
}
