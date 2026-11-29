using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Regtech.Infrastructure.Secrets;

namespace Regtech.Tests.Ai
{
    /// <summary>A request as the mock provider saw it.</summary>
    internal sealed class SeenRequest
    {
        public HttpMethod Method { get; set; }
        public Uri Uri { get; set; }
        public string Body { get; set; }
        public Dictionary<string, string> Headers { get; set; }
        public CancellationToken Token { get; set; }

        public string Header(string name) => Headers.TryGetValue(name, out var v) ? v : null;
    }

    /// <summary>
    /// In-process stand-in for a provider: no sockets, no network. Each request is recorded, then answered by the responder.
    /// </summary>
    internal sealed class MockProvider : HttpMessageHandler
    {
        private readonly Func<SeenRequest, Task<HttpResponseMessage>> _responder;

        public MockProvider(Func<SeenRequest, HttpResponseMessage> responder)
            : this(r => Task.FromResult(responder(r)))
        {
        }

        public MockProvider(Func<SeenRequest, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        public List<SeenRequest> Requests { get; } = new List<SeenRequest>();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
            if (request.Content != null)
                foreach (var h in request.Content.Headers) headers[h.Key] = string.Join(",", h.Value);
            var seen = new SeenRequest
            {
                Method = request.Method,
                Uri = request.RequestUri,
                Body = request.Content == null ? null : await request.Content.ReadAsStringAsync(),
                Headers = headers,
                Token = cancellationToken
            };
            lock (Requests) Requests.Add(seen);
            cancellationToken.ThrowIfCancellationRequested();
            return await _responder(seen);
        }

        public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        /// <summary>Waits until cancelled: simulates a provider that never answers.</summary>
        public static MockProvider Hanging() => new MockProvider(async r =>
        {
            await Task.Delay(Timeout.Infinite, r.Token).ConfigureAwait(false);
            return Json("{}");
        });
    }

    /// <summary>Secrets in memory, for gateway tests (DPAPI is tested separately).</summary>
    internal sealed class MemorySecretStore : ISecretStore
    {
        private readonly ConcurrentDictionary<string, string> _values = new ConcurrentDictionary<string, string>();

        public SecretSource SourceOf(string reference) => _values.ContainsKey(reference) ? SecretSource.ProtectedFile : SecretSource.None;

        public string Get(string reference) => _values.TryGetValue(reference, out var v) ? v : null;

        public void Set(string reference, string value)
        {
            SecretReferences.Check(reference);
            _values[reference] = SecretReferences.CheckValue(value);
        }

        public void Remove(string reference) => _values.TryRemove(reference, out _);
    }
}
