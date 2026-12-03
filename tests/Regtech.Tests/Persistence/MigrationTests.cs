using System.Data.Entity.Migrations;
using System.Linq;
using Regtech.Infrastructure.Health;
using Regtech.Infrastructure.Persistence;
using Xunit;
using MigrationsConfiguration = Regtech.Infrastructure.Persistence.Migrations.Configuration;

namespace Regtech.Tests.Persistence
{
    [Collection(DatabaseCollection.Name)]
    public class MigrationTests
    {
        private static DbMigrator CreateMigrator() => ReguAuditMigrator.Create(TestDatabase.ConnectionString);

        [Fact]
        public void Migrations_are_explicit_only()
        {
            var configuration = new MigrationsConfiguration();
            Assert.False(configuration.AutomaticMigrationsEnabled);
            Assert.False(configuration.AutomaticMigrationDataLossAllowed);
        }

        [Fact]
        public void At_least_one_migration_is_source_controlled()
        {
            Assert.NotEmpty(CreateMigrator().GetLocalMigrations());
        }

        [Fact]
        public void All_migrations_apply_and_model_matches_last_migration()
        {
            // Update() creates the test database if needed. It throws AutomaticMigrationsDisabledException
            // if the EF model has changed without a corresponding migration (model drift guard).
            var migrator = CreateMigrator();
            migrator.Update();

            Assert.Empty(migrator.GetPendingMigrations());
            Assert.Contains(migrator.GetLocalMigrations().Last(), migrator.GetDatabaseMigrations());
        }

        [Fact]
        public void Health_check_reports_healthy_after_migrations()
        {
            CreateMigrator().Update();

            var result = new DatabaseHealthCheck(TestDatabase.ConnectionString).Check();

            Assert.Equal(HealthStatus.Healthy, result.Status);
        }
    }

    [CollectionDefinition(Name, DisableParallelization = true)]
    public class DatabaseCollection
    {
        public const string Name = "SQL Server";
    }
}
