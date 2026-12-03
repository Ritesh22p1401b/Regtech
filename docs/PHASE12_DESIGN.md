# Phase 12 design: security, deployment and operations (on-prem IIS)

Phase prompt (`REGUAUDIT_AI_PHASE_PROMPTS.md`, Phase 12): harden upload, session and authentication, SQL access, file storage, logs,
secrets, TLS, roles and engagement permissions, tenant boundaries, retention and audit trails; review prompt-injection and data-leakage
risks in agent tools; add backup/restore and disaster-recovery guidance; produce deployment, rollback, monitoring, cost and
known-limitations documents; run all tests and report actual results. Plan exit criterion (`IMPLEMENTATION_PLAN.md` §8): **reviewed;
no provisioning without approval.**

**Hosting decision D10 (2026-12-03): on-premises IIS.** Windows Server with IIS 10, SQL Server and local evidence storage inside the
bank's or firm's network. Azure is not prepared beyond a short note on what would change (§H14). Nothing is provisioned or deployed.
The target framework stays .NET Framework 4.7.2 (ADR-0001).

## 1. What already exists (Phases 1–11)

| Area | In place |
|---|---|
| Authentication | OWIN cookie, Identity 2, PBKDF2-SHA256, 12-character complex passwords, lockout after 5 failures for 15 min, security stamp re-checked every 5 min, sign-in/sign-out/failure audit events, open-redirect guard |
| Pages | anonymous deny by default, `ReguAuditPage` sign-in gate, anti-XSRF (token cookie + `ViewStateUserKey` + user binding), encoded output, 404 on denial |
| Authorisation | all checks in application services against the database; tenant-isolation tests per cross-tenant operation |
| Uploads | allow-list, signature and package checks, SHA-256, Defender scan (required in Release), store outside the site, per-path request limits, hash-verified downloads with `attachment` and `no-store` |
| Secrets | `ISecretStore` (DPAPI files outside the site, env-var override); references only in SQL |
| Audit trail | hash chain, `sp_getapplock` serialisation, append-only trigger on `sec.AuditEvents`, verifier |
| Headers | `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, no version header; Release: secure cookies, `customErrors RemoteOnly`, no debug |

## 2. Gaps found

1. No second factor. Password-only sign-in for bank audit data (D3 planned TOTP MFA).
2. Sessions slide for 8 hours with no absolute limit; the anti-XSRF cookie survives sign-out.
3. No HSTS, no Content-Security-Policy, no `Permissions-Policy`; authenticated pages are cacheable by the browser; IIS `Server` header.
4. ASP.NET session state is on but unused.
5. No least-privilege SQL role definition; the app has only ever run as `dbo`.
6. Nothing checks the configuration at start-up (debug compilation, insecure cookies, no scanner, setup page enabled).
7. `/Health.ashx` gives check details to anonymous remote callers.
8. Logs are written under the site (`App_Data\logs`) with a fixed 30-day retention.
9. No backup, restore or evidence-integrity tooling; no restore has been tested.
10. No deployment package, deployment guide, rollback, monitoring, cost or limitations document.

## 3. Decisions

### H1. TOTP multi-factor authentication (RFC 6238)

- `Regtech.Domain.Security.Totp`: HMAC-SHA1, 30-second step, 6 digits, ±1 step drift (what authenticator apps use). Pure; tested
  against the RFC 6238 test vectors.
- New table `sec.UserAuthenticators` (one row per user): the secret **encrypted with DPAPI** (`IAuthenticatorKeyProtector`, entropy =
  user id; never stored in clear), confirmed time, last accepted time step (**replay protection**: a code is accepted once), and
  hashed single-use **recovery codes** (10, PBKDF2 hashes in `sec.UserRecoveryCodes`).
- Enrolment `/Account/Mfa`: shows the Base32 key and the `otpauth://` URI for manual entry (no QR package; manual entry works in every
  authenticator app); confirming needs a valid code; recovery codes are shown once. Disabling needs the password and a code.
- Sign-in becomes two steps when MFA is on: the password step issues no auth cookie, only a 5-minute encrypted *pending* cookie
  (OWIN `TwoFactorCookie` type); `/Account/Verify` takes a code or a recovery code. Failed codes count towards the same lockout.
- `ReguAudit.RequireMfa` (Release `true`, Debug `false`): a signed-in user without MFA is sent to `/Account/Mfa` and can open nothing
  else (enforced in `ReguAuditPage`, before any page code).
- Platform administrators can reset another user's MFA (`/Admin/Users` → reset; audited; the user enrols again at next sign-in).
- Audit events: `MfaEnabled`, `MfaDisabled`, `MfaReset`, `MfaFailed`, `RecoveryCodeUsed`. Codes and keys never go to logs or audit details.
- DR consequence: DPAPI ties the keys to the server account. After a restore onto a new server users re-enrol (admin reset). Stated in
  the DR guide.

### H2. Session lifetime

- `ReguAudit.SessionIdleMinutes` (default 30) replaces the 8-hour sliding window; `ReguAudit.SessionMaxHours` (default 10) is an
  absolute limit, held as the sign-in time in the cookie's authentication properties (kept across sliding renewal and security-stamp
  regeneration) and checked on every request.
- Sign-out also expires the anti-XSRF cookie. Sign-in already issues a new auth cookie (no fixation: there is no session id).
- `sessionState mode="Off"`: nothing uses it (checked), and it removes the `ASP.NET_SessionId` cookie.

### H3. HTTP response hardening

- All `ReguAuditPage` responses: `Cache-Control: no-store` (bank data stays out of the browser cache and the back button after sign-out).
- `Content-Security-Policy`: `default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self'
  data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'`.
  **`'unsafe-inline'` is required** by Web Forms (`__doPostBack`, `WebForm_*` and ScriptManager inline blocks); CSP here limits sources
  and framing, not inline script. Encoding remains the XSS control. Recorded as a known limitation.
- `Permissions-Policy: camera=(), microphone=(), geolocation=(), payment=()`; `Cross-Origin-Opener-Policy: same-origin`.
- Release only: `Strict-Transport-Security: max-age=31536000` (no `includeSubDomains`/preload: the bank's domain policy decides),
  `removeServerHeader` (IIS 10.0 1709+), `customErrors mode="On"` with a static `Error.html` that reveals nothing.
- `httpCookies sameSite="Lax"`; auth cookie remains `Lax` (a `Strict` cookie breaks links from email into the app).

### H4. Security posture check

`SecurityPosture.Evaluate` (pure, in `Regtech.Application.Platform`) inspects the effective settings: debug compilation, custom errors,
secure cookies, HTTPS-only, MFA required, malware scanner configured and found, first-run setup, store paths outside the site and
distinct from each other, session limits within bounds. Each item is **Critical** or **Warning**.

- Logged at start-up.
- `ReguAudit.EnforceProductionPosture` (Release `true`): the application refuses to start while any Critical item is present, naming
  it in the log (no partially secure production start).
- `/Admin/Security` (platform administrators only) lists the posture and can verify the audit hash chain on demand (audited).

### H5. Least-privilege SQL

- `tools/sql/Grant-ReguAuditApp.sql` creates two database roles. `reguaudit_app`: `SELECT, INSERT, UPDATE, DELETE` on the
  application schemas, `SELECT` on `dbo.__MigrationHistory` (health check), and **`DENY UPDATE, DELETE` on `sec.AuditEvents`**; no DDL,
  no `EXECUTE AS`, no server roles. `reguaudit_deploy`: membership of `db_owner`, used only by the migration step at deployment.
- Recommended identity: the IIS application pool's virtual account (`IIS APPPOOL\ReguAudit`) through Windows authentication, so no SQL
  password exists. SQL logins only if the SQL Server is in another domain; then the connection string is protected (H6).
- A test creates a user without a login in a temporary database, applies the script and runs the app's statements under
  `EXECUTE AS USER`: reads, writes and `sp_getapplock` work; DDL, audit-event updates and deletes, and `__MigrationHistory` writes fail.

### H6. Secrets, keys and configuration

- No new secret store. Production guidance: app pool `loadUserProfile=true` (DPAPI `CurrentUser` needs it); secret, evidence, library
  and log folders ACL'd to the app pool identity only; `connectionStrings.config` encrypted with `aspnet_regiis -pef` when it holds a
  password; a single server keeps the auto-generated machine key, a farm needs an explicit `machineKey` in a protected, git-ignored file.
- `ReguAudit.LogPath` (default `~/App_Data/logs`, production outside the site) and `ReguAudit.LogRetentionDays` (default 90).

### H7. Health endpoint

Remote callers get the overall status and each check's name and status. Details and durations go only to local requests (monitoring
agents on the server) and to `/Admin/Security`.

### H8. Retention

**No automatic or manual disposal is added.** The record-retention periods for audit files, evidence and logs come from the bank's
Board-approved policy and the applicable law, which have not been supplied; the platform must not invent them. Everything is kept;
the operations guide lists what each store holds and that disposal needs a later design (legal hold, four-eyes, audit event, evidence
store and backups together). Only the diagnostic log retention becomes configurable.

### H9. Backup, restore and integrity verification

- `tools/ops/Backup-ReguAudit.ps1`: full `BACKUP DATABASE … WITH CHECKSUM` (plus `COMPRESSION` where the edition allows), `RESTORE
  VERIFYONLY`, a copy of the evidence and library stores, and a manifest with SHA-256 of every copied file. Refuses a destination
  inside the site. The secret store is **not** copied (DPAPI files are useless elsewhere; re-enter credentials after DR).
- `tools/ops/Restore-ReguAudit.ps1`: restores into a **new** database name only (refuses an existing database), and copies the stores
  to a target folder.
- `tools/ops/ReguAuditOps` (C# console, net472, references Infrastructure): `verify` checks the audit hash chain and re-hashes every
  stored evidence original against `evid` metadata (missing, altered, orphaned). Exit code 0 only if everything matches.
- Verified by a real backup → restore → verify cycle on the E2E database.

### H10. Agent and AI data-leakage review

A written review of every agent tool (inputs, data returned, write path, permission check, untrusted wrapping) and the gateway gate,
with any defect fixed and tested in this phase. Output: `docs/PHASE12_SECURITY_REVIEW.md`.

### H11. Deployment package

- `Properties/PublishProfiles/FolderProfile.pubxml` (Release, file system). Verified by inspecting the output: Release transforms
  applied, no `src`, `tests`, `docs`, `tools`, `packages`, `connectionStrings.config`, `.git`, PDB-free.
- The published Release site is run under IIS Express on HTTPS (a separate site on a dev-certificate port) and checked: headers,
  secure cookies, setup refused, MFA enforced, errors hidden, posture enforced.

### H12. Documents

`DEPLOYMENT_GUIDE.md`, `ROLLBACK.md`, `OPERATIONS_MONITORING.md`, `BACKUP_RESTORE_DR.md`, `COSTS.md`, `KNOWN_LIMITATIONS.md`,
`PHASE12_SECURITY_REVIEW.md`, `PHASE12_REPORT.md`; the security assessment and plan updated.

### H13. Not in this phase

Azure resources, SQL Server row-level security, IP throttling in the app (IIS Dynamic IP Restrictions is documented instead), SSO/OIDC,
retention disposal, a QR code for MFA enrolment, and a SIEM connector (the audit table and log files are the integration points).

### H14. Azure (future, not prepared)

What would change if the hosting decision changes: Blob `IEvidenceStore`, Key Vault `ISecretStore` and authenticator-key protector
(DPAPI does not carry across App Service instances), Azure SQL with managed identity, data-protection keys shared across instances.
None of it is built.
