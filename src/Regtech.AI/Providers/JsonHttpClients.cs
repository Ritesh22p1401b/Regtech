using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;

namespace Regtech.AI.Providers
{
    /// <summary>A parsed chat reply, independent of the wire format.</summary>
    internal sealed class WireChatReply
    {
        public string Text { get; set; } = string.Empty;
        public string? FinishReason { get; set; }
        public string? ModelId { get; set; }
        public long? InputTokens { get; set; }
        public long? OutputTokens { get; set; }
    }

    internal sealed class WireEmbeddingReply
    {
        public List<float[]> Vectors { get; } = new List<float[]>();
        public long? InputTokens { get; set; }
    }

    /// <summary>
    /// The wire format for one JSON-over-HTTPS provider family (OpenAI-compatible or the ReguAudit custom contract).
    /// </summary>
    internal interface IJsonWireFormat
    {
        string ProviderName { get; }
        string ChatPath { get; }
        string EmbeddingsPath { get; }
        JsonObject BuildChat(string modelId, IReadOnlyList<(string Role, string Text)> messages, ChatOptions? options);
        WireChatReply ParseChat(JsonNode root);
        JsonObject BuildEmbeddings(string modelId, IReadOnlyList<string> inputs);
        WireEmbeddingReply ParseEmbeddings(JsonNode root);
    }

    /// <summary>Text-only JSON HTTP transport with careful error mapping. Response bodies never reach error messages.</summary>
    internal static class JsonHttp
    {
        private static readonly Regex SafeCode = new Regex(@"^[A-Za-z0-9_.\-]{1,40}$", RegexOptions.CultureInvariant);

        public static async Task<JsonNode> SendAsync(HttpClient client, HttpMethod method, Uri uri, JsonObject? body, CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(method, uri))
            {
                if (body != null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
                HttpResponseMessage response;
                try
                {
                    response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (OperationCanceledException ex)
                {
                    throw new AiProviderException("Timeout", "The provider did not respond in time.", ex);
                }
                catch (HttpRequestException ex)
                {
                    throw new AiProviderException("Network", "The provider could not be reached (" + ex.GetBaseException().GetType().Name + ").", ex);
                }

                using (response)
                {
                    var text = response.Content == null ? string.Empty : await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        var code = ErrorCode(text);
                        throw new AiProviderException("Http" + (int)response.StatusCode,
                            "The provider returned HTTP " + (int)response.StatusCode + (code == null ? "." : " (" + code + ")."));
                    }
                    try
                    {
                        return JsonNode.Parse(text) ?? throw new AiProviderException("BadResponse", "The provider returned an empty response.");
                    }
                    catch (JsonException ex)
                    {
                        throw new AiProviderException("BadResponse", "The provider returned a response that is not JSON.", ex);
                    }
                }
            }
        }

        /// <summary>A provider error code or type, only if it is a short identifier (never free text).</summary>
        private static string? ErrorCode(string body)
        {
            try
            {
                var error = JsonNode.Parse(body)?["error"];
                if (error is JsonObject obj)
                {
                    foreach (var name in new[] { "code", "type", "status" })
                    {
                        var value = obj[name] is JsonValue v ? v.ToString() : null;
                        if (value != null && SafeCode.IsMatch(value)) return value;
                    }
                }
            }
            catch (JsonException)
            {
            }
            return null;
        }

        public static IReadOnlyList<(string Role, string Text)> TextMessages(IEnumerable<ChatMessage> messages)
        {
            var result = new List<(string, string)>();
            foreach (var message in messages)
            {
                if (message.Contents.Any(c => !(c is TextContent)))
                    throw new AiProviderException("Unsupported", "This adapter accepts text messages only.");
                string role;
                if (message.Role == ChatRole.System) role = "system";
                else if (message.Role == ChatRole.User) role = "user";
                else if (message.Role == ChatRole.Assistant) role = "assistant";
                else throw new AiProviderException("Unsupported", "This adapter does not support the " + message.Role + " role.");
                result.Add((role, message.Text ?? string.Empty));
            }
            return result;
        }

        public static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

        public static long? Num(JsonNode? node) => node is JsonValue v && v.TryGetValue<long>(out var n) ? n : (long?)null;

        public static float[] Vector(JsonNode? node)
        {
            if (!(node is JsonArray array) || array.Count == 0) throw new AiProviderException("BadResponse", "The provider returned an embedding with no values.");
            var vector = new float[array.Count];
            for (var i = 0; i < array.Count; i++)
            {
                if (!(array[i] is JsonValue v) || !v.TryGetValue<double>(out var d)) throw new AiProviderException("BadResponse", "The provider returned a non-numeric embedding value.");
                vector[i] = (float)d;
            }
            return vector;
        }

        public static ChatFinishReason? Finish(string? reason)
        {
            switch ((reason ?? string.Empty).ToLowerInvariant())
            {
                case "": return null;
                case "stop": return ChatFinishReason.Stop;
                case "length": return ChatFinishReason.Length;
                case "content_filter": return ChatFinishReason.ContentFilter;
                case "tool_calls": return ChatFinishReason.ToolCalls;
                default: return new ChatFinishReason(reason!);
            }
        }
    }

    /// <summary>An <see cref="IChatClient"/> over a JSON wire format. Streaming and tools are not implemented (see G4).</summary>
    internal sealed class JsonHttpChatClient : IChatClient
    {
        private readonly AiHttp _http;
        private readonly AiProviderSettings _settings;
        private readonly Uri _baseUri;
        private readonly IJsonWireFormat _format;
        private readonly string _modelId;
        private readonly ChatClientMetadata _metadata;

        public JsonHttpChatClient(AiHttp http, AiProviderSettings settings, Uri baseUri, IJsonWireFormat format, string modelId)
        {
            _http = http;
            _settings = settings;
            _baseUri = baseUri;
            _format = format;
            _modelId = modelId;
            _metadata = new ChatClientMetadata(format.ProviderName, baseUri, modelId);
        }

        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (messages == null) throw new ArgumentNullException(nameof(messages));
            if (options?.Tools != null && options.Tools.Count > 0) throw new AiProviderException("Unsupported", "This adapter does not support tool calling.");
            var body = _format.BuildChat(_modelId, JsonHttp.TextMessages(messages), options);
            using (var client = _http.Create(_settings))
            {
                var root = await JsonHttp.SendAsync(client, HttpMethod.Post, AiHttp.Combine(_baseUri, _format.ChatPath), body, cancellationToken).ConfigureAwait(false);
                var reply = _format.ParseChat(root);
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, reply.Text))
                {
                    ModelId = reply.ModelId ?? _modelId,
                    FinishReason = JsonHttp.Finish(reply.FinishReason),
                    Usage = reply.InputTokens == null && reply.OutputTokens == null ? null : new UsageDetails
                    {
                        InputTokenCount = reply.InputTokens,
                        OutputTokenCount = reply.OutputTokens
                    }
                };
            }
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new AiProviderException("Unsupported", "This adapter does not support streaming.");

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

    internal sealed class JsonHttpEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        private readonly AiHttp _http;
        private readonly AiProviderSettings _settings;
        private readonly Uri _baseUri;
        private readonly IJsonWireFormat _format;
        private readonly string _modelId;
        private readonly EmbeddingGeneratorMetadata _metadata;

        public JsonHttpEmbeddingGenerator(AiHttp http, AiProviderSettings settings, Uri baseUri, IJsonWireFormat format, string modelId)
        {
            _http = http;
            _settings = settings;
            _baseUri = baseUri;
            _format = format;
            _modelId = modelId;
            _metadata = new EmbeddingGeneratorMetadata(format.ProviderName, baseUri, modelId);
        }

        public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
        {
            var inputs = (values ?? throw new ArgumentNullException(nameof(values))).ToList();
            using (var client = _http.Create(_settings))
            {
                var root = await JsonHttp.SendAsync(client, HttpMethod.Post, AiHttp.Combine(_baseUri, _format.EmbeddingsPath),
                    _format.BuildEmbeddings(_modelId, inputs), cancellationToken).ConfigureAwait(false);
                var reply = _format.ParseEmbeddings(root);
                if (reply.Vectors.Count != inputs.Count)
                    throw new AiProviderException("BadResponse", "The provider returned " + reply.Vectors.Count + " embeddings for " + inputs.Count + " inputs.");
                return new GeneratedEmbeddings<Embedding<float>>(reply.Vectors.Select(v => new Embedding<float>(v) { ModelId = _modelId }))
                {
                    Usage = reply.InputTokens == null ? null : new UsageDetails { InputTokenCount = reply.InputTokens }
                };
            }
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

    /// <summary>OpenAI Chat Completions / Embeddings wire format (also served by Ollama under /v1, vLLM and others).</summary>
    internal sealed class OpenAiWireFormat : IJsonWireFormat
    {
        public OpenAiWireFormat(string providerName)
        {
            ProviderName = providerName;
        }

        public string ProviderName { get; }
        public string ChatPath => "chat/completions";
        public string EmbeddingsPath => "embeddings";

        public JsonObject BuildChat(string modelId, IReadOnlyList<(string Role, string Text)> messages, ChatOptions? options)
        {
            var list = new JsonArray();
            foreach (var m in messages) list.Add(new JsonObject { ["role"] = m.Role, ["content"] = m.Text });
            var body = new JsonObject { ["model"] = modelId, ["messages"] = list, ["stream"] = false };
            if (options?.MaxOutputTokens != null) body["max_tokens"] = options.MaxOutputTokens.Value;
            if (options?.Temperature != null) body["temperature"] = options.Temperature.Value;
            if (options?.ResponseFormat is ChatResponseFormatJson json)
            {
                body["response_format"] = json.Schema == null
                    ? new JsonObject { ["type"] = "json_object" }
                    : new JsonObject
                    {
                        ["type"] = "json_schema",
                        ["json_schema"] = new JsonObject
                        {
                            ["name"] = string.IsNullOrWhiteSpace(json.SchemaName) ? "response" : json.SchemaName,
                            ["schema"] = JsonNode.Parse(json.Schema.Value.GetRawText()),
                            ["strict"] = true
                        }
                    };
            }
            return body;
        }

        public WireChatReply ParseChat(JsonNode root)
        {
            var choice = (root["choices"] as JsonArray)?.FirstOrDefault();
            var content = choice?["message"]?["content"];
            if (choice == null || content == null) throw new AiProviderException("BadResponse", "The provider response has no message content.");
            return new WireChatReply
            {
                Text = JsonHttp.Str(content) ?? throw new AiProviderException("BadResponse", "The provider message content is not text."),
                FinishReason = JsonHttp.Str(choice["finish_reason"]),
                ModelId = JsonHttp.Str(root["model"]),
                InputTokens = JsonHttp.Num(root["usage"]?["prompt_tokens"]),
                OutputTokens = JsonHttp.Num(root["usage"]?["completion_tokens"])
            };
        }

        public JsonObject BuildEmbeddings(string modelId, IReadOnlyList<string> inputs)
        {
            var array = new JsonArray();
            foreach (var input in inputs) array.Add(input);
            return new JsonObject { ["model"] = modelId, ["input"] = array };
        }

        public WireEmbeddingReply ParseEmbeddings(JsonNode root)
        {
            var data = root["data"] as JsonArray ?? throw new AiProviderException("BadResponse", "The provider response has no embedding data.");
            var reply = new WireEmbeddingReply { InputTokens = JsonHttp.Num(root["usage"]?["prompt_tokens"]) };
            // Results carry an index; order by it rather than trusting array order.
            foreach (var item in data.OrderBy(d => JsonHttp.Num(d?["index"]) ?? 0)) reply.Vectors.Add(JsonHttp.Vector(item?["embedding"]));
            return reply;
        }
    }

    /// <summary>The ReguAudit custom-model contract v1 (docs/CUSTOM_LLM_CONTRACT.md).</summary>
    internal sealed class ReguAuditV1WireFormat : IJsonWireFormat
    {
        public string ProviderName => "reguaudit-custom";
        public string ChatPath => "v1/chat";
        public string EmbeddingsPath => "v1/embeddings";

        public JsonObject BuildChat(string modelId, IReadOnlyList<(string Role, string Text)> messages, ChatOptions? options)
        {
            var list = new JsonArray();
            foreach (var m in messages) list.Add(new JsonObject { ["role"] = m.Role, ["content"] = m.Text });
            var body = new JsonObject { ["contractVersion"] = "1", ["model"] = modelId, ["messages"] = list };
            if (options?.MaxOutputTokens != null) body["maxOutputTokens"] = options.MaxOutputTokens.Value;
            if (options?.Temperature != null) body["temperature"] = options.Temperature.Value;
            if (options?.ResponseFormat is ChatResponseFormatJson json)
            {
                var format = new JsonObject { ["type"] = "json" };
                if (json.Schema != null) format["schema"] = JsonNode.Parse(json.Schema.Value.GetRawText());
                body["responseFormat"] = format;
            }
            return body;
        }

        public WireChatReply ParseChat(JsonNode root) => new WireChatReply
        {
            Text = JsonHttp.Str(root["content"]) ?? throw new AiProviderException("BadResponse", "The custom model response has no content."),
            FinishReason = JsonHttp.Str(root["finishReason"]),
            ModelId = JsonHttp.Str(root["model"]),
            InputTokens = JsonHttp.Num(root["usage"]?["inputTokens"]),
            OutputTokens = JsonHttp.Num(root["usage"]?["outputTokens"])
        };

        public JsonObject BuildEmbeddings(string modelId, IReadOnlyList<string> inputs)
        {
            var array = new JsonArray();
            foreach (var input in inputs) array.Add(input);
            return new JsonObject { ["contractVersion"] = "1", ["model"] = modelId, ["inputs"] = array };
        }

        public WireEmbeddingReply ParseEmbeddings(JsonNode root)
        {
            var list = root["embeddings"] as JsonArray ?? throw new AiProviderException("BadResponse", "The custom model response has no embeddings.");
            var reply = new WireEmbeddingReply { InputTokens = JsonHttp.Num(root["usage"]?["inputTokens"]) };
            foreach (var item in list) reply.Vectors.Add(JsonHttp.Vector(item));
            return reply;
        }
    }
}
