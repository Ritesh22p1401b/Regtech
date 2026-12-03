using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Regtech.AI;
using Xunit;

namespace Regtech.Tests.AI
{
    public class FakeChatClientTests
    {
        [Fact]
        public async Task Response_is_deterministic_and_identifies_itself_as_fake()
        {
            IChatClient client = new FakeChatClient();

            var first = await client.GetResponseAsync("ping");
            var second = await client.GetResponseAsync("ping");

            Assert.Equal("FAKE: ping", first.Text);
            Assert.Equal(first.Text, second.Text);
            Assert.Equal(FakeChatClient.DefaultModelId, first.ModelId);
            Assert.Equal(FakeChatClient.ProviderName, client.GetService<ChatClientMetadata>()?.ProviderName);
        }

        [Fact]
        public async Task Custom_responder_receives_full_history()
        {
            IReadOnlyList<ChatMessage> seen = null;
            IChatClient client = new FakeChatClient(history => { seen = history; return "ok"; });

            await client.GetResponseAsync(new[]
            {
                new ChatMessage(ChatRole.System, "sys"),
                new ChatMessage(ChatRole.User, "hello")
            });

            Assert.Equal(2, seen.Count);
            Assert.Equal(ChatRole.System, seen[0].Role);
        }

        [Fact]
        public async Task Honours_cancellation()
        {
            IChatClient client = new FakeChatClient();
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetResponseAsync("x", cancellationToken: cts.Token));
            }
        }

        [Fact]
        public async Task Streaming_yields_same_text()
        {
            IChatClient client = new FakeChatClient();
            var text = "";
            await foreach (var update in client.GetStreamingResponseAsync("stream"))
            {
                text += update.Text;
            }
            Assert.Equal("FAKE: stream", text);
        }
    }
}
