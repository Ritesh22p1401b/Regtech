# Backup, restore and disaster recovery

Tools: `tools/ops/Backup-ReguAudit.ps1`, `tools/ops/Restore-ReguAudit.ps1`, `tools/ops/ReguAuditOps` (`verify`). Verified on
2026-12-03 by a backup → restore → verify cycle on the E2E database (`PHASE12_REPORT.md`). Recovery objectives (RPO/RTO) and the
backup retention period are **the bank's decisions**; this guide does not set them.

## 1. What must be backed up together

| Data | Where | In the backup |
|---|---|---|
| Database (all schemas, audit trail, MFA rows) | SQL Server | Yes: full `BACKUP … WITH CHECKSUM, COPY_ONLY` (compressed unless Express), checked with `RESTORE VERIFYONLY` |
| Evidence originals | `ReguAudit.EvidenceStorePath` | Yes: copied, SHA-256 in `manifest.json` |
| Regulatory library sources | `ReguAudit.LibraryStorePath` | Yes, when `-LibraryStore` is given |
| AI secrets | `ReguAudit.SecretStorePath` | **No.** DPAPI files only open for the same user profile on the same machine; re-enter credentials after DR |
| Site, configuration | Site folder | No: redeploy the drop; keep `connectionStrings.config` and appSettings in the bank's configuration records |
| Logs | `ReguAudit.LogPath` | Not by these scripts; ship to the log platform |

The database and the stores must come from the **same** backup run: evidence metadata in the database points at the stored files by
hash.

## 2. Backup

```powershell
tools\ops\Backup-ReguAudit.ps1 -Server <sql> -Database <db> -Destination E:\Backups\ReguAudit `
  -EvidenceStore D:\ReguAudit\evidence -LibraryStore D:\ReguAudit\library -SitePath D:\ReguAudit\site `
  [-SqlBackupPath <folder SQL Server can write and you can read>] [-NotCopyOnly]
```

- Creates `E:\Backups\ReguAudit\<db>-yyyyMMdd-HHmmss\` with the `.bak`, the copied stores and `manifest.json`.
- Refuses a destination inside the site or inside a store.
- `COPY_ONLY` by default so it does not disturb an existing SQL backup chain; use `-NotCopyOnly` only if this is the bank's backup
  chain. Point-in-time recovery needs the database in FULL recovery with log backups, which is SQL Server administration outside these
  scripts.
- Copy the backup folder off the server (another site or offline media). Encrypt it at rest: it contains confidential client data and
  the protected (but not secret-free) MFA keys.

## 3. Restore

```powershell
tools\ops\Restore-ReguAudit.ps1 -BackupFolder E:\Backups\ReguAudit\<run> -Server <sql> -NewDatabase <name> `
  -EvidenceTarget <empty folder> [-LibraryTarget <empty folder>] [-SqlBackupPath <folder>]
tools\ops\ReguAuditOps\bin\...\ReguAuditOps.exe verify --server <sql> --database <name> --evidence <folder> [--library <folder>]
```

- The restore checks the manifest first, never overwrites (refuses an existing database or non-empty folders), relocates the data files
  with `MOVE`, and verifies page checksums.
- `verify` checks pending migrations, the audit hash chain, and re-hashes every recorded evidence original and library source. Orphan
  files (stored but not recorded) are reported as a warning; missing or altered files fail it.
- Only after `verify` exits 0: point `connectionStrings.config` and the store settings at the restored copies.

## 4. Disaster recovery on a new server

1. Build the server per `DEPLOYMENT_GUIDE.md` sections 1–5 with the same version's drop.
2. Restore (section 3), run `verify`, run `Grant-ReguAuditApp.sql`, add the new app pool login to `reguaudit_app`.
3. **AI credentials:** re-enter each provider credential (the DPAPI secret files did not travel). Until then providers report
   Unhealthy and no AI call is made.
4. **MFA:** authenticator keys were protected with DPAPI for the old app pool profile and cannot be opened on the new server. The
   platform administrator resets MFA for every user at `/Admin/Users` (each reset is audited), and users enrol again at next sign-in.
   The administrator's own MFA must be reset by a second platform administrator; if there is only one, use the first-administrator
   procedure (`DEPLOYMENT_GUIDE.md` section 7) temporarily to create a second one, or reset the row directly in SQL as the deployment
   principal (`DELETE FROM sec.UserRecoveryCodes WHERE UserId=…; DELETE FROM sec.UserAuthenticators WHERE UserId=…; UPDATE dbo.AspNetUsers
   SET TwoFactorEnabled=0, SecurityStamp=NEWID() WHERE Id=…`) and record that as an incident action.
5. If the server is part of a farm or uses an explicit machine key, restore that key from the bank's key records.
6. Smoke test (`DEPLOYMENT_GUIDE.md` section 8). Tell users that sign-in will ask for MFA enrolment again.

## 5. Test the backups

Restore monthly into a scratch database on a non-production server and run `verify`; drop the scratch copy afterwards. A backup that
has not been restored is not known to work.
