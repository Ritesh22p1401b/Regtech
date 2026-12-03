# Security Assessment

Status: Phase 0 draft, awaiting approval. Date: 2026-11-28. Nothing in the application has been changed.

## 7. Security & data-flow threat assessment (STRIDE summary)

| Asset / flow | Threat | Mitigation planned |
|---|---|---|
| Web Forms pages | CSRF on postbacks; ViewState tampering | ViewState MAC (default on), `ViewStateUserKey` bound to session/user, antiforgery on any AJAX/handler endpoints |
| Tenant data | Cross-tenant read via a guessed ID (IDOR) | Every query is scoped by `OrganisationId` in the application layer; SQL Server RLS as defence in depth; automated cross-tenant tests (Phase 2 gate) |
| Evidence uploads | Malicious file, polyglot, zip bomb, path traversal, script execution | Signature sniffing, size/page/row limits, random storage keys, store **outside webroot**, no ZIP in MVP, AV scan hook (Defender `MpCmdRun` locally), download via an authorised handler with `Content-Disposition: attachment` |
| Uploaded document → LLM | **Prompt injection** in PDFs/spreadsheets | Treat content as data (delimited); tools read-only by default; write tools create drafts only; no SQL/filesystem/HTTP tools; output validated against schema |
| AI provider egress | Confidential bank data sent to a public API | Classification gate per model profile; redaction; synthetic data only in dev; Gemini free tier may use data for training, so **do not use the free tier for real data** (check Google's current terms) |
| Ollama/Colab | Unauthenticated port 11434 exposed | Local only, or behind an authenticated TLS gateway; Colab marked dev-only |
| Secrets | Keys in Git/logs/UI | Secret references; masked UI ("Configured"); log scrubbing; `.gitignore` for secret include files |
| Audit trail | Repudiation / tampering | Append-only `AuditEvents` with hash chaining; no UPDATE/DELETE grants for the app login |
| SQL | Injection | EF6/parameterised queries only; no dynamic SQL from LLM output |
| Identity | Weak auth | OWIN cookie auth + ASP.NET Identity 2 (with TOTP MFA) **or** Entra ID via OIDC (decision D3) |
| Background jobs | Hangfire dashboard exposure | Dashboard restricted to the Platform Admin role, or disabled |

---


## Web Forms–specific controls (Phases 1–4)

- **Session/auth cookies:** `httpOnlyCookies`, `requireSSL`, `SameSite=Lax`; short sliding expiry; regenerate the session after login (session fixation).
- **Request limits:** `maxRequestLength` / `maxAllowedContentLength` set per upload endpoint (a `<location>`-scoped handler), not raised globally.
- **Output encoding:** `<%: %>` only, never `<%= %>`; `ValidateRequest` stays on.
- **Errors:** `customErrors mode="RemoteOnly"`; no stack traces in Release (`Web.Release.config` transform).
- **Headers:** HSTS, `X-Content-Type-Options: nosniff`, CSP (needs care with the WebForms/MsAjax inline scripts), `frame-ancestors 'none'`.
- **Insecure CDN reference:** `BundleConfig.cs` maps jQuery `CdnPath` over `http://`. It is unused unless `EnableCdn` is set, but switch it to https or remove it in Phase 1.
- **Uploads:** a `FileUpload` control plus a server-side signature check; files written to the configured store **outside the site root**; downloads through an authorised `.ashx` handler only.
- **Secrets:** `Web.config` references a git-ignored `appSettings file="secrets.config"` in dev; protected configuration (DPAPI) or an external secret manager in production.

## Data-flow trust boundaries

1. Browser ↔ IIS (TLS; authenticated cookie)
2. IIS app ↔ SQL Server (Windows auth / least-privilege login; TLS)
3. IIS app ↔ evidence store (filesystem ACL: app-pool identity only)
4. IIS app ↔ **external LLM provider** (TLS; classification gate; redaction; the highest-risk boundary)
5. IIS app ↔ Ollama / custom LLM (private network or authenticated TLS gateway only)
6. Uploaded document content → LLM prompt (**untrusted input boundary**; prompt-injection controls)

## Phase 12 status (2026-12-03)

The Phase 0 plan above is now implemented as follows; details and evidence are in `PHASE12_SECURITY_REVIEW.md`.

| Planned control | Status |
|---|---|
| TOTP MFA (decision D3, local accounts) | Done: RFC 6238, replay protection, recovery codes, required in Release |
| Cookies `HttpOnly`, `Secure`, `SameSite=Lax`, short expiry | Done: sliding idle plus absolute maximum; `Secure` in Release |
| `customErrors`, no stack traces in Release | Done: generic `Error.aspx` (500) |
| HSTS, nosniff, CSP, `frame-ancestors 'none'` | Done; CSP keeps `'unsafe-inline'` for Web Forms scripts (`KNOWN_LIMITATIONS.md`) |
| No UPDATE/DELETE on `AuditEvents` for the app login | Done as `tools/sql/Grant-ReguAuditApp.sql`, tested; must be applied at deployment |
| Secrets outside the site, masked | Done (Phase 5); posture check refuses a store inside the site |
| Evidence outside the webroot, AV scan | Done (Phase 4); posture check requires the scanner in Release |
| Classification gate for AI egress | Done (Phase 5); Phase 12 closed three leaks in agent tool output |
| SQL Server RLS as defence in depth | **Not done** (application-layer isolation, tested) |
| Entra ID / OIDC | **Not done** (local accounts only) |
