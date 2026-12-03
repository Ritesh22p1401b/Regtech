using System;
using System.Security.Cryptography;
using System.Text;

namespace Regtech.Infrastructure.Identity
{
    /// <summary>
    /// A user's TOTP authenticator (Phase 12). The key is stored only DPAPI-protected. <see cref="ConfirmedUtc"/> is null while
    /// enrolment is pending; MFA is on only once a code has confirmed it. <see cref="LastAcceptedStep"/> stops a code being reused.
    /// </summary>
    public class UserAuthenticator
    {
        public const int ProtectedKeyMaxLength = 1024;

        public string UserId { get; set; }
        public byte[] ProtectedKey { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime? ConfirmedUtc { get; set; }
        public long? LastAcceptedStep { get; set; }
    }

    /// <summary>A single-use recovery code, stored as a password hash.</summary>
    public class UserRecoveryCode
    {
        public const int CodeHashMaxLength = 256;

        public Guid Id { get; set; }
        public string UserId { get; set; }
        public string CodeHash { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime? UsedUtc { get; set; }
    }

    /// <summary>Protects authenticator keys at rest.</summary>
    public interface IAuthenticatorKeyProtector
    {
        byte[] Protect(string userId, byte[] key);
        byte[] Unprotect(string userId, byte[] protectedKey);
    }

    /// <summary>
    /// DPAPI (<see cref="DataProtectionScope.CurrentUser"/>, as the secret store) with entropy bound to the user id, so a protected key
    /// copied to another user does not decrypt. Keys do not move to another server or account: after a restore elsewhere, users
    /// enrol again (platform administrator reset).
    /// </summary>
    public sealed class DpapiAuthenticatorKeyProtector : IAuthenticatorKeyProtector
    {
        private static byte[] Entropy(string userId) => Encoding.UTF8.GetBytes("ReguAudit.Mfa.v1:" + userId);

        public byte[] Protect(string userId, byte[] key) =>
            ProtectedData.Protect(key, Entropy(userId), DataProtectionScope.CurrentUser);

        public byte[] Unprotect(string userId, byte[] protectedKey) =>
            ProtectedData.Unprotect(protectedKey, Entropy(userId), DataProtectionScope.CurrentUser);
    }
}
