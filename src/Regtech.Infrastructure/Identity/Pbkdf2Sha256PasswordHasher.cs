using System;
using System.Security.Cryptography;
using Microsoft.AspNet.Identity;

namespace Regtech.Infrastructure.Identity
{
    /// <summary>
    /// PBKDF2-HMAC-SHA256 password hasher. It replaces Identity 2's default (PBKDF2-HMAC-SHA1, 1,000 iterations).
    /// Format: "v1$&lt;iterations&gt;$&lt;base64 salt&gt;$&lt;base64 subkey&gt;". The iteration count is stored with
    /// each hash, so it can be raised later without invalidating existing passwords (they rehash on next sign-in).
    /// </summary>
    public sealed class Pbkdf2Sha256PasswordHasher : IPasswordHasher
    {
        public const int DefaultIterations = 600000;
        private const int SaltBytes = 16;
        private const int SubkeyBytes = 32;
        private const string Version = "v1";

        private readonly int _iterations;

        public Pbkdf2Sha256PasswordHasher(int iterations = DefaultIterations)
        {
            if (iterations < 10000) throw new ArgumentOutOfRangeException(nameof(iterations), "At least 10,000 iterations are required.");
            _iterations = iterations;
        }

        public string HashPassword(string password)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));

            var salt = new byte[SaltBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            var subkey = Derive(password, salt, _iterations);
            return string.Join("$", Version, _iterations.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Convert.ToBase64String(salt), Convert.ToBase64String(subkey));
        }

        public PasswordVerificationResult VerifyHashedPassword(string hashedPassword, string providedPassword)
        {
            if (string.IsNullOrEmpty(hashedPassword) || providedPassword == null) return PasswordVerificationResult.Failed;

            var parts = hashedPassword.Split('$');
            if (parts.Length != 4 || parts[0] != Version || !int.TryParse(parts[1], out var iterations) || iterations < 10000)
            {
                return PasswordVerificationResult.Failed;
            }

            byte[] salt, expected;
            try
            {
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            catch (FormatException)
            {
                return PasswordVerificationResult.Failed;
            }

            var actual = Derive(providedPassword, salt, iterations);
            if (!FixedTimeEquals(actual, expected)) return PasswordVerificationResult.Failed;

            return iterations < _iterations ? PasswordVerificationResult.SuccessRehashNeeded : PasswordVerificationResult.Success;
        }

        private static byte[] Derive(string password, byte[] salt, int iterations)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(SubkeyBytes);
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            var diff = 0;
            for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
