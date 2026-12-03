# Deployment guide: on-premises IIS

Decision D10 (2026-12-03): production runs on the bank's or firm's own Windows Server with IIS and SQL Server. Azure is a future
option only (section 9). Nothing in this guide has been provisioned or run on a production server. The package and the Release
configuration were checked under IIS Express over HTTPS (see `PHASE12_REPORT.md`).

## 1. Server prerequisites

| Item | Requirement |
|---|---|
| OS | Windows Server with IIS 10, role services ASP.NET 4.8, Request Filtering, Dynamic IP Restrictions (recommended), URL Rewrite not needed |
| .NET | .NET Framework 4.8 runtime (the app targets 4.7.2) |
| SQL Server | 2016 or later; Express works for small installs (backups then run without compression) |
| Malware scanner | Microsoft Defender (`MpCmdRun.exe`) on the web server; `RequireMalwareScan` is on in Release and the posture check refuses to start without it |
| Certificate | A TLS certificate the users' browsers trust, for the site's host name |
| Accounts | A dedicated app pool identity (virtual account `IIS AppPool\ReguAudit` or a domain service account), a separate deployment principal for migrations |

## 2. Build the package (build machine)

```powershell
nuget restore Regtech.slnx
& "<MSBuild>" Regtech.csproj /p:Configuration=Release /p:DeployOnBuild=true /p:PublishProfile=FolderProfile /p:PublishUrl=D:\drop\ReguAudit-<version>\
```

The Release transform turns on MFA, secure cookies, malware scanning, posture enforcement, HSTS and `customErrors="On"`, and turns
off first-run setup and debug compilation. Check the drop: it must contain no `src`, `tests`, `docs`, `tools`, `packages`, `.pdb`
or `connectionStrings.config`. Keep each version's drop folder: rollback reuses it (`ROLLBACK.md`).

## 3. Folders and permissions (server)

Create these **outside** the site folder, on a volume that is backed up (except the secret store, see `BACKUP_RESTORE_DR.md`):

| Folder (example) | appSetting | App pool identity | Others |
|---|---|---|---|
| `D:\ReguAudit\site\` | (the IIS site) | Read & execute | Administrators: full |
| `D:\ReguAudit\evidence\` | `ReguAudit.EvidenceStorePath` | Modify | none |
| `D:\ReguAudit\library\` | `ReguAudit.LibraryStorePath` | Modify | none |
| `D:\ReguAudit\logs\` | `ReguAudit.LogPath` | Modify | operations: read |
| `D:\ReguAudit\secrets\` | `ReguAudit.SecretStorePath` | Modify | none |

The posture check treats an evidence or secret store inside the site as Critical and a library store or log folder inside the site
as a warning, and wants the stores to be separate folders.

## 4. IIS

1. Application pool: .NET CLR v4.0, Integrated pipeline, identity as above, **Load User Profile = True** (DPAPI `CurrentUser` protects
   the authenticator keys and AI secrets; without a profile it fails). Recycling at a fixed off-hours time; no idle-timeout
   recycle surprises during working hours.
2. Site: physical path `D:\ReguAudit\site`, **HTTPS binding only** on 443 with the certificate. If an HTTP binding is required for
   redirect, keep it to a redirect rule only; HSTS (one year) is sent by the application.
3. TLS: disable TLS 1.0/1.1 and weak ciphers at the OS level (Schannel registry or IIS Crypto per the bank's baseline).
4. Dynamic IP Restrictions: deny by concurrent and by rate (for example 20 concurrent, 50 requests per 200 ms), log-only first. The
   application has account lockout but no IP throttling of its own.
5. Machine key: a single server can keep the auto-generated key. For a farm, or to keep pending-MFA cookies and ViewState valid across
   servers, set an explicit `<machineKey>` in an encrypted section (step 5.3), never in the repository.

## 5. Configuration on the server

1. Copy the drop to the site folder.
2. Create `connectionStrings.config` in the site folder from `connectionStrings.example.config`. Prefer **Windows authentication** as
   the app pool identity (`Integrated Security=True`), `Encrypt=True` if SQL Server has a trusted certificate. Never copy it from a
   developer machine.
3. If it contains a password, encrypt it: `aspnet_regiis -pef connectionStrings D:\ReguAudit\site` run as an administrator, then grant
   the app pool identity read on the RSA key container (`aspnet_regiis -pa "NetFrameworkConfigurationKey" "IIS AppPool\ReguAudit"`).
4. Set the appSettings for the folders (section 3), `SessionIdleMinutes` (5–480, default 30), `SessionMaxHours` (1–24, default 10),
   `LogRetentionDays`, `EvidenceMaxUploadMB`, `DefenderPath` if Defender is not in the default place.

## 6. Database

1. Create the database (or let the first migration create it) with the **deployment principal**.
2. Apply migrations as the deployment principal: `tools\Update-Database.ps1 -Configuration Release` from an admin workstation with
   the source built at the same commit as the drop and a local `connectionStrings.config` pointing at the production database
   (Windows authentication as the deployment principal). Run `-Script` first and review the SQL. Automatic migrations stay off.
3. Run `tools\sql\Grant-ReguAuditApp.sql` (idempotent) as the deployment principal, then add the app pool login to `reguaudit_app`
   only, and the deployment principal to `reguaudit_deploy`. The app login then cannot alter schema, back up, or change or delete
   audit events.

## 7. First start and first administrator

Release refuses `/Setup` and refuses to serve at all while setup is on (Critical posture item). For the very first administrator:

1. On the server only (bind the site to `localhost` or block the firewall port while doing this), set
   `ReguAudit.FirstRunSetupEnabled=true` and `ReguAudit.EnforceProductionPosture=false`.
2. Browse to `https://localhost/Setup` on the server, create the platform administrator, sign in, enrol MFA at `/Account/Mfa` and
   store the recovery codes offline.
3. Set both settings back (`false`, `true`). The site restarts; check `/Admin/Security` shows no Critical item and that `/Setup` is 404.
4. Open the binding to users. Grant other roles from the admin pages.

## 8. Smoke test after every deployment

- `GET /Health.ashx` from the server: 200 and every check `Healthy`; from a client: 200 with no details.
- Sign in with MFA; `/Admin/Security`: no Critical items, audit chain intact (button).
- Response headers include HSTS and CSP; cookies carry `Secure`.
- `tools\ops\ReguAuditOps verify --server <sql> --database <db> --evidence <path> --library <path>` exits 0.

## 9. Azure (future option, not prepared)

If hosting moves to Azure App Service later, these parts must change first: evidence store on Blob Storage (`IEvidenceStore`), secrets
and the authenticator-key protector on Key Vault (DPAPI keys do not move between instances), Azure SQL with a managed identity, a
shared machine key / data-protection keys across instances, and Defender for Storage or another scanner in place of `MpCmdRun`. None
of this is built, and no Azure resource has been created.
