using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Regtech.Domain.Ai;

namespace Regtech.AI.Providers
{
    /// <summary>Everything an adapter needs to reach a provider. The secret is held in memory only for the call.</summary>
    public sealed class AiProviderSettings
    {
        public AiProviderKind Kind { get; set; }
        /// <summary>Base URL; null means the adapter default (Gemini SDK default, Ollama on localhost).</summary>
        public Uri? Endpoint { get; set; }
        public AiAuthScheme AuthScheme { get; set; }
        public string? ApiKeyHeaderName { get; set; }
        public string? Secret { get; set; }
        /// <summary>Backstop for the HTTP client; the gateway also enforces the profile timeout by cancellation.</summary>
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);
    }

    public sealed class ProviderHealth
    {
        public ProviderHealth(bool healthy, string detail, IReadOnlyList<string>? models = null)
        {
            Healthy = healthy;
            Detail = detail;
            Models = models ?? new string[0];
        }

        public bool Healthy { get; }
        public string Detail { get; }
        /// <summary>Model ids the provider reported (may be empty).</summary>
        public IReadOnlyList<string> Models { get; }
    }

    /// <summary>
    /// One provider family. Adapters create <see cref="IChatClient"/> and embedding generators for a model,
    /// and run a health check that consumes no tokens where the provider allows it.
    /// </summary>
    public interface IAiProviderAdapter
    {
        AiProviderKind Kind { get; }
        IChatClient CreateChatClient(AiProviderSettings settings, string modelId);
        IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(AiProviderSettings settings, string modelId);
        Task<ProviderHealth> CheckHealthAsync(AiProviderSettings settings, CancellationToken cancellationToken);
    }

    /// <summary>
    /// A provider call failed. <see cref="Category"/> is a short code (for example Http401, Network, BadResponse);
    /// <see cref="Message"/> never contains provider response bodies, which may echo prompt content.
    /// </summary>
    public sealed class AiProviderException : Exception
    {
        public AiProviderException(string category, string message, Exception? inner = null) : base(message, inner)
        {
            Category = category;
        }

        public string Category { get; }
    }

    /// <summary>The adapters available to the gateway. Tests pass a handler so no real network is used.</summary>
    public sealed class AiProviderRegistry
    {
        private readonly Dictionary<AiProviderKind, IAiProviderAdapter> _adapters;

        public AiProviderRegistry(HttpMessageHandler? handler = null)
        {
            var http = new AiHttp(handler);
            _adapters = new IAiProviderAdapter[]
            {
                new FakeProviderAdapter(),
                new GeminiProviderAdapter(handler),
                new OpenAiCompatibleProviderAdapter(http),
                new OllamaProviderAdapter(http),
                new CustomHttpsProviderAdapter(http)
            }.ToDictionary(a => a.Kind);
        }

        public IAiProviderAdapter For(AiProviderKind kind)
        {
            if (_adapters.TryGetValue(kind, out var adapter)) return adapter;
            throw new AiProviderException("UnknownProvider", "No adapter exists for provider kind " + kind + ".");
        }
    }

    /// <summary>Shared HTTP plumbing: one handler per process (net472 has no SocketsHttpHandler), auth headers.</summary>
    internal sealed class AiHttp
    {
        private static readonly Lazy<HttpMessageHandler> SharedHandler = new Lazy<HttpMessageHandler>(() => new HttpClientHandler
        {
            AllowAutoRedirect = false,          // never follow a redirect with credentials attached
            UseCookies = false,
            UseProxy = true
        });

        private readonly HttpMessageHandler? _handler;

        public AiHttp(HttpMessageHandler? handler)
        {
            _handler = handler;
        }

        public HttpClient Create(AiProviderSettings settings)
        {
            var client = new HttpClient(_handler ?? SharedHandler.Value, disposeHandler: false)
            {
                Timeout = settings.Timeout + TimeSpan.FromSeconds(5)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ReguAudit-AI-Gateway/1.0");
            ApplyAuth(client.DefaultRequestHeaders, settings);
            return client;
        }

        public static void ApplyAuth(HttpRequestHeaders headers, AiProviderSettings settings)
        {
            switch (settings.AuthScheme)
            {
                case AiAuthScheme.None:
                    return;
                case AiAuthScheme.Bearer:
                    headers.Authorization = new AuthenticationHeaderValue("Bearer", RequireSecret(settings));
                    return;
                case AiAuthScheme.ApiKeyHeader:
                    if (!AiRules.IsValidHeaderName(settings.ApiKeyHeaderName))
                        throw new AiProviderException("Configuration", "The API key header name is not valid.");
                    headers.TryAddWithoutValidation(settings.ApiKeyHeaderName!, RequireSecret(settings));
                    return;
                default:
                    throw new AiProviderException("Configuration", "Auth scheme " + settings.AuthScheme + " is not supported by this adapter.");
            }
        }

        public static string RequireSecret(AiProviderSettings settings)
        {
            var secret = settings.Secret;
            if (string.IsNullOrEmpty(secret)) throw new AiProviderException("Configuration", "No credential has been set.");
            if (secret!.Any(char.IsControl)) throw new AiProviderException("Configuration", "The credential contains control characters.");
            return secret!;
        }

        /// <summary>Joins a base URL and a relative path without losing the base path.</summary>
        public static Uri Combine(Uri baseUri, string relative)
        {
            var text = baseUri.AbsoluteUri;
            if (!text.EndsWith("/", StringComparison.Ordinal)) text += "/";
            return new Uri(new Uri(text), relative.TrimStart('/'));
        }
    }

    /// <summary>Removes secrets from text before it is stored or logged.</summary>
    public static class SecretRedactor
    {
        public const int MaxLength = 500;
        private static readonly Regex QueryCredential = new Regex(
            @"(?i)\b(key|api[_-]?key|token|access_token|sig|signature|password)=([^&\s""']+)", RegexOptions.CultureInvariant);
        private static readonly Regex BearerToken = new Regex(@"(?i)\b(bearer)\s+[A-Za-z0-9._~+/=-]+", RegexOptions.CultureInvariant);

        public static string Redact(string? text, params string?[] secrets)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var result = text!;
            foreach (var secret in secrets)
            {
                if (!string.IsNullOrEmpty(secret) && secret!.Length >= 4) result = result.Replace(secret, "***");
            }
            result = QueryCredential.Replace(result, "$1=***");
            result = BearerToken.Replace(result, "$1 ***");
            result = new string(result.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
            return result.Length > MaxLength ? result.Substring(0, MaxLength) : result;
        }
    }
}
