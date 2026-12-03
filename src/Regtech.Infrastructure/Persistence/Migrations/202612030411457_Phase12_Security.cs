namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;

    /// <summary>
    /// Phase 12: TOTP authenticators (DPAPI-protected keys) and hashed single-use recovery codes, both in schema sec.
    /// </summary>
    public partial class Phase12_Security : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "sec.UserAuthenticators",
                c => new
                    {
                        UserId = c.String(nullable: false, maxLength: 128),
                        ProtectedKey = c.Binary(nullable: false, maxLength: 1024),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        ConfirmedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                        LastAcceptedStep = c.Long(),
                    })
                .PrimaryKey(t => t.UserId);

            CreateTable(
                "sec.UserRecoveryCodes",
                c => new
                    {
                        Id = c.Guid(nullable: false),
                        UserId = c.String(nullable: false, maxLength: 128),
                        CodeHash = c.String(nullable: false, maxLength: 256),
                        CreatedUtc = c.DateTime(nullable: false, precision: 7, storeType: "datetime2"),
                        UsedUtc = c.DateTime(precision: 7, storeType: "datetime2"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.UserId);

            AddForeignKey("sec.UserAuthenticators", "UserId", "dbo.AspNetUsers", "Id", cascadeDelete: true, name: "FK_UserAuthenticators_AspNetUsers");
            AddForeignKey("sec.UserRecoveryCodes", "UserId", "dbo.AspNetUsers", "Id", cascadeDelete: true, name: "FK_UserRecoveryCodes_AspNetUsers");
            Sql("ALTER TABLE sec.UserAuthenticators ADD CONSTRAINT CK_UserAuthenticators_Values CHECK (DATALENGTH(ProtectedKey) > 0 AND (ConfirmedUtc IS NULL OR ConfirmedUtc >= CreatedUtc) AND (LastAcceptedStep IS NULL OR LastAcceptedStep > 0))");
            Sql("ALTER TABLE sec.UserRecoveryCodes ADD CONSTRAINT CK_UserRecoveryCodes_Used CHECK (UsedUtc IS NULL OR UsedUtc >= CreatedUtc)");
        }

        public override void Down()
        {
            DropForeignKey("sec.UserRecoveryCodes", "FK_UserRecoveryCodes_AspNetUsers");
            DropForeignKey("sec.UserAuthenticators", "FK_UserAuthenticators_AspNetUsers");
            DropIndex("sec.UserRecoveryCodes", new[] { "UserId" });
            DropTable("sec.UserRecoveryCodes");
            DropTable("sec.UserAuthenticators");
        }
    }
}
