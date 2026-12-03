using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNet.Identity;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Security;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Identity;

namespace Regtech.Application.Account
{
    /// <summary>
    /// TOTP multi-factor authentication (Phase 12, decision H1). Keys are DPAPI-protected at rest, a code is accepted once,
    /// recovery codes are single-use password hashes, and wrong codes count towards the same lockout as wrong passwords.
    /// Neither codes nor keys are ever written to logs or audit details.
    /// </summary>
    public sealed partial class AccountService
    {
        public const string MfaIssuer = "ReguAudit AI";
        public const int RecoveryCodeCount = 10;
        private const int RecoveryCodeBytes = 8; // 64 bits, 13 Base32 characters

        /// <summary>Whether the signed-in user has a confirmed authenticator.</summary>
        public bool HasMfa()
        {
            var userId = _user?.UserId;
            if (string.IsNullOrEmpty(userId)) return false;
            return _db.UserAuthenticators.Any(a => a.UserId == userId && a.ConfirmedUtc != null);
        }

        public MfaStatus GetMfaStatus()
        {
            var userId = RequireUser();
            var auth = _db.UserAuthenticators.AsNoTracking().FirstOrDefault(a => a.UserId == userId);
            return new MfaStatus
            {
                Enabled = auth?.ConfirmedUtc != null,
                EnrolmentPending = auth != null && auth.ConfirmedUtc == null,
                EnabledUtc = auth?.ConfirmedUtc,
                RecoveryCodesLeft = _db.UserRecoveryCodes.Count(c => c.UserId == userId && c.UsedUtc == null)
            };
        }

        /// <summary>
        /// The key of a pending enrolment, starting one (new random key) if none is pending. Refused while MFA is on:
        /// disable it first, which needs the password and a code.
        /// </summary>
        public MfaEnrolment GetOrStartMfaEnrolment()
        {
            var userId = RequireUser();
            using (var tx = _db.Database.BeginTransaction())
            {
                var auth = _db.UserAuthenticators.FirstOrDefault(a => a.UserId == userId);
                if (auth?.ConfirmedUtc != null) throw new ValidationFailedException("Multi-factor authentication is already on.");

                byte[] key;
                if (auth == null)
                {
                    key = Totp.NewKey();
                    _db.UserAuthenticators.Add(new UserAuthenticator
                    {
                        UserId = userId,
                        ProtectedKey = _keys.Protect(userId, key),
                        CreatedUtc = DateTime.UtcNow
                    });
                    _db.SaveChanges();
                    AuditTrail.Append(_db, AuditActions.MfaEnrolmentStarted, null, userId, "User", userId, null);
                }
                else
                {
                    key = _keys.Unprotect(userId, auth.ProtectedKey);
                }
                tx.Commit();

                var email = _users.FindById(userId)?.Email ?? userId;
                return new MfaEnrolment
                {
                    Key = Group(Base32.Encode(key), 4),
                    ProvisioningUri = Totp.ProvisioningUri(MfaIssuer, email, key)
                };
            }
        }

        /// <summary>
        /// Confirms the pending enrolment with a code from the app. Turns MFA on, replaces the recovery codes and changes the
        /// security stamp (other sessions end). Returns the recovery codes (shown once) and a fresh identity for this session.
        /// </summary>
        public MfaEnrolmentResult ConfirmMfaEnrolment(string code, string authenticationType)
        {
            var userId = RequireUser();
            using (var tx = _db.Database.BeginTransaction())
            {
                var auth = _db.UserAuthenticators.FirstOrDefault(a => a.UserId == userId);
                if (auth == null || auth.ConfirmedUtc != null) throw new ValidationFailedException("There is no pending enrolment. Reload the page.");

                var step = Totp.Verify(_keys.Unprotect(userId, auth.ProtectedKey), code, DateTime.UtcNow, null);
                if (step == null) throw new ValidationFailedException("The code is not valid. Check the key and the phone's clock, then try the current code.");

                auth.ConfirmedUtc = DateTime.UtcNow;
                auth.LastAcceptedStep = step;
                var codes = ReplaceRecoveryCodes(userId);
                _db.SaveChanges();

                var result = _users.SetTwoFactorEnabled(userId, true); // also changes the security stamp
                if (!result.Succeeded) throw new ValidationFailedException(result.Errors);
                AuditTrail.Append(_db, AuditActions.MfaEnabled, null, userId, "User", userId, RecoveryCodeCount + " recovery codes issued");
                tx.Commit();

                return new MfaEnrolmentResult
                {
                    RecoveryCodes = codes,
                    Identity = _users.CreateIdentity(_users.FindById(userId), authenticationType)
                };
            }
        }

        /// <summary>Turns MFA off. Needs the password and a current code or a recovery code. Returns a fresh identity.</summary>
        public ClaimsIdentity DisableMfa(string password, string code, string authenticationType)
        {
            var userId = RequireUser();
            var user = _users.FindById(userId) ?? throw new AccessDeniedException();
            if (string.IsNullOrEmpty(password) || !_users.CheckPassword(user, password))
            {
                throw new ValidationFailedException("The password or code is not correct.");
            }
            if (!_db.UserAuthenticators.Any(a => a.UserId == userId && a.ConfirmedUtc != null))
            {
                throw new ValidationFailedException("Multi-factor authentication is not on.");
            }
            if (VerifySecondFactor(userId, code) == null) throw new ValidationFailedException("The password or code is not correct.");

            using (var tx = _db.Database.BeginTransaction())
            {
                RemoveAuthenticator(userId);
                var result = _users.SetTwoFactorEnabled(userId, false);
                if (!result.Succeeded) throw new ValidationFailedException(result.Errors);
                AuditTrail.Append(_db, AuditActions.MfaDisabled, null, userId, "User", userId, null);
                tx.Commit();
            }
            return _users.CreateIdentity(_users.FindById(userId), authenticationType);
        }

        /// <summary>
        /// Second sign-in step. <paramref name="userId"/> comes from the integrity-protected pending cookie that the web host
        /// issued after the password step. Applies the lockout; on success returns the identity for the auth cookie.
        /// </summary>
        public SignInResult CompleteMfaSignIn(string userId, string code, string authenticationType)
        {
            var user = string.IsNullOrEmpty(userId) ? null : _users.FindById(userId);
            if (user == null || !_db.UserAuthenticators.Any(a => a.UserId == userId && a.ConfirmedUtc != null))
            {
                return new SignInResult();
            }
            if (_users.IsLockedOut(userId))
            {
                AuditTrail.AppendStandalone(_connectionString, AuditActions.SignInFailed, null, userId, "User", userId, "Locked out (second factor)");
                return new SignInResult { LockedOut = true };
            }

            var method = VerifySecondFactor(userId, code);
            if (method == null)
            {
                _users.AccessFailed(userId);
                var lockedNow = _users.IsLockedOut(userId);
                AuditTrail.AppendStandalone(_connectionString, AuditActions.MfaFailed, null, userId, "User", userId,
                    lockedNow ? "Wrong or reused code; account now locked" : "Wrong or reused code");
                return new SignInResult { LockedOut = lockedNow };
            }

            _users.ResetAccessFailedCount(userId);
            var identity = _users.CreateIdentity(user, authenticationType);
            if (method == SecondFactor.RecoveryCode)
            {
                var left = _db.UserRecoveryCodes.Count(c => c.UserId == userId && c.UsedUtc == null);
                AuditTrail.AppendStandalone(_connectionString, AuditActions.RecoveryCodeUsed, null, userId, "User", userId, left + " recovery codes left");
            }
            AuditTrail.AppendStandalone(_connectionString, AuditActions.SignInSucceeded, null, userId, "User", userId,
                method == SecondFactor.RecoveryCode ? "Second factor: recovery code" : "Second factor: authenticator app");
            return new SignInResult { Succeeded = true, UserId = userId, Identity = identity };
        }

        private enum SecondFactor { AuthenticatorCode, RecoveryCode }

        /// <summary>
        /// Accepts a current TOTP code (once: the step is claimed with a conditional UPDATE, so two requests with the same code
        /// cannot both succeed) or an unused recovery code (also claimed with a conditional UPDATE).
        /// </summary>
        private SecondFactor? VerifySecondFactor(string userId, string code)
        {
            if (string.IsNullOrWhiteSpace(code) || code.Length > 64) return null;

            var digits = Totp.Normalise(code);
            if (digits != null && digits.Length == Totp.Digits)
            {
                var auth = _db.UserAuthenticators.AsNoTracking().FirstOrDefault(a => a.UserId == userId && a.ConfirmedUtc != null);
                if (auth == null) return null;
                var step = Totp.Verify(_keys.Unprotect(userId, auth.ProtectedKey), digits, DateTime.UtcNow, auth.LastAcceptedStep);
                if (step == null) return null;
                var claimed = _db.Database.ExecuteSqlCommand(
                    "UPDATE sec.UserAuthenticators SET LastAcceptedStep = @step WHERE UserId = @user AND ConfirmedUtc IS NOT NULL AND (LastAcceptedStep IS NULL OR LastAcceptedStep < @step)",
                    new SqlParameter("@step", step.Value), new SqlParameter("@user", userId));
                return claimed == 1 ? SecondFactor.AuthenticatorCode : (SecondFactor?)null;
            }

            var normalised = NormaliseRecoveryCode(code);
            if (normalised == null) return null;
            var unused = _db.UserRecoveryCodes.AsNoTracking().Where(c => c.UserId == userId && c.UsedUtc == null).ToList();
            foreach (var candidate in unused)
            {
                if (_users.PasswordHasher.VerifyHashedPassword(candidate.CodeHash, normalised) == PasswordVerificationResult.Failed) continue;
                var claimed = _db.Database.ExecuteSqlCommand(
                    "UPDATE sec.UserRecoveryCodes SET UsedUtc = SYSUTCDATETIME() WHERE Id = @id AND UsedUtc IS NULL",
                    new SqlParameter("@id", candidate.Id));
                return claimed == 1 ? SecondFactor.RecoveryCode : (SecondFactor?)null;
            }
            return null;
        }

        private IReadOnlyList<string> ReplaceRecoveryCodes(string userId)
        {
            _db.UserRecoveryCodes.RemoveRange(_db.UserRecoveryCodes.Where(c => c.UserId == userId));
            var codes = new List<string>(RecoveryCodeCount);
            using (var rng = RandomNumberGenerator.Create())
            {
                for (var i = 0; i < RecoveryCodeCount; i++)
                {
                    var bytes = new byte[RecoveryCodeBytes];
                    rng.GetBytes(bytes);
                    var code = Base32.Encode(bytes);
                    codes.Add(Group(code, 4));
                    _db.UserRecoveryCodes.Add(new UserRecoveryCode
                    {
                        Id = Guid.NewGuid(),
                        UserId = userId,
                        CodeHash = _users.PasswordHasher.HashPassword(code),
                        CreatedUtc = DateTime.UtcNow
                    });
                }
            }
            return codes;
        }

        /// <summary>Removes the authenticator and recovery codes (caller holds the transaction).</summary>
        internal static void RemoveAuthenticatorRows(Infrastructure.Persistence.ReguAuditDbContext db, string userId)
        {
            db.UserRecoveryCodes.RemoveRange(db.UserRecoveryCodes.Where(c => c.UserId == userId));
            db.UserAuthenticators.RemoveRange(db.UserAuthenticators.Where(a => a.UserId == userId));
            db.SaveChanges();
        }

        private void RemoveAuthenticator(string userId) => RemoveAuthenticatorRows(_db, userId);

        /// <summary>Upper-case Base32 without separators; null if the text cannot be a recovery code.</summary>
        internal static string NormaliseRecoveryCode(string code)
        {
            var sb = new StringBuilder();
            foreach (var c in code.Trim())
            {
                if (c == '-' || c == ' ') continue;
                var u = char.ToUpperInvariant(c);
                if ((u >= 'A' && u <= 'Z') || (u >= '2' && u <= '7')) sb.Append(u);
                else return null;
            }
            return sb.Length == (RecoveryCodeBytes * 8 + 4) / 5 ? sb.ToString() : null;
        }

        private static string Group(string text, int size)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < text.Length; i++)
            {
                if (i > 0 && i % size == 0) sb.Append('-');
                sb.Append(text[i]);
            }
            return sb.ToString();
        }

        private string RequireUser()
        {
            var userId = _user?.UserId;
            if (string.IsNullOrEmpty(userId)) throw new AccessDeniedException();
            return userId;
        }
    }

    public sealed class MfaStatus
    {
        public bool Enabled { get; set; }
        public bool EnrolmentPending { get; set; }
        public DateTime? EnabledUtc { get; set; }
        public int RecoveryCodesLeft { get; set; }
    }

    public sealed class MfaEnrolment
    {
        /// <summary>Base32 key in groups of four, for manual entry in an authenticator app.</summary>
        public string Key { get; set; }
        public string ProvisioningUri { get; set; }
    }

    public sealed class MfaEnrolmentResult
    {
        public IReadOnlyList<string> RecoveryCodes { get; set; }
        public ClaimsIdentity Identity { get; set; }
    }
}
