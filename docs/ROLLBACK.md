# Rollback

Applies to the on-premises IIS deployment in `DEPLOYMENT_GUIDE.md`. Nothing here has been rehearsed on a production server; the
backup and restore steps were checked on the E2E database (`PHASE12_REPORT.md`).

## Before every deployment

1. Keep the previous version's drop folder unchanged (`D:\drop\ReguAudit-<previous>`).
2. Take a backup: `tools\ops\Backup-ReguAudit.ps1 -Server <sql> -Database <db> -Destination <backup volume> -EvidenceStore <path>
   -LibraryStore <path> -SitePath <site>`. It verifies the `.bak` and writes a SHA-256 manifest.
3. Note the latest migration in the drop and in the database (`SELECT TOP 1 MigrationId FROM dbo.__MigrationHistory ORDER BY MigrationId DESC`).

## Case A: the release has no new migration

Code-only rollback. Stop the app pool, copy the previous drop over the site folder (keep the server's `connectionStrings.config`),
start the app pool, run the smoke test in `DEPLOYMENT_GUIDE.md` section 8.

## Case B: the release added a migration and no user has written data since

1. Stop the app pool.
2. Restore the pre-deployment backup **under a new name** (`Restore-ReguAudit.ps1` refuses to overwrite), run
   `ReguAuditOps verify` on it, then swap: rename the current database aside and the restored one into place (SQL Server
   `ALTER DATABASE … MODIFY NAME`), or point `connectionStrings.config` at the restored name.
3. Copy the previous drop, start the app pool, smoke test. Keep the renamed-aside database until the incident is closed.

## Case C: the release added a migration and users have written data since

Do **not** restore the old backup over live data: work done since would be lost, and the audit hash chain of the restored copy would
not contain those events. Options, in order:
1. Fix forward with a new release.
2. EF6 down-migration to the previous migration (`ef6 database update --target <previous migration>`), but only after reading its
   `Down()`: Phase migrations drop tables and columns on the way down, so data in them is lost. Take a backup first.
3. Restore plus manual re-entry: only with the engagement partners' agreement, recorded as a decision outside the system.

## What rollback cannot undo

- Signed reports, issued findings and audit events written by the new version stay in its database; they are not merged back.
- AI calls already made: prompts that reached a provider cannot be recalled.
- Users who enrolled MFA on the new version keep their authenticator only if the database is kept; after a Case B restore they enrol
  again (their authenticator app will show a stale entry).
