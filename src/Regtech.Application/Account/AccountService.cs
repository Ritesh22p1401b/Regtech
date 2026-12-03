using System;
using System.Linq;
using Microsoft.AspNet.Identity;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Account
{
    /// <summary>Credential checks, lockout and password changes. Sign-in cookies are issued by the web host.</summary>
    public sealed partial class AccountService
    {
        private readonly ReguAuditDbContext _db;
        private readonly ReguAuditUserManager _users;
        private readonly IUserContext _user;
        private readonly string _connectionString;
        private readonly IAuthenticatorKeyProtector _keys;

        internal AccountService(ReguAuditDbContext db, ReguAuditUserManager users, IUserContext user, string connectionString,
            IAuthenticatorKeyProtector keys = null)
        {
            _keys = keys ?? new DpapiAuthenticatorKeyProtector();
            _db = db;
            _users = users;
            _user = user;
            _connectionString = connectionString;
        }

        /// <summary>
        /// Verifies credentials, applying lockout. On success returns a claims identity for the given
        /// authentication type. Failure results never say whether the email exists.
        /// </summary>
        public SignInResult ValidateCredentials(string email, string password, string authenticationType)
        {
            email = Validation.Clean(email);
            var user = email == null ? null : _users.FindByEmail(email);
            if (user == null || string.IsNullOrEmpty(password))
            {
                AuditTrail.AppendStandalone(_connectionString, AuditActions.SignInFailed, null, null, "User", null, "Unknown account or empty password");
                return new SignInResult();
            }

            if (_users.IsLockedOut(user.Id))
            {
                AuditTrail.AppendStandalone(_connectionString, AuditActions.SignInFailed, null, user.Id, "User", user.Id, "Locked out");
                return new SignInResult { LockedOut = true };
            }

            if (!_users.CheckPassword(user, password))
            {
                _users.AccessFailed(user.Id);
                var lockedNow = _users.IsLockedOut(user.Id);
                AuditTrail.AppendStandalone(_connectionString, AuditActions.SignInFailed, null, user.Id, "User", user.Id,
                    lockedNow ? "Wrong password; account now locked" : "Wrong password");
                return new SignInResult { LockedOut = lockedNow };
            }

            // With MFA on, the password alone proves nothing yet: no identity, no reset of the failure count (so wrong codes
            // after a right password still lead to lockout), and the sign-in is recorded only after the second step.
            var userId = user.Id;
            if (_db.UserAuthenticators.Any(a => a.UserId == userId && a.ConfirmedUtc != null))
            {
                return new SignInResult { MfaRequired = true, UserId = user.Id };
            }

            _users.ResetAccessFailedCount(user.Id);
            var identity = _users.CreateIdentity(user, authenticationType);
            AuditTrail.AppendStandalone(_connectionString, AuditActions.SignInSucceeded, null, user.Id, "User", user.Id, null);
            return new SignInResult { Succeeded = true, UserId = user.Id, Identity = identity };
        }

        public void RecordSignOut()
        {
            if (string.IsNullOrEmpty(_user?.UserId)) return;
            AuditTrail.AppendStandalone(_connectionString, AuditActions.SignedOut, null, _user.UserId, "User", _user.UserId, null);
        }

        /// <summary>Changes the caller's password. The security stamp changes too, which revokes other sessions.</summary>
        public void ChangePassword(string currentPassword, string newPassword)
        {
            var userId = _user?.UserId;
            if (string.IsNullOrEmpty(userId)) throw new AccessDeniedException();
            if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword))
            {
                throw new ValidationFailedException("Current and new passwords are required.");
            }

            using (var tx = _db.Database.BeginTransaction())
            {
                var result = _users.ChangePassword(userId, currentPassword, newPassword);
                if (!result.Succeeded) throw new ValidationFailedException(result.Errors);
                AuditTrail.Append(_db, AuditActions.PasswordChanged, null, userId, "User", userId, null);
                tx.Commit();
            }
        }

        public string GetDisplayName()
        {
            var userId = _user?.UserId;
            return string.IsNullOrEmpty(userId) ? null : _users.FindById(userId)?.DisplayName;
        }
    }
}
