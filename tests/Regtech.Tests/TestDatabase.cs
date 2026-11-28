using System;
using System.Data.SqlClient;

namespace Regtech.Tests
{
    /// <summary>
    /// Integration tests run against a dedicated database that the tests create and own
    /// (default <c>ReguAudit_Test</c> on the local default instance). They never touch the
    /// development <c>ReguAudit</c> database and never drop anything.
    /// Override with the REGUAUDIT_TEST_SQL environment variable.
    /// </summary>
    internal static class TestDatabase
    {
        public const string DefaultConnectionString =
            "Server=.;Database=ReguAudit_Test;Integrated Security=true;Connect Timeout=10";

        public static string ConnectionString
        {
            get
            {
                var value = Environment.GetEnvironmentVariable("REGUAUDIT_TEST_SQL");
                var connectionString = string.IsNullOrWhiteSpace(value) ? DefaultConnectionString : value;
                var builder = new SqlConnectionStringBuilder(connectionString);
                if (string.Equals(builder.InitialCatalog, "ReguAudit", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Tests must not run against the development database 'ReguAudit'.");
                }
                return connectionString;
            }
        }
    }
}
