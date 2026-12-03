namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class Phase5_AiGateway : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "ai.ExecutionLogs",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        StartedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CompletedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        DurationMs = c.Int(),
                        UserId = c.String(maxLength: 128),
                        OrganisationId = c.Guid(),
                        EngagementId = c.Guid(),
                        ConnectionId = c.Guid(nullable: false),
                        ProfileId = c.Guid(),
                        ProviderKind = c.Int(nullable: false),
                        ModelId = c.String(maxLength: 200),
                        Operation = c.Int(nullable: false),
                        Purpose = c.String(nullable: false, maxLength: 64),
                        Classification = c.Int(nullable: false),
                        Status = c.Int(nullable: false),
                        InputCharacters = c.Int(nullable: false),
                        EstimatedInputTokens = c.Int(nullable: false),
                        InputTokens = c.Int(),
                        OutputTokens = c.Int(),
                        FinishReason = c.String(maxLength: 32),
                        RequestSha256 = c.String(maxLength: 64, fixedLength: true),
                        ResponseSha256 = c.String(maxLength: 64, fixedLength: true),
                        ErrorCategory = c.String(maxLength: 32),
                        ErrorMessage = c.String(maxLength: 500),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.StartedUtc)
                .Index(t => new { t.ConnectionId, t.StartedUtc });
            
            CreateTable(
                "ai.ModelProfiles",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        Name = c.String(nullable: false, maxLength: 100),
                        ConnectionId = c.Guid(nullable: false),
                        Purpose = c.Int(nullable: false),
                        ModelId = c.String(nullable: false, maxLength: 200),
                        Capabilities = c.Int(nullable: false),
                        MaxInputTokens = c.Int(nullable: false),
                        MaxOutputTokens = c.Int(nullable: false),
                        TimeoutSeconds = c.Int(nullable: false),
                        Temperature = c.Decimal(nullable: false, precision: 3, scale: 2),
                        AllowedClassifications = c.Int(nullable: false),
                        Enabled = c.Boolean(nullable: false),
                        IsDefault = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Name, unique: true)
                .Index(t => t.ConnectionId);
            
            CreateTable(
                "ai.ProviderConnections",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        Name = c.String(nullable: false, maxLength: 100),
                        Kind = c.Int(nullable: false),
                        Endpoint = c.String(maxLength: 500),
                        AuthScheme = c.Int(nullable: false),
                        ApiKeyHeaderName = c.String(maxLength: 64),
                        SecretReference = c.String(nullable: false, maxLength: 64),
                        Enabled = c.Boolean(nullable: false),
                        SecretSetUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        SecretSetByUserId = c.String(maxLength: 128),
                        LastHealthResult = c.Int(),
                        LastHealthUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        LastHealthDetail = c.String(maxLength: 500),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Name, unique: true)
                .Index(t => t.SecretReference, unique: true);

            // ---- Hand-written: foreign keys (no cascades), filtered unique default, checks.
            AddForeignKey("ai.ModelProfiles", "ConnectionId", "ai.ProviderConnections", "Id", name: "FK_ModelProfiles_Connections");
            AddForeignKey("ai.ExecutionLogs", "ConnectionId", "ai.ProviderConnections", "Id", name: "FK_ExecutionLogs_Connections");
            AddForeignKey("ai.ExecutionLogs", "ProfileId", "ai.ModelProfiles", "Id", name: "FK_ExecutionLogs_Profiles");
            AddForeignKey("ai.ExecutionLogs", "OrganisationId", "org.Organisations", "Id", name: "FK_ExecutionLogs_Organisations");
            AddForeignKey("ai.ExecutionLogs", "EngagementId", "audit.Engagements", "Id", name: "FK_ExecutionLogs_Engagements");
            CreateIndex("ai.ExecutionLogs", "ProfileId", name: "IX_ExecutionLogs_ProfileId");
            CreateIndex("ai.ExecutionLogs", "EngagementId", name: "IX_ExecutionLogs_EngagementId");

            Sql("CREATE UNIQUE INDEX UX_ModelProfiles_DefaultPerPurpose ON ai.ModelProfiles (Purpose) WHERE IsDefault = 1");
            Sql("ALTER TABLE ai.ProviderConnections ADD CONSTRAINT CK_ProviderConnections_Enums CHECK (Kind BETWEEN 1 AND 5 AND AuthScheme BETWEEN 0 AND 3 AND (LastHealthResult IS NULL OR LastHealthResult IN (1, 2)))");
            Sql("ALTER TABLE ai.ProviderConnections ADD CONSTRAINT CK_ProviderConnections_Header CHECK ((AuthScheme = 3 AND ApiKeyHeaderName IS NOT NULL) OR (AuthScheme <> 3 AND ApiKeyHeaderName IS NULL))");
            Sql("ALTER TABLE ai.ModelProfiles ADD CONSTRAINT CK_ModelProfiles_Values CHECK (Purpose IN (1, 2) AND Capabilities BETWEEN 1 AND 127 AND AllowedClassifications BETWEEN 1 AND 31)");
            Sql("ALTER TABLE ai.ModelProfiles ADD CONSTRAINT CK_ModelProfiles_Limits CHECK (MaxInputTokens BETWEEN 1 AND 2000000 AND MaxOutputTokens BETWEEN 1 AND 200000 AND TimeoutSeconds BETWEEN 5 AND 600 AND Temperature BETWEEN 0 AND 2)");
            Sql("ALTER TABLE ai.ModelProfiles ADD CONSTRAINT CK_ModelProfiles_DefaultEnabled CHECK (IsDefault = 0 OR Enabled = 1)");
            Sql("ALTER TABLE ai.ExecutionLogs ADD CONSTRAINT CK_ExecutionLogs_Values CHECK (ProviderKind BETWEEN 1 AND 5 AND Operation BETWEEN 1 AND 3 AND Status BETWEEN 0 AND 5 AND Classification BETWEEN 0 AND 31 AND InputCharacters >= 0 AND EstimatedInputTokens >= 0)");
            Sql("ALTER TABLE ai.ExecutionLogs ADD CONSTRAINT CK_ExecutionLogs_Hashes CHECK ((RequestSha256 IS NULL OR (LEN(RequestSha256) = 64 AND RequestSha256 NOT LIKE '%[^0-9a-f]%')) AND (ResponseSha256 IS NULL OR (LEN(ResponseSha256) = 64 AND ResponseSha256 NOT LIKE '%[^0-9a-f]%')))");
            
        }
        
        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up().
            Sql("ALTER TABLE ai.ExecutionLogs DROP CONSTRAINT CK_ExecutionLogs_Hashes");
            Sql("ALTER TABLE ai.ExecutionLogs DROP CONSTRAINT CK_ExecutionLogs_Values");
            Sql("ALTER TABLE ai.ModelProfiles DROP CONSTRAINT CK_ModelProfiles_DefaultEnabled");
            Sql("ALTER TABLE ai.ModelProfiles DROP CONSTRAINT CK_ModelProfiles_Limits");
            Sql("ALTER TABLE ai.ModelProfiles DROP CONSTRAINT CK_ModelProfiles_Values");
            Sql("ALTER TABLE ai.ProviderConnections DROP CONSTRAINT CK_ProviderConnections_Header");
            Sql("ALTER TABLE ai.ProviderConnections DROP CONSTRAINT CK_ProviderConnections_Enums");
            Sql("DROP INDEX UX_ModelProfiles_DefaultPerPurpose ON ai.ModelProfiles");
            DropIndex("ai.ExecutionLogs", "IX_ExecutionLogs_EngagementId");
            DropIndex("ai.ExecutionLogs", "IX_ExecutionLogs_ProfileId");
            DropForeignKey("ai.ExecutionLogs", "FK_ExecutionLogs_Engagements");
            DropForeignKey("ai.ExecutionLogs", "FK_ExecutionLogs_Organisations");
            DropForeignKey("ai.ExecutionLogs", "FK_ExecutionLogs_Profiles");
            DropForeignKey("ai.ExecutionLogs", "FK_ExecutionLogs_Connections");
            DropForeignKey("ai.ModelProfiles", "FK_ModelProfiles_Connections");

            // ---- Scaffolded.
            DropIndex("ai.ProviderConnections", new[] { "SecretReference" });
            DropIndex("ai.ProviderConnections", new[] { "Name" });
            DropIndex("ai.ModelProfiles", new[] { "ConnectionId" });
            DropIndex("ai.ModelProfiles", new[] { "Name" });
            DropIndex("ai.ExecutionLogs", new[] { "ConnectionId", "StartedUtc" });
            DropIndex("ai.ExecutionLogs", new[] { "StartedUtc" });
            DropTable("ai.ProviderConnections");
            DropTable("ai.ModelProfiles");
            DropTable("ai.ExecutionLogs");
        }
    }
}
