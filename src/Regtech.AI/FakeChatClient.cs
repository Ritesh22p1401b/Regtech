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
        private readonly ChatClientMetadata _metadata = new ChatClientMetadata(ProviderName, null, DefaultModelId);

        public FakeChatClient(Func<IReadOnlyList<ChatMessage>, string>? responder = null)
        {
            _responder = responder ?? (messages => "FAKE: " + (messages.LastOrDefault()?.Text ?? string.Empty));
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            if (messages == null) throw new ArgumentNullException(nameof(messages));
            cancellationToken.ThrowIfCancellationRequested();

            var history = messages.ToList();
            var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, _responder(history)))
            {
                ModelId = DefaultModelId,
                FinishReason = ChatFinishReason.Stop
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
