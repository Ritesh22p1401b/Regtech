using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;

namespace Regtech.AI
{
    /// <summary>
    /// Confirms the Microsoft.Extensions.AI runtime loads and executes in the current host, using the
    /// offline <see cref="FakeChatClient"/>. Exposes only BCL types, so callers such as Web Forms code
    /// never reference AI framework or vendor types directly.
    /// </summary>
    public static class AiRuntimeProbe
    {
        public sealed class Result
        {
            internal Result(bool succeeded, string detail, long durationMs)
            {
                Succeeded = succeeded;
                Detail = detail;
                DurationMs = durationMs;
            }

            public bool Succeeded { get; }
            public string Detail { get; }
            public long DurationMs { get; }
        }

        public static async Task<Result> RunAsync(CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                using (IChatClient client = new FakeChatClient())
                {
                    var reply = await client.GetResponseAsync("health", cancellationToken: cancellationToken).ConfigureAwait(false);
                    return reply.Text == "FAKE: health"
                        ? new Result(true, "In-process AI abstractions loaded; no providers configured.", stopwatch.ElapsedMilliseconds)
                        : new Result(false, "Unexpected response from offline client.", stopwatch.ElapsedMilliseconds);
                }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                Trace.TraceError("AI runtime probe failed: {0}", ex);
                return new Result(false, "AI runtime failed to load.", stopwatch.ElapsedMilliseconds);
            }
        }
    }
}
