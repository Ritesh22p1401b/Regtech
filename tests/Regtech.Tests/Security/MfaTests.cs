using System;
using System.Linq;
using System.Text;
using Microsoft.AspNet.Identity;
using Regtech.Application;
using Regtech.Application.Account;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Security;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Security
{
    /// <summary>Phase 12 (H1): TOTP enrolment, two-step sign-in, replay, recovery codes, lockout, removal and reset.</summary>
    [Collection(DatabaseCollection.Name)]
    public class MfaTests
    {
        private const string AuthType = DefaultAuthenticationTypes.ApplicationCookie;

        /// <summary>A new user with MFA confirmed. Returns the user id, the raw key, the step used to confirm and the codes.</summary>
        private static (string UserId, byte[] Key, long Step, string[] Codes) Enrolled()
        {
            var userId = TestWorld.NewUser("Mfa User");
            using (var app = TestWorld.As(userId))
            {
                var key = Base32.Decode(app.Account.GetOrStartMfaEnrolment().Key.Replace("-", ""));
                var step = Totp.TimeStep(DateTime.UtcNow);
                var result = app.Account.ConfirmMfaEnrolment(Totp.Code(key, step), AuthType);
                return (userId, key, step, result.RecoveryCodes.ToArray());
            }
        }

        private static SignInResult Password(string userId, string password = TestWorld.Password)
        {
            using (var app = TestWorld.As(null)) return app.Account.ValidateCredentials(TestWorld.EmailOf(userId), password, AuthType);
        }

        private static SignInResult Second(string userId, string code)
        {
            using (var app = TestWorld.As(null)) return app.Account.CompleteMfaSignIn(userId, code, AuthType);
        }

        private static string NextCode(byte[] key, long afterStep) => Totp.Code(key, Math.Max(afterStep + 1, Totp.TimeStep(DateTime.UtcNow)));

        [Fact]
        public void Enrolment_shows_a_stable_key_until_confirmed_and_stores_it_only_protected()
        {
            var userId = TestWorld.NewUser("Mfa Pending");
            using (var app = TestWorld.As(userId))
            {
                Assert.False(app.Account.GetMfaStatus().Enabled);
                var first = app.Account.GetOrStartMfaEnrolment();
                var second = app.Account.GetOrStartMfaEnrolment();
                Assert.Equal(first.Key, second.Key);
                Assert.True(app.Account.GetMfaStatus().EnrolmentPending);
                Assert.False(app.Account.HasMfa());

                var key = Base32.Decode(first.Key.Replace("-", ""));
                using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
                {
                    var stored = db.UserAuthenticators.Single(a => a.UserId == userId).ProtectedKey;
                    Assert.NotEqual(key, stored);
                    Assert.DoesNotContain(first.Key.Replace("-", ""), Encoding.ASCII.GetString(stored));
                }
            }
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.MfaEnrolmentStarted, userId));
        }

        [Fact]
        public void A_wrong_code_does_not_confirm_enrolment()
        {
            var userId = TestWorld.NewUser("Mfa Wrong");
            using (var app = TestWorld.As(userId))
            {
                app.Account.GetOrStartMfaEnrolment();
                Assert.Throws<ValidationFailedException>(() => app.Account.ConfirmMfaEnrolment("000000", AuthType));
                Assert.False(app.Account.HasMfa());
            }
        }

        [Fact]
        public void Confirmed_enrolment_turns_mfa_on_issues_codes_and_changes_the_security_stamp()
        {
            var userId = TestWorld.NewUser("Mfa Confirm");
            string stampBefore;
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString)) stampBefore = db.Users.Single(u => u.Id == userId).SecurityStamp;

            using (var app = TestWorld.As(userId))
            {
                var key = Base32.Decode(app.Account.GetOrStartMfaEnrolment().Key.Replace("-", ""));
                var result = app.Account.ConfirmMfaEnrolment(Totp.Code(key, Totp.TimeStep(DateTime.UtcNow)), AuthType);
                Assert.Equal(AccountService.RecoveryCodeCount, result.RecoveryCodes.Count);
                Assert.Equal(result.RecoveryCodes.Count, result.RecoveryCodes.Distinct().Count());
                Assert.NotNull(result.Identity);
                Assert.True(app.Account.HasMfa());
                Assert.Equal(AccountService.RecoveryCodeCount, app.Account.GetMfaStatus().RecoveryCodesLeft);
                Assert.Throws<ValidationFailedException>(() => app.Account.GetOrStartMfaEnrolment()); // already on
            }

            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                var user = db.Users.Single(u => u.Id == userId);
                Assert.True(user.TwoFactorEnabled);
                Assert.NotEqual(stampBefore, user.SecurityStamp);
                Assert.All(db.UserRecoveryCodes.Where(c => c.UserId == userId).ToList(), c => Assert.DoesNotMatch("^[A-Z2-7]{13}$", c.CodeHash));
            }
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.MfaEnabled, userId));
        }

        [Fact]
        public void Password_alone_gives_no_identity_once_mfa_is_on()
        {
            var u = Enrolled();
            var first = Password(u.UserId);
            Assert.False(first.Succeeded);
            Assert.True(first.MfaRequired);
            Assert.Null(first.Identity);
            Assert.Equal(u.UserId, first.UserId);

            var second = Second(u.UserId, NextCode(u.Key, u.Step));
            Assert.True(second.Succeeded);
            Assert.NotNull(second.Identity);
            Assert.Equal(u.UserId, second.Identity.GetUserId());
        }

        [Fact]
        public void Wrong_password_still_fails_before_any_second_factor()
        {
            var u = Enrolled();
            var result = Password(u.UserId, "Wrong-Password-123");
            Assert.False(result.Succeeded);
            Assert.False(result.MfaRequired);
        }

        [Fact]
        public void A_code_is_accepted_only_once()
        {
            var u = Enrolled();
            var code = NextCode(u.Key, u.Step);
            Assert.True(Second(u.UserId, code).Succeeded);
            Assert.False(Second(u.UserId, code).Succeeded);
            Assert.True(TestWorld.CountEvents(AuditActions.MfaFailed, u.UserId) >= 1);
        }

        [Fact]
        public void The_code_used_to_confirm_enrolment_cannot_sign_in()
        {
            var u = Enrolled();
            Assert.False(Second(u.UserId, Totp.Code(u.Key, u.Step)).Succeeded);
        }

        [Fact]
        public void A_recovery_code_works_once_in_any_case_and_with_or_without_dashes()
        {
            var u = Enrolled();
            var code = u.Codes[0];
            Assert.True(Second(u.UserId, code.Replace("-", "").ToLowerInvariant()).Succeeded);
            Assert.False(Second(u.UserId, code).Succeeded);
            Assert.True(Second(u.UserId, u.Codes[1]).Succeeded);
            using (var app = TestWorld.As(u.UserId)) Assert.Equal(AccountService.RecoveryCodeCount - 2, app.Account.GetMfaStatus().RecoveryCodesLeft);
            Assert.Equal(2, TestWorld.CountEvents(AuditActions.RecoveryCodeUsed, u.UserId));
        }

        [Fact]
        public void Wrong_codes_lock_the_account_even_after_a_right_password()
        {
            var u = Enrolled();
            for (var i = 0; i < ReguAuditUserManager.MaxFailedAccessAttempts; i++)
            {
                Assert.True(Password(u.UserId).MfaRequired); // the password stage never resets the failure count
                Assert.False(Second(u.UserId, "000000").Succeeded);
            }
            var locked = Second(u.UserId, NextCode(u.Key, u.Step));
            Assert.False(locked.Succeeded);
            Assert.True(locked.LockedOut);
            Assert.True(Password(u.UserId).LockedOut);
        }

        [Fact]
        public void Second_step_for_a_user_without_mfa_or_unknown_user_fails()
        {
            var plain = TestWorld.NewUser("No Mfa");
            Assert.False(Second(plain, "123456").Succeeded);
            Assert.False(Second("no-such-user", "123456").Succeeded);
            Assert.False(Second(null, "123456").Succeeded);
        }

        [Fact]
        public void Codes_and_keys_never_reach_the_audit_trail()
        {
            var u = Enrolled();
            Second(u.UserId, u.Codes[2]);
            Second(u.UserId, "000000");
            var keyText = Base32.Encode(u.Key);
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                var details = db.AuditEvents.Where(e => e.EntityId == u.UserId && e.Details != null).Select(e => e.Details).ToList();
                Assert.NotEmpty(details);
                Assert.DoesNotContain(details, d => d.Contains(keyText) || d.Contains(u.Codes[2]) || d.Contains(u.Codes[2].Replace("-", "")) || d.Contains("000000"));
            }
        }

        [Fact]
        public void Disabling_needs_the_password_and_a_code()
        {
            var u = Enrolled();
            using (var app = TestWorld.As(u.UserId))
            {
                Assert.Throws<ValidationFailedException>(() => app.Account.DisableMfa("Wrong-Password-123", NextCode(u.Key, u.Step), AuthType));
                Assert.Throws<ValidationFailedException>(() => app.Account.DisableMfa(TestWorld.Password, "000000", AuthType));
                Assert.True(app.Account.HasMfa());

                Assert.NotNull(app.Account.DisableMfa(TestWorld.Password, u.Codes[0], AuthType));
                Assert.False(app.Account.HasMfa());
                Assert.Equal(0, app.Account.GetMfaStatus().RecoveryCodesLeft);
            }
            Assert.True(Password(u.UserId).Succeeded);
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.MfaDisabled, u.UserId));
        }

        [Fact]
        public void Platform_administrator_can_reset_another_users_mfa_but_not_their_own()
        {
            var u = Enrolled();
            var admin = TestWorld.NewUser("Reset Admin", platformAdministrator: true);
            using (var app = TestWorld.As(admin))
            {
                Assert.Contains(app.Platform.ListUsers(), x => x.UserId == u.UserId && x.MfaEnabled);
                app.Platform.ResetMfa(u.UserId);
                Assert.Contains(app.Platform.ListUsers(), x => x.UserId == u.UserId && !x.MfaEnabled);
                Assert.Throws<ValidationFailedException>(() => app.Platform.ResetMfa(u.UserId)); // nothing left to reset
                Assert.Throws<AccessDeniedException>(() => app.Platform.ResetMfa("no-such-user"));
            }
            Assert.True(Password(u.UserId).Succeeded);
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.MfaReset, admin));

            // Their own: refused even though they are an administrator.
            using (var app = TestWorld.As(admin))
            {
                var key = Base32.Decode(app.Account.GetOrStartMfaEnrolment().Key.Replace("-", ""));
                app.Account.ConfirmMfaEnrolment(Totp.Code(key, Totp.TimeStep(DateTime.UtcNow)), AuthType);
                Assert.Throws<ValidationFailedException>(() => app.Platform.ResetMfa(admin));
            }
        }

        [Fact]
        public void Only_platform_administrators_list_users_reset_mfa_or_verify_the_chain()
        {
            var t = TestWorld.CreateTenant();
            var u = Enrolled();
            foreach (var who in new[] { t.OrgAdmin, t.Partner, t.Auditor })
            {
                using (var app = TestWorld.As(who))
                {
                    Assert.Throws<AccessDeniedException>(() => app.Platform.ListUsers());
                    Assert.Throws<AccessDeniedException>(() => app.Platform.ResetMfa(u.UserId));
                    Assert.Throws<AccessDeniedException>(() => app.Platform.VerifyAuditChain());
                    Assert.Throws<AccessDeniedException>(() => app.Platform.GetSecurityPosture(new Application.Platform.PostureInputs()));
                }
            }
            using (var app = TestWorld.As(u.UserId)) Assert.True(app.Account.HasMfa()); // untouched
        }

        [Fact]
        public void Anonymous_callers_cannot_use_enrolment_operations()
        {
            using (var app = TestWorld.As(null))
            {
                Assert.False(app.Account.HasMfa());
                Assert.Throws<AccessDeniedException>(() => app.Account.GetMfaStatus());
                Assert.Throws<AccessDeniedException>(() => app.Account.GetOrStartMfaEnrolment());
                Assert.Throws<AccessDeniedException>(() => app.Account.ConfirmMfaEnrolment("123456", AuthType));
                Assert.Throws<AccessDeniedException>(() => app.Account.DisableMfa(TestWorld.Password, "123456", AuthType));
            }
        }

        [Fact]
        public void Verify_audit_chain_reports_intact_and_is_recorded()
        {
            var admin = TestWorld.NewUser("Chain Admin", platformAdministrator: true);
            using (var app = TestWorld.As(admin))
            {
                var result = app.Platform.VerifyAuditChain();
                Assert.True(result.Intact, "Chain broken at " + result.FirstBrokenEventId + ": " + result.Reason);
                Assert.True(result.EventsChecked > 0);
            }
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.AuditChainVerified, admin));
        }
    }
}
