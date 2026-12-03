# Operations and monitoring

For the on-premises IIS deployment. ReguAudit has no SIEM connector or alerting of its own; it provides the signals below and the
bank's monitoring stack collects them.

## 1. Signals

| Signal | Where | Use |
|---|---|---|
| Health | `GET /Health.ashx`: 200 Healthy/Degraded, 503 Unhealthy or refused. Remote callers get status per check only; a probe **on the server** gets details and timings | Uptime probe every 1–5 minutes; alert on two consecutive non-200 |
| Posture refusal | Every request 503 with a generic text; the log has a `Security posture Critical: <item>` warning per failing item and an error with the refusal reason | Alert: a configuration change made the site unsafe; fix the setting named in the log |
| Application log | `ReguAudit.LogPath\reguaudit-yyyyMMdd.log`, daily files, kept `LogRetentionDays` (default 90) | Ship to the log platform; alert on `[ERR]`/`[FTL]` |
| Audit trail | `sec.AuditEvents` (`OccurredUtc`, `Action`, `ActorUserId`, `OrganisationId`, `EntityType`, `EntityId`, `Details`, hash chain) | Read-only extract by a reporting login (`SELECT` only) |
| AI execution log | `ai.ExecutionLogs` (hashes and counts, no prompt text) | Cost and failure tracking per profile |
| Integrity | `ReguAuditOps verify` exit code (0 OK, 1 problems, 2 cannot connect) | Nightly scheduled task; alert on non-zero |
| Windows | IIS logs, app pool recycles/crashes (WAS events), Defender detections | Standard server monitoring |

## 2. Audit events worth alerting on

Suggested thresholds are starting points for the bank's security team, not product values.

| Action | Meaning | Suggested alert |
|---|---|---|
| `SignInFailed` | wrong password, locked out | many for one account, or across accounts from one source (IIS log) |
| `MfaFailed` | wrong second factor | any burst; a correct password plus failing codes suggests a stolen password |
| `RecoveryCodeUsed` | a recovery code replaced the authenticator | each one, to the user and the security team |
| `MfaReset`, `MfaDisabled` | second factor removed | each one |
| `AccessDenied` | a request for a foreign or missing id | bursts for one user (probing) |
| `EvidenceFileQuarantined` | malware scanner flagged an upload | each one |
| `AuditChainVerified` with `BROKEN at event …` in `Details` | the hash chain does not verify | immediately; treat as an incident |
| `MemberRolesChanged`, library role grants | privilege change | review weekly |

## 3. Routine tasks

| When | Task |
|---|---|
| Daily | Backup (`BACKUP_RESTORE_DR.md`); check the health probe and the log for errors |
| Nightly | `ReguAuditOps verify` against the live database and stores |
| Weekly | `/Admin/Security`: posture has no Critical items, audit chain intact; review role changes |
| Monthly | Restore test into a scratch database and verify; review `/Admin/Users` for leavers and users without MFA |
| Quarterly | Patch Windows, IIS, SQL Server and .NET; renew/check the certificate expiry; review AI provider terms and costs |

## 4. Retention

Nothing is deleted by the application (`PHASE12_DESIGN.md` H8). Retention periods for audit files, evidence, the audit trail and
backups must come from the bank's Board-approved policy and the applicable law. Only the diagnostic log files roll over, after
`LogRetentionDays` days. Until a disposal design is approved, size the evidence volume and backup storage for keeping everything.

## 5. Common incidents

| Symptom | Likely cause | Action |
|---|---|---|
| All requests 503 with "failed its security check" | A Critical posture item after a config change | Read the log line, correct the setting, the site restarts on save |
| `/Health.ashx` 503, database Unhealthy | SQL Server down or login rights changed | Check SQL service and the app login's role membership |
| Users cannot complete MFA after a server move | DPAPI keys belong to the old server/profile | Reset MFA per user at `/Admin/Users` (`BACKUP_RESTORE_DR.md` §4) |
| Uploads refused | Defender missing or `MpCmdRun` path wrong | Fix `DefenderPath`; posture shows "Malware scanning" Critical |
| AI provider Unhealthy | Credential missing after restore, provider outage | Re-enter the credential at the AI admin page; check provider status |
| `FileLoadException` after an update | Missing binding redirect | Redeploy the previous drop (`ROLLBACK.md` case A); fix the build |
