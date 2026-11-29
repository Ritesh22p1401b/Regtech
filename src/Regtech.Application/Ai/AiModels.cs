using System;
using System.Collections.Generic;
using System.IO;
using Regtech.Domain.Ai;

namespace Regtech.Application.Ai
{
    /// <summary>AI gateway settings supplied by the host (plain values only).</summary>
    public sealed class AiSettings
    {
        /// <summary>Folder for DPAPI-protected secrets. Must be outside the web root.</summary>
        public string SecretStorePath { get; set; }

        public static string DefaultSecretStorePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReguAudit", "secrets");

        /// <summary>Throws if the secret folder is inside the web root (secrets must never be web-served).</summary>
        public static void EnsureOutsideWebRoot(string secretPath, string webRoot)
        {
            if (string.IsNullOrWhiteSpace(secretPath)) throw new InvalidOperationException("A secret storage folder is required.");
            if (string.IsNullOrWhiteSpace(webRoot)) return;
            var store = Path.GetFullPath(secretPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var root = Path.GetFullPath(webRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (store.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The secret storage folder must be outside the web application folder.");
        }
    }

    public sealed class AiAdapterInfo
    {
        public AiProviderKind Kind { get; set; }
        public AiCapabilities Supported { get; set; }
        public IReadOnlyList<AiAuthScheme> AuthSchemes { get; set; }
        public int ConnectionCount { get; set; }
        /// <summary>Best state across this kind's connections; NotConfigured when there are none.</summary>
        public AiConnectionState State { get; set; }
    }

    public sealed class AiConnectionSummary
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public AiProviderKind Kind { get; set; }
        public string Endpoint { get; set; }
        public AiConnectionState State { get; set; }
        public DateTime? LastHealthUtc { get; set; }
        public int ProfileCount { get; set; }
    }

    public sealed class AiConnectionDetail
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public AiProviderKind Kind { get; set; }
        public string Endpoint { get; set; }
        public string EffectiveEndpoint { get; set; }
        public AiAuthScheme AuthScheme { get; set; }
        public string ApiKeyHeaderName { get; set; }
        public bool Enabled { get; set; }
        public AiConnectionState State { get; set; }
        public string MissingConfiguration { get; set; }
        /// <summary>Where the credential comes from: "Not set", "Set in this application" or "Environment variable".</summary>
        public string SecretStatus { get; set; }
        public bool SecretFromEnvironment { get; set; }
        public string SecretEnvironmentVariable { get; set; }
        public DateTime? SecretSetUtc { get; set; }
        public string SecretSetBy { get; set; }
        public DateTime? LastHealthUtc { get; set; }
        public string LastHealthDetail { get; set; }
        public IReadOnlyList<AiAuthScheme> AllowedAuthSchemes { get; set; }
        public AiCapabilities Supported { get; set; }
        public IReadOnlyList<AiProfileSummary> Profiles { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class AiConnectionInput
    {
        public string Name { get; set; }
        public AiProviderKind Kind { get; set; }
        public string Endpoint { get; set; }
        public AiAuthScheme AuthScheme { get; set; }
        public string ApiKeyHeaderName { get; set; }
        public bool Enabled { get; set; } = true;
    }

    public sealed class AiHealthView
    {
        public AiConnectionState State { get; set; }
        public string Detail { get; set; }
        public IReadOnlyList<string> Models { get; set; } = new string[0];
    }

    public sealed class AiProfileSummary
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public Guid ConnectionId { get; set; }
        public string ConnectionName { get; set; }
        public AiProviderKind Kind { get; set; }
        public AiProfilePurpose Purpose { get; set; }
        public string ModelId { get; set; }
        public AiCapabilities Capabilities { get; set; }
        public AiDataClassifications AllowedClassifications { get; set; }
        public bool Enabled { get; set; }
        public bool IsDefault { get; set; }
    }

    public sealed class AiProfileDetail
    {
        public Guid Id { get; set; }
        public Guid ConnectionId { get; set; }
        public string ConnectionName { get; set; }
        public AiProviderKind Kind { get; set; }
        public AiConnectionState ConnectionState { get; set; }
        public AiCapabilities Supported { get; set; }
        public AiProfileInput Settings { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class AiProfileInput
    {
        public string Name { get; set; }
        public AiProfilePurpose Purpose { get; set; } = AiProfilePurpose.Chat;
        public string ModelId { get; set; }
        public AiCapabilities Capabilities { get; set; } = AiCapabilities.Chat;
        public int MaxInputTokens { get; set; } = 8000;
        public int MaxOutputTokens { get; set; } = 1024;
        public int TimeoutSeconds { get; set; } = 60;
        public decimal Temperature { get; set; }
        public AiDataClassifications AllowedClassifications { get; set; } = AiRules.DefaultAllowedClassifications;
        public bool Enabled { get; set; } = true;
        public bool IsDefault { get; set; }
    }

    public sealed class AiTestResult
    {
        public Guid LogId { get; set; }
        public AiExecutionStatus Status { get; set; }
        public string Text { get; set; }
        public string Message { get; set; }
        public string ModelId { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public int DurationMs { get; set; }
    }

    public sealed class AiExecutionLogView
    {
        public Guid Id { get; set; }
        public DateTime StartedUtc { get; set; }
        public int? DurationMs { get; set; }
        public string UserName { get; set; }
        public string ConnectionName { get; set; }
        public string ProfileName { get; set; }
        public AiProviderKind ProviderKind { get; set; }
        public string ModelId { get; set; }
        public AiOperation Operation { get; set; }
        public string Purpose { get; set; }
        public AiDataClassifications Classification { get; set; }
        public AiExecutionStatus Status { get; set; }
        public int EstimatedInputTokens { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public string FinishReason { get; set; }
        public string ErrorCategory { get; set; }
        public string ErrorMessage { get; set; }
    }

    // ------------------------------------------------------------------ internal gateway contract (Phase 6 callers)

    public enum AiMessageRole
    {
        System = 1,
        User = 2,
        Assistant = 3
    }

    public sealed class AiMessage
    {
        public AiMessage(AiMessageRole role, string text)
        {
            Role = role;
            Text = text ?? string.Empty;
        }

        public AiMessageRole Role { get; }
        public string Text { get; }
    }

    /// <summary>A vendor-neutral chat request. Callers state the data classification; the gateway enforces it.</summary>
    public sealed class AiChatRequest
    {
        /// <summary>The profile to use; null means the default Chat profile.</summary>
        public Guid? ProfileId { get; set; }
        /// <summary>Short code naming the calling feature, for example "AdminTest".</summary>
        public string Purpose { get; set; }
        public AiDataClassifications Classification { get; set; }
        public Guid? EngagementId { get; set; }
        public IList<AiMessage> Messages { get; set; } = new List<AiMessage>();
        /// <summary>A JSON schema; when set the response must be JSON (needs StructuredOutput).</summary>
        public string JsonSchema { get; set; }
        /// <summary>Capabilities beyond the purpose's base capability that this request needs.</summary>
        public AiCapabilities RequiredCapabilities { get; set; }
    }

    public sealed class AiChatResult
    {
        public Guid LogId { get; set; }
        public string Text { get; set; }
        public string ModelId { get; set; }
        public AiProviderKind ProviderKind { get; set; }
        public string FinishReason { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
    }

    public sealed class AiEmbeddingRequest
    {
        public Guid? ProfileId { get; set; }
        public string Purpose { get; set; }
        public AiDataClassifications Classification { get; set; }
        public Guid? EngagementId { get; set; }
        public IList<string> Inputs { get; set; } = new List<string>();
    }

    public sealed class AiEmbeddingResult
    {
        public Guid LogId { get; set; }
        public IReadOnlyList<float[]> Vectors { get; set; }
        public string ModelId { get; set; }
        public AiProviderKind ProviderKind { get; set; }
    }
}
