# ReguAudit AI

An AI-assisted regulatory intelligence and risk-based audit platform for Indian banking (RBIA and concurrent audit), built on the existing ASP.NET Web Forms application in this repository.

> Status: **Phase 1 (safe foundation) complete; awaiting approval for Phase 2.** See `docs/IMPLEMENTATION_STATUS.md`.
> The product never makes final legal, compliance or audit decisions. AI output is always a draft for human review.

## Repository layout

| Path | What it is |
|---|---|
| `Regtech.csproj` + root files | The Web Forms application (.NET Framework 4.7.2, packages.config, IIS Express). UI only; keep code-behind thin. |
| `src/Regtech.Infrastructure` | EF6 persistence (`ReguAuditDbContext`, migrations), health checks. SDK-style, net472. |
| `src/Regtech.AI` | AI provider layer on `Microsoft.Extensions.AI`. Currently holds only the offline `FakeChatClient` and runtime probe. |
| `tests/Regtech.Tests` | xUnit tests (net472), including SQL Server integration tests. |
| `tools/Update-Database.ps1` | Applies EF6 migrations to the dev database. |
| `docs/` | Requirements research, architecture, ADRs, status. |

`src`, `tests`, `docs`, `tools`, `packages`, `.git` and `.vs` are blocked from being served (`Web.config` → `hiddenSegments`), because the site root is also the repository root.

## Prerequisites

- Visual Studio 2026 (v18) with the ASP.NET workload, or its MSBuild
- .NET SDK 10 (for building and testing the SDK-style libraries)
- SQL Server reachable as `.` (local default instance) with Windows authentication, or adjust the connection strings below

## First-time setup

```powershell
# 1. Local connection string (git-ignored; never commit it)
Copy-Item connectionStrings.example.config connectionStrings.config

# 2. Build everything (restores PackageReference projects; packages.config is already restored in .\packages)
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" Regtech.slnx -restore -p:Configuration=Debug

# 3. Create or upgrade the dev database 'ReguAudit' (forward-only; -Script previews the SQL)
.\tools\Update-Database.ps1
```

If `packages\` is missing, run `nuget restore Regtech.slnx` first.

## Run

Press F5 in Visual Studio (IIS Express, `https://localhost:44360/`), or from a shell:

```powershell
& "C:\Program Files\IIS Express\iisexpress.exe" /path:"$PWD" /port:8081
```

Health check: `GET /Health.ashx` returns 200 with JSON when the database is reachable with no pending migrations and the AI runtime loads; otherwise it returns 503. The response never includes connection strings or exception messages.

## Test

```powershell
dotnet test tests\Regtech.Tests
```

Integration tests create and migrate their own database, `ReguAudit_Test` (never the dev `ReguAudit` database, and never dropped). Point them elsewhere with the `REGUAUDIT_TEST_SQL` environment variable.

## Adding a schema change

1. Change the model in `src/Regtech.Infrastructure`, then build.
2. Scaffold a migration (EF6 tooling from the NuGet cache; it needs a config containing a `ReguAudit` connection string):
   ```powershell
   & "$env:USERPROFILE\.nuget\packages\entityframework\6.5.2\tools\net45\any\ef6.exe" migrations add <Name> `
     --assembly src\Regtech.Infrastructure\bin\Debug\net472\Regtech.Infrastructure.dll `
     --project-dir src\Regtech.Infrastructure --root-namespace Regtech.Infrastructure `
     --migrations-config Regtech.Infrastructure.Persistence.Migrations.Configuration `
     --config Web.config --language C#
   ```
3. Review the generated `Up()`/`Down()` and run `.\tools\Update-Database.ps1 -Script` to inspect the SQL.
4. `dotnet test`. The migration test fails if the model and the latest migration drift apart.

## Adding or upgrading NuGet packages in `src/`

The web project uses `packages.config` and **does not generate binding redirects automatically**. After changing packages in `src/`, rebuild `Regtech.slnx` and copy any `MSB3247` redirect suggestions into `Web.config` → `<runtime>`. A missing redirect builds fine but fails at runtime with `FileLoadException` (shown in the Phase 1 spike, ADR-0002). Dependency DLLs reach `bin\` only once code in the library actually uses them, so new conflicts can appear the first time a package is used.

## Configuration and secrets

- `connectionStrings.config`: git-ignored, loaded via `configSource`. The example file is committed.
- API keys (Phase 5 onward) will never live in Git, ordinary SQL tables or logs. See `docs/SECURITY_ASSESSMENT.md`.
