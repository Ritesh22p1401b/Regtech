using System.Data.Entity;
using System.Data.Entity.SqlServer;

namespace Regtech.Infrastructure.Persistence
{
    /// <summary>
    /// Code-based EF6 configuration (discovered automatically from the context's assembly),
    /// so Web.config needs no &lt;entityFramework&gt; section.
    /// </summary>
    public class ReguAuditDbConfiguration : DbConfiguration
    {
        public ReguAuditDbConfiguration()
        {
            SetProviderServices(SqlProviderServices.ProviderInvariantName, SqlProviderServices.Instance);
            SetDefaultConnectionFactory(new System.Data.Entity.Infrastructure.SqlConnectionFactory());
        }
    }
}
