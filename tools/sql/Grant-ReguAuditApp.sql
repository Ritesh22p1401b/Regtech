/*
  ReguAudit AI: least-privilege database roles (Phase 12, decision H5).

  Run against the ReguAudit database as a member of db_owner, after the migrations:
      sqlcmd -S <server> -d ReguAudit -E -b -i tools\sql\Grant-ReguAuditApp.sql
  It is idempotent: running it again changes nothing. Re-run it after every deployment that applies migrations.

  reguaudit_app     The web application's identity. Reads and writes data; cannot change the schema, cannot rewrite or remove
                    audit events, cannot alter the migration history. Grants are database-wide, so tables added by later
                    migrations are covered; the DENYs always win over the GRANTs.
  reguaudit_deploy  The identity that applies migrations during a deployment (db_owner). Not used by the running site.

  Then add the principals (examples; use your own names):
      CREATE USER [IIS APPPOOL\ReguAudit] FROM LOGIN [IIS APPPOOL\ReguAudit];   -- app pool virtual account, same machine
      CREATE USER [CORP\svc-reguaudit] FROM LOGIN [CORP\svc-reguaudit];         -- or a domain service account
      ALTER ROLE reguaudit_app ADD MEMBER [IIS APPPOOL\ReguAudit];
      ALTER ROLE reguaudit_deploy ADD MEMBER [CORP\dba-deployer];
  The app's principal must not also be db_owner, db_ddladmin or sysadmin: those bypass the DENYs below.
*/
SET NOCOUNT ON;

IF DATABASE_PRINCIPAL_ID(N'reguaudit_app') IS NULL CREATE ROLE reguaudit_app AUTHORIZATION dbo;
IF DATABASE_PRINCIPAL_ID(N'reguaudit_deploy') IS NULL CREATE ROLE reguaudit_deploy AUTHORIZATION dbo;

-- Data access only, on every schema (present and future).
GRANT SELECT, INSERT, UPDATE, DELETE TO reguaudit_app;

-- The audit trail is append-only (the trigger enforces it for everyone; this refuses it at permission level too).
DENY UPDATE, DELETE ON OBJECT::sec.AuditEvents TO reguaudit_app;

-- Only deployments change the migration history; the app only reads it (health check: pending migrations).
DENY INSERT, UPDATE, DELETE ON OBJECT::dbo.__MigrationHistory TO reguaudit_app;

-- No schema changes, no ownership, no trigger tampering, no code execution beyond system procedures
-- (not DENY CONTROL: that would also deny every permission CONTROL implies, SELECT included)
-- (sp_getapplock, used to serialise the audit chain, is granted to public by SQL Server).
DENY ALTER, TAKE OWNERSHIP, REFERENCES, CREATE TABLE, CREATE VIEW, CREATE PROCEDURE, CREATE FUNCTION,
     CREATE SCHEMA, CREATE TYPE, CREATE SYNONYM, ALTER ANY SCHEMA, ALTER ANY USER, ALTER ANY ROLE, BACKUP DATABASE
     TO reguaudit_app;

-- Deployment identity: owner rights for migrations.
IF NOT EXISTS (SELECT 1 FROM sys.database_role_members rm
               JOIN sys.database_principals r ON r.principal_id = rm.role_principal_id AND r.name = N'db_owner'
               JOIN sys.database_principals m ON m.principal_id = rm.member_principal_id AND m.name = N'reguaudit_deploy')
    ALTER ROLE db_owner ADD MEMBER reguaudit_deploy;

PRINT 'ReguAudit roles: reguaudit_app (data only) and reguaudit_deploy (db_owner) are in place.';
