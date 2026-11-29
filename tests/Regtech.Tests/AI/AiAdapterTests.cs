using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Regtech.AI;
using Regtech.AI.Providers;
using Regtech.Domain.Ai;
using Xunit;

namespace Regtech.Tests.Ai
{
    /// <summary>
    /// Each adapter against an in-process mock of its provider's HTTP API. These prove request shape, auth and
    /// response mapping; they do not prove that a real provider accepts the request (no live calls are made).
    /// </summary>
    public class AiAdapterTests
    {
        private const string Secret = "SYNTHETIC-test-key-0001";

        private static AiProviderSettings Settings(AiProviderKind kind, string endpoint, AiAuthScheme scheme, string header = null) => new AiProviderSettings
        {
            Kind = kind,
            Endpoint = endpoint == null ? null : new Uri(endpoint),
            AuthScheme = scheme,
            ApiKeyHeaderName = header,
            Secret = scheme == AiAuthScheme.None ? null : Secret,
            Timeout = TimeSpan.FromSeconds(10)
        };

        private static readonly ChatMessage[] Prompt = { new ChatMessage(ChatRole.System, "Be brief."), new ChatMessage(ChatRole.User, "Synthetic question") };

        private const string OpenAiReply = "{\"model\":\"m-1\",\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"Synthetic answer\"},\"finish_reason\":\"stop\"}],\"usage\":{\"prompt_tokens\":12,\"completion_tokens\":3}}";

        [Fact]
        public async Task OpenAi_compatible_chat_sends_bearer_and_maps_reply()
        {
            var mock = new MockProvider(r => MockProvider.Json(OpenAiReply));
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.OpenAiCompatible);
            using (var client = adapter.CreateChatClient(Settings(AiProviderKind.OpenAiCompatible, "https://llm.example.test/v1", AiAuthScheme.Bearer), "m-1"))
            {
                var reply = await client.GetResponseAsync(Prompt, new ChatOptions { MaxOutputTokens = 50, Temperature = 0 });
                Assert.Equal("Synthetic answer", reply.Text);
                Assert.Equal(ChatFinishReason.Stop, reply.FinishReason);
                Assert.Equal(12, reply.Usage.InputTokenCount);
                Assert.Equal(3, reply.Usage.OutputTokenCount);
            }
            var seen = mock.Requests.Single();
            Assert.Equal(HttpMethodNames.Post, seen.Method.Method);
            Assert.Equal("https://llm.example.test/v1/chat/completions", seen.Uri.AbsoluteUri);
            Assert.Equal("Bearer " + Secret, seen.Header("Authorization"));
            using (var body = JsonDocument.Parse(seen.Body))
            {
                Assert.Equal("m-1", body.RootElement.GetProperty("model").GetString());
                Assert.Equal(50, body.RootElement.GetProperty("max_tokens").GetInt32());
                Assert.False(body.RootElement.GetProperty("stream").GetBoolean());
                var messages = body.RootElement.GetProperty("messages");
                Assert.Equal("system", messages[0].GetProperty("role").GetString());
                Assert.Equal("Synthetic question", messages[1].GetProperty("content").GetString());
            }
        }

        [Fact]
        public async Task OpenAi_compatible_structured_output_sends_json_schema()
        {
            var mock = new MockProvider(r => MockProvider.Json(OpenAiReply.Replace("Synthetic answer", "{\\\"ok\\\":true}")));
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.OpenAiCompatible);
            var schema = JsonDocument.Parse("{\"type\":\"object\",\"properties\":{\"ok\":{\"type\":\"boolean\"}}}").RootElement;
            using (var client = adapter.CreateChatClient(Settings(AiProviderKind.OpenAiCompatible, "https://llm.example.test/v1", AiAuthScheme.Bearer), "m-1"))
            {
                var reply = await client.GetResponseAsync(Prompt, new ChatOptions { ResponseFormat = ChatResponseFormat.ForJsonSchema(schema, "answer") });
                Assert.Equal("{\"ok\":true}", reply.Text);
            }
            using (var body = JsonDocument.Parse(mock.Requests.Single().Body))
            {
                var format = body.RootElement.GetProperty("response_format");
                Assert.Equal("json_schema", format.GetProperty("type").GetString());
                Assert.Equal("answer", format.GetProperty("json_schema").GetProperty("name").GetString());
                Assert.Equal("object", format.GetProperty("json_schema").GetProperty("schema").GetProperty("type").GetString());
            }
        }

        [Fact]
        public async Task OpenAi_compatible_embeddings_and_health()
        {
            var mock = new MockProvider(r => r.Uri.AbsolutePath.EndsWith("/embeddings")
                ? MockProvider.Json("{\"data\":[{\"index\":1,\"embedding\":[0.5,0.5]},{\"index\":0,\"embedding\":[1.0,0.0]}],\"usage\":{\"prompt_tokens\":4}}")
                : MockProvider.Json("{\"data\":[{\"id\":\"m-1\"},{\"id\":\"e-1\"}]}"));
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.OpenAiCompatible);
            var settings = Settings(AiProviderKind.OpenAiCompatible, "https://llm.example.test/v1/", AiAuthScheme.ApiKeyHeader, "X-Api-Key");
            using (var generator = adapter.CreateEmbeddingGenerator(settings, "e-1"))
            {
                var result = await generator.GenerateAsync(new[] { "first", "second" });
                Assert.Equal(new[] { 1.0f, 0.0f }, result[0].Vector.ToArray());   // ordered by index, not array position
                Assert.Equal(new[] { 0.5f, 0.5f }, result[1].Vector.ToArray());
                Assert.Equal(4, result.Usage.InputTokenCount);
            }
            var health = await adapter.CheckHealthAsync(settings, CancellationToken.None);
            Assert.True(health.Healthy);
            Assert.Equal(new[] { "m-1", "e-1" }, health.Models);
            Assert.All(mock.Requests, r => Assert.Equal(Secret, r.Header("X-Api-Key")));
            Assert.All(mock.Requests, r => Assert.Null(r.Header("Authorization")));
            Assert.Equal("https://llm.example.test/v1/models", mock.Requests.Last().Uri.AbsoluteUri);
        }

        [Fact]
        public async Task Http_errors_report_status_and_code_but_never_the_body()
        {
            var mock = new MockProvider(r => MockProvider.Json(
                "{\"error\":{\"code\":\"invalid_api_key\",\"message\":\"Key " + Secret + " rejected; prompt was: Synthetic question\"}}", HttpStatusCode.Unauthorized));
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.OpenAiCompatible);
            using (var client = adapter.CreateChatClient(Settings(AiProviderKind.OpenAiCompatible, "https://llm.example.test/v1", AiAuthScheme.Bearer), "m-1"))
            {
                var ex = await Assert.ThrowsAsync<AiProviderException>(() => client.GetResponseAsync(Prompt));
                Assert.Equal("Http401", ex.Category);
                Assert.Contains("invalid_api_key", ex.Message);
                Assert.DoesNotContain(Secret, ex.Message);
                Assert.DoesNotContain("Synthetic question", ex.Message);
            }
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("{\"choices\":[]}")]
        [InlineData("{\"choices\":[{\"message\":{\"content\":42}}]}")]
        public async Task Malformed_replies_are_bad_responses(string body)
        {
            var adapter = new AiProviderRegistry(new MockProvider(r => MockProvider.Json(body))).For(AiProviderKind.OpenAiCompatible);
            using (var client = adapter.CreateChatClient(Settings(AiProviderKind.OpenAiCompatible, "https://llm.example.test/v1", AiAuthScheme.Bearer), "m"))
            {
                var ex = await Assert.ThrowsAsync<AiProviderException>(() => client.GetResponseAsync(Prompt));
                Assert.Equal("BadResponse", ex.Category);
            }
        }

        [Fact]
        public async Task Json_adapters_refuse_streaming_tools_and_images_rather_than_pretending()
        {
            var mock = new MockProvider(r => MockProvider.Json(OpenAiReply));
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.CustomHttps);
            using (var client = adapter.CreateChatClient(Settings(AiProviderKind.CustomHttps, "https://llm.example.test", AiAuthScheme.Bearer), "m"))
            {
                Assert.Throws<AiProviderException>(() => client.GetStreamingResponseAsync(Prompt));
                var tool = AIFunctionFactory.Create(() => "x", "tool");
                await Assert.ThrowsAsync<AiProviderException>(() => client.GetResponseAsync(Prompt, new ChatOptions { Tools = new List<AITool> { tool } }));
                var image = new ChatMessage(ChatRole.User, new List<AIContent> { new DataContent(new byte[] { 1, 2, 3 }, "image/png") });
                await Assert.ThrowsAsync<AiProviderException>(() => client.GetResponseAsync(new[] { image }));
            }
            Assert.Empty(mock.Requests);
        }

        [Fact]
        public async Task Ollama_uses_v1_without_auth_and_checks_version_and_tags()
        {
            var mock = new MockProvider(r =>
                r.Uri.AbsolutePath == "/api/version" ? MockProvider.Json("{\"version\":\"0.0-synthetic\"}")
                : r.Uri.AbsolutePath == "/api/tags" ? MockProvider.Json("{\"models\":[{\"name\":\"synthetic-model:latest\"}]}")
                : MockProvider.Json(OpenAiReply));
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.Ollama);
            var settings = Settings(AiProviderKind.Ollama, null, AiAuthScheme.None);
            var health = await adapter.CheckHealthAsync(settings, CancellationToken.None);
            Assert.True(health.Healthy);
            Assert.Contains("0.0-synthetic", health.Detail);
            Assert.Equal("synthetic-model:latest", health.Models.Single());
            using (var client = adapter.CreateChatClient(settings, "synthetic-model:latest"))
            {
                Assert.Equal("Synthetic answer", (await client.GetResponseAsync(Prompt)).Text);
            }
            Assert.Equal(new[] { "http://localhost:11434/api/version", "http://localhost:11434/api/tags", "http://localhost:11434/v1/chat/completions" },
                mock.Requests.Select(r => r.Uri.AbsoluteUri));
            Assert.All(mock.Requests, r => Assert.Null(r.Header("Authorization")));
        }

        [Fact]
        public void Remote_ollama_without_https_or_auth_is_refused()
        {
            var adapter = new AiProviderRegistry(new MockProvider(r => MockProvider.Json("{}"))).For(AiProviderKind.Ollama);
            Assert.Throws<AiProviderException>(() => adapter.CreateChatClient(Settings(AiProviderKind.Ollama, "http://gpu.example.test:11434", AiAuthScheme.Bearer), "m"));
            Assert.Throws<AiProviderException>(() => adapter.CreateChatClient(Settings(AiProviderKind.Ollama, "https://gpu.example.test", AiAuthScheme.None), "m"));
        }

        [Fact]
        public async Task Custom_contract_v1_chat_embeddings_and_health()
        {
            var mock = new MockProvider(r =>
            {
                switch (r.Uri.AbsolutePath)
                {
                    case "/base/v1/health": return MockProvider.Json("{\"status\":\"ok\",\"contractVersion\":\"1\",\"models\":[\"bank-llm-synthetic\"]}");
                    case "/base/v1/chat": return MockProvider.Json("{\"model\":\"bank-llm-synthetic\",\"content\":\"Draft reply\",\"finishReason\":\"length\",\"usage\":{\"inputTokens\":9,\"outputTokens\":5}}");
                    case "/base/v1/embeddings": return MockProvider.Json("{\"model\":\"e\",\"embeddings\":[[0.1,0.2,0.3]],\"usage\":{\"inputTokens\":2}}");
                    default: return MockProvider.Json("{}", HttpStatusCode.NotFound);
                }
            });
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.CustomHttps);
            var settings = Settings(AiProviderKind.CustomHttps, "https://llm.example.test/base", AiAuthScheme.ApiKeyHeader, "X-Model-Key");

            var health = await adapter.CheckHealthAsync(settings, CancellationToken.None);
            Assert.True(health.Healthy);
            Assert.Equal("bank-llm-synthetic", health.Models.Single());
            using (var client = adapter.CreateChatClient(settings, "bank-llm-synthetic"))
            {
                var reply = await client.GetResponseAsync(Prompt, new ChatOptions { MaxOutputTokens = 20, ResponseFormat = ChatResponseFormat.Json });
                Assert.Equal("Draft reply", reply.Text);
                Assert.Equal(ChatFinishReason.Length, reply.FinishReason);
                Assert.Equal(9, reply.Usage.InputTokenCount);
            }
            using (var generator = adapter.CreateEmbeddingGenerator(settings, "e"))
            {
                Assert.Equal(3, (await generator.GenerateAsync(new[] { "x" }))[0].Vector.Length);
            }
            using (var body = JsonDocument.Parse(mock.Requests[1].Body))
            {
                Assert.Equal("1", body.RootElement.GetProperty("contractVersion").GetString());
                Assert.Equal(20, body.RootElement.GetProperty("maxOutputTokens").GetInt32());
                Assert.Equal("json", body.RootElement.GetProperty("responseFormat").GetProperty("type").GetString());
            }
            Assert.All(mock.Requests, r => Assert.Equal(Secret, r.Header("X-Model-Key")));
        }

        [Theory]
        [InlineData("{\"status\":\"ok\",\"contractVersion\":\"2\"}", "contract version")]
        [InlineData("{\"status\":\"degraded\",\"contractVersion\":\"1\"}", "degraded")]
        public async Task Custom_health_requires_contract_v1_and_ok(string reply, string detail)
        {
            var adapter = new AiProviderRegistry(new MockProvider(r => MockProvider.Json(reply))).For(AiProviderKind.CustomHttps);
            var health = await adapter.CheckHealthAsync(Settings(AiProviderKind.CustomHttps, "https://llm.example.test", AiAuthScheme.Bearer), CancellationToken.None);
            Assert.False(health.Healthy);
            Assert.Contains(detail, health.Detail);
        }

        [Fact]
        public async Task Custom_adapter_without_endpoint_or_credential_is_not_configured()
        {
            var adapter = new AiProviderRegistry(new MockProvider(r => MockProvider.Json("{}"))).For(AiProviderKind.CustomHttps);
            var noEndpoint = Settings(AiProviderKind.CustomHttps, null, AiAuthScheme.Bearer);
            Assert.Equal("Configuration", Assert.Throws<AiProviderException>(() => adapter.CreateChatClient(noEndpoint, "m")).Category);
            var noSecret = Settings(AiProviderKind.CustomHttps, "https://llm.example.test", AiAuthScheme.Bearer);
            noSecret.Secret = null;
            using (var client = adapter.CreateChatClient(noSecret, "m"))
            {
                Assert.Equal("Configuration", (await Assert.ThrowsAsync<AiProviderException>(() => client.GetResponseAsync(Prompt))).Category);
            }
        }

        [Fact]
        public async Task Gemini_adapter_uses_the_official_sdk_with_the_api_key()
        {
            var mock = new MockProvider(r => r.Method.Method == "GET"
                ? MockProvider.Json("{\"models\":[{\"name\":\"models/gemini-synthetic\",\"displayName\":\"Synthetic\"}]}")
                : MockProvider.Json("{\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"Gemini synthetic reply\"}]},\"finishReason\":\"STOP\"}],"
                    + "\"usageMetadata\":{\"promptTokenCount\":7,\"candidatesTokenCount\":4,\"totalTokenCount\":11},\"modelVersion\":\"gemini-synthetic\"}"));
            var adapter = new AiProviderRegistry(mock).For(AiProviderKind.Gemini);
            var settings = Settings(AiProviderKind.Gemini, null, AiAuthScheme.ApiKey);

            using (var client = adapter.CreateChatClient(settings, "gemini-synthetic"))
            {
                var reply = await client.GetResponseAsync(Prompt, new ChatOptions { MaxOutputTokens = 64, Temperature = 0 });
                Assert.Equal("Gemini synthetic reply", reply.Text);
                Assert.Equal(7, reply.Usage?.InputTokenCount);
                Assert.Equal(4, reply.Usage?.OutputTokenCount);
            }
            var health = await adapter.CheckHealthAsync(settings, CancellationToken.None);
            Assert.True(health.Healthy);
            Assert.Equal("gemini-synthetic", health.Models.Single());

            var generate = mock.Requests.First();
            Assert.Equal("generativelanguage.googleapis.com", generate.Uri.Host);
            Assert.Contains("models/gemini-synthetic:generateContent", generate.Uri.AbsolutePath);
            Assert.Equal(Secret, generate.Header("x-goog-api-key"));
            Assert.DoesNotContain(Secret, generate.Uri.AbsoluteUri);
            using (var body = JsonDocument.Parse(generate.Body))
            {
                Assert.Equal(64, body.RootElement.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());
                Assert.Contains("Be brief.", body.RootElement.GetProperty("systemInstruction").GetRawText());
            }
            Assert.Contains("/models", mock.Requests.Last().Uri.AbsolutePath);
        }

        [Fact]
        public void Gemini_requires_its_api_key_scheme_and_a_key()
        {
            var adapter = new AiProviderRegistry(new MockProvider(r => MockProvider.Json("{}"))).For(AiProviderKind.Gemini);
            Assert.Throws<AiProviderException>(() => adapter.CreateChatClient(Settings(AiProviderKind.Gemini, null, AiAuthScheme.Bearer), "g"));
            var noKey = Settings(AiProviderKind.Gemini, null, AiAuthScheme.ApiKey);
            noKey.Secret = "";
            Assert.Throws<AiProviderException>(() => adapter.CreateChatClient(noKey, "g"));
            Assert.Throws<AiProviderException>(() => adapter.CreateChatClient(
                Settings(AiProviderKind.Gemini, "http://gemini-proxy.example.test", AiAuthScheme.ApiKey), "g"));
        }

        [Fact]
        public async Task Fake_adapter_is_offline_and_deterministic()
        {
            var adapter = new AiProviderRegistry().For(AiProviderKind.Fake);
            var settings = Settings(AiProviderKind.Fake, null, AiAuthScheme.None);
            using (var client = adapter.CreateChatClient(settings, "x"))
            {
                Assert.Equal("FAKE: Synthetic question", (await client.GetResponseAsync(Prompt)).Text);
                var json = (await client.GetResponseAsync(Prompt, new ChatOptions { ResponseFormat = ChatResponseFormat.Json })).Text;
                using (var doc = JsonDocument.Parse(json)) Assert.True(doc.RootElement.GetProperty("fake").GetBoolean());
            }
            using (var generator = adapter.CreateEmbeddingGenerator(settings, "x"))
            {
                var a = await generator.GenerateAsync(new[] { "same", "same", "other" });
                Assert.Equal(a[0].Vector.ToArray(), a[1].Vector.ToArray());
                Assert.NotEqual(a[0].Vector.ToArray(), a[2].Vector.ToArray());
                Assert.Equal(FakeEmbeddingGenerator.Dimensions, a[0].Vector.Length);
                Assert.Equal(1.0, Math.Sqrt(a[0].Vector.ToArray().Sum(x => (double)x * x)), 4);
            }
            Assert.True((await adapter.CheckHealthAsync(settings, CancellationToken.None)).Healthy);
        }

        private static class HttpMethodNames
        {
            public const string Post = "POST";
        }
    }
}
