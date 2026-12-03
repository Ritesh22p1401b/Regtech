using System;
using Regtech.AI.Providers;
using Regtech.Domain.Ai;
using Xunit;

namespace Regtech.Tests.Ai
{
    public class AiRulesTests
    {
        [Theory]
        [InlineData("https://models.example.test/v1", AiAuthScheme.Bearer, true)]
        [InlineData("https://models.example.test", AiAuthScheme.ApiKeyHeader, true)]
        [InlineData("http://localhost:11434", AiAuthScheme.None, true)]
        [InlineData("http://127.0.0.1:8000/", AiAuthScheme.None, true)]
        [InlineData("http://[::1]:8000/", AiAuthScheme.Bearer, true)]
        [InlineData("http://models.example.test", AiAuthScheme.Bearer, false)]     // plain http off-machine
        [InlineData("https://models.example.test", AiAuthScheme.None, false)]      // unauthenticated off-machine
        [InlineData("https://user:pass@models.example.test", AiAuthScheme.Bearer, false)]
        [InlineData("https://models.example.test/v1?key=abc", AiAuthScheme.Bearer, false)]
        [InlineData("https://models.example.test/#x", AiAuthScheme.Bearer, false)]
        [InlineData("ftp://models.example.test", AiAuthScheme.Bearer, false)]
        [InlineData("file:///C:/models", AiAuthScheme.None, false)]
        [InlineData("models.example.test", AiAuthScheme.Bearer, false)]
        public void Endpoint_rules(string endpoint, AiAuthScheme scheme, bool accepted)
        {
            Assert.Equal(accepted, AiRules.CheckEndpoint(endpoint, scheme) == null);
        }

        [Theory]
        [InlineData("X-Api-Key", true)]
        [InlineData("api-key", true)]
        [InlineData("Authorization", true)]
        [InlineData("Host", false)]
        [InlineData("Content-Length", false)]
        [InlineData("X Api", false)]
        [InlineData("X-Api-Key\r\nX-Evil", false)]
        [InlineData("", false)]
        public void Header_names(string name, bool valid)
        {
            Assert.Equal(valid, AiRules.IsValidHeaderName(name));
        }

        [Fact]
        public void Adapters_declare_different_capabilities()
        {
            Assert.True(AiRules.SupportedCapabilities(AiProviderKind.Gemini).HasFlag(AiCapabilities.ToolCalling));
            Assert.False(AiRules.SupportedCapabilities(AiProviderKind.CustomHttps).HasFlag(AiCapabilities.ToolCalling));
            Assert.False(AiRules.SupportedCapabilities(AiProviderKind.OpenAiCompatible).HasFlag(AiCapabilities.Streaming));
            Assert.False(AiRules.SupportedCapabilities(AiProviderKind.Ollama).HasFlag(AiCapabilities.ImageInput));
            foreach (AiProviderKind kind in Enum.GetValues(typeof(AiProviderKind)))
                Assert.True(AiRules.SupportedCapabilities(kind).HasFlag(AiCapabilities.Chat));
        }

        [Fact]
        public void Custom_connection_is_not_configured_until_endpoint_and_credential_exist()
        {
            var c = new AiProviderConnection { Kind = AiProviderKind.CustomHttps, AuthScheme = AiAuthScheme.Bearer, Enabled = true };
            Assert.Equal(AiConnectionState.NotConfigured, AiRules.StateOf(c, secretPresent: false));
            c.Endpoint = "https://llm.example.test";
            Assert.Equal(AiConnectionState.NotConfigured, AiRules.StateOf(c, secretPresent: false));
            Assert.Equal(AiConnectionState.Untested, AiRules.StateOf(c, secretPresent: true));
            c.LastHealthResult = AiHealthResult.Healthy;
            Assert.Equal(AiConnectionState.Healthy, AiRules.StateOf(c, true));
            c.LastHealthResult = AiHealthResult.Unhealthy;
            Assert.Equal(AiConnectionState.Unhealthy, AiRules.StateOf(c, true));
            c.Enabled = false;
            Assert.Equal(AiConnectionState.Disabled, AiRules.StateOf(c, true));
        }

        [Fact]
        public void Ollama_needs_no_endpoint_or_secret_on_this_machine()
        {
            var c = new AiProviderConnection { Kind = AiProviderKind.Ollama, AuthScheme = AiAuthScheme.None, Enabled = true };
            Assert.Null(AiRules.MissingConfiguration(c, false));
            Assert.Equal(AiRules.DefaultOllamaEndpoint, AiRules.EffectiveEndpoint(c));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(3, 1)]
        [InlineData(4, 2)]
        [InlineData(3000, 1000)]
        [InlineData(3001, 1001)]
        public void Token_estimate_is_deterministic_and_rounds_up(long characters, int tokens)
        {
            Assert.Equal(tokens, AiRules.EstimateTokens(characters));
        }

        private static (AiModelProfile, AiProviderConnection) Pair(AiProviderKind kind = AiProviderKind.CustomHttps)
        {
            var c = new AiProviderConnection { Id = Guid.NewGuid(), Kind = kind, Endpoint = "https://llm.example.test", AuthScheme = AiAuthScheme.Bearer, Enabled = true };
            var p = new AiModelProfile
            {
                ConnectionId = c.Id, Purpose = AiProfilePurpose.Chat, ModelId = "m", Capabilities = AiCapabilities.Chat, Enabled = true,
                MaxInputTokens = 100, MaxOutputTokens = 50, TimeoutSeconds = 30, AllowedClassifications = AiRules.DefaultAllowedClassifications
            };
            return (p, c);
        }

        [Fact]
        public void Gate_allows_a_request_that_meets_every_condition()
        {
            var (p, c) = Pair();
            Assert.Null(AiRules.CheckRequest(p, c, true, AiOperation.Chat, AiCapabilities.None, AiDataClassifications.SyntheticTest, 100));
        }

        [Fact]
        public void Gate_refuses_data_the_profile_may_not_receive()
        {
            var (p, c) = Pair();
            foreach (var cls in new[] { AiDataClassifications.Internal, AiDataClassifications.Confidential, AiDataClassifications.Restricted })
                Assert.Contains("not allowed to receive", AiRules.CheckRequest(p, c, true, AiOperation.Chat, AiCapabilities.None, cls, 1));
        }

        [Theory]
        [InlineData(AiDataClassifications.None)]
        [InlineData(AiDataClassifications.Public | AiDataClassifications.Confidential)]
        [InlineData((AiDataClassifications)64)]
        public void Gate_requires_exactly_one_known_classification(AiDataClassifications cls)
        {
            var (p, c) = Pair();
            p.AllowedClassifications = (AiDataClassifications)31;
            Assert.Contains("exactly one", AiRules.CheckRequest(p, c, true, AiOperation.Chat, AiCapabilities.None, cls, 1));
        }

        [Fact]
        public void Gate_refuses_capabilities_the_profile_or_adapter_lacks()
        {
            var (p, c) = Pair();
            Assert.Contains("StructuredOutput", AiRules.CheckRequest(p, c, true, AiOperation.Chat, AiCapabilities.StructuredOutput, AiDataClassifications.Public, 1));
            // Enabled on the profile but not implemented by the custom adapter: still refused.
            p.Capabilities |= AiCapabilities.ToolCalling;
            Assert.Contains("ToolCalling", AiRules.CheckRequest(p, c, true, AiOperation.Chat, AiCapabilities.ToolCalling, AiDataClassifications.Public, 1));
        }

        [Fact]
        public void Gate_refuses_over_limit_disabled_unconfigured_and_wrong_purpose()
        {
            var (p, c) = Pair();
            Assert.Contains("exceeds", AiRules.CheckRequest(p, c, true, AiOperation.Chat, 0, AiDataClassifications.Public, 101));
            Assert.Contains("not configured", AiRules.CheckRequest(p, c, false, AiOperation.Chat, 0, AiDataClassifications.Public, 1));
            Assert.Contains("Embeddings", AiRules.CheckRequest(p, c, true, AiOperation.Embeddings, 0, AiDataClassifications.Public, 1));
            c.Enabled = false;
            Assert.Contains("disabled", AiRules.CheckRequest(p, c, true, AiOperation.Chat, 0, AiDataClassifications.Public, 1));
            c.Enabled = true;
            p.Enabled = false;
            Assert.Contains("disabled", AiRules.CheckRequest(p, c, true, AiOperation.Chat, 0, AiDataClassifications.Public, 1));
        }

        [Fact]
        public void Profile_validation_rejects_unsupported_capabilities_and_bad_limits()
        {
            var p = new AiModelProfile
            {
                Purpose = AiProfilePurpose.Chat, Capabilities = AiCapabilities.Chat | AiCapabilities.ToolCalling,
                MaxInputTokens = 0, MaxOutputTokens = 300000, TimeoutSeconds = 1, Temperature = 3m, AllowedClassifications = 0
            };
            var errors = AiRules.CheckProfile(p, AiProviderKind.Ollama);
            Assert.Equal(6, errors.Count);
            Assert.Empty(AiRules.CheckProfile(new AiModelProfile
            {
                Purpose = AiProfilePurpose.Embeddings, Capabilities = AiCapabilities.Embeddings, MaxInputTokens = 8000, MaxOutputTokens = 1,
                TimeoutSeconds = 60, Temperature = 0, AllowedClassifications = AiDataClassifications.Public
            }, AiProviderKind.Ollama));
        }

        [Fact]
        public void Redactor_removes_secrets_query_credentials_and_bearer_tokens()
        {
            const string secret = "sk-SYNTHETIC-1234567890";
            var text = SecretRedactor.Redact("failed for " + secret + " at https://x.example.test/v1?key=abc123&x=1 with Bearer abc.def-ghi\r\nnext", secret);
            Assert.DoesNotContain(secret, text);
            Assert.DoesNotContain("abc123", text);
            Assert.DoesNotContain("abc.def-ghi", text);
            Assert.DoesNotContain("\n", text);
            Assert.Equal(SecretRedactor.MaxLength, SecretRedactor.Redact(new string('a', 2000)).Length);
        }
    }
}
