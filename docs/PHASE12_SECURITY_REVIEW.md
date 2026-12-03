# Phase 12 security review

Date: 2026-12-03. Scope: the hardening areas from the Phase 12 prompt and the prompt-injection and data-leakage review of the agent
tools (decision H10 in `PHASE12_DESIGN.md`). Every "fixed" item below has a test; the mutation checks in `PHASE12_REPORT.md` show that
the tests fail when the fix is removed.

## 1. Hardening, area by area

| Area | State after Phase 12 | Evidence |
|---|---|---|
| Authentication | Local accounts (Identity 2), passwords of at least 12 characters, lockout after 5 failures for 15 minutes. **New:** TOTP MFA (RFC 6238) with replay protection, 10 single-use recovery codes, lockout shared with the password step; `ReguAudit.RequireMfa` (on in Release) sends users without MFA to enrolment from every page. The password step alone issues no auth cookie: a 5-minute, MachineKey-protected, path-scoped pending cookie carries the user to `/Account/Verify`. | `TotpTests`, `MfaTests`, e2e `p12 mfa`/`p12 sign-in`, release checks |
| Authenticator keys | DPAPI (`CurrentUser`, entropy bound to the user id) in `sec.UserAuthenticators`; never shown again after enrolment, never logged or audited. Recovery codes stored as password hashes. | `MfaTests` (protected storage, audit hygiene) |
| Session | Sliding idle timeout (`SessionIdleMinutes`, default 30) and an **absolute** limit (`SessionMaxHours`, default 10) taken from the original sign-in time, which survives renewal and security-stamp regeneration. Security stamp re-checked every 5 minutes, so an MFA reset or disable ends other sessions within that interval. ASP.NET session state is off. | `SessionPolicy` tests, e2e `no ASP.NET session cookie` |
| Cookies | Auth and anti-XSRF cookies `HttpOnly`, `SameSite=Lax`; `Secure` in Release (`requireSSL`, `RequireSecureCookies`). Sign-out expires the anti-XSRF and pending-MFA cookies too. | e2e and release cookie checks |
| Headers | CSP (`default-src 'self'`, `object-src 'none'`, `frame-ancestors 'none'`, `base-uri`/`form-action 'self'`; scripts and styles need `'unsafe-inline'` for Web Forms), `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy`, `Permissions-Policy`, COOP; HSTS one year and no `Server` header in Release; `X-Powered-By`/`X-AspNet-Version` removed. Signed-in pages are `no-store`. | e2e `p12 headers`, release checks |
| Errors | `customErrors` `RemoteOnly` (Debug) / `On` (Release) with `Error.aspx` (no master page, no database, no details, HTTP 500). | release `generic page` check |
| Configuration posture | `SecurityPosture.Evaluate` checks debug compilation, custom errors, tracing, secure cookies, MFA, first-run setup, malware scanning, session limits and that the evidence, secret, library and log stores lie outside the site and apart. Shown at `/Admin/Security`; with `EnforceProductionPosture` (on in Release) a Critical item turns **every** request into a generic 503 and is logged. | `SecurityPostureTests`, release `posture enforcement` checks |
| Uploads | Unchanged from Phase 4 (allow-list, stream-hash, signature/package check, malware scan, readability, store outside the site, per-page request limits). Posture now flags malware scanning that is off or missing. | Phase 4 tests |
| SQL access | **New** `tools/sql/Grant-ReguAuditApp.sql`: role `reguaudit_app` with data read/write only, `DENY UPDATE, DELETE` on `sec.AuditEvents` and on `__MigrationHistory`, no DDL, no `BACKUP`; role `reguaudit_deploy` (db_owner) for migrations only. Idempotent. | `LeastPrivilegeTests` (real statements refused with 229/262/1088) |
| Audit trail | Hash chain unchanged; **new** on-demand verification (`/Admin/Security`, `ReguAuditOps verify`), itself audited. With the grant script the app login cannot change or delete audit rows. | `MfaTests`, e2e, ops verify |
| File storage | Evidence originals re-hashed by `ReguAuditOps verify` (missing, altered, orphans). Backups carry a SHA-256 manifest checked before restore. | backup/restore cycle (report §3) |
| Logs | Path configurable (`LogPath`, production outside the site), retention `LogRetentionDays`. Credentials, codes, keys and prompt text are never logged. | `MfaTests` audit/log hygiene |
| Secrets | Unchanged (Phase 5 `ISecretStore`, DPAPI outside the site, env override). Posture refuses a secret store inside the site. Not copied by backups. | `SecurityPostureTests` |
| TLS | Enforced by IIS binding plus HSTS and secure cookies (Release). The application does not terminate TLS itself; see `DEPLOYMENT_GUIDE.md`. | release `HTTPS`/`HSTS` checks |
| Health | Remote callers get only overall and per-check status; details only for local callers. | e2e `p12 health` |
| Roles and permissions | Unchanged rules; new admin pages (`/Admin/Users`, `/Admin/Security`) are platform-admin only and 404 for everyone else; an admin cannot reset their own MFA. | `MfaTests`, e2e `404 for an auditor` |
| Tenant boundaries | Unchanged (every service method checks membership against the database). The new methods are platform-wide administration, not tenant data. | `TenantIsolationTests` (unchanged, passing) |
| Retention | **Not implemented by design (H8).** Periods must come from the bank's Board-approved policy and law; nothing is disposed of. | `KNOWN_LIMITATIONS.md` |

## 2. Agent tools: prompt injection and data leakage

Controls common to every tool (ADR-0005, unchanged): the model returns one JSON action per turn and the server validates it; tools
run through the application services with the initiator's permissions; id arguments must have appeared in earlier tool results of the
same run; every tool result is wrapped with `UntrustedContent.Wrap` and scanned for injection phrasing; write tools only create
`agent.Approvals` proposals for a lead or partner; there is no SQL, shell, file or HTTP tool. Every model call passes the gateway gate:
one data classification the profile allows, enabled capabilities, token estimate and timeout. A run starts at the Confidential baseline
(engagement data), so a profile that does not allow Confidential cannot run engagement agents at all.

| Tool | Data returned | Finding | Result |
|---|---|---|---|
| `get_engagement_context` | entity, category, period, branches, team names and roles | Confidential baseline covers it | OK |
| `search_approved_clauses` | published, verified clauses | Public regulatory text | OK |
| `list_missing_evidence` | missing/overdue requests; unreadable or quarantined files | **File names of Restricted files were sent** to profiles that may not receive Restricted data | **Fixed:** name and processing message withheld, class shown; injection scan skips withheld names |
| `list_evidence_files` | files with type, status, class | **Same: Restricted file names and request titles were sent** | **Fixed:** name and request title withheld above the profile; fileId kept so a permitted tool call still works |
| `inspect_document_extraction` | extracted text | Already gated by class (Phase 6) | OK (test strengthened: neither content nor name reaches the model) |
| `get_approved_controls`, `retrieve_risk_register` | control library, register, ratings | Confidential baseline; read only | OK |
| `summarise_transaction_population` | row counts, totals, rule-run counts | **Totals computed from a Restricted extract were sent** under the Confidential baseline | **Fixed:** the highest class of the files behind the imports is computed; the summary is withheld unless the profile allows it, otherwise the run's classification is raised to that class |
| `run_approved_procedure` | evidence status summary / clause applicability | counts and published clauses | OK |
| `list_workpapers`, `list_findings` | status, counts, titles | No response text, no notes | OK (see residual 1) |
| `create_draft_*`, `draft_*` | proposals only | Human approval; drafts stay labelled AI until adopted; findings wording checked for "fraud" | OK |
| `request_human_approval`, `delegate` | a question; a sub-run | Sub-run inherits the run's profile and gate | OK |

Residual risks (accepted for approval, listed in `KNOWN_LIMITATIONS.md`):
1. Text that **people** write (finding conditions, workpaper narratives, request titles of non-Restricted files) carries no classification
   of its own; if a user copies Restricted content into it, it travels under the Confidential baseline.
2. Injection detection is a phrase heuristic. It flags; it does not prove absence. The structural controls (no dangerous tools, human
   approval for writes, server-side validation) are what limit the impact.
3. A provider's own retention of prompts is governed by the provider's terms, not by this platform. Use only providers and tiers the
   bank has approved for the class of data the profile allows.

## 3. Items checked and left as they are

- ViewState MAC and the anti-XSRF token (unchanged, Phase 2); request validation on; output encoding rules unchanged.
- No dynamic SQL from user or model input; the new conditional `UPDATE` statements for TOTP replay claims are parameterised.
- `/Setup` answers 404 once a user exists, and always in Release (`FirstRunSetupEnabled=false`; checked in the Release run).
