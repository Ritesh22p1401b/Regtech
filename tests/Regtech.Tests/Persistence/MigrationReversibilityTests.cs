using System.Data.SqlClient;
using System.Linq;
using Regtech.Infrastructure.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Persistence
{
    /// <summary>
    /// Applies every migration to a fresh, test-owned database, rolls all the way back, and applies
    /// again. Uses its own ReguAudit_Tmp_* database, so the shared test and dev databases are untouched.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class MigrationReversibilityTests
    {
        [Fact]
        public void All_migrations_are_reversible()
        {
            var connectionString = TestWorld.TemporaryDatabase();
            try
            {
                var migrator = ReguAuditMigrator.Create(connectionString);
                migrator.Update();
                Assert.True(TableCount(connectionString) > 0);
                Assert.Equal(1, TriggerCount(connectionString));

                ReguAuditMigrator.Create(connectionString).Update("0"); // full rollback
                Assert.Equal(0, TableCount(connectionString));
                Assert.Equal(0, TriggerCount(connectionString));

                migrator = ReguAuditMigrator.Create(connectionString);
                migrator.Update();
                Assert.Empty(migrator.GetPendingMigrations());
            }
            finally
            {
                TestWorld.DropDatabase(connectionString);
            }
        }

        private static int TableCount(string cs) =>
            Scalar(cs, "SELECT COUNT(*) FROM sys.tables WHERE name <> '__MigrationHistory'");

        private static int TriggerCount(string cs) =>
            Scalar(cs, "SELECT COUNT(*) FROM sys.triggers WHERE name = 'TR_AuditEvents_AppendOnly'");

        private static int Scalar(string cs, string sql)
        {
            using (var c = new SqlConnection(cs))
            using (var cmd = new SqlCommand(sql, c))
            {
                c.Open();
                return (int)cmd.ExecuteScalar();
            }
        }
    }
}
