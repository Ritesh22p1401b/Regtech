# Phase 2 report: organisations, entity profiles, engagements, identity

Date: 2026-11-28. Design: `PHASE2_DESIGN.md`. Status: **complete, awaiting approval**.

## 1. What was built

| Layer | Project | Contents |
|---|---|---|
| Domain | `src/Regtech.Domain` (netstandard2.0) | Organisation, OrganisationMember (flag roles), RegulatedEntity (`EntityCategory`), BusinessUnit, Engagement (audit type, period, objectives, scope, status, prior references), team and scope links, `EngagementWorkflow` (pure status rules and planning gaps), AuditEvent and action names |
| Infrastructure | `src/Regtech.Infrastructure` | `IdentityDbContext`; ASP.NET Identity 2 user manager (12+ character mixed passwords, 5-attempt/15-minute lockout, PBKDF2-SHA256 600k hasher); SHA-256 hash-chained `AuditTrail` (serialised with `sp_getapplock`) and `AuditChainVerifier`; Serilog `AppLog`; migration `Phase2_TenancyEngagementsIdentity` |
| Application | `src/Regtech.Application` | `PlatformService`, `SetupService`, `OrganisationService`, `EngagementService`, `AccountService`, behind the `ReguAuditApplication` facade. All authorisation lives here, is read from the database on every call, and fails closed |
| Web host | `src/Regtech.WebHost` | OWIN cookie auth (HttpOnly, SameSite=Lax, Secure in Release, 8h sliding, security stamp re-checked every 5 min) and the sign-in/out helpers. Keeps OWIN/Identity types out of the Web Forms project |
| Web Forms | repo root | `Code/ReguAuditPage` base page (authentication gate, anti-XSRF bound to ViewState, access denied mapped to 404, validation display, PRG); pages listed below; role-aware navigation on both master pages |

Pages (friendly URLs): `/Account/Login`, `/Account/Logout` (POST), `/Account/ChangePassword`, `/Setup` (first run only), `/Admin/Organisations`, `/` (my organisations), `/Org/Members`, `/Org/Entities`, `/Org/Entity`, `/Engagements/List`, `/Engagements/New`, `/Engagements/Detail` (details, business units in scope, team, status workflow, history).

Rules enforced on the server (see `PHASE2_DESIGN.md` section 4 for the full matrix):
- Tenant isolation. Every read and write resolves the target's organisation and requires an active membership. A foreign or missing id gives the same `AccessDeniedException` (HTTP 404) and records an `AccessDenied` audit event in its own transaction.
- Platform administrators provision organisations but cannot read entities or engagements.
- Engagement visibility: partners see all engagements in the organisation; everyone else sees only engagements whose team they are on; client contributors see none.
- Workflow: Draft → Planned → In progress → In review → Closed, and Cancelled from any open state. Planning requires objectives, scope text, at least one business unit and a Lead and a Reviewer. The Lead cannot close their own engagement, and one person cannot be both Lead and Reviewer. Cancelling needs a partner and a reason. Closed and cancelled engagements are read-only.
- Optimistic concurrency (rowversion) on entities and engagements.
- Entity category is stored exactly as entered and is never inferred from the name. Phase 2 does not evaluate regulatory applicability.
- Every successful write appends an audit event in the same transaction as the change.

## 2. Schema changes (migration `202611281320143_Phase2_TenancyEngagementsIdentity`)

New schemas: `org`, `audit`, `sec`. No existing table was altered or dropped (the Phase 1 baseline was empty).

| Table | Purpose | Key constraints |
|---|---|---|
| `dbo.AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins` | ASP.NET Identity 2 (plus `DisplayName`, `CreatedUtc`) | Identity defaults; unique user name |
| `org.Organisations` | Tenant | Unique `Name`; `CK_Organisations_Jurisdiction` (two capital letters) |
| `org.OrganisationMembers` | User ↔ tenant with role flags | Unique (Organisation, User); FKs to Organisations and AspNetUsers; `CK_OrganisationMembers_Roles` (1–255) |
| `org.RegulatedEntities` | Audited entity profile | Unique (Organisation, LegalName); FK to Organisations; jurisdiction check; rowversion |
| `org.BusinessUnits` | Branches, offices, departments (hierarchical) | Unique (Entity, Code); FKs to Organisations, RegulatedEntities and the parent unit |
| `audit.Engagements` | Engagement | Unique (Organisation, Reference); FKs to Organisations, RegulatedEntities and the prior engagement; `CK_Engagements_Period`, `CK_Engagements_Status`; rowversion |
| `audit.EngagementScopeUnits` | Units in scope | PK (Engagement, Unit); FKs |
| `audit.EngagementTeamMembers` | Team with engagement role | Unique (Engagement, User, Role); FKs |
| `sec.AuditEvents` | Append-only hash-chained audit trail | `TR_AuditEvents_AppendOnly` (INSTEAD OF UPDATE, DELETE → error 51000) |

No foreign key cascades: nothing is deleted implicitly. The trigger is defence in depth only. TRUNCATE and `sysadmin` bypass it, so production must also withhold UPDATE, DELETE and ALTER on `sec` from the application login (recorded as a Phase 9 hardening task).

**Reversal.** `Down()` removes everything above in reverse order. `MigrationReversibilityTests` applies all migrations to a throwaway `ReguAudit_Tmp_*` database, rolls back to zero, checks that no tables or trigger remain, and re-applies. `tools/Update-Database.ps1` is forward-only on purpose. A rollback **drops all Phase 2 data**, so it needs explicit approval. To preview the SQL without running it, point EF6 at a config file outside the repo whose `connectionStrings` holds `<add name="ReguAudit" connectionString="..." providerName="System.Data.SqlClient" />`. EF6 binds to `name=ReguAudit` and ignores `--connection-string`. Then run:

```powershell
& "$env:USERPROFILE\.nuget\packages\entityframework\6.5.2\tools\net45\any\ef6.exe" database update `
  --target 202611281252205_InitialBaseline --script `
  --assembly src\Regtech.Infrastructure\bin\Debug\net472\Regtech.Infrastructure.dll `
  --migrations-config Regtech.Infrastructure.Persistence.Migrations.Configuration `
  --config C:\path\outside\repo\ef-design.config
```

Verified on 2026-11-28: the script contains 13 `DROP TABLE` and 1 `DROP TRIGGER`, and `--script` left the database unchanged. Without `--script` the same command performs the rollback.

## 3. Verified results (2026-11-28)

| Check | Result |
|---|---|
| `MSBuild Regtech.slnx -restore /p:Configuration=Debug` | Success, 0 errors, 0 warnings (after adding 5 MSB3247 binding redirects) |
| `dotnet test tests\Regtech.Tests` | **57 passed, 0 failed** (13 from Phase 1 + 44 new) |
| Tenant isolation | 18 cross-tenant operations × 3 privileged roles of the other tenant: all denied with the generic message, each denial recorded |
| Mutation check | Removing the `ListEntities` permission check made 2 isolation tests fail (restored afterwards) |
| Audit trail | UPDATE and DELETE on `sec.AuditEvents` rejected by the database; verifier detects altered and removed events; every write type emits its event |
| Migration reversibility | Up → down to 0 → up on a temporary database, which is dropped afterwards |
| Dev database | Migration applied to `ReguAudit`; 103-event hash chain verified intact |
| IIS Express end-to-end (HTTPS, scripted browser flow) | 24/24 checks passed: first-run setup then 404, sign-in (generic failure message), organisation, members, entity, two branches, engagement, scope, Reviewer, Draft → Planned, history; platform admin, non-team auditor, unknown id and malformed id all get 404; replayed form from another session rejected; sign-out by POST |
| Anonymous access | Only login, setup, health and static assets; others redirect to login; source, config and `App_Data` return 404 |

Development data created in `ReguAudit` during verification, all synthetic (`*.example.test`): the platform administrator `platform.admin@example.test` (password given in the hand-off message; **change it via /Account/ChangePassword**), plus four synthetic test organisations with their users. Nothing was deleted.

## 4. Deviations and known limitations

- A replayed or corrupted ViewState returns 500 (ASP.NET MAC failure, logged) rather than 400. It is rejected either way.
- The `AccessDenied` reason for a non-member is recorded as "not on team". It is accurate for audit purposes but not specific.
- No MFA, email confirmation or self-service password reset yet; administrators set initial passwords. These are deferred per `PHASE2_DESIGN.md` section 7.
- Row-level security in SQL Server is deferred; isolation is enforced in the application layer and covered by tests.
- An engagement shows the reference of its prior engagement even when the viewer is not on that engagement's team (same organisation only).
- Organisation profile editing (rename, deactivate) is not exposed in the UI yet.
- Web pages are verified end to end, not by automated UI tests. The scripted check lives outside the repository.
