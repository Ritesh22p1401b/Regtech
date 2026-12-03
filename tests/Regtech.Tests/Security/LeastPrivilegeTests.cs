using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using Regtech.Infrastructure.Persistence;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Security
{
    /// <summary>
    /// Phase 12 (H5): tools/sql/Grant-ReguAuditApp.sql on a freshly migrated temporary database. A user without a login stands in for
    /// the app pool identity; statements run under EXECUTE AS USER.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class LeastPrivilegeTests
    {
        private const string AppUser = "reguaudit_test_app";

        private static string ScriptPath
        {
            get
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Regtech.slnx"))) dir = dir.Parent;
                if (dir == null) throw new InvalidOperationException("Repository root not found.");
                return Path.Combine(dir.FullName, "tools", "sql", "Grant-ReguAuditApp.sql");
            }
        }

        [Fact]
        public void App_role_can_read_and_write_data_but_not_change_schema_audit_events_or_migration_history()
        {
            var cs = TestWorld.TemporaryDatabase();
            try
            {
                ReguAuditMigrator.Create(cs).Update();
                using (var c = new SqlConnection(cs))
                {
                    c.Open();
                    var script = File.ReadAllText(ScriptPath);
                    Exec(c, script);
                    Exec(c, script); // idempotent
                    Exec(c, "CREATE USER " + AppUser + " WITHOUT LOGIN; ALTER ROLE reguaudit_app ADD MEMBER " + AppUser + ";");

                    // Every user table: full DML, except the two protected tables.
                    var tables = new List<string>();
                    using (var cmd = new SqlCommand("SELECT QUOTENAME(s.name) + '.' + QUOTENAME(t.name) FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id", c))
                    using (var r = cmd.ExecuteReader()) while (r.Read()) tables.Add(r.GetString(0));
                    Assert.True(tables.Count > 50);

                    foreach (var table in tables)
                    {
                        var audit = table == "[sec].[AuditEvents]";
                        var history = table == "[dbo].[__MigrationHistory]";
                        Assert.True(Perm(c, table, "SELECT"), table + " SELECT");
                        Assert.Equal(!history, Perm(c, table, "INSERT"));
                        Assert.Equal(!audit && !history, Perm(c, table, "UPDATE"));
                        Assert.Equal(!audit && !history, Perm(c, table, "DELETE"));
                        Assert.False(Perm(c, table, "ALTER"), table + " ALTER");
                    }
                    Assert.False(DbPerm(c, "CREATE TABLE"));
                    Assert.False(DbPerm(c, "ALTER"));
                    Assert.False(DbPerm(c, "CONTROL"));
                    Assert.False(DbPerm(c, "ALTER ANY SCHEMA"));

                    // Real statements under the app identity.
                    AsApp(c, "SELECT COUNT(*) FROM sec.AuditEvents");
                    AsApp(c, "BEGIN TRAN; DECLARE @r int; EXEC @r = sp_getapplock @Resource = 'ReguAudit.AuditChain', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 1000; IF @r < 0 THROW 50000, 'no lock', 1; COMMIT;");
                    AsApp(c, "INSERT INTO sec.AuditEvents (OccurredUtc, Action, Hash) VALUES (SYSUTCDATETIME(), 'LeastPrivilegeTest', REPLICATE('0', 64))");
                    Assert.Equal(229, AsAppError(c, "UPDATE sec.AuditEvents SET Details = N'x'"));
                    Assert.Equal(229, AsAppError(c, "DELETE FROM sec.AuditEvents"));
                    Assert.Equal(229, AsAppError(c, "DELETE FROM dbo.__MigrationHistory"));
                    Assert.Equal(262, AsAppError(c, "CREATE TABLE dbo.Intruder (Id int)"));
                    Assert.Equal(1088, AsAppError(c, "TRUNCATE TABLE ai.ExecutionLogs"));
                    Assert.NotEqual(0, AsAppError(c, "DISABLE TRIGGER ALL ON sec.AuditEvents"));
                }
            }
            finally
            {
                TestWorld.DropDatabase(cs);
            }
        }

        private static void Exec(SqlConnection c, string sql)
        {
            using (var cmd = new SqlCommand(sql, c)) cmd.ExecuteNonQuery();
        }

        private static bool Perm(SqlConnection c, string table, string permission) =>
            Scalar(c, "EXECUTE AS USER = '" + AppUser + "'; SELECT HAS_PERMS_BY_NAME(@t, 'OBJECT', @p); REVERT;", table, permission) == 1;

        private static bool DbPerm(SqlConnection c, string permission) =>
            Scalar(c, "EXECUTE AS USER = '" + AppUser + "'; SELECT HAS_PERMS_BY_NAME(NULL, 'DATABASE', @p); REVERT;", null, permission) == 1;

        private static int Scalar(SqlConnection c, string sql, string table, string permission)
        {
            using (var cmd = new SqlCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@t", (object)table ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@p", permission);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static void AsApp(SqlConnection c, string sql)
        {
            Exec(c, "EXECUTE AS USER = '" + AppUser + "';");
            try { Exec(c, sql); }
            finally { Exec(c, "REVERT;"); }
        }

        /// <summary>Runs a statement as the app and returns the SQL error number (0 if it succeeded).</summary>
        private static int AsAppError(SqlConnection c, string sql)
        {
            Exec(c, "EXECUTE AS USER = '" + AppUser + "';");
            try
            {
                Exec(c, sql);
                return 0;
            }
            catch (SqlException ex)
            {
                return ex.Number;
            }
            finally
            {
                Exec(c, "IF USER_NAME() = '" + AppUser + "' REVERT;");
            }
        }
    }
}
