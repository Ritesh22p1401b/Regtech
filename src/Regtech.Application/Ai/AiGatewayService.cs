using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Regtech.AI.Providers;
using Regtech.Application.Common;
using Regtech.Domain.Ai;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Persistence;
using Regtech.Infrastructure.Secrets;

namespace Regtech.Application.Ai
{
    /// <summary>
    /// Provider-neutral AI gateway: platform-level provider configuration, write-only secrets, health checks,
    /// model profiles, and the single path through which any feature calls a model (classification gate,
    /// capability gate, token limit, timeout, execution log). Callers never see vendor types.
    /// </summary>
    public sealed class AiGatewayService : ServiceBase
    {
        public const string AdminTestPurpose = "AdminTest";
        public const string HealthCheckPurpose = "HealthCheck";
        public const int MaxTestPromptLength = 4000;
        public const int HealthTimeoutSeconds = 30;
        private static readonly Regex PurposeCode = new Regex("^[A-Za-z][A-Za-z0-9.-]{0,63}$", RegexOptions.CultureInvariant);

        private readonly ISecretStore _secrets;
        private readonly AiProviderRegistry _registry;

        internal AiGatewayService(ReguAuditDbContext db, AccessControl access, ISecretStore secrets, AiProviderRegistry registry)
            : base(db, access)
        {
            _secrets = secrets;
            _registry = registry;
        }

        public bool CanAdminister() => Access.IsPlatformAdministrator();

        // ================================================================ providers and connections

        public IReadOnlyList<AiAdapterInfo> ListAdapters()
        {
            Access.RequirePlatformAdministrator("ListAiAdapters");
            var connections = Db.AiProviderConnections.AsNoTracking().ToList();
            return ((AiProviderKind[])Enum.GetValues(typeof(AiProviderKind))).Select(kind =>
            {
                var states = connections.Where(c => c.Kind == kind).Select(StateOf).ToList();
                return new AiAdapterInfo
                {
                    Kind = kind,
                    Supported = AiRules.SupportedCapabilities(kind),
                    AuthSchemes = AiRules.AllowedAuthSchemes(kind),
                    ConnectionCount = states.Count,
                    State = states.Count == 0 ? AiConnectionState.NotConfigured : states.OrderBy(Rank).First()
                };
            }).ToList();
        }

        private static int Rank(AiConnectionState state)
        {
            switch (state)
            {
                case AiConnectionState.Healthy: return 0;
                case AiConnectionState.Untested: return 1;
                case AiConnectionState.Unhealthy: return 2;
                case AiConnectionState.NotConfigured: return 3;
                default: return 4;
            }
        }

        public IReadOnlyList<AiConnectionSummary> ListConnections()
        {
            Access.RequirePlatformAdministrator("ListAiConnections");
            var connections = Db.AiProviderConnections.AsNoTracking().OrderBy(c => c.Name).ToList();
            var counts = Db.AiModelProfiles.AsNoTracking().GroupBy(p => p.ConnectionId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionary(g => g.Key, g => g.Count);
            return connections.Select(c => new AiConnectionSummary
            {
                Id = c.Id,
                Name = c.Name,
                Kind = c.Kind,
                Endpoint = AiRules.EffectiveEndpoint(c),
                State = StateOf(c),
                LastHealthUtc = c.LastHealthUtc,
                ProfileCount = counts.TryGetValue(c.Id, out var n) ? n : 0
            }).ToList();
        }

        public AiConnectionDetail GetConnection(Guid connectionId)
        {
            Access.RequirePlatformAdministrator("GetAiConnection");
            var c = FindConnection(connectionId, "GetAiConnection", tracking: false);
            var source = SecretSource(c);
            var setBy = c.SecretSetByUserId == null ? null : Db.Users.AsNoTracking().Where(u => u.Id == c.SecretSetByUserId).Select(u => u.DisplayName).FirstOrDefault();
            return new AiConnectionDetail
            {
                Id = c.Id,
                Name = c.Name,
                Kind = c.Kind,
                Endpoint = c.Endpoint,
                EffectiveEndpoint = AiRules.EffectiveEndpoint(c),
                AuthScheme = c.AuthScheme,
                ApiKeyHeaderName = c.ApiKeyHeaderName,
                Enabled = c.Enabled,
                State = StateOf(c),
                MissingConfiguration = AiRules.MissingConfiguration(c, source != Infrastructure.Secrets.SecretSource.None),
                SecretStatus = source == Infrastructure.Secrets.SecretSource.Environment ? "Environment variable"
                    : source == Infrastructure.Secrets.SecretSource.ProtectedFile ? "Set in this application (DPAPI-protected)" : "Not set",
                SecretFromEnvironment = source == Infrastructure.Secrets.SecretSource.Environment,
                SecretEnvironmentVariable = SecretReferences.EnvironmentVariableFor(c.SecretReference),
                SecretSetUtc = c.SecretSetUtc,
                SecretSetBy = setBy,
                LastHealthUtc = c.LastHealthUtc,
                LastHealthDetail = c.LastHealthDetail,
                AllowedAuthSchemes = AiRules.AllowedAuthSchemes(c.Kind),
                Supported = AiRules.SupportedCapabilities(c.Kind),
                Profiles = ProfileSummaries(Db.AiModelProfiles.AsNoTracking().Where(p => p.ConnectionId == connectionId).ToList(), new[] { c }),
                RowVersion = c.RowVersion
            };
        }

        public Guid CreateConnection(AiConnectionInput input)
        {
            Access.RequirePlatformAdministrator("CreateAiConnection");
            var entity = new AiProviderConnection { Id = Guid.NewGuid(), Kind = input?.Kind ?? 0 };
            ApplyConnection(entity, input, isNew: true);
            entity.SecretReference = AiProviderConnection.SecretReferenceFor(entity.Id);
            entity.CreatedUtc = DateTime.UtcNow;
            entity.CreatedByUserId = Access.CurrentUserId;
            return InTransaction(() =>
            {
                Db.AiProviderConnections.Add(entity);
                Db.SaveChanges();
                Audit(AuditActions.AiConnectionCreated, null, "AiConnection", entity.Id, Describe(entity));
                return entity.Id;
            }, "A provider connection with that name already exists.");
        }

        public void UpdateConnection(Guid connectionId, AiConnectionInput input, byte[] rowVersion)
        {
            Access.RequirePlatformAdministrator("UpdateAiConnection");
            var entity = FindConnection(connectionId, "UpdateAiConnection", tracking: true);
            Db.Entry(entity).Property(c => c.RowVersion).OriginalValue = rowVersion;
            var before = entity.Endpoint + "|" + entity.AuthScheme + "|" + entity.ApiKeyHeaderName;
            ApplyConnection(entity, input, isNew: false);
            if (before != entity.Endpoint + "|" + entity.AuthScheme + "|" + entity.ApiKeyHeaderName) ResetHealth(entity);
            entity.UpdatedUtc = DateTime.UtcNow;
            entity.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.AiConnectionUpdated, null, "AiConnection", entity.Id, Describe(entity));
            }, "A provider connection with that name already exists.");
        }

        private static void ApplyConnection(AiProviderConnection entity, AiConnectionInput input, bool isNew)
        {
            if (input == null) throw new ValidationFailedException("Enter the connection details.");
            var name = Validation.Clean(input.Name);
            var endpoint = Validation.Clean(input.Endpoint);
            var header = Validation.Clean(input.ApiKeyHeaderName);
            var kind = isNew ? input.Kind : entity.Kind;
            var v = new Validation()
                .Required(name, "Name", AiProviderConnection.NameMaxLength)
                .Check(Enum.IsDefined(typeof(AiProviderKind), kind), "Choose a provider type.")
                .Check(isNew || input.Kind == entity.Kind || input.Kind == 0, "The provider type of a connection cannot be changed; add a new connection.");
            if (Enum.IsDefined(typeof(AiProviderKind), kind))
            {
                v.Check(AiRules.AllowedAuthSchemes(kind).Contains(input.AuthScheme), "Choose an authentication scheme that " + kind + " supports.");
                if (!AiRules.UsesEndpoint(kind)) v.Check(string.IsNullOrEmpty(endpoint), "The offline fake provider has no endpoint.");
                if (!string.IsNullOrEmpty(endpoint))
                {
                    v.Check(endpoint.Length <= AiProviderConnection.EndpointMaxLength, "The endpoint is too long.");
                    var error = AiRules.CheckEndpoint(endpoint, input.AuthScheme);
                    if (error != null) v.Check(false, error);
                }
                else if (kind == AiProviderKind.Ollama)
                {
                    var error = AiRules.CheckEndpoint(AiRules.DefaultOllamaEndpoint, input.AuthScheme);
                    if (error != null) v.Check(false, error);
                }
                if (input.AuthScheme == AiAuthScheme.ApiKeyHeader) v.Check(AiRules.IsValidHeaderName(header), "Enter a valid header name for the API key (letters, digits and hyphens).");
            }
            v.ThrowIfInvalid();

            entity.Name = name;
            entity.Kind = kind;
            entity.Endpoint = string.IsNullOrEmpty(endpoint) ? null : endpoint;
            entity.AuthScheme = input.AuthScheme;
            entity.ApiKeyHeaderName = input.AuthScheme == AiAuthScheme.ApiKeyHeader ? header : null;
            entity.Enabled = input.Enabled;
        }

        private static string Describe(AiProviderConnection c) =>
            "Name=" + c.Name + "; Kind=" + c.Kind + "; Endpoint=" + (c.Endpoint ?? "(default)") + "; Auth=" + c.AuthScheme
            + (c.ApiKeyHeaderName == null ? "" : "; Header=" + c.ApiKeyHeaderName) + "; Enabled=" + c.Enabled;

        private static void ResetHealth(AiProviderConnection c)
        {
            c.LastHealthResult = null;
            c.LastHealthUtc = null;
            c.LastHealthDetail = null;
        }

        // ================================================================ secrets (write-only)

        /// <summary>Stores the credential in the secret store. The database records only who set it and when.</summary>
        public void SetSecret(Guid connectionId, string value)
        {
            Access.RequirePlatformAdministrator("SetAiSecret");
            var entity = FindConnection(connectionId, "SetAiSecret", tracking: true);
            if (!AiRules.NeedsSecret(entity.AuthScheme)) throw new ValidationFailedException("This connection's authentication scheme does not use a credential.");
            try
            {
                SecretReferences.CheckValue(value);
            }
            catch (ArgumentException)
            {
                throw new ValidationFailedException("Enter the credential on one line (at most " + SecretReferences.MaxValueLength + " characters).");
            }
            _secrets.Set(entity.SecretReference, value);
            entity.SecretSetUtc = DateTime.UtcNow;
            entity.SecretSetByUserId = Access.CurrentUserId;
            ResetHealth(entity);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.AiSecretSet, null, "AiConnection", entity.Id, "Reference=" + entity.SecretReference);
            });
        }

        public void ClearSecret(Guid connectionId)
        {
            Access.RequirePlatformAdministrator("ClearAiSecret");
            var entity = FindConnection(connectionId, "ClearAiSecret", tracking: true);
            _secrets.Remove(entity.SecretReference);
            entity.SecretSetUtc = null;
            entity.SecretSetByUserId = null;
            ResetHealth(entity);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.AiSecretCleared, null, "AiConnection", entity.Id, "Reference=" + entity.SecretReference);
            });
        }

        // ================================================================ health

        /// <summary>Contacts the provider (no tokens where the provider allows) and records the result. Never claims success without a reply.</summary>
        public async Task<AiHealthView> CheckHealthAsync(Guid connectionId, CancellationToken cancellationToken = default)
        {
            Access.RequirePlatformAdministrator("CheckAiHealth");
            var userId = Access.CurrentUserId;
            var entity = FindConnection(connectionId, "CheckAiHealth", tracking: true);
            var secret = ReadSecret(entity, out var secretError);
            var log = NewLog(userId, null, entity, null, null, AiOperation.HealthCheck, HealthCheckPurpose, AiDataClassifications.None);

            var missing = secretError ?? AiRules.MissingConfiguration(entity, secret != null || !AiRules.NeedsSecret(entity.AuthScheme));
            if (!entity.Enabled || missing != null)
            {
                Finish(log, AiExecutionStatus.Refused, "Refused", entity.Enabled ? missing : "The connection is disabled.");
                Db.AiExecutionLogs.Add(log);
                Db.SaveChanges();
                return new AiHealthView { State = entity.Enabled ? AiConnectionState.NotConfigured : AiConnectionState.Disabled, Detail = log.ErrorMessage };
            }

            Db.AiExecutionLogs.Add(log);
            Db.SaveChanges();
            var watch = Stopwatch.StartNew();
            ProviderHealth health;
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(HealthTimeoutSeconds)))
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token))
            {
                try
                {
                    health = await _registry.For(entity.Kind).CheckHealthAsync(SettingsFor(entity, secret, HealthTimeoutSeconds), linked.Token);
                    Finish(log, health.Healthy ? AiExecutionStatus.Succeeded : AiExecutionStatus.Failed,
                        health.Healthy ? null : "Unhealthy", health.Healthy ? null : SecretRedactor.Redact(health.Detail, secret));
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    health = new ProviderHealth(false, "No reply within " + HealthTimeoutSeconds + " seconds.");
                    Finish(log, AiExecutionStatus.TimedOut, "Timeout", health.Detail);
                }
                catch (AiProviderException ex)
                {
                    health = new ProviderHealth(false, ex.Category + ": " + SecretRedactor.Redact(ex.Message, secret));
                    Finish(log, AiExecutionStatus.Failed, ex.Category, health.Detail);
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    health = new ProviderHealth(false, "Unexpected error (" + ex.GetType().Name + ").");
                    Finish(log, AiExecutionStatus.Failed, "Error", health.Detail);
                }
            }
            log.DurationMs = (int)watch.ElapsedMilliseconds;

            entity.LastHealthResult = health.Healthy ? AiHealthResult.Healthy : AiHealthResult.Unhealthy;
            entity.LastHealthUtc = DateTime.UtcNow;
            entity.LastHealthDetail = Truncate(SecretRedactor.Redact(health.Detail, secret), AiProviderConnection.DetailMaxLength);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.AiConnectionHealthChecked, null, "AiConnection", entity.Id, "Result=" + entity.LastHealthResult + "; Log=" + log.Id);
            });
            return new AiHealthView
            {
                State = health.Healthy ? AiConnectionState.Healthy : AiConnectionState.Unhealthy,
                Detail = entity.LastHealthDetail,
                Models = health.Models.Take(200).Select(m => SecretRedactor.Redact(m, secret)).ToList()
            };
        }

        // ================================================================ model profiles

        public IReadOnlyList<AiProfileSummary> ListProfiles()
        {
            Access.RequirePlatformAdministrator("ListAiProfiles");
            return ProfileSummaries(Db.AiModelProfiles.AsNoTracking().ToList(), Db.AiProviderConnections.AsNoTracking().ToList());
        }

        private static IReadOnlyList<AiProfileSummary> ProfileSummaries(IEnumerable<AiModelProfile> profiles, IEnumerable<AiProviderConnection> connections)
        {
            var byId = connections.ToDictionary(c => c.Id);
            return profiles.Select(p => new AiProfileSummary
            {
                Id = p.Id,
                Name = p.Name,
                ConnectionId = p.ConnectionId,
                ConnectionName = byId.TryGetValue(p.ConnectionId, out var c) ? c.Name : "",
                Kind = c?.Kind ?? 0,
                Purpose = p.Purpose,
                ModelId = p.ModelId,
                Capabilities = p.Capabilities,
                AllowedClassifications = p.AllowedClassifications,
                Enabled = p.Enabled,
                IsDefault = p.IsDefault
            }).OrderBy(p => p.Name).ToList();
        }

        public AiProfileDetail GetProfile(Guid profileId)
        {
            Access.RequirePlatformAdministrator("GetAiProfile");
            var p = FindProfile(profileId, "GetAiProfile", tracking: false);
            var c = Db.AiProviderConnections.AsNoTracking().Single(x => x.Id == p.ConnectionId);
            return new AiProfileDetail
            {
                Id = p.Id,
                ConnectionId = c.Id,
                ConnectionName = c.Name,
                Kind = c.Kind,
                ConnectionState = StateOf(c),
                Supported = AiRules.SupportedCapabilities(c.Kind),
                RowVersion = p.RowVersion,
                Settings = new AiProfileInput
                {
                    Name = p.Name,
                    Purpose = p.Purpose,
                    ModelId = p.ModelId,
                    Capabilities = p.Capabilities,
                    MaxInputTokens = p.MaxInputTokens,
                    MaxOutputTokens = p.MaxOutputTokens,
                    TimeoutSeconds = p.TimeoutSeconds,
                    Temperature = p.Temperature,
                    AllowedClassifications = p.AllowedClassifications,
                    Enabled = p.Enabled,
                    IsDefault = p.IsDefault
                }
            };
        }

        public Guid CreateProfile(Guid connectionId, AiProfileInput input)
        {
            Access.RequirePlatformAdministrator("CreateAiProfile");
            var connection = FindConnection(connectionId, "CreateAiProfile", tracking: false);
            var entity = new AiModelProfile { Id = Guid.NewGuid(), ConnectionId = connection.Id, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId };
            ApplyProfile(entity, input, connection.Kind);
            return InTransaction(() =>
            {
                if (entity.IsDefault) ClearOtherDefaults(entity);
                Db.AiModelProfiles.Add(entity);
                Db.SaveChanges();
                Audit(AuditActions.AiProfileCreated, null, "AiProfile", entity.Id, Describe(entity));
                return entity.Id;
            }, "A model profile with that name already exists.");
        }

        public void UpdateProfile(Guid profileId, AiProfileInput input, byte[] rowVersion)
        {
            Access.RequirePlatformAdministrator("UpdateAiProfile");
            var entity = FindProfile(profileId, "UpdateAiProfile", tracking: true);
            Db.Entry(entity).Property(p => p.RowVersion).OriginalValue = rowVersion;
            var kind = Db.AiProviderConnections.AsNoTracking().Where(c => c.Id == entity.ConnectionId).Select(c => c.Kind).Single();
            ApplyProfile(entity, input, kind);
            entity.UpdatedUtc = DateTime.UtcNow;
            entity.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                if (entity.IsDefault) ClearOtherDefaults(entity);
                Db.SaveChanges();
                Audit(AuditActions.AiProfileUpdated, null, "AiProfile", entity.Id, Describe(entity));
            }, "A model profile with that name already exists.");
        }

        /// <summary>Saved first, so the filtered unique index never sees two defaults for one purpose.</summary>
        private void ClearOtherDefaults(AiModelProfile entity)
        {
            var others = Db.AiModelProfiles.Where(p => p.Purpose == entity.Purpose && p.IsDefault && p.Id != entity.Id).ToList();
            if (others.Count == 0) return;
            var wanted = entity.IsDefault;
            var tracked = Db.Entry(entity).State != EntityState.Detached;
            if (tracked) entity.IsDefault = false;
            foreach (var other in others)
            {
                other.IsDefault = false;
                other.UpdatedUtc = DateTime.UtcNow;
                other.UpdatedByUserId = Access.CurrentUserId;
                Audit(AuditActions.AiProfileUpdated, null, "AiProfile", other.Id, "IsDefault=False (replaced by " + entity.Id + ")");
            }
            Db.SaveChanges();
            entity.IsDefault = wanted;
        }

        private static void ApplyProfile(AiModelProfile entity, AiProfileInput input, AiProviderKind kind)
        {
            if (input == null) throw new ValidationFailedException("Enter the profile details.");
            var name = Validation.Clean(input.Name);
            var model = Validation.Clean(input.ModelId);
            var candidate = new AiModelProfile
            {
                Purpose = input.Purpose,
                Capabilities = input.Capabilities,
                MaxInputTokens = input.MaxInputTokens,
                MaxOutputTokens = input.MaxOutputTokens,
                TimeoutSeconds = input.TimeoutSeconds,
                Temperature = input.Temperature,
                AllowedClassifications = input.AllowedClassifications
            };
            var v = new Validation()
                .Required(name, "Name", AiModelProfile.NameMaxLength)
                .Required(model, "Model id", AiModelProfile.ModelIdMaxLength)
                .Check(model == null || !model.Any(ch => char.IsControl(ch) || char.IsWhiteSpace(ch)), "The model id must not contain spaces.")
                .Check(!input.IsDefault || input.Enabled, "A default profile must be enabled.");
            foreach (var error in AiRules.CheckProfile(candidate, kind)) v.Check(false, error);
            v.ThrowIfInvalid();

            entity.Name = name;
            entity.ModelId = model;
            entity.Purpose = input.Purpose;
            entity.Capabilities = input.Capabilities;
            entity.MaxInputTokens = input.MaxInputTokens;
            entity.MaxOutputTokens = input.MaxOutputTokens;
            entity.TimeoutSeconds = input.TimeoutSeconds;
            entity.Temperature = decimal.Round(input.Temperature, 2);
            entity.AllowedClassifications = input.AllowedClassifications;
            entity.Enabled = input.Enabled;
            entity.IsDefault = input.IsDefault;
        }

        private static string Describe(AiModelProfile p) =>
            "Name=" + p.Name + "; Purpose=" + p.Purpose + "; Model=" + p.ModelId + "; Capabilities=" + p.Capabilities
            + "; Classes=" + p.AllowedClassifications + "; MaxIn=" + p.MaxInputTokens + "; MaxOut=" + p.MaxOutputTokens
            + "; Timeout=" + p.TimeoutSeconds + "; Temperature=" + p.Temperature + "; Enabled=" + p.Enabled + "; Default=" + p.IsDefault;

        // ================================================================ administrator test

        /// <summary>
        /// Sends an administrator's prompt to a profile, always classified as synthetic test data. The prompt and reply
        /// are returned to the page and not stored. Failures are reported in the result, not thrown.
        /// </summary>
        public async Task<AiTestResult> TestProfileAsync(Guid profileId, string prompt, CancellationToken cancellationToken = default)
        {
            Access.RequirePlatformAdministrator("TestAiProfile");
            var profile = FindProfile(profileId, "TestAiProfile", tracking: false);
            prompt = (prompt ?? "").Trim();
            new Validation()
                .Check(prompt.Length > 0, "Enter a test prompt.")
                .Check(prompt.Length <= MaxTestPromptLength, "The test prompt must be at most " + MaxTestPromptLength + " characters.")
                .ThrowIfInvalid();

            var result = new AiTestResult();
            var watch = Stopwatch.StartNew();
            try
            {
                if (profile.Purpose == AiProfilePurpose.Embeddings)
                {
                    var embedded = await EmbedCoreAsync(new AiEmbeddingRequest
                    {
                        ProfileId = profileId, Purpose = AdminTestPurpose, Classification = AiDataClassifications.SyntheticTest, Inputs = new[] { prompt }
                    }, null, cancellationToken);
                    result.LogId = embedded.LogId;
                    result.ModelId = embedded.ModelId;
                    result.Status = AiExecutionStatus.Succeeded;
                    result.Text = embedded.Vectors.Count + " vector(s) of " + embedded.Vectors[0].Length + " dimensions; first values: "
                        + string.Join(", ", embedded.Vectors[0].Take(5).Select(x => x.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)));
                }
                else
                {
                    var reply = await CompleteCoreAsync(new AiChatRequest
                    {
                        ProfileId = profileId, Purpose = AdminTestPurpose, Classification = AiDataClassifications.SyntheticTest,
                        Messages = new List<AiMessage> { new AiMessage(AiMessageRole.User, prompt) }
                    }, null, cancellationToken);
                    result.LogId = reply.LogId;
                    result.ModelId = reply.ModelId;
                    result.Status = AiExecutionStatus.Succeeded;
                    result.Text = reply.Text;
                    result.InputTokens = reply.InputTokens;
                    result.OutputTokens = reply.OutputTokens;
                }
            }
            catch (AiGatewayFailure failure)
            {
                result.LogId = failure.LogId;
                result.Status = failure.Status;
                result.Message = failure.Message;
            }
            result.DurationMs = (int)watch.ElapsedMilliseconds;
            InTransaction(() => Audit(AuditActions.AiProfileTested, null, "AiProfile", profileId, "Status=" + result.Status + "; Log=" + result.LogId));
            return result;
        }

        public IReadOnlyList<AiExecutionLogView> ListLogs(int take = 200)
        {
            Access.RequirePlatformAdministrator("ListAiLogs");
            take = Math.Max(1, Math.Min(1000, take));
            var logs = Db.AiExecutionLogs.AsNoTracking().OrderByDescending(l => l.StartedUtc).Take(take).ToList();
            var connections = Db.AiProviderConnections.AsNoTracking().ToDictionary(c => c.Id, c => c.Name);
            var profiles = Db.AiModelProfiles.AsNoTracking().ToDictionary(p => p.Id, p => p.Name);
            var userIds = logs.Select(l => l.UserId).Where(u => u != null).Distinct().ToList();
            var users = Db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionary(u => u.Id, u => u.DisplayName);
            return logs.Select(l => new AiExecutionLogView
            {
                Id = l.Id,
                StartedUtc = l.StartedUtc,
                DurationMs = l.DurationMs,
                UserName = l.UserId != null && users.TryGetValue(l.UserId, out var u) ? u : "",
                ConnectionName = connections.TryGetValue(l.ConnectionId, out var c) ? c : "",
                ProfileName = l.ProfileId != null && profiles.TryGetValue(l.ProfileId.Value, out var p) ? p : "",
                ProviderKind = l.ProviderKind,
                ModelId = l.ModelId,
                Operation = l.Operation,
                Purpose = l.Purpose,
                Classification = l.Classification,
                Status = l.Status,
                EstimatedInputTokens = l.EstimatedInputTokens,
                InputTokens = l.InputTokens,
                OutputTokens = l.OutputTokens,
                FinishReason = l.FinishReason,
                ErrorCategory = l.ErrorCategory,
                ErrorMessage = l.ErrorMessage
            }).ToList();
        }

        // ================================================================ gateway entry points (internal: Phase 6 services call these)

        /// <summary>
        /// Chat completion through the gate. With an engagement, the caller must be able to view it; without one,
        /// only a platform administrator may call. Refusals and failures throw <see cref="AiGatewayFailure"/>.
        /// </summary>
        internal Task<AiChatResult> CompleteAsync(AiChatRequest request, CancellationToken cancellationToken = default)
        {
            var organisationId = Authorise(request?.EngagementId, "AiComplete");
            return CompleteCoreAsync(request, organisationId, cancellationToken);
        }

        internal Task<AiEmbeddingResult> EmbedAsync(AiEmbeddingRequest request, CancellationToken cancellationToken = default)
        {
            var organisationId = Authorise(request?.EngagementId, "AiEmbed");
            return EmbedCoreAsync(request, organisationId, cancellationToken);
        }

        private Guid? Authorise(Guid? engagementId, string operation)
        {
            if (engagementId == null)
            {
                Access.RequirePlatformAdministrator(operation);
                return null;
            }
            return Access.LoadEngagement(engagementId.Value, operation).Engagement.OrganisationId;
        }

        private async Task<AiChatResult> CompleteCoreAsync(AiChatRequest request, Guid? organisationId, CancellationToken cancellationToken)
        {
            var userId = Access.CurrentUserId;
            if (request == null || request.Messages == null || request.Messages.Count == 0) throw new ValidationFailedException("The request has no messages.");
            CheckPurpose(request.Purpose);
            JsonElement? schema = null;
            if (!string.IsNullOrWhiteSpace(request.JsonSchema))
            {
                try
                {
                    using (var doc = JsonDocument.Parse(request.JsonSchema)) schema = doc.RootElement.Clone();
                }
                catch (JsonException)
                {
                    throw new ValidationFailedException("The JSON schema is not valid JSON.");
                }
            }
            var (profile, connection) = ResolveProfile(request.ProfileId, AiProfilePurpose.Chat, "AiComplete");
            var required = request.RequiredCapabilities | (schema != null ? AiCapabilities.StructuredOutput : AiCapabilities.None);
            var characters = request.Messages.Sum(m => (long)m.Text.Length) + (request.JsonSchema?.Length ?? 0);
            var canonical = new StringBuilder().Append(profile.Id).Append('|').Append(profile.ModelId).Append('|').Append(request.JsonSchema ?? "");
            foreach (var m in request.Messages) canonical.Append('\n').Append(m.Role).Append(':').Append(m.Text);

            var log = NewLog(userId, organisationId, connection, profile, request.EngagementId, AiOperation.Chat, request.Purpose, request.Classification);
            log.InputCharacters = (int)Math.Min(int.MaxValue, characters);
            log.EstimatedInputTokens = AiRules.EstimateTokens(characters);
            log.RequestSha256 = Sha256(canonical.ToString());
            var secret = Gate(log, profile, connection, AiOperation.Chat, required, request.Classification);

            var messages = request.Messages.Select(m => new ChatMessage(
                m.Role == AiMessageRole.System ? ChatRole.System : m.Role == AiMessageRole.Assistant ? ChatRole.Assistant : ChatRole.User, m.Text)).ToList();
            var options = new ChatOptions
            {
                ModelId = profile.ModelId,
                MaxOutputTokens = profile.MaxOutputTokens,
                Temperature = (float)profile.Temperature
            };
            if (schema != null) options.ResponseFormat = ChatResponseFormat.ForJsonSchema(schema.Value, "response");

            var reply = await Call(log, profile, secret, cancellationToken, async token =>
            {
                using (var client = _registry.For(connection.Kind).CreateChatClient(SettingsFor(connection, secret, profile.TimeoutSeconds), profile.ModelId))
                {
                    var response = await client.GetResponseAsync(messages, options, token);
                    var text = response.Text ?? string.Empty;
                    if (schema != null && !IsJson(text)) throw new AiProviderException("BadResponse", "The provider did not return JSON for a structured-output request.");
                    log.InputTokens = ToInt(response.Usage?.InputTokenCount);
                    log.OutputTokens = ToInt(response.Usage?.OutputTokenCount);
                    log.FinishReason = Truncate(response.FinishReason?.Value, AiExecutionLog.FinishReasonMaxLength);
                    if (!string.IsNullOrEmpty(response.ModelId)) log.ModelId = Truncate(response.ModelId, AiModelProfile.ModelIdMaxLength);
                    log.ResponseSha256 = Sha256(text);
                    return text;
                }
            });

            return new AiChatResult
            {
                LogId = log.Id,
                Text = reply,
                ModelId = log.ModelId,
                ProviderKind = connection.Kind,
                FinishReason = log.FinishReason,
                InputTokens = log.InputTokens,
                OutputTokens = log.OutputTokens
            };
        }

        private async Task<AiEmbeddingResult> EmbedCoreAsync(AiEmbeddingRequest request, Guid? organisationId, CancellationToken cancellationToken)
        {
            var userId = Access.CurrentUserId;
            if (request == null || request.Inputs == null || request.Inputs.Count == 0 || request.Inputs.Any(i => i == null))
                throw new ValidationFailedException("The request has no inputs.");
            CheckPurpose(request.Purpose);
            var (profile, connection) = ResolveProfile(request.ProfileId, AiProfilePurpose.Embeddings, "AiEmbed");
            var characters = request.Inputs.Sum(i => (long)i.Length);
            var log = NewLog(userId, organisationId, connection, profile, request.EngagementId, AiOperation.Embeddings, request.Purpose, request.Classification);
            log.InputCharacters = (int)Math.Min(int.MaxValue, characters);
            log.EstimatedInputTokens = AiRules.EstimateTokens(characters);
            log.RequestSha256 = Sha256(profile.Id + "|" + profile.ModelId + "|" + string.Join("\n", request.Inputs));
            var secret = Gate(log, profile, connection, AiOperation.Embeddings, AiCapabilities.None, request.Classification);

            var vectors = await Call(log, profile, secret, cancellationToken, async token =>
            {
                using (var generator = _registry.For(connection.Kind).CreateEmbeddingGenerator(SettingsFor(connection, secret, profile.TimeoutSeconds), profile.ModelId))
                {
                    var generated = await generator.GenerateAsync(request.Inputs, null, token);
                    var list = generated.Select(e => e.Vector.ToArray()).ToList();
                    if (list.Count != request.Inputs.Count || list.Any(v => v.Length == 0))
                        throw new AiProviderException("BadResponse", "The provider returned the wrong number of embeddings.");
                    log.InputTokens = ToInt(generated.Usage?.InputTokenCount);
                    log.ResponseSha256 = Sha256(string.Join(";", list.Select(v => v.Length + ":" + v[0].ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
                    return (IReadOnlyList<float[]>)list;
                }
            });
            return new AiEmbeddingResult { LogId = log.Id, Vectors = vectors, ModelId = log.ModelId, ProviderKind = connection.Kind };
        }

        /// <summary>Applies the gate. On refusal the log row is written as Refused and the call never happens.</summary>
        private string Gate(AiExecutionLog log, AiModelProfile profile, AiProviderConnection connection, AiOperation operation,
            AiCapabilities required, AiDataClassifications classification)
        {
            var secret = ReadSecret(connection, out var secretError);
            var refusal = secretError ?? AiRules.CheckRequest(profile, connection, secret != null || !AiRules.NeedsSecret(connection.AuthScheme),
                operation, required, classification, log.EstimatedInputTokens);
            if (refusal != null)
            {
                Finish(log, AiExecutionStatus.Refused, "Refused", refusal);
                Db.AiExecutionLogs.Add(log);
                Db.SaveChanges();
                throw new AiGatewayFailure(log.Id, AiExecutionStatus.Refused, "Refused: " + refusal);
            }
            Db.AiExecutionLogs.Add(log);
            Db.SaveChanges(); // Started: a crash during the call still leaves a trace
            return secret;
        }

        private async Task<T> Call<T>(AiExecutionLog log, AiModelProfile profile, string secret, CancellationToken cancellationToken, Func<CancellationToken, Task<T>> call)
        {
            var watch = Stopwatch.StartNew();
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(profile.TimeoutSeconds)))
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token))
            {
                try
                {
                    var result = await call(linked.Token);
                    log.DurationMs = (int)watch.ElapsedMilliseconds;
                    Finish(log, AiExecutionStatus.Succeeded, null, null);
                    Db.SaveChanges();
                    return result;
                }
                catch (Exception ex)
                {
                    log.DurationMs = (int)watch.ElapsedMilliseconds;
                    AiExecutionStatus status;
                    string category, message;
                    if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested)
                    {
                        status = AiExecutionStatus.Cancelled; category = "Cancelled"; message = "The caller cancelled the request.";
                    }
                    else if (ex is OperationCanceledException || (ex as AiProviderException)?.Category == "Timeout")
                    {
                        status = AiExecutionStatus.TimedOut; category = "Timeout"; message = "No reply within " + profile.TimeoutSeconds + " seconds.";
                    }
                    else if (ex is AiProviderException provider)
                    {
                        status = AiExecutionStatus.Failed; category = provider.Category; message = provider.Message;
                    }
                    else
                    {
                        // Unknown exception text may carry provider bodies; keep the type only.
                        status = AiExecutionStatus.Failed; category = "Error"; message = "Unexpected error (" + ex.GetType().Name + ").";
                    }
                    Finish(log, status, category, SecretRedactor.Redact(message, secret));
                    log.ResponseSha256 = null;
                    Db.SaveChanges();
                    if (status == AiExecutionStatus.Cancelled) throw;
                    throw new AiGatewayFailure(log.Id, status, "The AI provider call " + (status == AiExecutionStatus.TimedOut ? "timed out" : "failed")
                        + " (" + category + "): " + log.ErrorMessage);
                }
            }
        }

        // ================================================================ helpers

        private (AiModelProfile, AiProviderConnection) ResolveProfile(Guid? profileId, AiProfilePurpose purpose, string operation)
        {
            AiModelProfile profile;
            if (profileId != null)
            {
                profile = FindProfile(profileId.Value, operation, tracking: false);
            }
            else
            {
                profile = Db.AiModelProfiles.AsNoTracking().SingleOrDefault(p => p.Purpose == purpose && p.IsDefault);
                if (profile == null) throw new ValidationFailedException("No default " + purpose + " model profile is configured.");
            }
            var connection = Db.AiProviderConnections.AsNoTracking().Single(c => c.Id == profile.ConnectionId);
            return (profile, connection);
        }

        private static void CheckPurpose(string purpose)
        {
            if (purpose == null || !PurposeCode.IsMatch(purpose)) throw new ValidationFailedException("The request must name its purpose with a short code.");
        }

        private AiProviderConnection FindConnection(Guid id, string operation, bool tracking)
        {
            var query = tracking ? Db.AiProviderConnections : Db.AiProviderConnections.AsNoTracking();
            return query.SingleOrDefault(c => c.Id == id) ?? throw Access.Deny(null, "AiConnection", id, operation + ": not found");
        }

        private AiModelProfile FindProfile(Guid id, string operation, bool tracking)
        {
            var query = tracking ? Db.AiModelProfiles : Db.AiModelProfiles.AsNoTracking();
            return query.SingleOrDefault(p => p.Id == id) ?? throw Access.Deny(null, "AiProfile", id, operation + ": not found");
        }

        private Infrastructure.Secrets.SecretSource SecretSource(AiProviderConnection c) => _secrets.SourceOf(c.SecretReference);

        private AiConnectionState StateOf(AiProviderConnection c) =>
            AiRules.StateOf(c, !AiRules.NeedsSecret(c.AuthScheme) || SecretSource(c) != Infrastructure.Secrets.SecretSource.None);

        /// <summary>The secret, or null. An unreadable secret (for example, protected by another Windows account) is reported, never thrown.</summary>
        private string ReadSecret(AiProviderConnection c, out string error)
        {
            error = null;
            if (!AiRules.NeedsSecret(c.AuthScheme)) return null;
            try
            {
                return _secrets.Get(c.SecretReference);
            }
            catch (CryptographicException)
            {
                error = "The stored credential cannot be decrypted by this server account; set it again.";
                return null;
            }
        }

        private static AiProviderSettings SettingsFor(AiProviderConnection c, string secret, int timeoutSeconds) => new AiProviderSettings
        {
            Kind = c.Kind,
            Endpoint = string.IsNullOrEmpty(c.Endpoint) ? null : new Uri(c.Endpoint),
            AuthScheme = c.AuthScheme,
            ApiKeyHeaderName = c.ApiKeyHeaderName,
            Secret = secret,
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        private static AiExecutionLog NewLog(string userId, Guid? organisationId, AiProviderConnection connection, AiModelProfile profile,
            Guid? engagementId, AiOperation operation, string purpose, AiDataClassifications classification) => new AiExecutionLog
        {
            Id = Guid.NewGuid(),
            StartedUtc = DateTime.UtcNow,
            UserId = userId,
            OrganisationId = organisationId,
            EngagementId = engagementId,
            ConnectionId = connection.Id,
            ProfileId = profile?.Id,
            ProviderKind = connection.Kind,
            ModelId = profile?.ModelId,
            Operation = operation,
            Purpose = purpose,
            Classification = classification,
            Status = AiExecutionStatus.Started
        };

        private static void Finish(AiExecutionLog log, AiExecutionStatus status, string category, string message)
        {
            log.Status = status;
            log.CompletedUtc = DateTime.UtcNow;
            log.ErrorCategory = Truncate(category, AiExecutionLog.ErrorCategoryMaxLength);
            log.ErrorMessage = Truncate(message, AiExecutionLog.ErrorMessageMaxLength);
        }

        private static bool IsJson(string text)
        {
            try
            {
                using (JsonDocument.Parse(text)) return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static int? ToInt(long? value) => value == null ? (int?)null : (int)Math.Min(int.MaxValue, Math.Max(0, value.Value));

        private static string Truncate(string value, int max) => value == null ? null : value.Length <= max ? value : value.Substring(0, max);

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
            }
        }
    }

    /// <summary>A gateway call was refused or failed. The message is safe to show; details are in the execution log.</summary>
    public sealed class AiGatewayFailure : Exception
    {
        public AiGatewayFailure(Guid logId, AiExecutionStatus status, string message) : base(message)
        {
            LogId = logId;
            Status = status;
        }

        public Guid LogId { get; }
        public AiExecutionStatus Status { get; }
    }
}
