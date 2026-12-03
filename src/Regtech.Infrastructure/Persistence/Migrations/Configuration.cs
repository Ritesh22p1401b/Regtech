using System.Data.Entity.Migrations;

namespace Regtech.Infrastructure.Persistence.Migrations
{
    public sealed class Configuration : DbMigrationsConfiguration<ReguAuditDbContext>
    {
        public Configuration()
        {
            // Every schema change must be an explicit, reviewed migration.
            AutomaticMigrationsEnabled = false;
            AutomaticMigrationDataLossAllowed = false;
            MigrationsDirectory = @"Persistence\Migrations";
            MigrationsNamespace = "Regtech.Infrastructure.Persistence.Migrations";
            ContextKey = "Regtech.ReguAudit";
        }

        // No Seed override: seed data is added only as reviewed, non-sensitive reference data.
    }
}
