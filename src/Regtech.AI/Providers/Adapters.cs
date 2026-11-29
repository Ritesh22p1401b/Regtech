using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Regtech.Domain.Ai;

namespace Regtech.AI.Providers
{
    internal static class Endpoints
    {
        public static Uri Required(AiProviderSettings settings)
        {
            var endpoint = settings.Endpoint ?? throw new AiProviderException("Configuration", "No endpoint has been set.");
            var error = AiRules.CheckEndpoint(endpoint.AbsoluteUri, settings.AuthScheme);
            if (error != null) throw new AiProviderException("Configuration", error);
            return endpoint;
        }

        public static void CheckScheme(AiProviderSettings settings, AiProviderKind kind)
        {
            if (!AiRules.AllowedAuthSchemes(kind).Contains(settings.AuthScheme))
                throw new AiProviderException("Configuration", "Auth scheme " + settings.AuthScheme + " is not allowed for " + kind + ".");
        }

        public static List<string> Names(JsonNode? array, string? property)
        {
            var names = new List<string>();
            if (array is JsonArray items)
            {
                foreach (var item in items)
                {
                    var name = JsonHttp.Str(property == null ? item : item?[property]);
                    if (!string.IsNullOrWhiteSpace(name)) names.Add(name!);
                }
            }
            return names;
        }
    }

    /// <summary>Any server implementing the OpenAI Chat Completions and Embeddings APIs.</summary>
    internal sealed class OpenAiCompatibleProviderAdapter : IAiProviderAdapter
    {
        private static readonly OpenAiWireFormat Format = new OpenAiWireFormat("openai-compatible");
        private readonly AiHttp _http;

        public OpenAiCompatibleProviderAdapter(AiHttp http)
        {
            _http = http;
        }

        public AiProviderKind Kind => AiProviderKind.OpenAiCompatible;

        public IChatClient CreateChatClient(AiProviderSettings settings, string modelId)
        {
            Endpoints.CheckScheme(settings, Kind);
            return new JsonHttpChatClient(_http, settings, Endpoints.Required(settings), Format, modelId);
        }

        public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(AiProviderSettings settings, string modelId)
        {
            Endpoints.CheckScheme(settings, Kind);
            return new JsonHttpEmbeddingGenerator(_http, settings, Endpoints.Required(settings), Format, modelId);
        }

        public async Task<ProviderHealth> CheckHealthAsync(AiProviderSettings settings, CancellationToken cancellationToken)
        {
            Endpoints.CheckScheme(settings, Kind);
            var endpoint = Endpoints.Required(settings);
            using (var client = _http.Create(settings))
            {
                var root = await JsonHttp.SendAsync(client, HttpMethod.Get, AiHttp.Combine(endpoint, "models"), null, cancellationToken).ConfigureAwait(false);
                var models = Endpoints.Names(root["data"], "id");
                return new ProviderHealth(true, "Model list returned " + models.Count + " model(s).", models);
            }
        }
    }

    /// <summary>
    /// Ollama: chat and embeddings through its OpenAI-compatible <c>/v1</c> API; health from <c>/api/version</c> and <c>/api/tags</c>.
    /// </summary>
    internal sealed class OllamaProviderAdapter : IAiProviderAdapter
    {
        private static readonly OpenAiWireFormat Format = new OpenAiWireFormat("ollama");
        private readonly AiHttp _http;

        public OllamaProviderAdapter(AiHttp http)
        {
            _http = http;
        }

        public AiProviderKind Kind => AiProviderKind.Ollama;

        private static Uri BaseOf(AiProviderSettings settings)
        {
            if (settings.Endpoint == null) settings.Endpoint = new Uri(AiRules.DefaultOllamaEndpoint);
            return Endpoints.Required(settings);
        }

        public IChatClient CreateChatClient(AiProviderSettings settings, string modelId)
        {
            Endpoints.CheckScheme(settings, Kind);
            return new JsonHttpChatClient(_http, settings, AiHttp.Combine(BaseOf(settings), "v1"), Format, modelId);
        }

        public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(AiProviderSettings settings, string modelId)
        {
            Endpoints.CheckScheme(settings, Kind);
            return new JsonHttpEmbeddingGenerator(_http, settings, AiHttp.Combine(BaseOf(settings), "v1"), Format, modelId);
        }

        public async Task<ProviderHealth> CheckHealthAsync(AiProviderSettings settings, CancellationToken cancellationToken)
        {
            Endpoints.CheckScheme(settings, Kind);
            var endpoint = BaseOf(settings);
            using (var client = _http.Create(settings))
            {
                var version = await JsonHttp.SendAsync(client, HttpMethod.Get, AiHttp.Combine(endpoint, "api/version"), null, cancellationToken).ConfigureAwait(false);
                var tags = await JsonHttp.SendAsync(client, HttpMethod.Get, AiHttp.Combine(endpoint, "api/tags"), null, cancellationToken).ConfigureAwait(false);
                var models = Endpoints.Names(tags["models"], "name");
                var v = JsonHttp.Str(version["version"]) ?? "unknown";
                return new ProviderHealth(true, "Ollama " + SecretRedactor.Redact(v) + "; " + models.Count + " model(s) installed.", models);
            }
        }
    }

    /// <summary>
    /// The future custom hosted LLM, reached over HTTPS with Bearer or named-header authentication, speaking the
    /// ReguAudit custom-model contract v1 (docs/CUSTOM_LLM_CONTRACT.md).
    /// </summary>
    internal sealed class CustomHttpsProviderAdapter : IAiProviderAdapter
    {
        public const string SupportedContractVersion = "1";
        private static readonly ReguAuditV1WireFormat Format = new ReguAuditV1WireFormat();
        private readonly AiHttp _http;

        public CustomHttpsProviderAdapter(AiHttp http)
        {
            _http = http;
        }

        public AiProviderKind Kind => AiProviderKind.CustomHttps;

        public IChatClient CreateChatClient(AiProviderSettings settings, string modelId)
        {
            Endpoints.CheckScheme(settings, Kind);
            return new JsonHttpChatClient(_http, settings, Endpoints.Required(settings), Format, modelId);
        }

        public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(AiProviderSettings settings, string modelId)
        {
            Endpoints.CheckScheme(settings, Kind);
            return new JsonHttpEmbeddingGenerator(_http, settings, Endpoints.Required(settings), Format, modelId);
        }

        public async Task<ProviderHealth> CheckHealthAsync(AiProviderSettings settings, CancellationToken cancellationToken)
        {
            Endpoints.CheckScheme(settings, Kind);
            var endpoint = Endpoints.Required(settings);
            using (var client = _http.Create(settings))
            {
                var root = await JsonHttp.SendAsync(client, HttpMethod.Get, AiHttp.Combine(endpoint, "v1/health"), null, cancellationToken).ConfigureAwait(false);
                var status = JsonHttp.Str(root["status"]);
                var contract = JsonHttp.Str(root["contractVersion"]);
                var models = Endpoints.Names(root["models"], null);
                if (contract != SupportedContractVersion)
                    return new ProviderHealth(false, "The endpoint does not declare contract version " + SupportedContractVersion + ".", models);
                if (!string.Equals(status, "ok", StringComparison.OrdinalIgnoreCase))
                    return new ProviderHealth(false, "The endpoint reported status '" + SecretRedactor.Redact(status ?? "missing") + "'.", models);
                return new ProviderHealth(true, "Contract v1; " + models.Count + " model(s) offered.", models);
            }
        }
    }

    /// <summary>Offline and deterministic. Never contacts a network endpoint.</summary>
    internal sealed class FakeProviderAdapter : IAiProviderAdapter
    {
        public AiProviderKind Kind => AiProviderKind.Fake;

        public IChatClient CreateChatClient(AiProviderSettings settings, string modelId) =>
            modelId == FakeAgentScript.ModelId
                ? new FakeChatClient(FakeAgentScript.Respond, responderReturnsJson: true, modelId: FakeAgentScript.ModelId)
                : new FakeChatClient();

        public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(AiProviderSettings settings, string modelId) => new FakeEmbeddingGenerator();

        public Task<ProviderHealth> CheckHealthAsync(AiProviderSettings settings, CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderHealth(true, "Offline fake provider (no network).", new[] { FakeChatClient.DefaultModelId, FakeAgentScript.ModelId }));
    }

    /// <summary>Deterministic unit vectors derived from SHA-256 of the text: equal texts give equal vectors. Not semantic.</summary>
    public sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public const int Dimensions = 32;
        private readonly EmbeddingGeneratorMetadata _metadata = new EmbeddingGeneratorMetadata(FakeChatClient.ProviderName, null, FakeChatClient.DefaultModelId, Dimensions);

        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            cancellationToken.ThrowIfCancellationRequested();
            var result = new GeneratedEmbeddings<Embedding<float>>(values.Select(v => new Embedding<float>(VectorOf(v ?? string.Empty)) { ModelId = FakeChatClient.DefaultModelId }));
            return Task.FromResult(result);
        }

        public static float[] VectorOf(string text)
        {
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            var vector = hash.Select(b => (b - 127.5f) / 127.5f).ToArray();
            var norm = (float)Math.Sqrt(vector.Sum(x => x * x));
            return norm == 0 ? vector : vector.Select(x => x / norm).ToArray();
        }

        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            if (serviceType == null) throw new ArgumentNullException(nameof(serviceType));
            if (serviceKey != null) return null;
            if (serviceType == typeof(EmbeddingGeneratorMetadata)) return _metadata;
            return serviceType.IsInstanceOfType(this) ? this : null;
        }

        public void Dispose()
        {
        }
    }
}
