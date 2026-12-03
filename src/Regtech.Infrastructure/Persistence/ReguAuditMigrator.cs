using System;
using System.Data.Entity.Migrations;
using MigrationsConfiguration = Regtech.Infrastructure.Persistence.Migrations.Configuration;

namespace Regtech.Infrastructure.Persistence
{
    /// <summary>
    /// Creates a <see cref="DbMigrator"/> bound to an explicit connection string. The context instance
    /// is passed in, because EF6 would otherwise build the context through "name=ReguAudit" from
    /// app config and ignore the requested target database.
    /// </summary>
    public static class ReguAuditMigrator
    {
        public static DbMigrator Create(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentException("A connection string is required.", nameof(connectionString));
            }

            return new DbMigrator(new MigrationsConfiguration(), new ReguAuditDbContext(connectionString));
        }
    }
}
