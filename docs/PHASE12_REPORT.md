# Phase 12 report: security, deployment and optional Azure integration

The design and decisions H1–H14 are in `PHASE12_DESIGN.md`. Hosting decision D10: **on-premises IIS** (2026-12-03). Azure is
documented as a future option only. **Nothing was provisioned or deployed.**

## 1. What was built

- **Multi-factor authentication** (H1):
  - `Regtech.Domain/Security/Totp.cs` implements RFC 6238 and Base32 and is checked against the RFC 6238 and RFC 4648 vectors.
  - `AccountService.Mfa.cs` handles enrolment with a stable pending key, confirmation, ten recovery codes, disable (password plus
    code) and the two-step sign-in.
  - Replay is refused by the last accepted step and a conditional `UPDATE`. Lockout is shared with the password step.
  - Keys are protected with DPAPI. The new audit events never include codes or keys.
  - Pages: `/Account/Mfa` and `/Account/Verify`.
  - `RequireMfa` sends users without MFA to enrolment.
- **Sessions and cookies** (H2): sliding idle timeout plus an absolute maximum based on the original sign-in time. ASP.NET session
  state is off. The anti-XSRF cookie is `SameSite=Lax`. Sign-out clears every ReguAudit cookie.
- **HTTP hardening** (H3):
  - Headers: CSP, Permissions-Policy, COOP, nosniff, frame DENY and Referrer-Policy. Release adds HSTS and removes the `Server`
    header. `X-Powered-By` is removed.
  - Signed-in pages are `no-store`.
  - A generic `Error.aspx` (HTTP 500, no details) handles errors.
- **Security posture** (H4): `SecurityPosture.Evaluate` covers 14 items and is shown at `/Admin/Security`. With
  `EnforceProductionPosture` (on in Release), a Critical item makes every request a generic 503.
- **Administration**:
  - `/Admin/Users` lists users with MFA state and offers an audited MFA reset (never your own).
  - `/Admin/Security` shows the posture and runs an on-demand audit-chain verification, which is also audited.
- **Least-privilege SQL** (H5): `tools/sql/Grant-ReguAuditApp.sql` creates roles `reguaudit_app` and `reguaudit_deploy`. The app role
  cannot change or delete audit events or migration history, run DDL or take backups.
- **Logs** (H6): `LogPath` and `LogRetentionDays` are configurable, and the posture check covers the log and store locations.
- **Health** (H7): remote callers see status only.
- **Backup, restore, verify** (H9):
  - `tools/ops/Backup-ReguAudit.ps1` and `tools/ops/Restore-ReguAudit.ps1`.
  - `tools/ops/ReguAuditOps verify` checks the migrations and the audit chain, and re-hashes the evidence and library files.
- **Agent data-leakage review** (H10, `PHASE12_SECURITY_REVIEW.md`): three leaks were fixed.
  - `summarise_transaction_population` sent totals from Restricted extracts.
  - `list_evidence_files` and `list_missing_evidence` sent the names and titles of Restricted files.
  - All three are now withheld unless the profile allows the class.
- **Deployment package** (H11): `Properties/PublishProfiles/FolderProfile.pubxml` (Release, file system), with a `.gitignore`
  exception for that file only.
- **Docs** (H12): `DEPLOYMENT_GUIDE.md`, `ROLLBACK.md`, `OPERATIONS_MONITORING.md`, `BACKUP_RESTORE_DR.md`, `COSTS.md` (no
  prices), `KNOWN_LIMITATIONS.md` and `PHASE12_SECURITY_REVIEW.md`.
- **End to end**:
  - `tools/e2e/Checks.Phase12.cs` (33 checks) runs against the Debug site.
  - `tools/e2e/Checks.Release.cs` (17 checks, `dotnet run -- release`) runs against the published Release site over HTTPS.
  - The driver now records response headers and `Set-Cookie`, and references `Regtech.Domain` for TOTP codes.

## 2. Schema changes (migration `202612030411457_Phase12_Security`)

- `sec.UserAuthenticators`: UserId PK, protected key, created, confirmed, last accepted step.
- `sec.UserRecoveryCodes`: hash, created, used.
- Both have FKs to `dbo.AspNetUsers` with cascade, and CHECK constraints (`CK_UserAuthenticators_Values`,
  `CK_UserRecoveryCodes_Used`).
- Applied to the dev `ReguAudit` database after reviewing the script (CREATE/ALTER only). The test and E2E databases get it from the
  migration.

## 3. Verified results (2026-12-03)

- MSBuild (Debug): 0 errors, 0 warnings, no new binding redirects. `aspnet_compiler` precompiles every page.
- `dotnet test`: **656 passed, 0 failed**, 63 more than Phase 11.
- E2E on a fresh `ReguAudit_E2E` (Debug, IIS Express): **231/231** (198 + 33).
- Release package:
  - Published with the profile. The drop holds no `src`, `tests`, `docs`, `tools`, `packages`, `.pdb` or
    `connectionStrings.config`. Transforms applied: MFA, secure cookies, `customErrors On`, HSTS, no Server header, setup off,
    enforcement on.
  - Served from the drop by IIS Express on `https://localhost:44361`: **17/17** release checks.
  - The checks covered: HTTPS and HSTS, the Secure and HttpOnly cookie flags, `/Setup` returning 404, the generic 500 page,
    redirection to MFA enrolment, and the posture refusal (503, no details), which clears once the setting is restored.
- Backup → restore → verify on `ReguAudit_E2E`:
  - The `.bak` verified, and the manifest matched 116 files.
  - The restore went to a new name. `verify` reported the schema up to date, the chain intact (215 events) and 14/14 evidence files
    matching. Result: OK.
  - Negative checks earlier in the phase all behaved as expected:
    - A tampered evidence file is reported as ALTERED with exit 1.
    - An existing database name is refused.
    - A manifest mismatch is refused.
- The dev `ReguAudit` audit chain is intact (672 events), and its 5/5 evidence files match.
- Mutation checks: **4/4 caught**. Each removed a fix and the matching test failed.
  - Name withholding off.
  - Population classification gate off.
  - TOTP replay check and claim off.
  - `DENY` on audit events removed from the grant script.

## 4. Gaps and points for approval

1. Not deployed to Windows Server IIS. Untested: TLS settings, app-pool rights, `aspnet_regiis` and SQL logins
   (`KNOWN_LIMITATIONS.md` §11).
2. CSP still needs `'unsafe-inline'` for Web Forms scripts.
3. MFA enrolment has no QR code.
4. No retention or disposal: the periods must come from the bank's policy.
5. DPAPI ties MFA keys and AI secrets to one server. After DR, MFA has to be reset for every user and AI credentials re-entered.
   This is documented, not automated.
6. One file is left behind outside the repository: the first backup attempt left a `.bak` in SQL Server's default backup folder. It
   could not be deleted without elevation. Delete `ReguAudit-*.bak` there as an administrator if it is not wanted.
7. The local folder `..\ReguAudit-publish` (outside the repository) holds the checked Release drop, without a connection string. It
   can be deleted.
