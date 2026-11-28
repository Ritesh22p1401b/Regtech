using System;
using System.Data.SqlClient;
using System.Linq;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Security
{
    [Collection(DatabaseCollection.Name)]
    public class AuditTrailTests
    {
        [Fact]
        public void Database_rejects_update_and_delete_of_audit_events()
        {
            TestWorld.CreateTenant(); // ensures events exist
            using (var connection = new SqlConnection(TestWorld.ConnectionString))
            {
                connection.Open();
                foreach (var sql in new[]
                {
                    "UPDATE sec.AuditEvents SET Details = N'tampered' WHERE Id = (SELECT MAX(Id) FROM sec.AuditEvents)",
                    "DELETE FROM sec.AuditEvents WHERE Id = (SELECT MAX(Id) FROM sec.AuditEvents)"
                })
                {
                    using (var command = new SqlCommand(sql, connection))
                    {
                        var ex = Assert.Throws<SqlException>(() => command.ExecuteNonQuery());
                        Assert.Contains("append-only", ex.Message);
                    }
                }
            }
        }

        [Fact]
        public void Stored_chain_is_intact()
        {
            TestWorld.CreateTenant();
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                var result = AuditChainVerifier.Verify(db);
                Assert.True(result.IsIntact, "Chain broken at event " + result.FirstBrokenEventId + ": " + result.Reason);
                Assert.True(result.EventsChecked > 0);
            }
        }

        [Fact]
        public void Verifier_detects_altered_and_removed_events()
        {
            AuditEvent[] chain;
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                TestWorld.CreateTenant();
                chain = db.AuditEvents.AsNoTracking().OrderBy(e => e.Id).ToArray();
            }
            Assert.True(chain.Length >= 3);

            var altered = chain.Select(Copy).ToArray();
            altered[1].Details = "tampered";
            Assert.Equal(altered[1].Id, AuditChainVerifier.Verify(altered).FirstBrokenEventId);

            var removed = chain.Where((e, i) => i != 1).ToArray();
            Assert.Equal(chain[2].Id, AuditChainVerifier.Verify(removed).FirstBrokenEventId);
        }

        [Fact]
        public void Append_outside_a_transaction_is_refused()
        {
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                Assert.Throws<InvalidOperationException>(() => AuditTrail.Append(db, "Test", null, null, null, null, null));
            }
        }

        [Fact]
        public void Password_hasher_round_trips_and_rejects_wrong_password()
        {
            var hasher = new Pbkdf2Sha256PasswordHasher(10000);
            var hash = hasher.HashPassword("A-synthetic-passw0rd");
            Assert.StartsWith("v1$10000$", hash);
            Assert.Equal(Microsoft.AspNet.Identity.PasswordVerificationResult.Success, hasher.VerifyHashedPassword(hash, "A-synthetic-passw0rd"));
            Assert.Equal(Microsoft.AspNet.Identity.PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(hash, "a-synthetic-passw0rd"));
            Assert.NotEqual(hash, hasher.HashPassword("A-synthetic-passw0rd")); // salted
        }

        [Fact]
        public void Lockout_after_repeated_failures_and_events_recorded()
        {
            var userId = TestWorld.NewUser("Lockout Subject");
            var email = TestWorld.EmailOf(userId);
            using (var app = TestWorld.As(null))
            {
                for (var i = 0; i < 5; i++) app.Account.ValidateCredentials(email, "wrong-password", "Test");
                var result = app.Account.ValidateCredentials(email, TestWorld.Password, "Test");
                Assert.False(result.Succeeded);
                Assert.True(result.LockedOut);
            }
            Assert.True(TestWorld.CountEvents(AuditActions.SignInFailed, userId) >= 6);
        }

        [Fact]
        public void Valid_credentials_sign_in_and_unknown_email_does_not_reveal_existence()
        {
            var userId = TestWorld.NewUser("Signin Subject");
            using (var app = TestWorld.As(null))
            {
                var ok = app.Account.ValidateCredentials(TestWorld.EmailOf(userId), TestWorld.Password, "Test");
                Assert.True(ok.Succeeded);
                Assert.Equal(userId, ok.UserId);

                var unknown = app.Account.ValidateCredentials("nobody-" + Guid.NewGuid().ToString("N") + "@example.test", "x", "Test");
                var wrong = app.Account.ValidateCredentials(TestWorld.EmailOf(userId), "wrong-password", "Test");
                Assert.False(unknown.Succeeded);
                Assert.False(wrong.Succeeded);
                Assert.Equal(unknown.LockedOut, wrong.LockedOut);
            }
        }

        private static AuditEvent Copy(AuditEvent e) => new AuditEvent
        {
            Id = e.Id, OccurredUtc = e.OccurredUtc, OrganisationId = e.OrganisationId, ActorUserId = e.ActorUserId,
            Action = e.Action, EntityType = e.EntityType, EntityId = e.EntityId, Details = e.Details,
            PreviousHash = e.PreviousHash, Hash = e.Hash
        };
    }
}
