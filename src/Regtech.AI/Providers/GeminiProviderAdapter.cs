using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.AI;
using Regtech.Domain.Ai;

namespace Regtech.AI.Providers
{
    /// <summary>
    /// Google Gemini API through the official Google.GenAI SDK and its Microsoft.Extensions.AI bridge.
    /// API-key authentication only (Vertex AI / Enterprise mode is not offered). Environment variables that
    /// the SDK would otherwise read are overridden by explicit arguments.
    /// </summary>
    internal sealed class GeminiProviderAdapter : IAiProviderAdapter
    {
        private readonly HttpMessageHandler? _handler;

        public GeminiProviderAdapter(HttpMessageHandler? handler)
        {
            _handler = handler;
        }

        public AiProviderKind Kind => AiProviderKind.Gemini;

        private Client CreateClient(AiProviderSettings settings)
        {
            Endpoints.CheckScheme(settings, Kind);
            var apiKey = AiHttp.RequireSecret(settings);
            var http = new HttpOptions { Timeout = (int)Math.Min(int.MaxValue, settings.Timeout.TotalMilliseconds) };
            if (settings.Endpoint != null)
            {
                var error = AiRules.CheckEndpoint(settings.Endpoint.AbsoluteUri, settings.AuthScheme);
                if (error != null) throw new AiProviderException("Configuration", error);
                http.BaseUrl = settings.Endpoint.AbsoluteUri;
            }
            var handler = _handler;
            var options = handler == null ? null : new ClientOptions { HttpClientFactory = () => new HttpClient(handler, disposeHandler: false) };
            return new Client(enterprise: false, vertexAI: false, apiKey: apiKey, credential: null, project: null, location: null,
                httpOptions: http, clientOptions: options);
        }

        public IChatClient CreateChatClient(AiProviderSettings settings, string modelId) =>
            new OwningChatClient(CreateClient(settings), modelId);

        public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(AiProviderSettings settings, string modelId)
        {
            var client = CreateClient(settings);
            return client.AsIEmbeddingGenerator(modelId);
        }

        public async Task<ProviderHealth> CheckHealthAsync(AiProviderSettings settings, CancellationToken cancellationToken)
        {
            var client = CreateClient(settings);
            try
            {
                var pager = await client.Models.ListAsync(new ListModelsConfig { PageSize = 100 }, cancellationToken).ConfigureAwait(false);
                var models = pager.CurrentPage.Select(m => (m.Name ?? string.Empty).Replace("models/", "")).Where(n => n.Length > 0).ToList();
                return new ProviderHealth(true, "Gemini API model list returned " + models.Count + " model(s).", models);
            }
            catch (ApiException ex)
            {
                throw Map(ex, settings.Secret);
            }
            finally
            {
                (client as IDisposable)?.Dispose();
            }
        }

        internal static AiProviderException Map(ApiException ex, string? secret) =>
            new AiProviderException("Provider", "The Gemini API returned an error (" + SecretRedactor.Redact(ex.GetType().Name, secret) + ").", ex);

        /// <summary>Wraps the SDK's chat client so the underlying SDK client is disposed with it and SDK errors are mapped.</summary>
        private sealed class OwningChatClient : DelegatingChatClient
        {
            private readonly Client _client;

            public OwningChatClient(Client client, string modelId) : base(client.AsIChatClient(modelId))
            {
                _client = client;
            }

            public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            {
                try
                {
                    return await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
                }
                catch (ApiException ex)
                {
                    throw Map(ex, null);
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) (_client as IDisposable)?.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
