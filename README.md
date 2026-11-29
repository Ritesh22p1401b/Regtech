# ReguAudit AI

An AI-assisted regulatory intelligence and risk-based audit platform for Indian banking (RBIA and concurrent audit), built on the existing ASP.NET Web Forms application in this repository.

> Status: **Phases 0–4 approved; Phase 5 (AI provider gateway) complete, awaiting approval.** See `docs/IMPLEMENTATION_STATUS.md`.
> The product never makes final legal, compliance or audit decisions. AI output is always a draft for human review.

## Repository layout

| Path | What it is |
|---|---|
| `Regtech.csproj` + root files | The Web Forms application (.NET Framework 4.7.2, packages.config, IIS Express). UI only; keep code-behind thin. |
| `Code/` | Web Forms support code: `ReguAuditPage` base page (sign-in gate, anti-XSRF, 404 on access denied), display helpers, navigation model. |
| `src/Regtech.Domain` | Entities, enums and pure rules (engagement workflow; regulatory dates, scope, clause segmentation; evidence statuses). netstandard2.0, no dependencies. |
| `src/Regtech.Application` | Use cases and **all authorisation** (`ReguAuditApplication` facade). The only API pages call. net472. |
| `src/Regtech.WebHost` | OWIN cookie authentication startup and sign-in helpers, so the web project never touches OWIN or Identity types. net472. |
| `src/Regtech.Infrastructure` | EF6 persistence (`ReguAuditDbContext`, migrations), ASP.NET Identity 2, hash-chained audit trail, Serilog, health checks, PDF text extraction (PdfPig), the library file store, and the evidence store, file inspection and malware-scanner integration. SDK-style, net472. |
| `src/Regtech.AI` | AI provider adapters behind `IAiProviderAdapter`, on `Microsoft.Extensions.AI`: Gemini (official Google.GenAI SDK), OpenAI-compatible, Ollama, custom HTTPS LLM (contract v1) and an offline fake. No page code touches them. |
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

### First sign-in

There is no self-registration. On a database with no users, open `/Setup` **from the server itself**. It works only while `ReguAudit.FirstRunSetupEnabled` is `true` (Debug Web.config; Release turns it off). Use it to create the first platform administrator. Then:

1. As platform administrator: **Platform administration** → create an organisation and its first organisation administrator. Platform administrators cannot see any organisation's engagements.
2. As organisation administrator: **Members** (add people with roles), then **Entities and units** (the audited entity, its category, branches and offices).
3. As audit manager or engagement partner: **Engagements** → **New engagement**, then set the business units in scope, add the team (a Reviewer is required), and move it through the workflow.

### Regulatory library (Phase 3)

The library is shared by all organisations. As platform administrator, open **Library roles** and grant an existing user **Regulatory Librarian** (prepares content) or **Regulatory Reviewer** (verifies, publishes, approves; never their own work). Then, in **Regulatory library**:

1. A librarian adds a document (or clicks **Import starter catalogue**, which creates draft metadata only), adds a version with the dates **the source states**, ticks the entity categories the source says it applies to, uploads the official PDF (text layer) or a UTF-8 `.txt`, and creates draft clauses (or transcribes them).
2. A reviewer compares each clause with the official source, verifies it, and publishes the version once every publication requirement is met.
3. Librarians propose obligations (or generate verbatim modal-verb suggestions) that cite verified clauses, and a reviewer approves or rejects them.

Only published versions whose scope includes an entity's category and whose dates overlap the engagement period appear under **Regulatory sources** on an engagement. Uploaded files go to `App_Data\library` (git-ignored, never served), or to the folder set in the `ReguAudit.LibraryStorePath` appSetting.

### Evidence workspace (Phase 4)

Open an engagement and choose **Evidence workspace**. The Lead (or a partner) works through these steps:

1. Add requests, or apply a checklist (create checklists under **Manage checklists**; the optional starter checklist has one placeholder per concurrent-audit area).
2. Edit each request to name what is needed, and assign a client contributor if the bank will upload.
3. **Send** the requests.

Client contributors see their sent requests under **My evidence requests** and upload files there; team members upload on the request page.

Every upload goes through these steps:
- Checked by extension, leading bytes and package structure.
- Hashed (SHA-256).
- Scanned for malware.
- Checked for readability.

The workspace lists missing, overdue, unreadable and quarantined evidence. A Lead, Reviewer or partner (never the uploader) accepts or rejects files, then accepts the request, marks it partially received, or rejects it. Downloads are always attachments, are re-checked against the stored hash, and are audited.

Evidence settings (`Web.config` appSettings):

| Key | Default | Meaning |
|---|---|---|
| `ReguAudit.EvidenceStorePath` | empty = `%LOCALAPPDATA%\ReguAudit\evidence` | Folder for originals. Must be outside the site folder (the site refuses to start otherwise). In IIS, give only the app-pool identity access. |
| `ReguAudit.EvidenceMaxUploadMB` | 25 | Per-file limit (the `<location>` request limits for `Evidence/Request` allow 27 MB) |
| `ReguAudit.MalwareScanner` | `Defender` | `Defender` (Microsoft Defender `MpCmdRun`) or `None` |
| `ReguAudit.DefenderPath` | empty = `C:\Program Files\Windows Defender\MpCmdRun.exe` | Scanner executable |
| `ReguAudit.RequireMalwareScan` | `false` (Release: `true`) | Refuse uploads when no scanner is configured. **A malware scanning service is a required production dependency.** |

### AI provider gateway (Phase 5)

Platform administrators manage AI providers at **AI providers** (`/Admin/Ai/`). All other users get a 404.

1. **Add a connection.** Choose Gemini, OpenAI-compatible, Ollama, Custom LLM (HTTPS) or Fake (offline). Set the endpoint and authentication, then set the credential. The credential is write-only and never shown again.
2. **Run a health check.** A connection that is missing its endpoint or credential stays **Not configured**, and nothing is contacted. Results are stored and audited. A connection is reported Healthy only when the provider actually answered.
3. **Add a model profile.** Set the provider model id, the enabled capabilities (only those the adapter implements are offered), the token limits, the timeout, the temperature, and the **allowed data classifications** (new profiles allow only Public and Synthetic test data). One profile per purpose can be the default.
4. **Send a synthetic test prompt** from the profile page. The reply is shown as draft output and is not stored.

Every call, health check and refusal is recorded at `/Admin/Ai/Logs`: who, which profile and model, the classification, the status, counts, duration and SHA-256 hashes. Prompt and reply text are never recorded. The custom-model HTTP contract is in `docs/CUSTOM_LLM_CONTRACT.md`. No live provider has been tested yet; see `docs/PHASE5_REPORT.md`.

AI settings (`Web.config` appSettings):

| Key | Default | Meaning |
|---|---|---|
| `ReguAudit.SecretStorePath` | empty = `%LOCALAPPDATA%\ReguAudit\secrets` | Folder for DPAPI-protected credential files. Must be outside the site folder (the site refuses to start otherwise). In IIS, the app pool must load its user profile, and a credential set under one Windows account cannot be read by another. |

### AI agents (Phase 6)

Open an engagement and choose **AI agents** (`/Agents/?engagement=`). Team members who are not read-only, and partners, can start a run. Pick an agent, an agent-capable profile and a task. A profile is agent-capable when it is enabled, has **Structured Output**, and allows **Confidential** data.

- Agents use only narrow tools through the normal permission checks, so they can't see anything the person who started the run can't see.
- Writes (evidence requests, programme and finding drafts) become **proposals**. They take effect only when the engagement lead or a partner approves them on the run page. Approved evidence requests are created as unsent drafts.
- An agent can ask a human a question. The run then waits until it is answered and continued.
- Text from uploaded documents is treated as untrusted data. Instruction-like text is flagged on the run and on any proposal.
- Every step, model call, citation and decision is kept with the run. The output is a draft for human review.

For an offline demonstration, create a Fake connection with a profile using model `fake-agent-script`. It is a fixed script, not an AI. See `docs/PHASE6_REPORT.md`.

### Risk-based internal audit and audit planning (Phase 7)

Choose **Risk and audit plan** (`/Risk/`), then a regulated entity.

1. **Methodology.** Create a draft:
   - The RBI (Commercial Banks – Internal Audit Function) Directions, 2026 basis is offered for commercial banks only. It seeds the para 21 factors and the para 17 matrix.
   - Other categories use the bank-policy basis.
   - Enter the thresholds, the audit frequency for each rating and the maximum interval from the bank's Board-approved policy. RBI prescribes no numbers and none are seeded.
   - Submit. An engagement partner other than the submitter records the Board / ACB approval.
2. **Universe and register.** Add branches (one click), products, processes and functions. Then add register risks, prior findings and audit coverage.
   - Only members with the Risk Manager role set the Risk Management rating. It is shown alongside, but the internal audit score never uses it.
3. **Assessment.** Score each factor and the control design and operating effectiveness (1–5).
   - The deterministic engine shows the cell, the rating, every calculation step and the formula and input hashes.
   - A manager or partner other than the preparer approves.
   - An override needs a reason and another approver's acceptance; the calculated rating is kept.
4. **Control library.** Controls become usable once someone other than the author approves them.
5. **Annual Audit Plan.**
   - Generate it from the approved assessments; the same data always gives the same plan.
   - Adjust quarters with a reason, then submit.
   - A partner other than the submitter publishes it with the Board / ACB reference. Published plans are frozen.
6. **Audit programme.** From an engagement, choose **Audit programme**.
   - Steps may cite only verified, published library clauses.
   - The engagement lead or a partner other than the preparer approves.
   - An approved agent programme proposal arrives here as a draft.

AI agents can read the register and the approved controls but cannot change any score, rating, override or plan. See `docs/PHASE7_REPORT.md`.

Anything other than sign-in, setup, the health check and static files requires sign-in. Application logs go to `App_Data\logs` (git-ignored, never served).

Health check: `GET /Health.ashx` returns 200 with JSON when the database is reachable with no pending migrations and the AI runtime loads; otherwise it returns 503. The response never includes connection strings or exception messages.

## Test

```powershell
dotnet test tests\Regtech.Tests
```

Integration tests create and migrate their own database, `ReguAudit_Test` (never the dev `ReguAudit` database, and never dropped). Point them elsewhere with the `REGUAUDIT_TEST_SQL` environment variable. The migration-reversibility test also creates a throwaway `ReguAudit_Tmp_<random>` database and drops it afterwards; the drop helper refuses any other name.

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
- AI provider credentials never live in Git, SQL tables or logs. They are set write-only at `/Admin/Ai/Connection` and kept as DPAPI-protected files outside the site (`ReguAudit.SecretStorePath`), or supplied as `REGUAUDIT_SECRET_<REF>` environment variables, which take precedence. The database holds only the reference name. See `docs/SECURITY_ASSESSMENT.md`.
