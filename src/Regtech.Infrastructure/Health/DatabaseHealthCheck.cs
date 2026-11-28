using System;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Linq;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Infrastructure.Health
{
    /// <summary>
    /// Checks that SQL Server is reachable and that every source-controlled migration has been applied.
    /// </summary>
    public sealed class DatabaseHealthCheck
    {
        public const string CheckName = "database";
        private readonly string _connectionString;

        public DatabaseHealthCheck(string connectionString)
        {
            _connectionString = connectionString;
        }

        public HealthCheckResult Check()
        {
            var stopwatch = Stopwatch.StartNew();

            if (string.IsNullOrWhiteSpace(_connectionString))
            {
                return HealthCheckResult.Unhealthy(CheckName, 0, "Connection string 'ReguAudit' is not configured.");
            }

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand("SELECT 1", connection))
                {
                    connection.Open();
                    command.ExecuteScalar();
                }
            }
            catch (Exception ex) when (ex is SqlException || ex is InvalidOperationException || ex is ArgumentException)
            {
                Trace.TraceError("Database health check failed to connect: {0}", ex);
                return HealthCheckResult.Unhealthy(CheckName, stopwatch.ElapsedMilliseconds, "Database is unreachable.");
            }

            try
            {
                var pending = ReguAuditMigrator.Create(_connectionString).GetPendingMigrations().Count();

                return pending == 0
                    ? HealthCheckResult.Healthy(CheckName, stopwatch.ElapsedMilliseconds, "Connected; schema up to date.")
                    : HealthCheckResult.Degraded(CheckName, stopwatch.ElapsedMilliseconds,
                        pending + " pending migration(s).");
            }
            catch (Exception ex)
            {
                Trace.TraceError("Database health check failed to read migration state: {0}", ex);
                return HealthCheckResult.Unhealthy(CheckName, stopwatch.ElapsedMilliseconds, "Migration state could not be read.");
            }
        }
    }
}
