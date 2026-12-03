using System;
using Regtech.AI.Providers;
using Regtech.Application.Account;
using Regtech.Application.Agents;
using Regtech.Application.Analytics;
using Regtech.Application.Findings;
using Regtech.Application.Ai;
using Regtech.Application.Common;
using Regtech.Application.Engagements;
using Regtech.Application.Evidence;
using Regtech.Application.Library;
using Regtech.Application.Organisations;
using Regtech.Application.Platform;
using Regtech.Application.Risk;
using Regtech.Application.Workpapers;
using Regtech.Infrastructure.Documents;
using Regtech.Infrastructure.Evidence;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;
using Regtech.Infrastructure.Secrets;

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
            : this(connectionString, user, passwordHasher: null, libraryStorePath: null)
        {
        }

        public ReguAuditApplication(string connectionString, IUserContext user, string libraryStorePath)
            : this(connectionString, user, passwordHasher: null, libraryStorePath: libraryStorePath)
        {
        }

        public ReguAuditApplication(string connectionString, IUserContext user, string libraryStorePath, EvidenceSettings evidence)
            : this(connectionString, user, passwordHasher: null, libraryStorePath: libraryStorePath, evidence: evidence)
        {
        }

        public ReguAuditApplication(string connectionString, IUserContext user, string libraryStorePath, EvidenceSettings evidence, AiSettings ai)
            : this(connectionString, user, passwordHasher: null, libraryStorePath: libraryStorePath, evidence: evidence, ai: ai)
        {
        }

        /// <summary>
        /// Allows tests to supply a faster password hasher, a substitute malware scanner, a secret store and a mock
        /// HTTP handler for AI providers (internal: keeps Identity, Infrastructure and HTTP types off the public API).
        /// </summary>
        internal ReguAuditApplication(string connectionString, IUserContext user, Microsoft.AspNet.Identity.IPasswordHasher passwordHasher,
            string libraryStorePath, EvidenceSettings evidence = null, IMalwareScanner scanner = null,
            AiSettings ai = null, ISecretStore secrets = null, System.Net.Http.HttpMessageHandler aiHandler = null,
            IAuthenticatorKeyProtector authenticatorKeys = null)
        {
            if (string.IsNullOrWhiteSpace(connectionString)) throw new ArgumentException("A connection string is required.", nameof(connectionString));

            _db = new ReguAuditDbContext(connectionString);
            _users = new ReguAuditUserManager(_db, passwordHasher);
            var access = new AccessControl(_db, user, connectionString);

            Platform = new PlatformService(_db, access, _users);
            Organisations = new OrganisationService(_db, access, _users);
            Engagements = new EngagementService(_db, access);
            Account = new AccountService(_db, _users, user, connectionString, authenticatorKeys);
            Setup = new SetupService(_db, _users);
            Library = new RegulatoryLibraryService(_db, access, _users, new FileSystemDocumentStore(libraryStorePath ?? DefaultLibraryStorePath));

            evidence = evidence ?? new EvidenceSettings();
            var evidenceStore = new LocalFileEvidenceStore(string.IsNullOrWhiteSpace(evidence.StorePath) ? EvidenceSettings.DefaultStorePath : evidence.StorePath);
            Evidence = new EvidenceService(_db, access, evidenceStore, scanner ?? CreateScanner(evidence), evidence);

            secrets = secrets ?? new EnvironmentOverrideSecretStore(new DpapiFileSecretStore(
                string.IsNullOrWhiteSpace(ai?.SecretStorePath) ? AiSettings.DefaultSecretStorePath : ai.SecretStorePath));
            Ai = new AiGatewayService(_db, access, secrets, new AiProviderRegistry(aiHandler));
            Risk = new RiskService(_db, access, Library);
            Workpapers = new WorkpaperService(_db, access, Library);
            Analytics = new AnalyticsService(_db, access, evidenceStore);
            Findings = new FindingService(_db, access, Library);
            Agents = new AgentService(_db, access, Ai, Evidence, Library, Engagements, Risk, Workpapers, Analytics, Findings);
        }

        public WorkpaperService Workpapers { get; }

        public AnalyticsService Analytics { get; }
        public FindingService Findings { get; }

        public AiGatewayService Ai { get; }

        public AgentService Agents { get; }

        public RiskService Risk { get; }

        public PlatformService Platform { get; }
        public OrganisationService Organisations { get; }
        public EngagementService Engagements { get; }
        public AccountService Account { get; }
        public SetupService Setup { get; }
        public RegulatoryLibraryService Library { get; }
        public EvidenceService Evidence { get; }

        private static IMalwareScanner CreateScanner(EvidenceSettings settings)
        {
            var name = (settings.MalwareScanner ?? "").Trim();
            if (name.Equals("Defender", StringComparison.OrdinalIgnoreCase)) return new MicrosoftDefenderScanner(settings.DefenderPath);
            if (name.Length == 0 || name.Equals("None", StringComparison.OrdinalIgnoreCase)) return new NoMalwareScanner();
            throw new InvalidOperationException("Unknown malware scanner '" + name + "'. Use Defender or None.");
        }

        /// <summary>Where uploaded library sources are kept when no path is configured (App_Data is never web-served).</summary>
        public static string DefaultLibraryStorePath => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "library");

        public void Dispose()
        {
            _users.Dispose();
            _db.Dispose();
        }
    }
}
