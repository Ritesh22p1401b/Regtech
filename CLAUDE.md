# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project overview

Regtech is an ASP.NET **Web Forms** application on **.NET Framework 4.7.2** (not .NET Core/.NET 5+). It is being built into **ReguAudit AI**, an Indian banking RBIA and concurrent-audit platform, in approved phases. The phases, ADRs and status are in `docs/` (start with `docs/IMPLEMENTATION_STATUS.md`; architecture decisions are in `docs/ADRs/`). Implement one approved phase at a time and stop for approval at the end of each.

`Regtech.slnx` (XML solution format) holds:
- `Regtech.csproj`: the old-style (non-SDK) Web Forms project in the repo root, using `packages.config`. UI only.
- `src/Regtech.Domain`: netstandard2.0. Entities, enums, pure rules (`EngagementWorkflow`, `RegulatoryRules`, `EvidenceRules`). No dependencies.
- `src/Regtech.Application`: net472. Services behind the `ReguAuditApplication` facade; **all authorisation lives here**.
- `src/Regtech.WebHost`: net472. OWIN cookie-auth `Startup` (selected by the `owin:appStartup` appSetting) and `ReguAuditWeb` sign-in helpers.
- `src/Regtech.Infrastructure`: SDK-style net472 library. EF6 6.5 `IdentityDbContext`, migrations, Identity 2 user manager, hash-chained `AuditTrail`, Serilog `AppLog`, health checks.
- `src/Regtech.AI`: SDK-style net472 library. AI layer on `Microsoft.Extensions.AI` (offline `FakeChatClient` so far).
- `tests/Regtech.Tests`: xUnit, net472.

## Build and run

Build the web project with Visual Studio's MSBuild, run from a Developer PowerShell or Developer Command Prompt:

```powershell
nuget restore Regtech.slnx                                  # packages.config packages into ./packages
msbuild Regtech.slnx -restore /p:Configuration=Debug       # restore -> PackageReference for src/ and tests/
dotnet test tests\Regtech.Tests                            # needs local SQL Server; uses DB ReguAudit_Test
.\tools\Update-Database.ps1                                # apply EF6 migrations to the DB in connectionStrings.config (-Script to preview)
```

MSBuild is at `C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe` and is not on PATH in plain shells. The `dotnet` CLI can build and test the SDK-style projects in `src/` and `tests/`, but not the web project.

- The build fails early through the `EnsureNuGetPackageBuildImports` target if packages are missing, so restore first.
- To run it, use IIS Express (F5 in Visual Studio). The project URL is `https://localhost:44360/`.
- First-time setup: copy `connectionStrings.example.config` to the git-ignored `connectionStrings.config` (loaded through `configSource`; never commit it).
- `GET /Health.ashx` reports database and AI-runtime health (200/503).
- No linter is set up.

## Architecture

- **Startup**: `Global.asax.cs` → `Application_Start` calls `RouteConfig.RegisterRoutes` and `BundleConfig.RegisterBundles` (both in `App_Start/`).
- **Routing**: `Microsoft.AspNet.FriendlyUrls` is enabled with `RedirectMode.Permanent`, so pages are served without the `.aspx` extension (`/About` maps to `About.aspx`). Link to pages by their friendly URLs.
- **Mobile views**: FriendlyUrls also chooses `Site.Mobile.Master` for mobile browsers. `ViewSwitcher.ascx` lets users switch between the desktop and mobile views. Any change to `Site.Master` usually needs a matching change in `Site.Mobile.Master`.
- **Pages**: every page has three files: `X.aspx` (markup), `X.aspx.cs` (code-behind) and `X.aspx.designer.cs` (generated control fields). Pages use `MasterPageFile="~/Site.Master"` and fill `ContentPlaceHolderID="MainContent"`. When you add controls to markup by hand, also add the matching `protected` fields to the designer file.
- **New files must be registered in `Regtech.csproj`**: markup and static assets go in `<Content Include>`, and `.cs` files go in `<Compile Include>` with `<DependentUpon>`. This style of project does not pick up files by wildcard.
- **Bundling** (`System.Web.Optimization`):
  - CSS bundles are declared in `Bundle.config` (`~/Content/css` = bootstrap.css + Site.css) and referenced through `<webopt:bundlereference>` in the master page.
  - Script bundles (`~/bundles/WebFormsJs`, `~/bundles/MsAjaxJs`, `~/bundles/modernizr`) are declared in `App_Start/BundleConfig.cs` and loaded through `<asp:ScriptManager>` in `Site.Master`. The MsAjax bundle's include order matters.
  - jQuery is registered as a ScriptManager resource mapping (`"jquery"` → `Scripts/jquery-3.7.0*.js`). If you upgrade jQuery, update the version-specific paths here.
- **App shell (UI)**: signed-in pages get the sidebar layout, anonymous pages get a centred `auth-card`. Both master pages switch on `Nav.SignedIn` around one shared `MainContent`. The sidebar is `Controls/AppSidebar.ascx`, used by both masters; add new nav links there, and add icons as `<symbol>`s in it. Theme variables and components are in `Content/Site.css`. Status columns use `<%# Regtech.Code.Display.Badge(...) %>`, which encodes the label itself. `Web.config` sets `globalization fileEncoding="utf-8"` because several pages have no BOM. Both `ScriptManager`s use `AjaxFrameworkMode="Disabled"`, because no page uses ASP.NET AJAX and `MicrosoftAjax.js` registers a deprecated `unload` handler that Chrome reports. Re-enable it and add back the `MsAjaxBundle` reference only if a page needs `UpdatePanel` or `PageMethods`. Stylesheets and scripts are linked through `Regtech.Code.Assets.Url("~/...")`, which adds `?v=<file time>` so browsers never keep a stale copy. Use it for any new static file.
- **Demo data**: `tools/demo/ReguAuditDemo seed --owner <platform-admin email>` adds one synthetic firm, bank, engagement and risk dataset to the dev DB through the services. It refuses to run twice. Its frequencies are illustrative and are not RBI values. The local dev DB is `ReguAudit_Dev` (whichever DB connectionStrings.config names). It was rebuilt clean on 2026-12-03, and the old `ReguAudit` DB was left in place.
- **Front end**: Bootstrap 5.2.3 and jQuery 3.7.0 come in as NuGet content packages and are committed under `Content/` and `Scripts/`. Treat those as vendored files. Custom styles go in `Content/Site.css`.
- **Config**: `Web.config`, with `Web.Debug.config` and `Web.Release.config` transforms applied on publish. C# in pages is compiled at runtime by the Roslyn CodeDom provider (`Microsoft.CodeDom.Providers.DotNetCompilerPlatform`).
- **Libraries vs the web project**: the web project cannot compile against NuGet packages that only reach it through `src/` libraries (packages.config has no transitive references). Keep Web Forms code to application-owned types, for example `AiRuntimeProbe`, never `Microsoft.Extensions.AI` or vendor SDK types.
- **Binding redirects are manual**: web projects don't auto-generate them. After changing packages in `src/`, rebuild and copy any `MSB3247` suggestions into `Web.config` `<runtime>`. A missing redirect builds fine and then fails at runtime with `FileLoadException`. Dependency DLLs reach `bin\` only once library code actually uses them.
- **Schema changes** go only through EF6 migrations (automatic migrations are off and the DB initializer is disabled). Build a `DbMigrator` with `ReguAuditMigrator.Create(connectionString)`. EF6 otherwise binds to `name=ReguAudit` and ignores the requested target. Migration `.resx` snapshots must embed as `<Namespace>.<Class>.resources` (configured in the Infrastructure csproj).
- **Served-path safety**: the site root is the repo root. `Web.config` `hiddenSegments` blocks `src`, `tests`, `docs`, `tools`, `packages`, `.git`, `.vs`. Add any new non-web top-level folder there.
- **Pages and security**: application pages inherit `Regtech.Code.ReguAuditPage`, which provides the sign-in gate, the anti-XSRF check, `App` (per-request `ReguAuditApplication`), `Execute(...)` for showing validation errors, and `RedirectWithStatus` (post/redirect/get). Pages call only `App.*` services, never `ReguAuditDbContext`. Every service method checks tenant membership and role against the database and throws `AccessDeniedException` (rendered as 404, logged as an `AccessDenied` audit event) for both foreign and missing ids. Hiding controls in a page is advisory only. Every write calls `Audit(...)` inside `InTransaction(...)`. New cross-tenant operations need a case in `TenantIsolationTests`.
- **Web Forms gotchas**: bind controls that raise commands (`Repeater`, `GridView`) only when `!IsPostBack`, or their events never fire. Encode output: use `<%#: %>`, `Literal Mode="Encode"` and `BoundField`. `AddError` encodes text for `ValidationSummary`. Do not name a page control `Form`, `Controls` or `StatusText` (they hide base members) or a user-control method `Load`. Inside LINQ-to-Entities queries use local variables, not method calls. Link folder default pages with a trailing slash (`/Library/`): `/Library` 301-redirects. Anonymous URLs need a `<location>` allow for both the friendly path and the `.aspx` path.
- **Scripted HTTP checks from Git Bash**: set `MSYS_NO_PATHCONV=1`. Otherwise ViewState values that start with `/` get rewritten as Windows paths. With it set, give curl relative or `C:/...` output paths (it cannot write to `/c/...`).
- **Regulatory library** (`App.Library`, schema `reg`): platform-wide, not tenant data. Curators hold the Identity roles `RegulatoryLibrarian` / `RegulatoryReviewer` (granted at `/Admin/LibraryRoles`); org members read published content only. A version applies only to categories in its explicit scope, only once published, and only within its effective dates. Reviewers never verify, publish or approve their own work. Every obligation cites verified clauses of the same version.
- **Evidence workspace** (`App.Evidence`, schema `evid`): this is tenant data, owned by an engagement.
  - Client contributors reach only requests that have been sent and assigned to them (`/Evidence/Mine`). Team access follows the Phase 2 engagement rules.
  - Originals go through `IEvidenceStore` (`LocalFileEvidenceStore`, default `%LOCALAPPDATA%\ReguAudit\evidence`). The store must stay outside the site folder, and `ReguAuditWeb` refuses to start otherwise. Never write evidence under the repo or `App_Data`.
  - Upload order: allow-listed extension, then stream and hash, then signature and package check, then malware scan (`IMalwareScanner`), then readability check.
  - Downloads go only through `/Evidence/Download`, which re-verifies the SHA-256.
  - `Overdue` is derived, never stored. Nobody reviews a file they uploaded.
  - Tests use `TestWorld.As(user, new FakeScanner())`. Don't run EICAR against the real Defender scanner.
  - Don't name a page class after a `Page` member (for example `Request`); the request page class is `EvidenceRequestPage`.
- **AI gateway** (`App.Ai`, schema `ai`): providers and profiles are platform-wide and administered only by platform administrators.
  - Adapters live in `src/Regtech.AI/Providers` behind `IAiProviderAdapter`. Pages never see SDK types.
  - Credentials go only through `ISecretStore`: DPAPI files outside the site, overridden by `REGUAUDIT_SECRET_<REF>`. The database holds the reference name only. Never put a credential in SQL, logs, audit details or page output.
  - Every call goes through the gate in `AiGatewayService`: one data classification that the profile allows, enabled capabilities, the token estimate and the timeout. Each call writes an `ai.ExecutionLogs` row holding hashes and counts, never prompt or reply text.
  - `CompleteAsync` and `EmbedAsync` are `internal`, for later-phase services. Pass an engagement id so engagement access is checked.
  - Never report a provider as Healthy, or a call as successful, without a real response.
  - Tests use `TestWorld.AsAi(user, new MockProvider(...), new MemorySecretStore())`. They never contact a real provider.
  - Async pages (`Async="true"`) use `RegisterAsyncTask` and `ExecuteAsync`. `ReguAuditPage.Render` skips rendering after a denial, because async pages otherwise throw on render.
- **Agents** (`App.Agents`, schema `agent`): a bounded in-house loop (ADR-0005). The model returns one JSON action per turn through `AiGatewayService.CompleteAsync`, and the server validates and executes it.
  - Tools exist only in `AgentCatalogue` and run only through the application services (for example `EvidenceService.Agents.cs`, `RegulatoryLibraryService.Agents.cs`), with the initiator's permissions. Never add a SQL, shell, file or HTTP tool.
  - Id arguments must have appeared in earlier tool results in the same run (`ToolArguments.Reference`). Wrap every tool result with `UntrustedContent.Wrap`.
  - Write tools only create `agent.Approvals` proposals. The action executes when a lead or partner approves. Citations are re-validated against verified, published clauses.
  - `ServiceBase.InTransaction` is re-entrant: it joins an outer transaction. With no navigation properties, EF6 doesn't order inserts across tables, so save parent rows first.
  - Tests use `ScriptedModel` and `AgentWorld` (`tests/Regtech.Tests/Agents`). The Fake provider's `fake-agent-script` model is an offline script for UI checks, not an AI.
- **Risk and planning** (`App.Risk`, schema `risk`): tenant data, kept per regulated entity. Engagement programmes live here too.
  - All scoring goes through `RbiaEngine` (pure, `rbia-matrix-1`). Results store the formula hash (canonical methodology) and the inputs hash; approval re-runs the engine and refuses a mismatch. If you change the formula, bump `RbiaEngine.Version`.
  - The RBI basis (`RbiaTemplates`, paras 17 and 21) applies to commercial banks only. RBI prescribes no frequencies, maximum interval or thresholds: never seed them as RBI values.
  - Four-eyes everywhere: methodology and plan approval need a partner other than the submitter, with a Board / ACB reference. Assessment, override and control approval need someone other than the preparer, proposer or author. Database CHECK constraints enforce the same rules.
  - The Risk Management rating (`RiskManager` role only) is display-only. It never feeds the IA score.
  - Agent tools are read-only (`RiskService.Programmes.cs` helpers). No agent tool may write scores, ratings, overrides or plans.
  - Tests use `RiskWorld` (`tests/Regtech.Tests/Risk`). Its frequencies are test values.
- **Procedures and workpapers** (`App.Workpapers`, schema `wp`): procedures per organisation, workpapers per engagement, and the concurrent-auditor register per entity.
  - Procedures go Draft → Approved → Retired. Approval needs every field and a manager or partner other than the author. Changes go into a new version.
  - Sampling goes through `SamplingEngine` (seeded, reproducible). Results are human-entered or computed by amount comparison. The conclusion hash is stored at submission and must reproduce at sign-off.
  - Physical verification is recorded only by the person who did it, never by an agent or from documents. The system never says "fraud".
  - Rotation rules (`ConcurrentAuditRules`) apply to commercial banks only and report violations rather than blocking them.
  - Pages can be precompiled with `aspnet_compiler -v /Regtech -p <repo>` (no target dir) to catch markup errors.
- **Transaction analytics** (`App.Analytics`, schema `ana`): tenant data per engagement.
  - Imports read only CSV/XLSX engagement evidence through `IEvidenceStore`, re-verifying the SHA-256 before every read. There is no separate upload path.
  - Schemas are fixed in `DatasetCatalogue` (code change and version bump to add one). Dates follow the declared format and are never guessed.
  - Rejected rows stay on record and never enter rules, totals or samples. Acceptance needs control totals or a completeness note.
  - Rules live in `AnalyticsRules` (pure, versioned). An empty or unmapped input is `BlockedMissingData`, and a missing policy parameter is `NotRun`; never report either as clean. Policy parameters have no product defaults and need a source; they are never RBI values.
  - Runs store parameter and result hashes and must reproduce. Exceptions cite file, sheet and row. Dispositions are made by a reviewer, lead or partner, never the person who ran the rule.
  - Triage (`TriageEngine`) is a separate signal that never creates exceptions. It is not validated beyond synthetic fixtures.
  - Fixtures and hand-written expected results are in `tests/Regtech.Tests/Analytics/Fixtures/manifest.json` (hashes checked by a test). Change a fixture only together with its manifest entry. Tests use `AnalyticsWorld`.
- **Findings and reports** (`App.Findings`, schema `fnd`): tenant data per engagement.
  - A finding needs condition, criteria (a verified published clause or a criteria note), effect, recommendation and at least one linked record of the engagement; a cause needs the basis that established it (`FindingRules`, versioned). Links are validated against the engagement; a foreign id is denied.
  - Provenance: AI suggestions stay labelled until a team member confirms them against the evidence; only approval makes a finding final. The approver (lead or partner) is never the preparer, submitter or AI confirmer. Serious and suspected-irregularity findings need an escalation record before issue; nothing is sent.
  - Clients reach only findings issued to them (`ListMine`), never notes, links, AI drafts or escalation. Responses are appended and labelled by source; team-recorded ones say who gave them. Actions close only by verification from someone other than the implementer, or partner risk acceptance. Overdue is derived. Follow-up continues on Closed engagements; Cancelled ones are read-only.
  - Reports are built deterministically from the records with every value HTML-encoded, hashed, and signed only by an Engagement partner who neither created nor generated the version; the content must reproduce the hash at signing. Signed reports are immutable; a later signed version supersedes them. Pages show report HTML only after the hash verifies.
  - AI text never contains "fraud" or "fraudulent" (`FindingService.CheckAiWording`). Agent tools only propose; approvals create drafts that humans confirm or adopt. Tests use `FindingWorld`.
- **Synthetic validation** (Phase 11, `tests/Regtech.Tests/Validation`):
  - `SyntheticPack` generates the fictional pack in `Validation/Pack` (bank, branches, customers, loans, transactions, cash, KYC, ledger, a fictional direction in two versions). Every file starts with `SYNTHETIC TEST DATA — NOT FOR OFFICIAL USE`, so CSV imports use header row 2. Never add real Aadhaar, PAN, IFSC, account, customer or bank data; a test rejects PAN/Aadhaar/IFSC-shaped values.
  - `Pack/manifest.json` is the hand-written ground truth (planted cases P1–P10, clean controls, row counts and totals, file hashes). Never fill it from rule output. To change the pack, change the generator and the manifest together, then run `SyntheticPackTests` once with `REGUAUDIT_WRITE_PACK=1`. PDF letters are compared by extracted text (PdfPig output is not byte-stable).
  - `ValidationRunTests` runs the whole flow and writes `%TEMP%\ReguAuditTests\validation-scorecard.md`. The scripted model measures the guards, not an AI.
  - Rules `LOAN-SANCTION-EVIDENCE`, `LOAN-SANCTION-AUTHORITY` (delegation matrix `CODE=limit; …`) and `KYC-FIELDS` (required-field list) use datasets `LoanSanctions` and `CustomerKyc` (`datasets-2`). Their policy parameters have no defaults.
  - Finding citations must apply to the engagement (`RegulatoryLibraryService.ApplicableCitations`: category in scope and in force during the period). `AddClause` refuses, `ApproveFinding` re-checks, AI approvals drop inapplicable clauses.
- **Security and operations** (Phase 12, schema `sec`; hosting is on-premises IIS, see `docs/DEPLOYMENT_GUIDE.md`):
  - MFA is TOTP (`Regtech.Domain/Security/Totp.cs`) in `AccountService.Mfa.cs`. Keys are DPAPI-protected (`IAuthenticatorKeyProtector`) and recovery codes are password-hashed. Never log, audit or re-display a key or code. The password step issues only the pending-MFA cookie (`ReguAuditWeb.BeginMfaSignIn`), never the auth cookie.
  - Pages that must work without MFA when `RequireMfa` is on (enrolment, sign-out) set `AllowWithoutMfa`. Anonymous pages need `<location>` allows (as for `Account/Verify` and `Error.aspx`).
  - Session lifetime: the sign-in time is kept in the auth properties (`reguaudit.signin`). `RefreshSignIn` must keep it, or the absolute limit resets.
  - `SecurityPosture.Evaluate` is pure. Release turns on `EnforceProductionPosture`, so a Critical item makes every request 503 (`Global.asax` `Application_BeginRequest`). When adding a production-relevant setting, add a posture item and a test.
  - Release transforms (`Web.Release.config`) carry the production values. Check them with the publish profile `Properties/PublishProfiles/FolderProfile.pubxml` and `tools/e2e` `dotnet run -- release`. A publish leaves `obj\Release\...\web.config` inside the site tree, and `aspnet_compiler` then fails with ASPCONFIG: delete `obj\Release` before precompiling.
  - SQL rights: `tools/sql/Grant-ReguAuditApp.sql` (tested by `LeastPrivilegeTests`). A new schema object that the app must not modify needs a `DENY` there and a test.
  - Ops tools: `tools/ops/Backup-ReguAudit.ps1` and `Restore-ReguAudit.ps1` (they never overwrite, and the secret store is excluded) and `ReguAuditOps verify` (exit codes: 0 OK, 1 problems, 2 cannot connect). Never restore over the dev DB; restore to a new name.
  - Agent tools withhold content, totals and file names whose class is above the run's profile (`AgentTools.NameVisibility`, the population gate). A new tool that returns file-derived data needs the same check.
  - Nothing is ever disposed of: retention periods come from the bank's policy, never invented.
- **End-to-end checks**: the `tools/e2e` C# driver runs against IIS Express and a throwaway `ReguAudit_E2E` database, never the dev DB. See its README. Add each phase's checks in a `Checks.PhaseN.cs` partial. Rebuild the web project with MSBuild before running it. No Python on this machine.
- **Shell gotchas**: awk `-v` and sed mangle Windows backslash paths in content (`Regtech.csproj`!), so use the Edit tool for csproj changes. An awk `NR==FNR` guard with an empty first file swallows the whole input.
- **Domain rules**: AI output is a draft for human review. Calculations and audit tests are deterministic. Never invent regulatory provisions or results. Regulatory applicability depends on entity category (commercial bank vs SFB/PB/UCB/LAB/RRB/NBFC); see `docs/RESEARCH/REGULATORY_RESEARCH.md`.
