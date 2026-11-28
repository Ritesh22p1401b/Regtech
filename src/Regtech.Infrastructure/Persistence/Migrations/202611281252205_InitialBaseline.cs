namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    /// <summary>
    /// Phase 1 baseline: creates the database and the __MigrationHistory table only.
    /// Domain tables arrive in later, separately reviewed migrations.
    /// </summary>
    public partial class InitialBaseline : DbMigration
    {
        public override void Up()
        {
        }
        
        public override void Down()
        {
        }
    }
}
