# Phase 1 Baseline Report

Date: 2026-11-28. Branch: `reguaudit/foundation`.

## 1. Baseline before Phase 1 (commit 3ad4efc plus your uncommitted VS edits)

| Area | Baseline |
|---|---|
| Pages | `Default`, `About`, `Contact` (template content); `Site.Master`, `Site.Mobile.Master`, `ViewSwitcher.ascx` |
| Navigation | Home / About / Contact in `Site.Master`; FriendlyUrls with permanent redirect from `.aspx` |
| Dependencies | 14 `packages.config` packages (Bootstrap 5.2.3, jQuery 3.7.0, FriendlyUrls 1.0.2, Web.Optimization 1.1.3, Newtonsoft.Json 13.0.3, Roslyn CodeDom 2.0.1, …) |
| SQL access | None |
| Authentication | None |
| Build | **Broken.** `Default.aspx.cs` line 1 read `claudeusing System;` (uncommitted), giving error CS1529 |
| Tests | None |

Smoke test after the revert (IIS Express, port 8081): `/`, `/About`, `/Contact` returned 200; `/About.aspx` returned 301 to `/About`; `/Regtech.csproj` and `/packages.config` returned 404.

## 2. Changes made in Phase 1

| Change | Files |
|---|---|
| Reverted the stray `claude` text (the only diff in that file) | `Default.aspx.cs` |
| Infrastructure library: EF6 6.5.2 context (initializer disabled), code-based provider config, explicit-only migrations, empty `InitialBaseline` migration, `ReguAuditMigrator`, `DatabaseHealthCheck` | `src/Regtech.Infrastructure/**` |
| AI library: `Microsoft.Extensions.AI.Abstractions` 11.0.1, `Google.GenAI` 2.2.0 (referenced, not yet used), offline `FakeChatClient`, `AiRuntimeProbe` | `src/Regtech.AI/**` |
| Tests: 13 xUnit tests (health check fail-closed and no leakage, migration apply + drift guard, fake client determinism/cancellation/streaming) | `tests/Regtech.Tests/**` |
| Health endpoint `GET /Health.ashx` (200 / 503 JSON) | `Health.ashx`, `Health.ashx.cs`, `Regtech.csproj` |
| Connection string moved to git-ignored `connectionStrings.config` via `configSource`; example committed | `Web.config`, `connectionStrings.example.config`, `.gitignore` |
| `hiddenSegments` for src/tests/docs/tools/packages/.git/.vs | `Web.config` |
| Six binding redirects required by the AI dependency graph | `Web.config` |
| jQuery CDN fallback URL changed from http to https (CDN not enabled; defence in depth) | `App_Start/BundleConfig.cs` |
| Branding: "ReguAudit AI" in title, navbar and footer (desktop), and title/heading (mobile) | `Site.Master`, `Site.Mobile.Master` |
| Projects added to the solution | `Regtech.slnx` |
| Migration runner script | `tools/Update-Database.ps1` |
| Docs | `README.md`, this file, ADR updates, `IMPLEMENTATION_STATUS.md`, `CLAUDE.md` |

**Not changed:** target framework, `packages.config`, authentication (there is none yet), deployment model, page content, routing.

## 3. ADR-0002 spike (in-process AI on net472): PASSED, with one condition

1. A throwaway inline page (`Spike.aspx`) called the official Gemini SDK inside IIS Express: `new Google.GenAI.Client(apiKey: placeholder).AsIChatClient(model)`, then read `ChatClientMetadata`. No network call was made.
2. **Without binding redirects it failed**: `FileLoadException: Microsoft.Bcl.AsyncInterfaces, Version=10.0.0.8 … manifest definition does not match`.
3. With the six redirects MSBuild suggested (MSB3247) it passed: `provider=gcp.gen_ai; model=spike-model-id; System.Text.Json=11.0.0.0; Google.GenAI=2.2.0.0`.
4. The spike files were deleted afterwards.

Conditions:
- Redirects must be maintained by hand (README, "Adding or upgrading NuGet packages").
- A live HTTPS call to Gemini (Google.Apis.Core HTTP stack) is **not yet proven**. That is a Phase 5 exit criterion and needs your API key.
- The web project can't compile against packages that only reach it through the libraries, so Web Forms code must use application-owned types (for example `AiRuntimeProbe`). That's the boundary the spec wants anyway.

## 4. Verified results (exact commands)

```text
MSBuild.exe Regtech.slnx -restore -p:Configuration=Debug
  -> Regtech.Infrastructure.dll, Regtech.AI.dll, Regtech.dll. 0 errors, 0 warnings (after redirects)

dotnet test tests\Regtech.Tests
  Passed!  - Failed: 0, Passed: 13, Skipped: 0, Total: 13 (net472)

.\tools\Update-Database.ps1
  Applying explicit migration: 202611281252205_InitialBaseline   (created database ReguAudit + __MigrationHistory)

GET /Health.ashx   -> 200 {"status":"Healthy", database: "Connected; schema up to date.", ai-runtime: Healthy}
                      (before the dev DB existed: 503, database "Database is unreachable.", with no server name or error text)
GET / /About /Contact                                  -> 200
GET /connectionStrings.config /Web.config /bin/Regtech.dll
    /src/... /tests/... /docs/... /tools/...           -> 404
Mobile UA on /  -> Site.Mobile.Master with "ReguAudit AI" heading and ViewSwitcher
```

Health latency: about 2 s on the first request (EF model build), about 5 ms afterwards.

## 5. Deviations from the approved plan

| Plan item | What happened | Why |
|---|---|---|
| Serilog in Phase 1 | **Deferred to Phase 2** | It would be another package graph to redirect, with nothing to log yet. `Trace` is used meanwhile; Phase 2 adds Serilog alongside audit events. |
| Global error page | **Deferred to Phase 2** | Goes in with the auth/session hardening (`customErrors`, cookie flags), which only makes sense once there's a login. |
| ADR-0003 named `Microsoft.EntityFramework.SqlServer` (Microsoft.Data.SqlClient) | Used EF6's built-in `EntityFramework.SqlServer` provider (System.Data.SqlClient) | No native SNI dependency to deploy in a packages.config web app. System.Data.SqlClient is supported on .NET Framework. Can be revisited if TLS 1.3 / Always Encrypted is needed. |
| Domain / Application projects | **Not created yet** | Nothing to put in them until Phase 2. Empty projects add no value. |

## 6. Known limitations

- The mobile master's `<title>` renders empty (the template already had an empty title; cosmetic).
- Tests need a reachable SQL Server. Without one, the four migration tests fail rather than skip, deliberately, so a missing database can't produce a false pass.
- `ReguAudit_Test` is left on the local instance after tests run (never dropped).
- Publishing/deployment of `connectionStrings.config` isn't handled yet (Phase 12).
- `Google.GenAI` is referenced but unused, so its DLLs only reach `bin\` once Phase 5 code uses it. Stale copies from the spike may sit in `bin\` until a clean build.
