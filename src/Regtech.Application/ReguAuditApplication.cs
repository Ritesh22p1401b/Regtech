using System;
using Regtech.Application.Account;
using Regtech.Application.Common;
using Regtech.Application.Engagements;
using Regtech.Application.Organisations;
using Regtech.Application.Platform;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application
{
    /// <summary>
    /// Per-request entry point for the web tier. One database context per instance; dispose at the
    /// end of the request. Every service enforces authorisation itself; the UI's checks are advisory only.
    /// </summary>
    public sealed class ReguAuditApplication : IDisposable
    {
        private readonly ReguAuditDbContext _db;
        private readonly ReguAuditUserManager _users;

        public ReguAuditApplication(string connectionString, IUserContext user)
            : this(connectionString, user, passwordHasher: null)
        {
        }

        /// <summary>Allows tests to supply a faster password hasher (internal: keeps Identity types off the public API).</summary>
        internal ReguAuditApplication(string connectionString, IUserContext user, Microsoft.AspNet.Identity.IPasswordHasher passwordHasher)
        {
            if (string.IsNullOrWhiteSpace(connectionString)) throw new ArgumentException("A connection string is required.", nameof(connectionString));

            _db = new ReguAuditDbContext(connectionString);
            _users = new ReguAuditUserManager(_db, passwordHasher);
            var access = new AccessControl(_db, user, connectionString);

            Platform = new PlatformService(_db, access, _users);
            Organisations = new OrganisationService(_db, access, _users);
            Engagements = new EngagementService(_db, access);
            Account = new AccountService(_db, _users, user, connectionString);
            Setup = new SetupService(_db, _users);
        }

        public PlatformService Platform { get; }
        public OrganisationService Organisations { get; }
        public EngagementService Engagements { get; }
        public AccountService Account { get; }
        public SetupService Setup { get; }

        public void Dispose()
        {
            _users.Dispose();
            _db.Dispose();
        }
    }
}
