using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;

namespace Regtech.AI
{
    /// <summary>
    /// Deterministic, offline <see cref="IChatClient"/> used for automated tests and the
    /// no-LLM mode. It never contacts a network endpoint and never pretends to be a real model:
    /// its provider name is always <see cref="ProviderName"/>.
    /// </summary>
    public sealed class FakeChatClient : IChatClient
    {
        public const string ProviderName = "fake";
        public const string DefaultModelId = "fake-deterministic";

        private readonly Func<IReadOnlyList<ChatMessage>, string> _responder;
        private readonly bool _responderReturnsJson;
        private readonly string _modelId;
        private readonly ChatClientMetadata _metadata = new ChatClientMetadata(ProviderName, null, DefaultModelId);

        public FakeChatClient(Func<IReadOnlyList<ChatMessage>, string>? responder = null, bool responderReturnsJson = false, string modelId = DefaultModelId)
        {
            _responder = responder ?? (messages => "FAKE: " + (messages.LastOrDefault()?.Text ?? string.Empty));
            _responderReturnsJson = responderReturnsJson;
            _modelId = modelId;
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            if (messages == null) throw new ArgumentNullException(nameof(messages));
            cancellationToken.ThrowIfCancellationRequested();

            var history = messages.ToList();
            var text = _responder(history);
            if (options?.ResponseFormat is ChatResponseFormatJson && !_responderReturnsJson)
            {
                // Structured-output mode: a fixed JSON shape, so callers can exercise JSON handling offline.
                text = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["fake"] = true, ["echo"] = text });
            }
            var inputChars = history.Sum(m => (m.Text ?? string.Empty).Length);
            var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
            {
                ModelId = _modelId,
                FinishReason = ChatFinishReason.Stop,
                Usage = new UsageDetails { InputTokenCount = (inputChars + 2) / 3, OutputTokenCount = (text.Length + 2) / 3 }
            };
            return Task.FromResult(response);
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var response = await GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
            foreach (var update in response.ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            if (serviceType == null) throw new ArgumentNullException(nameof(serviceType));
            if (serviceKey != null) return null;
            if (serviceType == typeof(ChatClientMetadata)) return _metadata;
            return serviceType.IsInstanceOfType(this) ? this : null;
        }

        public void Dispose()
        {
        }
    }
}
