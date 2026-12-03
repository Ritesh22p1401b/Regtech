using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Regtech.Application.Ai;
using Regtech.Infrastructure.Secrets;
using Xunit;

namespace Regtech.Tests.Ai
{
    public class SecretStoreTests : IDisposable
    {
        private const string Value = "SYNTHETIC-secret-value-9f8e7d6c";
        private readonly string _root = Path.Combine(Path.GetTempPath(), "ReguAuditTests", "secrets-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }

        [Fact]
        public void Dpapi_store_round_trips_and_never_writes_plaintext()
        {
            var store = new DpapiFileSecretStore(_root);
            Assert.Equal(SecretSource.None, store.SourceOf("ai-test"));
            Assert.Null(store.Get("ai-test"));

            store.Set("ai-test", Value);
            Assert.Equal(SecretSource.ProtectedFile, store.SourceOf("ai-test"));
            Assert.Equal(Value, store.Get("ai-test"));

            var bytes = File.ReadAllBytes(Path.Combine(_root, "ai-test.secret"));
            Assert.DoesNotContain(Value, Encoding.UTF8.GetString(bytes));
            Assert.DoesNotContain(Value, Encoding.Unicode.GetString(bytes));

            store.Set("ai-test", Value + "-2");
            Assert.Equal(Value + "-2", store.Get("ai-test"));
            Assert.Single(Directory.GetFiles(_root));   // replaced in place, no temp files left

            store.Remove("ai-test");
            Assert.Null(store.Get("ai-test"));
            Assert.Empty(Directory.GetFiles(_root));
        }

        [Fact]
        public void A_secret_file_copied_to_another_reference_does_not_decrypt()
        {
            var store = new DpapiFileSecretStore(_root);
            store.Set("ai-one", Value);
            File.Copy(Path.Combine(_root, "ai-one.secret"), Path.Combine(_root, "ai-two.secret"));
            Assert.ThrowsAny<CryptographicException>(() => store.Get("ai-two"));
        }

        [Theory]
        [InlineData("..\\evil")]
        [InlineData("../evil")]
        [InlineData("C:\\temp\\x")]
        [InlineData("AI-UPPER")]
        [InlineData("")]
        [InlineData("-leading")]
        [InlineData("a b")]
        public void Invalid_references_are_rejected(string reference)
        {
            var store = new DpapiFileSecretStore(_root);
            Assert.Throws<ArgumentException>(() => store.Set(reference, Value));
            Assert.Throws<ArgumentException>(() => store.Get(reference));
        }

        [Theory]
        [InlineData("")]
        [InlineData("line1\r\nX-Injected: 1")]
        [InlineData("tab\there")]
        public void Invalid_values_are_rejected(string value)
        {
            Assert.Throws<ArgumentException>(() => new DpapiFileSecretStore(_root).Set("ai-x", value));
        }

        [Fact]
        public void Environment_variable_overrides_and_is_read_only()
        {
            var env = new Dictionary<string, string> { ["REGUAUDIT_SECRET_AI_ABC"] = "from-environment" };
            var inner = new DpapiFileSecretStore(_root);
            var store = new EnvironmentOverrideSecretStore(inner, name => env.TryGetValue(name, out var v) ? v : null);

            Assert.Equal("REGUAUDIT_SECRET_AI_ABC", SecretReferences.EnvironmentVariableFor("ai-abc"));
            Assert.Equal(SecretSource.Environment, store.SourceOf("ai-abc"));
            Assert.Equal("from-environment", store.Get("ai-abc"));
            store.Set("ai-abc", Value);
            Assert.Equal("from-environment", store.Get("ai-abc"));   // environment still wins
            store.Remove("ai-abc");
            Assert.Equal("from-environment", store.Get("ai-abc"));

            Assert.Null(store.Get("ai-other"));
        }

        [Theory]
        [InlineData(@"C:\site\App_Data\secrets", @"C:\site", true)]
        [InlineData(@"C:\site", @"C:\site\", true)]
        [InlineData(@"C:\Users\x\AppData\Local\ReguAudit\secrets", @"C:\site", false)]
        [InlineData(@"C:\sitesecrets", @"C:\site", false)]
        public void Secret_folder_inside_the_web_root_is_refused(string path, string webRoot, bool refused)
        {
            if (refused) Assert.Throws<InvalidOperationException>(() => AiSettings.EnsureOutsideWebRoot(path, webRoot));
            else AiSettings.EnsureOutsideWebRoot(path, webRoot);
        }
    }
}
