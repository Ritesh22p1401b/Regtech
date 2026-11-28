using System;
using System.Data.Entity;
using System.Data.Entity.ModelConfiguration.Conventions;

namespace Regtech.Infrastructure.Persistence
{
    /// <summary>
    /// Authoritative relational store for ReguAudit AI. Schema changes are made only through
    /// explicit, source-controlled migrations: the database initializer is disabled so the
    /// application never creates or alters the schema on its own.
    /// </summary>
    public class ReguAuditDbContext : DbContext
    {
        public const string ConnectionStringName = "ReguAudit";

        static ReguAuditDbContext()
        {
            Database.SetInitializer<ReguAuditDbContext>(null);
        }

        public ReguAuditDbContext()
            : base("name=" + ConnectionStringName)
        {
        }

        public ReguAuditDbContext(string nameOrConnectionString)
            : base(nameOrConnectionString)
        {
        }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            modelBuilder.Conventions.Remove<PluralizingTableNameConvention>();

            // UTC timestamps are stored as datetime2; money uses explicit precision.
            modelBuilder.Properties<DateTime>().Configure(p => p.HasColumnType("datetime2"));
            modelBuilder.Properties<decimal>().Configure(p => p.HasPrecision(19, 4));
        }
    }
}
