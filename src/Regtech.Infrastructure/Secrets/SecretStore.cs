using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Regtech.Infrastructure.Secrets
{
    public enum SecretSource
    {
        None = 0,
        /// <summary>From an environment variable; read-only to the application.</summary>
        Environment = 1,
        /// <summary>DPAPI-protected file written by the application.</summary>
        ProtectedFile = 2
    }

    /// <summary>
    /// Server-side secret storage addressed by reference name. Values never go to SQL, logs or the UI.
    /// Azure Key Vault (Phase 11) will be another implementation.
    /// </summary>
    public interface ISecretStore
    {
        SecretSource SourceOf(string reference);
        /// <summary>The secret value, or null when none is stored.</summary>
        string Get(string reference);
        void Set(string reference, string value);
        /// <summary>Removes the application-managed value (an environment variable is not affected).</summary>
        void Remove(string reference);
    }

    public static class SecretReferences
    {
        public const int MaxValueLength = 4096;
        private static readonly Regex Pattern = new Regex("^[a-z0-9][a-z0-9-]{0,63}$", RegexOptions.CultureInvariant);

        public static bool IsValid(string reference) => reference != null && Pattern.IsMatch(reference);

        public static void Check(string reference)
        {
            if (!IsValid(reference)) throw new ArgumentException("Invalid secret reference.", nameof(reference));
        }

        /// <summary>REGUAUDIT_SECRET_ plus the reference upper-cased with '-' as '_'.</summary>
        public static string EnvironmentVariableFor(string reference)
        {
            Check(reference);
            return "REGUAUDIT_SECRET_" + reference.ToUpperInvariant().Replace('-', '_');
        }

        /// <summary>Rejects empty, oversized and multi-line values (header-injection guard).</summary>
        public static string CheckValue(string value)
        {
            if (string.IsNullOrEmpty(value)) throw new ArgumentException("A secret value is required.", nameof(value));
            if (value.Length > MaxValueLength) throw new ArgumentException("The secret value is too long.", nameof(value));
            if (value.Any(char.IsControl)) throw new ArgumentException("The secret value contains control characters.", nameof(value));
            return value;
        }
    }

    /// <summary>
    /// Each secret is a file <c>{reference}.secret</c> encrypted with DPAPI (<see cref="DataProtectionScope.CurrentUser"/>)
    /// and entropy bound to the reference name, so a file copied to another name does not decrypt.
    /// Under IIS the app pool must load its user profile. The folder must be outside the web root.
    /// </summary>
    public sealed class DpapiFileSecretStore : ISecretStore
    {
        private readonly string _root;

        public DpapiFileSecretStore(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("A secret store folder is required.", nameof(root));
            _root = Path.GetFullPath(root);
        }

        public string Root => _root;

        public static string DefaultPath =>
            Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "ReguAudit", "secrets");

        private string PathOf(string reference)
        {
            SecretReferences.Check(reference);
            var path = Path.GetFullPath(Path.Combine(_root, reference + ".secret"));
            if (!path.StartsWith(_root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Invalid secret reference.", nameof(reference));
            return path;
        }

        private static byte[] Entropy(string reference) => Encoding.UTF8.GetBytes("ReguAudit.Secret.v1:" + reference);

        public SecretSource SourceOf(string reference) => File.Exists(PathOf(reference)) ? SecretSource.ProtectedFile : SecretSource.None;

        public string Get(string reference)
        {
            var path = PathOf(reference);
            if (!File.Exists(path)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy(reference), DataProtectionScope.CurrentUser);
            try
            {
                return Encoding.UTF8.GetString(plain);
            }
            finally
            {
                Array.Clear(plain, 0, plain.Length);
            }
        }

        public void Set(string reference, string value)
        {
            SecretReferences.CheckValue(value);
            var path = PathOf(reference);
            Directory.CreateDirectory(_root);
            var plain = Encoding.UTF8.GetBytes(value);
            byte[] cipher;
            try
            {
                cipher = ProtectedData.Protect(plain, Entropy(reference), DataProtectionScope.CurrentUser);
            }
            finally
            {
                Array.Clear(plain, 0, plain.Length);
            }
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllBytes(temp, cipher);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        public void Remove(string reference)
        {
            var path = PathOf(reference);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    /// <summary>An environment variable (REGUAUDIT_SECRET_…) overrides the inner store; otherwise the inner store is used.</summary>
    public sealed class EnvironmentOverrideSecretStore : ISecretStore
    {
        private readonly ISecretStore _inner;
        private readonly Func<string, string> _readVariable;

        public EnvironmentOverrideSecretStore(ISecretStore inner, Func<string, string> readVariable = null)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _readVariable = readVariable ?? System.Environment.GetEnvironmentVariable;
        }

        private string FromEnvironment(string reference)
        {
            var value = _readVariable(SecretReferences.EnvironmentVariableFor(reference));
            return string.IsNullOrEmpty(value) ? null : value;
        }

        public SecretSource SourceOf(string reference) =>
            FromEnvironment(reference) != null ? SecretSource.Environment : _inner.SourceOf(reference);

        public string Get(string reference) => FromEnvironment(reference) ?? _inner.Get(reference);

        public void Set(string reference, string value) => _inner.Set(reference, value);

        public void Remove(string reference) => _inner.Remove(reference);
    }
}
