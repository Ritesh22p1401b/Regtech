namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class Phase2_TenancyEngagementsIdentity : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "sec.AuditEvents",
                c => new
                    {
                        Id = c.Long(nullable: false, identity: true),
                        OccurredUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        OrganisationId = c.Guid(),
                        ActorUserId = c.String(maxLength: 128),
                        Action = c.String(nullable: false, maxLength: 100),
                        EntityType = c.String(maxLength: 100),
                        EntityId = c.String(maxLength: 128),
                        Details = c.String(maxLength: 4000),
                        PreviousHash = c.String(maxLength: 64, fixedLength: true),
                        Hash = c.String(nullable: false, maxLength: 64, fixedLength: true),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.OrganisationId, t.EntityType, t.EntityId });
            
            CreateTable(
                "org.BusinessUnits",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        ParentBusinessUnitId = c.Guid(),
                        Code = c.String(nullable: false, maxLength: 50),
                        Name = c.String(nullable: false, maxLength: 200),
                        UnitType = c.Int(nullable: false),
                        Location = c.String(maxLength: 200),
                        IsActive = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.OrganisationId)
                .Index(t => new { t.RegulatedEntityId, t.Code }, unique: true);
            
            CreateTable(
                "audit.Engagements",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        RegulatedEntityId = c.Guid(nullable: false),
                        Reference = c.String(nullable: false, maxLength: 50),
                        Title = c.String(nullable: false, maxLength: 200),
                        AuditType = c.Int(nullable: false),
                        PeriodStart = c.DateTime(nullable: false, storeType: "date"),
                        PeriodEnd = c.DateTime(nullable: false, storeType: "date"),
                        Objectives = c.String(maxLength: 4000),
                        Scope = c.String(maxLength: 4000),
                        Status = c.Int(nullable: false),
                        PriorEngagementId = c.Guid(),
                        PriorAuditReference = c.String(maxLength: 200),
                        CancellationReason = c.String(maxLength: 4000),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.OrganisationId, t.Reference }, unique: true);
            
            CreateTable(
                "audit.EngagementScopeUnits",
                c => new
                    {
                        EngagementId = c.Guid(nullable: false),
                        BusinessUnitId = c.Guid(nullable: false),
                        AddedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        AddedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => new { t.EngagementId, t.BusinessUnitId });
            
            CreateTable(
                "audit.EngagementTeamMembers",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        EngagementId = c.Guid(nullable: false),
                        UserId = c.String(nullable: false, maxLength: 128),
                        Role = c.Int(nullable: false),
                        AddedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        AddedByUserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.EngagementId, t.UserId, t.Role }, unique: true);
            
            CreateTable(
                "org.OrganisationMembers",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        UserId = c.String(nullable: false, maxLength: 128),
                        Roles = c.Int(nullable: false),
                        IsActive = c.Boolean(nullable: false),
                        AddedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        AddedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.OrganisationId, t.UserId }, unique: true);
            
            CreateTable(
                "org.Organisations",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        Name = c.String(nullable: false, maxLength: 200),
                        Kind = c.Int(nullable: false),
                        JurisdictionCode = c.String(nullable: false, maxLength: 2, fixedLength: true),
                        IsActive = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Name, unique: true);
            
            CreateTable(
                "org.RegulatedEntities",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        OrganisationId = c.Guid(nullable: false),
                        LegalName = c.String(nullable: false, maxLength: 300),
                        ShortName = c.String(maxLength: 100),
                        Category = c.Int(nullable: false),
                        JurisdictionCode = c.String(nullable: false, maxLength: 2, fixedLength: true),
                        RegistrationReference = c.String(maxLength: 100),
                        IsActive = c.Boolean(nullable: false),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        CreatedByUserId = c.String(nullable: false, maxLength: 128),
                        UpdatedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        UpdatedByUserId = c.String(maxLength: 128),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => new { t.OrganisationId, t.LegalName }, unique: true);
            
            CreateTable(
                "dbo.AspNetRoles",
                c => new
                    {
                        Id = c.String(nullable: false, maxLength: 128),
                        Name = c.String(nullable: false, maxLength: 256),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Name, unique: true, name: "RoleNameIndex");
            
            CreateTable(
                "dbo.AspNetUserRoles",
                c => new
                    {
                        UserId = c.String(nullable: false, maxLength: 128),
                        RoleId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => new { t.UserId, t.RoleId })
                .ForeignKey("dbo.AspNetRoles", t => t.RoleId, cascadeDelete: true)
                .ForeignKey("dbo.AspNetUsers", t => t.UserId, cascadeDelete: true)
                .Index(t => t.UserId)
                .Index(t => t.RoleId);
            
            CreateTable(
                "dbo.AspNetUsers",
                c => new
                    {
                        Id = c.String(nullable: false, maxLength: 128),
                        DisplayName = c.String(nullable: false, maxLength: 200),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        Email = c.String(maxLength: 256),
                        EmailConfirmed = c.Boolean(nullable: false),
                        PasswordHash = c.String(),
                        SecurityStamp = c.String(),
                        PhoneNumber = c.String(),
                        PhoneNumberConfirmed = c.Boolean(nullable: false),
                        TwoFactorEnabled = c.Boolean(nullable: false),
                        LockoutEndDateUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        LockoutEnabled = c.Boolean(nullable: false),
                        AccessFailedCount = c.Int(nullable: false),
                        UserName = c.String(nullable: false, maxLength: 256),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.UserName, unique: true, name: "UserNameIndex");
            
            CreateTable(
                "dbo.AspNetUserClaims",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        UserId = c.String(nullable: false, maxLength: 128),
                        ClaimType = c.String(),
                        ClaimValue = c.String(),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.AspNetUsers", t => t.UserId, cascadeDelete: true)
                .Index(t => t.UserId);
            
            CreateTable(
                "dbo.AspNetUserLogins",
                c => new
                    {
                        LoginProvider = c.String(nullable: false, maxLength: 128),
                        ProviderKey = c.String(nullable: false, maxLength: 128),
                        UserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => new { t.LoginProvider, t.ProviderKey, t.UserId })
                .ForeignKey("dbo.AspNetUsers", t => t.UserId, cascadeDelete: true)
                .Index(t => t.UserId);

            // ---- Hand-written (not scaffolded): the domain POCOs have no navigation properties, so the
            // ---- relational integrity below is declared explicitly. No cascades: nothing deletes silently.
            AddForeignKey("org.OrganisationMembers", "OrganisationId", "org.Organisations", "Id", name: "FK_OrganisationMembers_Organisations");
            AddForeignKey("org.OrganisationMembers", "UserId", "dbo.AspNetUsers", "Id", name: "FK_OrganisationMembers_AspNetUsers");
            AddForeignKey("org.RegulatedEntities", "OrganisationId", "org.Organisations", "Id", name: "FK_RegulatedEntities_Organisations");
            AddForeignKey("org.BusinessUnits", "OrganisationId", "org.Organisations", "Id", name: "FK_BusinessUnits_Organisations");
            AddForeignKey("org.BusinessUnits", "RegulatedEntityId", "org.RegulatedEntities", "Id", name: "FK_BusinessUnits_RegulatedEntities");
            AddForeignKey("org.BusinessUnits", "ParentBusinessUnitId", "org.BusinessUnits", "Id", name: "FK_BusinessUnits_Parent");
            AddForeignKey("audit.Engagements", "OrganisationId", "org.Organisations", "Id", name: "FK_Engagements_Organisations");
            AddForeignKey("audit.Engagements", "RegulatedEntityId", "org.RegulatedEntities", "Id", name: "FK_Engagements_RegulatedEntities");
            AddForeignKey("audit.Engagements", "PriorEngagementId", "audit.Engagements", "Id", name: "FK_Engagements_PriorEngagement");
            AddForeignKey("audit.EngagementScopeUnits", "EngagementId", "audit.Engagements", "Id", name: "FK_EngagementScopeUnits_Engagements");
            AddForeignKey("audit.EngagementScopeUnits", "BusinessUnitId", "org.BusinessUnits", "Id", name: "FK_EngagementScopeUnits_BusinessUnits");
            AddForeignKey("audit.EngagementTeamMembers", "EngagementId", "audit.Engagements", "Id", name: "FK_EngagementTeamMembers_Engagements");
            AddForeignKey("audit.EngagementTeamMembers", "UserId", "dbo.AspNetUsers", "Id", name: "FK_EngagementTeamMembers_AspNetUsers");

            CreateIndex("org.OrganisationMembers", "UserId", name: "IX_OrganisationMembers_UserId");
            CreateIndex("org.RegulatedEntities", "OrganisationId", name: "IX_RegulatedEntities_OrganisationId");
            CreateIndex("audit.Engagements", "RegulatedEntityId", name: "IX_Engagements_RegulatedEntityId");
            CreateIndex("audit.EngagementScopeUnits", "BusinessUnitId", name: "IX_EngagementScopeUnits_BusinessUnitId");
            CreateIndex("audit.EngagementTeamMembers", "UserId", name: "IX_EngagementTeamMembers_UserId");

            Sql("ALTER TABLE audit.Engagements ADD CONSTRAINT CK_Engagements_Period CHECK (PeriodEnd >= PeriodStart)");
            Sql("ALTER TABLE audit.Engagements ADD CONSTRAINT CK_Engagements_Status CHECK (Status BETWEEN 1 AND 6)");
            Sql("ALTER TABLE org.OrganisationMembers ADD CONSTRAINT CK_OrganisationMembers_Roles CHECK (Roles > 0 AND Roles < 256)");
            Sql("ALTER TABLE org.Organisations ADD CONSTRAINT CK_Organisations_Jurisdiction CHECK (JurisdictionCode LIKE '[A-Z][A-Z]')");
            Sql("ALTER TABLE org.RegulatedEntities ADD CONSTRAINT CK_RegulatedEntities_Jurisdiction CHECK (JurisdictionCode LIKE '[A-Z][A-Z]')");

            // Append-only audit trail (defence in depth; production also withholds UPDATE/DELETE grants,
            // because TRUNCATE and privileged users bypass triggers).
            Sql(@"CREATE TRIGGER sec.TR_AuditEvents_AppendOnly ON sec.AuditEvents
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 51000, 'sec.AuditEvents is append-only: updates and deletes are not permitted.', 1;
END");
        }

        public override void Down()
        {
            // ---- Reverse of the hand-written section of Up().
            Sql("DROP TRIGGER sec.TR_AuditEvents_AppendOnly");
            Sql("ALTER TABLE org.RegulatedEntities DROP CONSTRAINT CK_RegulatedEntities_Jurisdiction");
            Sql("ALTER TABLE org.Organisations DROP CONSTRAINT CK_Organisations_Jurisdiction");
            Sql("ALTER TABLE org.OrganisationMembers DROP CONSTRAINT CK_OrganisationMembers_Roles");
            Sql("ALTER TABLE audit.Engagements DROP CONSTRAINT CK_Engagements_Status");
            Sql("ALTER TABLE audit.Engagements DROP CONSTRAINT CK_Engagements_Period");
            DropForeignKey("audit.EngagementTeamMembers", "FK_EngagementTeamMembers_AspNetUsers");
            DropForeignKey("audit.EngagementTeamMembers", "FK_EngagementTeamMembers_Engagements");
            DropForeignKey("audit.EngagementScopeUnits", "FK_EngagementScopeUnits_BusinessUnits");
            DropForeignKey("audit.EngagementScopeUnits", "FK_EngagementScopeUnits_Engagements");
            DropForeignKey("audit.Engagements", "FK_Engagements_PriorEngagement");
            DropForeignKey("audit.Engagements", "FK_Engagements_RegulatedEntities");
            DropForeignKey("audit.Engagements", "FK_Engagements_Organisations");
            DropForeignKey("org.BusinessUnits", "FK_BusinessUnits_Parent");
            DropForeignKey("org.BusinessUnits", "FK_BusinessUnits_RegulatedEntities");
            DropForeignKey("org.BusinessUnits", "FK_BusinessUnits_Organisations");
            DropForeignKey("org.RegulatedEntities", "FK_RegulatedEntities_Organisations");
            DropForeignKey("org.OrganisationMembers", "FK_OrganisationMembers_AspNetUsers");
            DropForeignKey("org.OrganisationMembers", "FK_OrganisationMembers_Organisations");
            DropIndex("audit.EngagementTeamMembers", "IX_EngagementTeamMembers_UserId");
            DropIndex("audit.EngagementScopeUnits", "IX_EngagementScopeUnits_BusinessUnitId");
            DropIndex("audit.Engagements", "IX_Engagements_RegulatedEntityId");
            DropIndex("org.RegulatedEntities", "IX_RegulatedEntities_OrganisationId");
            DropIndex("org.OrganisationMembers", "IX_OrganisationMembers_UserId");

            DropForeignKey("dbo.AspNetUserRoles", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.AspNetUserLogins", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.AspNetUserClaims", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.AspNetUserRoles", "RoleId", "dbo.AspNetRoles");
            DropIndex("dbo.AspNetUserLogins", new[] { "UserId" });
            DropIndex("dbo.AspNetUserClaims", new[] { "UserId" });
            DropIndex("dbo.AspNetUsers", "UserNameIndex");
            DropIndex("dbo.AspNetUserRoles", new[] { "RoleId" });
            DropIndex("dbo.AspNetUserRoles", new[] { "UserId" });
            DropIndex("dbo.AspNetRoles", "RoleNameIndex");
            DropIndex("org.RegulatedEntities", new[] { "OrganisationId", "LegalName" });
            DropIndex("org.Organisations", new[] { "Name" });
            DropIndex("org.OrganisationMembers", new[] { "OrganisationId", "UserId" });
            DropIndex("audit.EngagementTeamMembers", new[] { "EngagementId", "UserId", "Role" });
            DropIndex("audit.Engagements", new[] { "OrganisationId", "Reference" });
            DropIndex("org.BusinessUnits", new[] { "RegulatedEntityId", "Code" });
            DropIndex("org.BusinessUnits", new[] { "OrganisationId" });
            DropIndex("sec.AuditEvents", new[] { "OrganisationId", "EntityType", "EntityId" });
            DropTable("dbo.AspNetUserLogins");
            DropTable("dbo.AspNetUserClaims");
            DropTable("dbo.AspNetUsers");
            DropTable("dbo.AspNetUserRoles");
            DropTable("dbo.AspNetRoles");
            DropTable("org.RegulatedEntities");
            DropTable("org.Organisations");
            DropTable("org.OrganisationMembers");
            DropTable("audit.EngagementTeamMembers");
            DropTable("audit.EngagementScopeUnits");
            DropTable("audit.Engagements");
            DropTable("org.BusinessUnits");
            DropTable("sec.AuditEvents");
        }
    }
}
