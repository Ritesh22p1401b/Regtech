# Phase 5 design: provider-neutral AI gateway

Date: 2026-11-29. Status: implemented; verified results in `PHASE5_REPORT.md`.

## Compatibility check (done first)

Re-checked against the nuget.org API on 2026-11-29:

| Package | Latest stable | Target used here |
|---|---|---|
| Google.GenAI (official Gemini SDK) | 2.2.0 | netstandard2.0 (also ships net8.0) |
| Microsoft.Extensions.AI.Abstractions | 11.0.1 | net462 |

The Phase 1 spike (ADR-0002) already loaded `Google.GenAI` inside the IIS Express net472 host, with manual binding redirects. The SDK has the hooks this phase needs:
- `ClientOptions.HttpClientFactory`, so mock tests can drive the real adapter;
- `AsIChatClient` and `AsIEmbeddingGenerator`;
- `Models.ListAsync`, a health check that uses no tokens.

**Decision: the gateway stays in process (ADR-0002 Option A).** The separate internal AI API service (Option B) is not needed.
- Web Forms code never references SDK or `Microsoft.Extensions.AI` types; it calls application services only.
- All adapters sit behind application-owned interfaces. Option B can therefore be added later as one more adapter, without changing callers.
- The OpenAI-compatible, Ollama and custom adapters use plain `HttpClient` and `System.Text.Json`. No extra vendor SDKs are added to the web host's dependency graph, so no further binding redirects are needed.

## Decisions

| # | Decision |
|---|---|
| G1 | **Layers.** Domain (`Regtech.Domain.Ai`) holds enums, entities and pure rules (capabilities, endpoint rules, classification gate, token estimate). `Regtech.AI` holds the adapters (`IAiProviderAdapter`) and the registry. Infrastructure holds the secret stores and the `ai` schema. Application (`AiGatewayService`) holds administration, authorisation, gating, timeouts and execution logs. |
| G2 | **Providers are platform-wide**, administered by platform administrators (like the library, R1). Organisations cannot add providers. Per-organisation opt-in is a later decision. |
| G3 | **Adapters:** `Fake` (offline, deterministic), `Gemini` (official SDK, Gemini API with an API key), `OpenAiCompatible` (`/chat/completions`, `/embeddings`, `/models`), `Ollama` (its OpenAI-compatible `/v1` API, health from `/api/version` and `/api/tags`) and `CustomHttps` (the ReguAudit custom-model contract v1, `docs/CUSTOM_LLM_CONTRACT.md`). Vertex AI / Enterprise mode is not offered. |
| G4 | **Capabilities differ by adapter, and the code never assumes they are the same.** The adapter declares what it supports; the profile enables a subset; a request states what it needs. The gateway refuses (and logs) a request that needs anything the profile lacks. Supported sets are in the table below. |
| G5 | **Secrets** live only in an `ISecretStore`, never in Git, SQL tables, logs or the UI. The database holds a *reference name* only (`ai-<connection id>`). <br>• Production order: an environment variable `REGUAUDIT_SECRET_<REF>` (read-only) wins; otherwise a DPAPI-protected file (`CurrentUser` scope plus per-reference entropy) under `%LOCALAPPDATA%\ReguAudit\secrets`. The site refuses to start if that folder is inside the web root. <br>• The UI is write-only: it shows "Configured" or "Not set", plus who set it and when. <br>• Provider error text is redacted for the secret value before it is stored or logged. <br>• Azure Key Vault comes in Phase 11, behind the same interface. |
| G6 | **Connection state** is derived. **Disabled**; **Not configured** (missing endpoint, or no secret when the auth scheme needs one); **Untested**; **Healthy**; **Unhealthy** (with a sanitised reason). A new Custom LLM connection stays *Not configured* until an endpoint and credential are supplied. |
| G7 | **Endpoints:** HTTPS only; plain HTTP only to loopback (local Ollama or a dev model server). No user-info in the URL, no query string or fragment. Gemini uses the SDK default endpoint unless an HTTPS base URL is given. |
| G8 | **Auth schemes:** `None` (loopback only), `ApiKey` (Gemini), `Bearer`, `ApiKeyHeader` (header name configurable). Client-certificate (mTLS) auth is listed as a later option for the custom model. |
| G9 | **Model profiles:** name, purpose (Chat or Embeddings), connection, provider model id (typed by the administrator; nothing is guessed), enabled capabilities, max input tokens, max output tokens, timeout (5–600 s), temperature (0–2, default 0), allowed data classifications, enabled, default for its purpose (at most one, enforced by a filtered unique index). |
| G10 | **Data classification gate.** Classes are Public, Synthetic test data, Internal, Confidential, Restricted. Every request must state one, and the profile must allow it. New profiles allow only Public and Synthetic. Raising that is an explicit administrator decision, which the audit trail records. The Gemini page warns that the API's data-use terms depend on the billing tier and must be checked before any real data is allowed. |
| G11 | **Token limits:** the input estimate is deterministic, `ceil(characters / 3)`, conservative for English. A request over the profile's limit is refused before any call. `MaxOutputTokens` is passed to the provider. Provider-reported usage is recorded when the provider reports it. |
| G12 | **Timeouts:** the profile timeout is enforced with a linked cancellation token, and the HTTP client has a backstop timeout. A timeout is logged as *TimedOut*. |
| G13 | **Execution logs** (`ai.ExecutionLogs`): one row per chat, embedding or health call, including refusals. Each row records: <br>• when, who, organisation and engagement (when given), profile, connection, provider, model and purpose code; <br>• classification and status; <br>• input characters, estimated tokens and reported tokens; <br>• finish reason, duration, and SHA-256 hashes of the request and response; <br>• a sanitised error category and message. <br>**No prompt or response text is stored.** The row is written before the call and completed afterwards, so a crash leaves a trace. Administrative changes also go to the hash-chained audit trail. |
| G14 | **Who can call the gateway in Phase 5.** Only platform administrators, through the profile test page, which forces the Synthetic test data class and shows a "no real data" warning. The general `CompleteAsync`/`EmbedAsync` entry points are `internal` and are used by tests now and by permission-checked application services in Phase 6. No page can send arbitrary data to a provider. |
| G15 | **Async:** gateway calls are `async`. Pages use `Async="true"` and `RegisterAsyncTask`, so IIS threads are not blocked. EF6 work stays synchronous, on one context per request. Long or batch AI work will move to Hangfire (ADR-0004) when it appears. |
| G16 | **No live call is assumed.** The Gemini, OpenAI-compatible, Ollama and Custom adapters are proven by mock HTTP tests. A live Gemini test runs only when a key has been configured. No key is configured on this machine, and none is claimed. |

### Adapter capabilities (G4)

| Adapter | Chat | Streaming | Structured output | Tool calling | Embeddings | Image input | File input |
|---|---|---|---|---|---|---|---|
| Fake | ✓ | ✓ | ✓ | | ✓ (deterministic) | | |
| Gemini (SDK) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| OpenAI-compatible | ✓ | | ✓ | | ✓ | | |
| Ollama | ✓ | | ✓ | | ✓ | | |
| Custom HTTPS (contract v1) | ✓ | | ✓ | | ✓ | | |

A blank cell means the adapter does not implement that capability yet, and the gateway refuses requests that need it. For Gemini, the profile must also enable a capability before it can be used; whether a particular Gemini model supports it is the administrator's call (check the model card).

## Permissions

| Action | Who |
|---|---|
| View providers, profiles and logs; add or edit connections and profiles; set or clear secrets; run health checks and test prompts | Platform administrator |
| Anyone else | 404, plus an `AccessDenied` audit event |

## Model (`ai` schema)

- `ai.ProviderConnections`: Name (unique), Kind, Endpoint, AuthScheme, ApiKeyHeaderName, SecretReference (unique), Enabled, SecretSetAt/By, LastHealthState/At/Detail, created/updated, RowVersion.
- `ai.ModelProfiles`: Name (unique), ConnectionId (FK), Purpose, ModelId, Capabilities, MaxInputTokens, MaxOutputTokens, TimeoutSeconds, Temperature, AllowedClassifications, Enabled, IsDefault (filtered unique per purpose), created/updated, RowVersion.
- `ai.ExecutionLogs`: see G13. FKs to connection and profile (the profile is optional for health checks).
- CHECK constraints cover the enum ranges, the limits (input and output tokens > 0, timeout 5–600, temperature 0–2) and the log status.
