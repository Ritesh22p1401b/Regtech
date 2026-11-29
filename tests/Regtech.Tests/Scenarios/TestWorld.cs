using System;
using System.Data.SqlClient;
using System.Linq;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Regtech.Application;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Tests.Scenarios
{
    /// <summary>
    /// Builds isolated scenarios in the shared test database. Every scenario uses fresh, uniquely
    /// named organisations and users, so tests never depend on each other's data.
    /// </summary>
    internal static class TestWorld
    {
        public const string Password = "Correct-Horse-9-Battery";
        private static readonly object Sync = new object();
        private static bool _migrated;

        /// <summary>Fast hasher for tests only (the minimum the hasher allows); production uses 600,000 iterations.</summary>
        public static readonly IPasswordHasher FastHasher = new Pbkdf2Sha256PasswordHasher(10000);

        public static string ConnectionString
        {
            get
            {
                lock (Sync)
                {
                    if (!_migrated)
                    {
                        ReguAuditMigrator.Create(TestDatabase.ConnectionString).Update();
                        _migrated = true;
                    }
                }
                return TestDatabase.ConnectionString;
            }
        }

        public static ReguAuditApplication As(string userId) => As(userId, null);

        /// <summary>An application whose evidence uses the test store and, optionally, a substitute malware scanner or settings.</summary>
        public static ReguAuditApplication As(string userId, Regtech.Infrastructure.Evidence.IMalwareScanner scanner, Regtech.Application.Evidence.EvidenceSettings evidence = null) =>
            new ReguAuditApplication(ConnectionString, new FixedUserContext(userId), FastHasher, LibraryStorePath,
                evidence ?? new Regtech.Application.Evidence.EvidenceSettings { StorePath = EvidenceStorePath }, scanner,
                new Regtech.Application.Ai.AiSettings { SecretStorePath = SecretStorePath });

        /// <summary>An application whose AI providers are reached only through <paramref name="handler"/> (no real network).</summary>
        public static ReguAuditApplication AsAi(string userId, System.Net.Http.HttpMessageHandler handler, Regtech.Infrastructure.Secrets.ISecretStore secrets) =>
            new ReguAuditApplication(ConnectionString, new FixedUserContext(userId), FastHasher, LibraryStorePath,
                new Regtech.Application.Evidence.EvidenceSettings { StorePath = EvidenceStorePath }, null,
                new Regtech.Application.Ai.AiSettings { SecretStorePath = SecretStorePath }, secrets, handler);

        /// <summary>DPAPI secrets written by tests go to a temp folder, never the real store.</summary>
        public static readonly string SecretStorePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ReguAuditTests", "secrets");

        /// <summary>Evidence files written by tests go to a temp folder outside the repository.</summary>
        public static readonly string EvidenceStorePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ReguAuditTests", "evidence");

        public static string Unique(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 10);

        /// <summary>Library source files written by tests go to a temp folder, never the web App_Data.</summary>
        public static readonly string LibraryStorePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ReguAuditTests", "library");

        public static string NewUser(string displayName, bool platformAdministrator = false, params string[] platformRoles)
        {
            using (var db = new ReguAuditDbContext(ConnectionString))
            using (var users = new ReguAuditUserManager(db, FastHasher))
            {
                var email = Unique(displayName.Replace(' ', '.').ToLowerInvariant()) + "@example.test";
                var user = new ApplicationUser { UserName = email, Email = email, DisplayName = displayName, CreatedUtc = DateTime.UtcNow };
                var result = users.Create(user, Password);
                if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors));

                foreach (var role in platformRoles)
                {
                    if (!db.Roles.Any(r => r.Name == role))
                    {
                        db.Roles.Add(new IdentityRole(role));
                        db.SaveChanges();
                    }
                    users.AddToRole(user.Id, role);
                }

                if (platformAdministrator)
                {
                    if (!db.Roles.Any(r => r.Name == PlatformRoles.PlatformAdministrator))
                    {
                        db.Roles.Add(new IdentityRole(PlatformRoles.PlatformAdministrator));
                        db.SaveChanges();
                    }
                    users.AddToRole(user.Id, PlatformRoles.PlatformAdministrator);
                }
                return user.Id;
            }
        }

        public static string EmailOf(string userId)
        {
            using (var db = new ReguAuditDbContext(ConnectionString))
            {
                return db.Users.Single(u => u.Id == userId).Email;
            }
        }

        public static int CountEvents(string action, string actorUserId = null)
        {
            using (var db = new ReguAuditDbContext(ConnectionString))
            {
                return db.AuditEvents.Count(e => e.Action == action && (actorUserId == null || e.ActorUserId == actorUserId));
            }
        }

        public static int CountEventsFor(string entityType, Guid entityId)
        {
            var id = entityId.ToString();
            using (var db = new ReguAuditDbContext(ConnectionString))
            {
                return db.AuditEvents.Count(e => e.EntityType == entityType && e.EntityId == id);
            }
        }

        /// <summary>
        /// A complete tenant: organisation, people in each role, one commercial-bank entity with two branches.
        /// </summary>
        public static Tenant CreateTenant()
        {
            var t = new Tenant
            {
                PlatformAdmin = NewUser("Platform Admin", platformAdministrator: true),
                OrgAdmin = NewUser("Org Admin")
            };

            using (var app = As(t.PlatformAdmin))
            {
                t.OrganisationId = app.Platform.CreateOrganisation(Unique("Firm"), OrganisationKind.AuditFirm, "IN",
                    EmailOf(t.OrgAdmin), "Org Admin", null);
            }

            using (var app = As(t.OrgAdmin))
            {
                t.Partner = AddMember(app, t.OrganisationId, "Partner", OrganisationRole.EngagementPartner);
                t.Manager = AddMember(app, t.OrganisationId, "Manager", OrganisationRole.AuditManager);
                t.ReviewerManager = AddMember(app, t.OrganisationId, "Reviewer", OrganisationRole.AuditManager);
                t.Auditor = AddMember(app, t.OrganisationId, "Auditor", OrganisationRole.Auditor);
                t.OutsideAuditor = AddMember(app, t.OrganisationId, "Outside Auditor", OrganisationRole.Auditor);
                t.Client = AddMember(app, t.OrganisationId, "Client", OrganisationRole.ClientContributor);

                t.EntityId = app.Organisations.CreateEntity(t.OrganisationId, Unique("Synthetic Bank Ltd"), "SB",
                    EntityCategory.CommercialBank, "IN", null);
                t.BranchA = app.Organisations.CreateUnit(t.EntityId, "BR001", "Branch A", BusinessUnitType.Branch, null, "Mumbai");
                t.BranchB = app.Organisations.CreateUnit(t.EntityId, "BR002", "Branch B", BusinessUnitType.Branch, null, "Pune");
            }
            return t;
        }

        private static string AddMember(ReguAuditApplication app, Guid organisationId, string name, OrganisationRole roles)
        {
            var userId = NewUser(name);
            app.Organisations.AddMember(organisationId, EmailOf(userId), name, null, roles);
            return userId;
        }

        /// <summary>Creates a Draft engagement led by the tenant's manager.</summary>
        public static Guid CreateEngagement(Tenant t, string reference = null, Guid? entityId = null, DateTime? periodStart = null, DateTime? periodEnd = null)
        {
            using (var app = As(t.Manager))
            {
                return app.Engagements.CreateEngagement(new CreateEngagementRequest
                {
                    OrganisationId = t.OrganisationId,
                    RegulatedEntityId = entityId ?? t.EntityId,
                    Reference = reference ?? Unique("ENG"),
                    Title = "Concurrent audit Q3",
                    AuditType = Domain.Engagements.AuditType.ConcurrentAudit,
                    PeriodStart = periodStart ?? new DateTime(2026, 7, 1),
                    PeriodEnd = periodEnd ?? new DateTime(2026, 9, 30),
                    Objectives = "Examine transactions soon after they occur.",
                    Scope = "Cash, advances and KYC at the listed branches."
                });
            }
        }

        public static void DropDatabase(string connectionString)
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            var name = builder.InitialCatalog;
            if (!name.StartsWith("ReguAudit_Tmp_", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Refusing to drop a database that was not created by a test: " + name);
            }
            SqlConnection.ClearAllPools();
            builder.InitialCatalog = "master";
            using (var connection = new SqlConnection(builder.ConnectionString))
            using (var command = new SqlCommand(
                "IF DB_ID(@n) IS NOT NULL BEGIN DECLARE @s nvarchar(300) = N'ALTER DATABASE ' + QUOTENAME(@n) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(@n); EXEC(@s); END",
                connection))
            {
                command.Parameters.AddWithValue("@n", name);
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        /// <summary>A uniquely named, test-owned database (always prefixed ReguAudit_Tmp_ so only those can be dropped).</summary>
        public static string TemporaryDatabase()
        {
            var builder = new SqlConnectionStringBuilder(TestDatabase.ConnectionString)
            {
                InitialCatalog = "ReguAudit_Tmp_" + Guid.NewGuid().ToString("N").Substring(0, 12)
            };
            return builder.ConnectionString;
        }

        public static string AuditActionsAccessDenied => AuditActions.AccessDenied;
    }

    public sealed class Tenant
    {
        public string PlatformAdmin { get; set; }
        public string OrgAdmin { get; set; }
        public string Partner { get; set; }
        public string Manager { get; set; }
        public string ReviewerManager { get; set; }
        public string Auditor { get; set; }
        public string OutsideAuditor { get; set; }
        public string Client { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EntityId { get; set; }
        public Guid BranchA { get; set; }
        public Guid BranchB { get; set; }
    }
}
