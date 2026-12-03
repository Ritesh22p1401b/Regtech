# Phase 5 report: provider-neutral AI gateway

Date: 2026-11-29. Design, compatibility check and decisions G1–G16 are in `PHASE5_DESIGN.md`. The custom-model wire contract is in `CUSTOM_LLM_CONTRACT.md`.

## 1. What was built

- **Compatibility check first.** Google.GenAI 2.2.0 and Microsoft.Extensions.AI 11.0.1 are still the latest stable versions, and both target net472-compatible frameworks.
  - The gateway therefore stays **in process** (ADR-0002 Option A). No separate AI service was needed, and no further vendor SDKs were added.
  - The full build produced no new binding-redirect warnings (MSB3247).
  - The Gemini SDK is confirmed to run inside IIS Express (see §3).
- **Adapters** (`src/Regtech.AI/Providers`), all behind `IAiProviderAdapter` and returning `Microsoft.Extensions.AI` chat clients and embedding generators:
  - **Gemini:** the official Google.GenAI SDK, with an API key only. Arguments are explicit, so the SDK cannot pick up stray environment variables, and Vertex AI is never used by accident. Health check: model list.
  - **Custom HTTPS LLM:** the ReguAudit contract v1, with a bearer token or a named API-key header. Health check: `v1/health`, which must declare contract version 1. The connection shows **Not configured** until an endpoint and credential are supplied.
  - **OpenAI-compatible:** `/chat/completions`, `/embeddings` and `/models`.
  - **Ollama:** its OpenAI-compatible `/v1` API, with health from `/api/version` and `/api/tags`. The default endpoint is localhost; a remote Ollama must use HTTPS with a bearer token.
  - **Fake:** offline and deterministic. Chat, JSON mode and hash-based unit-vector embeddings.
  - The JSON adapters use plain `HttpClient`. They do not follow redirects, and they never put response bodies into error text.
- **Capabilities are per adapter, per profile and per request** (G4). A request that needs a capability that is not both implemented and enabled is refused and logged. The JSON adapters refuse streaming, tools and images outright.
- **Model profiles:**
  - Each has a purpose (Chat or Embeddings) and a provider model id typed by the administrator.
  - Capabilities, input and output token limits, timeout (5–600 s) and temperature are configurable.
  - Allowed data classifications: new profiles get only Public and Synthetic test data.
  - Enabled flag, and at most one **default** per purpose, enforced by a filtered unique index. Changing the default profile switches provider without any change to the caller (tested: custom LLM to Gemini).
- **The gateway** (`AiGatewayService`):
  - **Classification gate:** each request states exactly one class, and the profile must allow it.
  - **Capability and purpose gates**, plus a **deterministic input-token estimate** of ⌈characters / 3⌉ checked against the limit.
  - **Timeout:** linked cancellation, plus an HTTP backstop.
  - **Structured output** is validated as JSON.
  - **Execution log:** a row is written before the call, then completed. It holds user, organisation, engagement, profile, connection, provider, model, purpose and classification; status (Succeeded, Failed, Refused, TimedOut or Cancelled); character and token counts; finish reason; duration; request and response SHA-256; and a sanitised error. **Prompt and reply text are never stored.**
  - The entry points `CompleteAsync` and `EmbedAsync` are `internal` for Phase 6 services. With an engagement, the caller must be able to view it. Without one, only a platform administrator may call.
- **Secrets** (G5):
  - `ISecretStore` comes in two parts:
    - `DpapiFileSecretStore`: `CurrentUser` scope, with entropy bound to the reference, so a copied file does not decrypt. Default folder `%LOCALAPPDATA%\ReguAudit\secrets`; the site refuses to start if the folder is inside the web root.
    - `EnvironmentOverrideSecretStore`: `REGUAUDIT_SECRET_<REF>` takes precedence.
  - The database stores only the reference name and who set the secret and when.
  - The UI is write-only. Values are refused if they contain line breaks or other control characters, which guards against header injection.
  - Error text is redacted (the secret value, `key=` query values and bearer tokens) before it is stored.
- **Health checks** contact the provider only when the connection is fully configured. Each result is stored on the connection, written to the execution log and audited. A connection that is not configured or is disabled is recorded as Refused, and nothing is contacted.
- **Admin UI** (platform administrators; everyone else gets a 404):
  - `/Admin/Ai/`: adapters with implemented capabilities and state, connections, profiles, add connection.
  - `/Admin/Ai/Connection?id=`: settings, write-only credential, health check with the reported models, profiles. Gemini data-terms note, custom contract note.
  - `/Admin/Ai/Profile?id=`: settings, capability and classification check boxes, and a **synthetic-only test prompt**. The reply is shown as a draft and is not stored.
  - `/Admin/Ai/Logs`: the latest 200 execution-log rows.
  - An "AI providers" link in both master pages.
- **Audit events:** `AiConnectionCreated`, `AiConnectionUpdated`, `AiSecretSet`, `AiSecretCleared`, `AiConnectionHealthChecked`, `AiProfileCreated`, `AiProfileUpdated` (with the classes, so raising them is recorded) and `AiProfileTested`. Denials are recorded as `AccessDenied`.
- **Web Forms fix found during testing:** on `Async="true"` pages, an access denial rendered a 500 error ("RegisterForEventValidation can only be called during Render()") instead of the 404. `ReguAuditPage` now skips rendering once the 404 has been written. All page types were re-checked (§3).

## 2. Schema changes (migration `202611290554085_Phase5_AiGateway`)

New schema `ai`. No existing table was altered.

| Table | Purpose | Key constraints |
|---|---|---|
| `ai.ProviderConnections` | Provider endpoint, auth scheme, secret **reference**, health | Unique name; unique secret reference; enum checks; "named-header scheme ⇔ header name" check |
| `ai.ModelProfiles` | Model profile | Unique name; FK to connection; `UX_ModelProfiles_DefaultPerPurpose` (filtered unique); value, limit and "default must be enabled" checks |
| `ai.ExecutionLogs` | One row per call, health check or refusal | FKs to connection, profile, organisation and engagement; value checks; SHA-256 format checks |

No cascades. **Reversal:** `Down()` drops the checks, filtered index, FKs and the three tables. A rollback deletes provider configuration and logs, but not the secret files, so it needs explicit approval. Preview it with the command in `PHASE3_REPORT.md`, using `--target 202611290412361_Phase4_EvidenceWorkspace`. The forward script was previewed before applying: it contained only `CREATE`/`ALTER` statements on `ai`, with no drops or deletes and nothing on other schemas. Reversibility is proven by the migration test on a temporary database.

## 3. Verified results (2026-11-29)

| Check | Result |
|---|---|
| `MSBuild Regtech.slnx -restore /p:Configuration=Debug` | Success, 0 errors, 0 warnings; no MSB3247 binding-redirect suggestions |
| `dotnet test tests\Regtech.Tests` | **284 passed, 0 failed** (193 before this phase + 91 new) |
| Rules | Endpoint rules (13 cases), header names, per-adapter capabilities, connection states, token estimate, gate refusals (classification, capability, limit, purpose, disabled, unconfigured), profile validation, redaction |
| Adapters (mock HTTP, no network) | OpenAI-compatible chat, JSON schema, embeddings ordered by index, health, named-header auth; HTTP 401 reports status and code without the body or key; malformed replies; streaming, tools and images refused with no request sent; Ollama paths without auth, remote HTTP or unauthenticated refused; custom contract v1 chat, embeddings, health, wrong contract version and "degraded" are Unhealthy, missing endpoint or credential gives Configuration; **Gemini through the official SDK**: `models/{id}:generateContent` on `generativelanguage.googleapis.com` with the key in `x-goog-api-key` (not in the URL), system instruction and `maxOutputTokens` mapped, usage read back, model list for health; fake adapter deterministic |
| Secrets | DPAPI round trip, no plaintext on disk, a file copied to another reference fails to decrypt, 7 bad references and 3 bad values refused, environment override is read-only, web-root folder refused |
| Gateway (SQL Server) | Custom LLM Not configured until endpoint and credential, then Untested, then Healthy; Unhealthy recorded; key found in **0 rows** across all `ai` tables and the audit trail; prompt and reply text in 0 rows; Internal, Confidential and Restricted refused before any call, and allowed only after an audited profile change; timeout at 5 s; provider 503 logged as `Http503`; default switch Custom → Gemini with the same request; embeddings gated; test prompt forced to Synthetic; connection validation (8 invalid inputs, duplicate name, kind change, stale row version); cleared credential stops calls; org admin, partner, manager and client each get 11 denials with 11 `AccessDenied` events; engagement-scoped calls allowed for the team and denied for a non-team auditor, another tenant's partner and admin, and the platform administrator |
| Mutation checks | Removing the classification gate made 6 tests fail. Removing the platform-admin check on `SetSecret` made 1 fail. Disabling secret-value redaction made 1 (unit) test fail: the gateway tests cannot see it, because adapters already keep provider bodies out of error text, so redaction is a second layer. All three were restored byte-for-byte |
| Migration | Applied to dev `ReguAudit` after the preview; the three `ai` tables are present |
| IIS Express end to end (HTTPS, scripted, no external network) | **36/36** on the final run. Checks: admin nav and page; 5 adapters; fake connection health Healthy with model listed; profile created with Public and Synthetic only and only implemented capabilities offered; **test prompt answered** by the fake model and shown as a draft; markup rejected; custom LLM Not configured (no endpoint, then no credential); remote http refused; credential set and never echoed, box empty afterwards; health check against loopback with nothing listening is **Unhealthy (Network)**, not invented; **Gemini SDK ran inside IIS** against a loopback endpoint and reported Unhealthy with no `FileLoadException`; Ollama defaults to localhost and is Unhealthy (not installed); log page shows calls, checks and failures but neither the prompt nor the key; DPAPI file outside the site without plaintext; no `*.secret` under the repo; key in 0 database rows; org admin has no link and gets 404 on all 4 pages; anonymous user redirected; unknown and malformed ids give 404 |
| E2E iterations (reported as they happened) | Run 1: 29/36. The 5 failures from the async-page 404 bug were fixed in code. The other 2 were script mistakes: checkbox attribute order, and the purpose code shown raw. One real label inconsistency ("Not Configured") was fixed in `Display`. Run 2: 34/36; both failures were script assumptions about an empty database. Run 3: 36/36 |
| Regression after the base-page change | Home, Platform administration and My evidence requests render fully (200). Unknown ids on Evidence, Engagement, Library and AI pages give the clean 404 |
| Dev audit chain | 413 events, intact |

**Not verified, because nothing is configured:** no call has been made to the real Gemini API, an OpenAI-compatible service, Ollama or a custom model. No Gemini key exists on this machine (decision D6), Ollama is not installed (D7), and no custom endpoint exists (D8). The Gemini adapter's request shape is verified against a mock of the SDK's HTTP traffic, not against Google.

Development data added (synthetic): AI connections from the three E2E runs. Per run:
- one offline fake connection, with a profile and a test call;
- a custom LLM and a Gemini connection, each pointing at `https://localhost:1/` with a synthetic credential;
- a local Ollama connection.

The synthetic credentials are DPAPI files in `%LOCALAPPDATA%\ReguAudit\secrets`. Nothing was deleted.

## 4. Deviations and known limitations

- **No live provider test** (see above). To run one: add a Gemini connection, set a key on its page (or set `REGUAUDIT_SECRET_AI_<ID>`), run the health check, add a profile with a model id from the reported list, and send a synthetic test prompt. Use a paid-tier key before allowing any real data (check Google's current terms).
- The OpenAI-compatible, Ollama and custom adapters implement text chat, JSON output and embeddings only. Tools, streaming and images are refused. Gemini embeddings go through the SDK bridge but are not covered by a mock test, and the SDK's streaming, tool and file features are allowed by capability but not yet exercised.
- **DPAPI `CurrentUser` scope:** under IIS, the app pool must load its user profile, and a secret set under one Windows account cannot be read by another (the UI reports this). Azure Key Vault and managed identity come in Phase 11.
- The token estimate is a conservative heuristic, not the provider's tokenizer. The provider's reported counts are logged when available.
- Execution logs are ordinary table rows, not part of the hash chain, because of their volume. Administrative changes are hash-chained.
- No rate limiting or cost budgets yet. No retry or backoff: a failed call is reported as failed.
- Providers are platform-wide (G2). Per-organisation opt-in to a provider is a later decision.
- Client-certificate (mTLS) authentication for the custom model is not implemented.
- The Gemini SDK's own retry options are left at their defaults.
- The admin test prompt runs on the request thread (async). Batch AI work will use Hangfire (ADR-0004) once it exists.
