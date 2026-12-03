using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Regtech.Application;
using Regtech.Application.Ai;
using Regtech.Application.Common;
using Regtech.Domain.Ai;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Persistence;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Ai
{
    [Collection(DatabaseCollection.Name)]
    public class AiGatewayTests
    {
        private const string CustomReply = "{\"model\":\"bank-llm-synthetic\",\"content\":\"Synthetic draft\",\"finishReason\":\"stop\",\"usage\":{\"inputTokens\":11,\"outputTokens\":2}}";
        private const string PromptText = "SYNTHETIC-PROMPT-marker-4471: summarise the dummy branch";

        private readonly string _admin = TestWorld.NewUser("AI Admin", platformAdministrator: true);
        private readonly MemorySecretStore _secrets = new MemorySecretStore();
        private readonly string _key = "SYNTHETIC-KEY-" + Guid.NewGuid().ToString("N");

        private static MockProvider CustomMock(string chatReply = CustomReply, HttpStatusCode status = HttpStatusCode.OK) => new MockProvider(r =>
            r.Uri.AbsolutePath.EndsWith("/v1/health") ? MockProvider.Json("{\"status\":\"ok\",\"contractVersion\":\"1\",\"models\":[\"bank-llm-synthetic\"]}")
            : r.Uri.AbsolutePath.EndsWith("/v1/embeddings") ? MockProvider.Json("{\"embeddings\":[[0.25,0.75]],\"usage\":{\"inputTokens\":3}}")
            : MockProvider.Json(chatReply, status));

        private ReguAuditApplication App(MockProvider mock, string user = null) => TestWorld.AsAi(user ?? _admin, mock, _secrets);

        /// <summary>A configured custom-LLM connection with its credential, plus a chat profile.</summary>
        private (Guid Connection, Guid Profile) CustomSetup(MockProvider mock, Action<AiProfileInput> configure = null, bool setSecret = true)
        {
            using (var app = App(mock))
            {
                var connection = app.Ai.CreateConnection(new AiConnectionInput
                {
                    Name = TestWorld.Unique("Custom LLM"), Kind = AiProviderKind.CustomHttps,
                    Endpoint = "https://llm.example.test/base", AuthScheme = AiAuthScheme.Bearer
                });
                if (setSecret) app.Ai.SetSecret(connection, _key);
                var input = new AiProfileInput { Name = TestWorld.Unique("Custom chat"), ModelId = "bank-llm-synthetic", MaxInputTokens = 1000, TimeoutSeconds = 30 };
                configure?.Invoke(input);
                return (connection, app.Ai.CreateProfile(connection, input));
            }
        }

        private static AiChatRequest Chat(Guid? profile, AiDataClassifications cls = AiDataClassifications.SyntheticTest, string text = PromptText) => new AiChatRequest
        {
            ProfileId = profile, Purpose = "Test.Gateway", Classification = cls,
            Messages = new List<AiMessage> { new AiMessage(AiMessageRole.System, "Synthetic system prompt"), new AiMessage(AiMessageRole.User, text) }
        };

        private static AiExecutionLog Log(Guid id)
        {
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString)) return db.AiExecutionLogs.AsNoTracking().Single(l => l.Id == id);
        }

        /// <summary>Counts rows in every AI table and the audit trail whose text columns contain <paramref name="needle"/>.</summary>
        private static int RowsContaining(string needle)
        {
            const string sql = @"
SELECT (SELECT COUNT(*) FROM ai.ProviderConnections WHERE CONCAT(Name, Endpoint, ApiKeyHeaderName, SecretReference, LastHealthDetail) LIKE @n)
     + (SELECT COUNT(*) FROM ai.ModelProfiles WHERE CONCAT(Name, ModelId) LIKE @n)
     + (SELECT COUNT(*) FROM ai.ExecutionLogs WHERE CONCAT(ModelId, Purpose, FinishReason, RequestSha256, ResponseSha256, ErrorCategory, ErrorMessage) LIKE @n)
     + (SELECT COUNT(*) FROM sec.AuditEvents WHERE CONCAT(Action, EntityType, EntityId, Details) LIKE @n)";
            using (var c = new SqlConnection(TestWorld.ConnectionString))
            using (var cmd = new SqlCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@n", "%" + needle + "%");
                c.Open();
                return (int)cmd.ExecuteScalar();
            }
        }

        [Fact]
        public async Task Custom_llm_is_not_configured_until_endpoint_and_credential_then_health_checks()
        {
            var mock = CustomMock();
            using (var app = App(mock))
            {
                var id = app.Ai.CreateConnection(new AiConnectionInput { Name = TestWorld.Unique("Bank LLM"), Kind = AiProviderKind.CustomHttps, AuthScheme = AiAuthScheme.Bearer });
                var detail = app.Ai.GetConnection(id);
                Assert.Equal(AiConnectionState.NotConfigured, detail.State);
                Assert.Equal("No endpoint has been set.", detail.MissingConfiguration);
                Assert.Equal("ai-" + id.ToString("N"), detail.SecretEnvironmentVariable.Substring("REGUAUDIT_SECRET_".Length).Replace('_', '-').ToLowerInvariant());

                var refused = await app.Ai.CheckHealthAsync(id);
                Assert.Equal(AiConnectionState.NotConfigured, refused.State);
                Assert.Empty(mock.Requests);   // nothing contacted

                app.Ai.UpdateConnection(id, new AiConnectionInput { Name = detail.Name, Kind = AiProviderKind.CustomHttps, Endpoint = "https://llm.example.test/base", AuthScheme = AiAuthScheme.Bearer, Enabled = true }, detail.RowVersion);
                Assert.Equal("No credential has been set.", app.Ai.GetConnection(id).MissingConfiguration);
                app.Ai.SetSecret(id, _key);
                detail = app.Ai.GetConnection(id);
                Assert.Equal(AiConnectionState.Untested, detail.State);
                Assert.Equal("Set in this application (DPAPI-protected)", detail.SecretStatus);

                var health = await app.Ai.CheckHealthAsync(id);
                Assert.Equal(AiConnectionState.Healthy, health.State);
                Assert.Equal("bank-llm-synthetic", health.Models.Single());
                Assert.Equal(AiConnectionState.Healthy, app.Ai.GetConnection(id).State);
                Assert.Equal("Bearer " + _key, mock.Requests.Single().Header("Authorization"));

                var logs = app.Ai.ListLogs(1000).Where(l => l.Operation == AiOperation.HealthCheck && l.ConnectionName == detail.Name).ToList();
                Assert.Equal(new[] { AiExecutionStatus.Succeeded, AiExecutionStatus.Refused }, logs.Select(l => l.Status));
                Assert.Equal(4, TestWorld.CountEventsFor("AiConnection", id));   // created, updated, secret set, health checked
            }
            Assert.Equal(0, RowsContaining(_key));
        }

        [Fact]
        public async Task Unhealthy_provider_is_recorded_without_leaking_the_key()
        {
            var mock = new MockProvider(r => MockProvider.Json("{\"error\":{\"code\":\"unauthorised\",\"message\":\"bad key " + _key + "\"}}", HttpStatusCode.Unauthorized));
            var (connection, _) = CustomSetup(mock);
            using (var app = App(mock))
            {
                var health = await app.Ai.CheckHealthAsync(connection);
                Assert.Equal(AiConnectionState.Unhealthy, health.State);
                Assert.Contains("Http401", health.Detail);
                Assert.Contains("unauthorised", health.Detail);
                Assert.Equal(AiConnectionState.Unhealthy, app.Ai.GetConnection(connection).State);
            }
            Assert.Equal(0, RowsContaining(_key));
        }

        [Fact]
        public async Task Successful_call_logs_hashes_and_counts_but_no_prompt_or_reply_text()
        {
            var mock = CustomMock();
            var (_, profile) = CustomSetup(mock);
            using (var app = App(mock))
            {
                var result = await app.Ai.CompleteAsync(Chat(profile));
                Assert.Equal("Synthetic draft", result.Text);
                Assert.Equal(AiProviderKind.CustomHttps, result.ProviderKind);

                var log = Log(result.LogId);
                Assert.Equal(AiExecutionStatus.Succeeded, log.Status);
                Assert.Equal(AiOperation.Chat, log.Operation);
                Assert.Equal(AiDataClassifications.SyntheticTest, log.Classification);
                Assert.Equal("Test.Gateway", log.Purpose);
                Assert.Equal(_admin, log.UserId);
                Assert.Equal(11, log.InputTokens);
                Assert.Equal(2, log.OutputTokens);
                Assert.Equal("stop", log.FinishReason);
                Assert.Equal(PromptText.Length + "Synthetic system prompt".Length, log.InputCharacters);
                Assert.Equal(AiRules.EstimateTokens(log.InputCharacters), log.EstimatedInputTokens);
                Assert.Equal(64, log.RequestSha256.Length);
                Assert.Equal(64, log.ResponseSha256.Length);
                Assert.NotNull(log.CompletedUtc);
                Assert.NotNull(log.DurationMs);
            }
            var body = mock.Requests.Single(r => r.Uri.AbsolutePath.EndsWith("/v1/chat")).Body;
            Assert.Contains(PromptText, body);                     // the provider got the prompt...
            Assert.Contains("\"maxOutputTokens\":1024", body);
            Assert.Equal(0, RowsContaining("SYNTHETIC-PROMPT-marker-4471"));   // ...the database did not
            Assert.Equal(0, RowsContaining("Synthetic draft"));
            Assert.Equal(0, RowsContaining(_key));
        }

        [Theory]
        [InlineData(AiDataClassifications.Internal)]
        [InlineData(AiDataClassifications.Confidential)]
        [InlineData(AiDataClassifications.Restricted)]
        public async Task Data_above_the_profiles_classification_is_refused_before_any_call(AiDataClassifications cls)
        {
            var mock = CustomMock();
            var (_, profile) = CustomSetup(mock);
            using (var app = App(mock))
            {
                var failure = await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(Chat(profile, cls)));
                Assert.Equal(AiExecutionStatus.Refused, failure.Status);
                Assert.Contains("not allowed to receive " + cls, failure.Message);
                var log = Log(failure.LogId);
                Assert.Equal(AiExecutionStatus.Refused, log.Status);
                Assert.Equal(cls, log.Classification);
            }
            Assert.DoesNotContain(mock.Requests, r => r.Uri.AbsolutePath.EndsWith("/v1/chat"));
        }

        [Fact]
        public async Task Classification_can_be_raised_only_by_explicit_profile_change_and_is_audited()
        {
            var mock = CustomMock();
            var (_, profile) = CustomSetup(mock);
            using (var app = App(mock))
            {
                var detail = app.Ai.GetProfile(profile);
                Assert.Equal(AiRules.DefaultAllowedClassifications, detail.Settings.AllowedClassifications);
                detail.Settings.AllowedClassifications |= AiDataClassifications.Internal;
                app.Ai.UpdateProfile(profile, detail.Settings, detail.RowVersion);
                Assert.Equal("Synthetic draft", (await app.Ai.CompleteAsync(Chat(profile, AiDataClassifications.Internal))).Text);
            }
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                var id = profile.ToString();
                var update = db.AuditEvents.Where(e => e.EntityId == id && e.Action == AuditActions.AiProfileUpdated).Select(e => e.Details).Single();
                Assert.Contains("Classes=Public, SyntheticTest, Internal", update);
            }
        }

        [Fact]
        public async Task Capabilities_token_limits_and_purpose_are_enforced()
        {
            var mock = CustomMock();
            var (connection, profile) = CustomSetup(mock, p => p.MaxInputTokens = 20);
            using (var app = App(mock))
            {
                var structured = Chat(profile, text: "short");
                structured.JsonSchema = "{\"type\":\"object\"}";
                Assert.Contains("StructuredOutput", (await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(structured))).Message);

                var tools = Chat(profile, text: "short");
                tools.RequiredCapabilities = AiCapabilities.ToolCalling;
                Assert.Contains("ToolCalling", (await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(tools))).Message);

                Assert.Contains("exceeds the profile limit of 20", (await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(Chat(profile, text: new string('x', 100))))).Message);

                var embed = new AiEmbeddingRequest { ProfileId = profile, Purpose = "Test", Classification = AiDataClassifications.Public, Inputs = new[] { "x" } };
                Assert.Contains("for Chat, not Embeddings", (await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.EmbedAsync(embed))).Message);

                // The custom adapter does not implement tool calling, so a profile cannot enable it.
                var bad = Assert.Throws<ValidationFailedException>(() => app.Ai.CreateProfile(connection, new AiProfileInput
                {
                    Name = TestWorld.Unique("bad"), ModelId = "m", Capabilities = AiCapabilities.Chat | AiCapabilities.ToolCalling
                }));
                Assert.Contains(bad.Errors, e => e.Contains("does not support: ToolCalling"));
                await Assert.ThrowsAsync<ValidationFailedException>(() => app.Ai.CompleteAsync(new AiChatRequest { ProfileId = profile, Purpose = "bad purpose!", Classification = AiDataClassifications.Public, Messages = Chat(profile).Messages }));
            }
            Assert.Empty(mock.Requests);
        }

        [Fact]
        public async Task Structured_output_must_come_back_as_json()
        {
            var mock = CustomMock(CustomReply.Replace("Synthetic draft", "not json"));
            var (_, profile) = CustomSetup(mock, p => p.Capabilities = AiCapabilities.Chat | AiCapabilities.StructuredOutput);
            using (var app = App(mock))
            {
                var request = Chat(profile);
                request.JsonSchema = "{\"type\":\"object\",\"properties\":{\"answer\":{\"type\":\"string\"}}}";
                var failure = await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(request));
                Assert.Equal(AiExecutionStatus.Failed, failure.Status);
                Assert.Equal("BadResponse", Log(failure.LogId).ErrorCategory);
                Assert.Contains("\"responseFormat\":{\"type\":\"json\",\"schema\"", mock.Requests.Single().Body);

                request.JsonSchema = "{not json";
                await Assert.ThrowsAsync<ValidationFailedException>(() => app.Ai.CompleteAsync(request));
            }
        }

        [Fact]
        public async Task Provider_that_never_answers_times_out_at_the_profile_limit()
        {
            var mock = MockProvider.Hanging();
            var (_, profile) = CustomSetup(mock, p => p.TimeoutSeconds = AiRules.MinTimeoutSeconds);
            using (var app = App(mock))
            {
                var watch = Stopwatch.StartNew();
                var failure = await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(Chat(profile)));
                watch.Stop();
                Assert.Equal(AiExecutionStatus.TimedOut, failure.Status);
                Assert.InRange(watch.Elapsed.TotalSeconds, 4.5, 15);
                var log = Log(failure.LogId);
                Assert.Equal(AiExecutionStatus.TimedOut, log.Status);
                Assert.Equal("Timeout", log.ErrorCategory);
            }
        }

        [Fact]
        public async Task Provider_errors_are_logged_sanitised()
        {
            var mock = CustomMock("{\"error\":{\"code\":\"overloaded\",\"message\":\"" + PromptText + " key=" + "abc\"}}", HttpStatusCode.ServiceUnavailable);
            var (_, profile) = CustomSetup(mock);
            using (var app = App(mock))
            {
                var failure = await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(Chat(profile)));
                Assert.Equal(AiExecutionStatus.Failed, failure.Status);
                var log = Log(failure.LogId);
                Assert.Equal("Http503", log.ErrorCategory);
                Assert.Contains("overloaded", log.ErrorMessage);
                Assert.Null(log.ResponseSha256);
            }
            Assert.Equal(0, RowsContaining("SYNTHETIC-PROMPT-marker-4471"));
        }

        [Fact]
        public async Task Default_profile_switches_provider_without_changing_the_caller()
        {
            var custom = CustomMock();
            var (_, customProfile) = CustomSetup(custom, p => p.IsDefault = true);
            using (var app = App(custom))
            {
                Assert.Equal(AiProviderKind.CustomHttps, (await app.Ai.CompleteAsync(Chat(null))).ProviderKind);
            }

            var gemini = new MockProvider(r => MockProvider.Json("{\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"Gemini draft\"}]},\"finishReason\":\"STOP\"}],\"usageMetadata\":{\"promptTokenCount\":5,\"candidatesTokenCount\":2}}"));
            Guid geminiProfile;
            using (var app = App(gemini))
            {
                var connection = app.Ai.CreateConnection(new AiConnectionInput { Name = TestWorld.Unique("Gemini"), Kind = AiProviderKind.Gemini, AuthScheme = AiAuthScheme.ApiKey });
                app.Ai.SetSecret(connection, _key);
                geminiProfile = app.Ai.CreateProfile(connection, new AiProfileInput { Name = TestWorld.Unique("Gemini chat"), ModelId = "gemini-synthetic", IsDefault = true });
                var result = await app.Ai.CompleteAsync(Chat(null));   // same request, no profile named
                Assert.Equal(AiProviderKind.Gemini, result.ProviderKind);
                Assert.Equal("Gemini draft", result.Text);
                Assert.Equal(5, result.InputTokens);
                Assert.False(app.Ai.GetProfile(customProfile).Settings.IsDefault);
                Assert.Single(app.Ai.ListProfiles(), p => p.IsDefault && p.Purpose == AiProfilePurpose.Chat);
            }
            Assert.Equal(_key, gemini.Requests.Single().Header("x-goog-api-key"));
            Assert.Equal(0, RowsContaining(_key));
        }

        [Fact]
        public async Task Embeddings_go_through_the_same_gate()
        {
            var mock = CustomMock();
            var (connection, _) = CustomSetup(mock);
            using (var app = App(mock))
            {
                var profile = app.Ai.CreateProfile(connection, new AiProfileInput
                {
                    Name = TestWorld.Unique("Custom embed"), Purpose = AiProfilePurpose.Embeddings, ModelId = "e-synthetic", Capabilities = AiCapabilities.Embeddings
                });
                var result = await app.Ai.EmbedAsync(new AiEmbeddingRequest { ProfileId = profile, Purpose = "Test.Embed", Classification = AiDataClassifications.Public, Inputs = new[] { "synthetic clause" } });
                Assert.Equal(new[] { 0.25f, 0.75f }, result.Vectors.Single());
                var log = Log(result.LogId);
                Assert.Equal(AiOperation.Embeddings, log.Operation);
                Assert.Equal(3, log.InputTokens);
                await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.EmbedAsync(new AiEmbeddingRequest { ProfileId = profile, Purpose = "Test.Embed", Classification = AiDataClassifications.Restricted, Inputs = new[] { "x" } }));
            }
        }

        [Fact]
        public async Task Admin_test_prompt_is_always_synthetic_and_reports_refusals()
        {
            var mock = CustomMock();
            var (_, profile) = CustomSetup(mock);
            using (var app = App(mock))
            {
                var ok = await app.Ai.TestProfileAsync(profile, "Synthetic hello");
                Assert.Equal(AiExecutionStatus.Succeeded, ok.Status);
                Assert.Equal("Synthetic draft", ok.Text);
                Assert.Equal(AiDataClassifications.SyntheticTest, Log(ok.LogId).Classification);
                Assert.Equal(AiGatewayService.AdminTestPurpose, Log(ok.LogId).Purpose);

                var detail = app.Ai.GetProfile(profile);
                detail.Settings.AllowedClassifications = AiDataClassifications.Public;   // synthetic no longer allowed
                app.Ai.UpdateProfile(profile, detail.Settings, detail.RowVersion);
                var refused = await app.Ai.TestProfileAsync(profile, "Synthetic hello");
                Assert.Equal(AiExecutionStatus.Refused, refused.Status);
                Assert.Contains("SyntheticTest", refused.Message);

                Assert.Throws<ValidationFailedException>(() => app.Ai.TestProfileAsync(profile, " ").GetAwaiter().GetResult());
                Assert.Throws<ValidationFailedException>(() => app.Ai.TestProfileAsync(profile, new string('a', AiGatewayService.MaxTestPromptLength + 1)).GetAwaiter().GetResult());
                Assert.Equal(4, TestWorld.CountEventsFor("AiProfile", profile));   // created, updated, 2 tests
            }
            Assert.Single(mock.Requests);
        }

        [Fact]
        public void Connection_validation()
        {
            using (var app = App(CustomMock()))
            {
                ValidationFailedException Create(AiConnectionInput i) => Assert.Throws<ValidationFailedException>(() => app.Ai.CreateConnection(i));
                Create(new AiConnectionInput { Name = "x-" + Guid.NewGuid(), Kind = AiProviderKind.CustomHttps, Endpoint = "http://llm.example.test", AuthScheme = AiAuthScheme.Bearer });
                Create(new AiConnectionInput { Name = "x-" + Guid.NewGuid(), Kind = AiProviderKind.CustomHttps, Endpoint = "https://llm.example.test", AuthScheme = AiAuthScheme.None });
                Create(new AiConnectionInput { Name = "x-" + Guid.NewGuid(), Kind = AiProviderKind.CustomHttps, Endpoint = "https://u:p@llm.example.test", AuthScheme = AiAuthScheme.Bearer });
                Create(new AiConnectionInput { Name = "x-" + Guid.NewGuid(), Kind = AiProviderKind.Gemini, AuthScheme = AiAuthScheme.Bearer });
                Create(new AiConnectionInput { Name = "x-" + Guid.NewGuid(), Kind = AiProviderKind.CustomHttps, AuthScheme = AiAuthScheme.ApiKeyHeader, ApiKeyHeaderName = "Host" });
                Create(new AiConnectionInput { Name = "x-" + Guid.NewGuid(), Kind = AiProviderKind.Fake, Endpoint = "https://x.example.test", AuthScheme = AiAuthScheme.None });
                Create(new AiConnectionInput { Name = "", Kind = AiProviderKind.Fake });
                Create(new AiConnectionInput { Name = "x-" + Guid.NewGuid(), Kind = (AiProviderKind)99 });

                var name = TestWorld.Unique("Local Ollama");
                var ollama = app.Ai.CreateConnection(new AiConnectionInput { Name = name, Kind = AiProviderKind.Ollama, AuthScheme = AiAuthScheme.None });
                Assert.Equal(AiRules.DefaultOllamaEndpoint, app.Ai.GetConnection(ollama).EffectiveEndpoint);
                Assert.Throws<ValidationFailedException>(() => app.Ai.SetSecret(ollama, "x"));   // scheme uses no credential
                Create(new AiConnectionInput { Name = name, Kind = AiProviderKind.Fake });          // duplicate name

                var detail = app.Ai.GetConnection(ollama);
                Assert.Throws<ValidationFailedException>(() => app.Ai.UpdateConnection(ollama, new AiConnectionInput { Name = name, Kind = AiProviderKind.Gemini, AuthScheme = AiAuthScheme.ApiKey }, detail.RowVersion));
                Assert.Throws<ConcurrencyConflictException>(() => app.Ai.UpdateConnection(ollama, new AiConnectionInput { Name = name, Kind = AiProviderKind.Ollama, AuthScheme = AiAuthScheme.None, Enabled = false }, new byte[8]));
            }
        }

        [Fact]
        public async Task Clearing_the_credential_makes_the_connection_unusable()
        {
            var mock = CustomMock();
            var (connection, profile) = CustomSetup(mock);
            using (var app = App(mock))
            {
                app.Ai.ClearSecret(connection);
                Assert.Equal(AiConnectionState.NotConfigured, app.Ai.GetConnection(connection).State);
                Assert.Null(_secrets.Get(AiProviderConnection.SecretReferenceFor(connection)));
                var failure = await Assert.ThrowsAsync<AiGatewayFailure>(() => app.Ai.CompleteAsync(Chat(profile)));
                Assert.Contains("No credential has been set", failure.Message);
            }
            Assert.Empty(mock.Requests);
        }

        [Fact]
        public async Task Only_platform_administrators_can_use_the_gateway_administration()
        {
            var t = TestWorld.CreateTenant();
            var mock = CustomMock();
            var (connection, profile) = CustomSetup(mock);
            foreach (var user in new[] { t.OrgAdmin, t.Partner, t.Manager, t.Client })
            {
                var before = TestWorld.CountEvents(AuditActions.AccessDenied, user);
                using (var app = App(mock, user))
                {
                    Assert.False(app.Ai.CanAdminister());
                    Assert.Throws<AccessDeniedException>(() => app.Ai.ListAdapters());
                    Assert.Throws<AccessDeniedException>(() => app.Ai.ListConnections());
                    Assert.Throws<AccessDeniedException>(() => app.Ai.GetConnection(connection));
                    Assert.Throws<AccessDeniedException>(() => app.Ai.CreateConnection(new AiConnectionInput { Name = "x", Kind = AiProviderKind.Fake }));
                    Assert.Throws<AccessDeniedException>(() => app.Ai.SetSecret(connection, "stolen"));
                    Assert.Throws<AccessDeniedException>(() => app.Ai.ClearSecret(connection));
                    await Assert.ThrowsAsync<AccessDeniedException>(() => app.Ai.CheckHealthAsync(connection));
                    Assert.Throws<AccessDeniedException>(() => app.Ai.GetProfile(profile));
                    await Assert.ThrowsAsync<AccessDeniedException>(() => app.Ai.TestProfileAsync(profile, "x"));
                    Assert.Throws<AccessDeniedException>(() => app.Ai.ListLogs());
                    await Assert.ThrowsAsync<AccessDeniedException>(() => app.Ai.CompleteAsync(Chat(profile)));   // no engagement: admin only
                }
                Assert.Equal(11, TestWorld.CountEvents(AuditActions.AccessDenied, user) - before);
            }
            using (var app = App(mock))
            {
                Assert.Equal(AiConnectionState.Untested, app.Ai.GetConnection(connection).State);   // credential untouched
                Assert.Throws<AccessDeniedException>(() => app.Ai.GetConnection(Guid.NewGuid()));     // unknown id: same 404
            }
            Assert.Equal(_key, _secrets.Get(AiProviderConnection.SecretReferenceFor(connection)));
            Assert.Empty(mock.Requests);
        }

        [Fact]
        public async Task Engagement_scoped_calls_require_engagement_access_and_record_the_engagement()
        {
            var t = TestWorld.CreateTenant();
            var engagement = TestWorld.CreateEngagement(t);
            var other = TestWorld.CreateTenant();
            var mock = CustomMock();
            var (_, profile) = CustomSetup(mock);

            using (var app = App(mock, t.Manager))
            {
                var request = Chat(profile);
                request.EngagementId = engagement;
                var result = await app.Ai.CompleteAsync(request);
                var log = Log(result.LogId);
                Assert.Equal(engagement, log.EngagementId);
                Assert.Equal(t.OrganisationId, log.OrganisationId);
            }
            foreach (var outsider in new[] { t.OutsideAuditor, other.Partner, other.OrgAdmin, _admin })
            {
                using (var app = App(mock, outsider))
                {
                    var request = Chat(profile);
                    request.EngagementId = engagement;
                    await Assert.ThrowsAsync<AccessDeniedException>(() => app.Ai.CompleteAsync(request));
                }
            }
            Assert.Single(mock.Requests);
        }
    }
}
