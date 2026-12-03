# Existing Project Assessment

Status: Phase 0 draft, awaiting approval. Date: 2026-11-28. Nothing in the application has been changed.

## 1. Existing project inspection (verified)

| Item | Finding | Evidence |
|---|---|---|
| Solution | `Regtech.slnx` (XML solution format), one project | file contents |
| Project type | **ASP.NET Web Application** (not a Web Site project). Old-style, non-SDK csproj | ProjectTypeGuids `{349c5851-…}` (Web App) + `{fae04ec0-…}` (C#) |
| Target framework | **.NET Framework 4.7.2** | `<TargetFrameworkVersion>v4.7.2</TargetFrameworkVersion>`, `Web.config` `targetFramework="4.7.2"` |
| C# language version | `/langversion:default` via Roslyn CodeDom provider 2.0.1 (runtime page compilation); MSBuild compile uses VS 18's compiler default for net472 (C# 7.3) | `Web.config` `<system.codedom>` |
| Package management | `packages.config` (14 packages: Bootstrap 5.2.3, jQuery 3.7.0, FriendlyUrls 1.0.2, Web.Optimization 1.1.3, Newtonsoft.Json 13.0.3, …) | `packages.config` |
| Hosting | IIS Express, `https://localhost:44360/`, integrated pipeline | csproj |
| Pages | Template only: `Default`, `About`, `Contact`, `Site.Master`, `Site.Mobile.Master`, `ViewSwitcher.ascx` | file listing |
| Data access | **None.** No connection strings, no EF/ADO.NET, no SQL scripts | `Web.config`, file listing |
| Authentication | **None configured** (no `<authentication>`, no OWIN, no Identity) | `Web.config`, `Global.asax.cs` |
| Upload capability | None | — |
| Logging/validation | None beyond template | — |
| `App_Data` | Empty | — |
| Secrets in config | None found | `Web.config` |
| Tests / linter | None | — |

### 1.1 Toolchain on this machine (verified)

- Visual Studio 18 Community, MSBuild at `C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe` (not on PATH in plain shells).
- .NET SDK 10.0.401 (for SDK-style class libraries/tests; it cannot build the web project itself).
- **SQL Server default instance `MSSQLSERVER` is running.** LocalDB is installed, but its automatic instance has not been created yet. `sqlcmd` is available.
- Node 24.21.0 is installed. **Python is not installed** (only the Store alias). **Ollama is not installed.**
- `nuget.exe` is not on PATH. The `packages/` folder is already restored.

### 1.2 Baseline build: currently BROKEN (verified)

```
msbuild Regtech.csproj /p:Configuration=Debug
Default.aspx.cs(2,1): error CS1529: A using clause must precede all other elements ...
```

Cause: an **uncommitted** edit changed line 1 of `Default.aspx.cs` to `claudeusing System;`. It looks like accidental typing. I have **not** fixed it, because it is your uncommitted change. Approving Phase 1 covers reverting it.

Other uncommitted changes (harmless, made by VS): `<SubType>ASPXCodeBehind</SubType>` added in the csproj, and a project `Id` added in the slnx. `CLAUDE.md` is untracked.

### 1.3 Missing inputs

- `REGUAUDIT_AI_MASTER_SPEC.md` and `REGUAUDIT_AI_PHASE_PROMPTS.md` are **not in the repository**. The spec was pasted into chat only. I recommend committing the spec as `docs/REGUAUDIT_AI_MASTER_SPEC.md` so later phases can cite it.

---

