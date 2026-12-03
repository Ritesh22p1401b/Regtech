using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Regtech.Domain.Ai
{
    public enum AiProviderKind
    {
        Fake = 1,
        Gemini = 2,
        OpenAiCompatible = 3,
        Ollama = 4,
        CustomHttps = 5
    }

    /// <summary>What an adapter implements, what a profile enables, and what a request needs.</summary>
    [Flags]
    public enum AiCapabilities
    {
        None = 0,
        Chat = 1,
        Streaming = 2,
        StructuredOutput = 4,
        ToolCalling = 8,
        Embeddings = 16,
        ImageInput = 32,
        FileInput = 64
    }

    /// <summary>Data classes a profile may receive. A request states exactly one.</summary>
    [Flags]
    public enum AiDataClassifications
    {
        None = 0,
        Public = 1,
        SyntheticTest = 2,
        Internal = 4,
        Confidential = 8,
        Restricted = 16
    }

    public enum AiAuthScheme
    {
        None = 0,
        /// <summary>Provider API key handled by the vendor SDK (Gemini).</summary>
        ApiKey = 1,
        Bearer = 2,
        /// <summary>The secret sent in a named request header.</summary>
        ApiKeyHeader = 3
    }

    public enum AiProfilePurpose
    {
        Chat = 1,
        Embeddings = 2
    }

    public enum AiHealthResult
    {
        Healthy = 1,
        Unhealthy = 2
    }

    /// <summary>Derived for display; never stored.</summary>
    public enum AiConnectionState
    {
        NotConfigured = 1,
        Disabled = 2,
        Untested = 3,
        Healthy = 4,
        Unhealthy = 5
    }

    public enum AiOperation
    {
        Chat = 1,
        Embeddings = 2,
        HealthCheck = 3
    }

    public enum AiExecutionStatus
    {
        Started = 0,
        Succeeded = 1,
        Failed = 2,
        Refused = 3,
        TimedOut = 4,
        Cancelled = 5
    }

    /// <summary>A configured provider endpoint. Holds a secret <em>reference</em>, never the secret.</summary>
    public class AiProviderConnection
    {
        public const int NameMaxLength = 100;
        public const int EndpointMaxLength = 500;
        public const int HeaderNameMaxLength = 64;
        public const int SecretReferenceMaxLength = 64;
        public const int DetailMaxLength = 500;

        public Guid Id { get; set; }
        public string Name { get; set; }
        public AiProviderKind Kind { get; set; }
        public string Endpoint { get; set; }
        public AiAuthScheme AuthScheme { get; set; }
        public string ApiKeyHeaderName { get; set; }
        public string SecretReference { get; set; }
        public bool Enabled { get; set; }
        public DateTime? SecretSetUtc { get; set; }
        public string SecretSetByUserId { get; set; }
        public AiHealthResult? LastHealthResult { get; set; }
        public DateTime? LastHealthUtc { get; set; }
        public string LastHealthDetail { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }

        public static string SecretReferenceFor(Guid connectionId) => "ai-" + connectionId.ToString("N");
    }

    public class AiModelProfile
    {
        public const int NameMaxLength = 100;
        public const int ModelIdMaxLength = 200;

        public Guid Id { get; set; }
        public string Name { get; set; }
        public Guid ConnectionId { get; set; }
        public AiProfilePurpose Purpose { get; set; }
        public string ModelId { get; set; }
        public AiCapabilities Capabilities { get; set; }
        public int MaxInputTokens { get; set; }
        public int MaxOutputTokens { get; set; }
        public int TimeoutSeconds { get; set; }
        public decimal Temperature { get; set; }
        public AiDataClassifications AllowedClassifications { get; set; }
        public bool Enabled { get; set; }
        public bool IsDefault { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    /// <summary>One provider call (or refusal). Holds hashes and counts, never prompt or response text.</summary>
    public class AiExecutionLog
    {
        public const int PurposeMaxLength = 64;
        public const int FinishReasonMaxLength = 32;
        public const int ErrorCategoryMaxLength = 32;
        public const int ErrorMessageMaxLength = 500;

        public Guid Id { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime? CompletedUtc { get; set; }
        public int? DurationMs { get; set; }
        public string UserId { get; set; }
        public Guid? OrganisationId { get; set; }
        public Guid? EngagementId { get; set; }
        public Guid ConnectionId { get; set; }
        public Guid? ProfileId { get; set; }
        public AiProviderKind ProviderKind { get; set; }
        public string ModelId { get; set; }
        public AiOperation Operation { get; set; }
        public string Purpose { get; set; }
        public AiDataClassifications Classification { get; set; }
        public AiExecutionStatus Status { get; set; }
        public int InputCharacters { get; set; }
        public int EstimatedInputTokens { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public string FinishReason { get; set; }
        public string RequestSha256 { get; set; }
        public string ResponseSha256 { get; set; }
        public string ErrorCategory { get; set; }
        public string ErrorMessage { get; set; }
    }

    /// <summary>Pure rules for provider configuration and request gating.</summary>
    public static class AiRules
    {
        public const int MinTimeoutSeconds = 5;
        public const int MaxTimeoutSeconds = 600;
        public const int MaxInputTokensLimit = 2000000;
        public const int MaxOutputTokensLimit = 200000;
        public const decimal MaxTemperature = 2m;
        public const string DefaultOllamaEndpoint = "http://localhost:11434";

        /// <summary>New profiles may receive only these until an administrator decides otherwise.</summary>
        public const AiDataClassifications DefaultAllowedClassifications = AiDataClassifications.Public | AiDataClassifications.SyntheticTest;

        public static readonly AiDataClassifications[] Classes =
        {
            AiDataClassifications.Public, AiDataClassifications.SyntheticTest, AiDataClassifications.Internal,
            AiDataClassifications.Confidential, AiDataClassifications.Restricted
        };

        public static readonly AiCapabilities[] CapabilityList =
        {
            AiCapabilities.Chat, AiCapabilities.Streaming, AiCapabilities.StructuredOutput, AiCapabilities.ToolCalling,
            AiCapabilities.Embeddings, AiCapabilities.ImageInput, AiCapabilities.FileInput
        };

        private static readonly Regex HeaderToken = new Regex(@"^[A-Za-z0-9!#$%&'*+.^_`|~-]{1,64}$", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> ReservedHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Host", "Content-Length", "Content-Type", "Transfer-Encoding", "Connection", "Cookie", "Expect", "Upgrade", "Te", "Trailer"
        };

        /// <summary>What each adapter actually implements (see PHASE5_DESIGN.md G4).</summary>
        public static AiCapabilities SupportedCapabilities(AiProviderKind kind)
        {
            switch (kind)
            {
                case AiProviderKind.Fake:
                    return AiCapabilities.Chat | AiCapabilities.Streaming | AiCapabilities.StructuredOutput | AiCapabilities.Embeddings;
                case AiProviderKind.Gemini:
                    return AiCapabilities.Chat | AiCapabilities.Streaming | AiCapabilities.StructuredOutput | AiCapabilities.ToolCalling
                        | AiCapabilities.Embeddings | AiCapabilities.ImageInput | AiCapabilities.FileInput;
                case AiProviderKind.OpenAiCompatible:
                case AiProviderKind.Ollama:
                case AiProviderKind.CustomHttps:
                    return AiCapabilities.Chat | AiCapabilities.StructuredOutput | AiCapabilities.Embeddings;
                default:
                    return AiCapabilities.None;
            }
        }

        public static IReadOnlyList<AiAuthScheme> AllowedAuthSchemes(AiProviderKind kind)
        {
            switch (kind)
            {
                case AiProviderKind.Fake: return new[] { AiAuthScheme.None };
                case AiProviderKind.Gemini: return new[] { AiAuthScheme.ApiKey };
                case AiProviderKind.Ollama: return new[] { AiAuthScheme.None, AiAuthScheme.Bearer };
                case AiProviderKind.OpenAiCompatible:
                case AiProviderKind.CustomHttps: return new[] { AiAuthScheme.Bearer, AiAuthScheme.ApiKeyHeader, AiAuthScheme.None };
                default: return new AiAuthScheme[0];
            }
        }

        public static bool NeedsSecret(AiAuthScheme scheme) => scheme != AiAuthScheme.None;

        /// <summary>Whether the kind cannot work without an explicit endpoint.</summary>
        public static bool RequiresEndpoint(AiProviderKind kind) =>
            kind == AiProviderKind.OpenAiCompatible || kind == AiProviderKind.CustomHttps;

        /// <summary>The endpoint used when none is configured (null: the SDK default, or none needed).</summary>
        public static string DefaultEndpoint(AiProviderKind kind) => kind == AiProviderKind.Ollama ? DefaultOllamaEndpoint : null;

        public static bool UsesEndpoint(AiProviderKind kind) => kind != AiProviderKind.Fake;

        /// <summary>
        /// HTTPS, or plain HTTP to loopback only; no user-info, query or fragment; unauthenticated only on loopback.
        /// Returns an error message, or null when the endpoint is acceptable.
        /// </summary>
        public static string CheckEndpoint(string endpoint, AiAuthScheme scheme)
        {
            Uri uri;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out uri)) return "Enter the endpoint as an absolute URL, for example https://models.example.test/.";
            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return "The endpoint must use https.";
            if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback) return "Plain http is allowed only to this machine (localhost); use https.";
            if (!string.IsNullOrEmpty(uri.UserInfo)) return "Do not put credentials in the endpoint URL; set the secret instead.";
            if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return "The endpoint must not contain a query string or fragment.";
            if (scheme == AiAuthScheme.None && !uri.IsLoopback) return "An endpoint without authentication must be on this machine (localhost).";
            return null;
        }

        public static bool IsValidHeaderName(string name) =>
            !string.IsNullOrEmpty(name) && HeaderToken.IsMatch(name) && !ReservedHeaders.Contains(name);

        public static string EffectiveEndpoint(AiProviderConnection connection) =>
            string.IsNullOrWhiteSpace(connection.Endpoint) ? DefaultEndpoint(connection.Kind) : connection.Endpoint;

        /// <summary>Missing configuration that keeps a connection from being usable, or null when complete.</summary>
        public static string MissingConfiguration(AiProviderConnection connection, bool secretPresent)
        {
            if (RequiresEndpoint(connection.Kind) && string.IsNullOrWhiteSpace(connection.Endpoint)) return "No endpoint has been set.";
            if (NeedsSecret(connection.AuthScheme) && !secretPresent) return "No credential has been set.";
            return null;
        }

        public static AiConnectionState StateOf(AiProviderConnection connection, bool secretPresent)
        {
            if (!connection.Enabled) return AiConnectionState.Disabled;
            if (MissingConfiguration(connection, secretPresent) != null) return AiConnectionState.NotConfigured;
            if (connection.LastHealthResult == null) return AiConnectionState.Untested;
            return connection.LastHealthResult == AiHealthResult.Healthy ? AiConnectionState.Healthy : AiConnectionState.Unhealthy;
        }

        /// <summary>Deterministic, conservative input estimate: one token per three characters, rounded up.</summary>
        public static int EstimateTokens(long characters) =>
            characters <= 0 ? 0 : (int)Math.Min(int.MaxValue, (characters + 2) / 3);

        public static bool IsSingleClass(AiDataClassifications value) =>
            value != AiDataClassifications.None && (value & (value - 1)) == 0 && Classes.Contains(value);

        public static AiProfilePurpose PurposeFor(AiOperation operation) =>
            operation == AiOperation.Embeddings ? AiProfilePurpose.Embeddings : AiProfilePurpose.Chat;

        public static AiCapabilities BaseCapability(AiProfilePurpose purpose) =>
            purpose == AiProfilePurpose.Embeddings ? AiCapabilities.Embeddings : AiCapabilities.Chat;

        /// <summary>
        /// The gate every request passes before a provider is contacted. Returns the refusal reason, or null.
        /// </summary>
        public static string CheckRequest(AiModelProfile profile, AiProviderConnection connection, bool secretPresent,
            AiOperation operation, AiCapabilities required, AiDataClassifications classification, int estimatedInputTokens)
        {
            if (!profile.Enabled) return "The model profile is disabled.";
            if (connection == null || connection.Id != profile.ConnectionId) return "The model profile has no connection.";
            if (!connection.Enabled) return "The provider connection is disabled.";
            var missing = MissingConfiguration(connection, secretPresent);
            if (missing != null) return "The provider connection is not configured: " + missing;
            if (profile.Purpose != PurposeFor(operation)) return "The model profile is for " + profile.Purpose + ", not " + operation + ".";
            if (!IsSingleClass(classification)) return "The request must state exactly one data classification.";
            if ((profile.AllowedClassifications & classification) == 0) return "The model profile is not allowed to receive " + classification + " data.";
            var needed = required | BaseCapability(profile.Purpose);
            var lacking = needed & ~(profile.Capabilities & SupportedCapabilities(connection.Kind));
            if (lacking != AiCapabilities.None) return "The model profile does not support: " + lacking + ".";
            if (estimatedInputTokens > profile.MaxInputTokens)
                return "The input (about " + estimatedInputTokens + " tokens) exceeds the profile limit of " + profile.MaxInputTokens + ".";
            return null;
        }

        /// <summary>Validation errors for a profile's settings against its connection's adapter.</summary>
        public static IReadOnlyList<string> CheckProfile(AiModelProfile profile, AiProviderKind kind)
        {
            var errors = new List<string>();
            if (!Enum.IsDefined(typeof(AiProfilePurpose), profile.Purpose)) errors.Add("Choose the profile's purpose.");
            var unsupported = profile.Capabilities & ~SupportedCapabilities(kind);
            if (unsupported != AiCapabilities.None) errors.Add("The " + kind + " adapter does not support: " + unsupported + ".");
            if (Enum.IsDefined(typeof(AiProfilePurpose), profile.Purpose) && (profile.Capabilities & BaseCapability(profile.Purpose)) == 0)
                errors.Add("A " + profile.Purpose + " profile must enable the " + BaseCapability(profile.Purpose) + " capability.");
            if (profile.MaxInputTokens < 1 || profile.MaxInputTokens > MaxInputTokensLimit) errors.Add("Max input tokens must be between 1 and " + MaxInputTokensLimit + ".");
            if (profile.MaxOutputTokens < 1 || profile.MaxOutputTokens > MaxOutputTokensLimit) errors.Add("Max output tokens must be between 1 and " + MaxOutputTokensLimit + ".");
            if (profile.TimeoutSeconds < MinTimeoutSeconds || profile.TimeoutSeconds > MaxTimeoutSeconds) errors.Add("The timeout must be between " + MinTimeoutSeconds + " and " + MaxTimeoutSeconds + " seconds.");
            if (profile.Temperature < 0 || profile.Temperature > MaxTemperature) errors.Add("Temperature must be between 0 and 2.");
            var classes = Classes.Aggregate(AiDataClassifications.None, (a, c) => a | c);
            if (profile.AllowedClassifications == AiDataClassifications.None || (profile.AllowedClassifications & ~classes) != 0)
                errors.Add("Allow at least one data classification.");
            return errors;
        }
    }
}
