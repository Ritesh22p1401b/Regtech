# Implementation status

| Phase | Status | Date |
|---|---|---|
| 0: Inspection & research | **Approved** | 2026-11-28 |
| 1: Safe Web Forms foundation | **Approved** | 2026-11-28 |
| 2: Organisations, engagements, identity | **Approved** | 2026-11-28 |
| 3: Regulatory library | **Approved** | 2026-11-29 |
| 4: Evidence workspace | **Approved** | 2026-11-29 |
| 5: AI provider gateway | **Approved** | 2026-11-29 |
| 6: Bounded agent workflows | **Approved** | 2026-11-29 |
| 7: RBIA risk assessment and audit planning | **Approved** | 2026-12-02 |
| 8: Banking audit procedures and workpapers | **Approved** | 2026-12-02 |
| 9: Transaction imports, audit analytics and sampling | **Approved** | 2026-12-02 |
| 10: Audit findings, remediation and report generation | **Approved** | 2026-12-02 |
| 11: Synthetic test data and validation | **Approved** | 2026-12-02 |
| 12: Security, deployment and optional Azure integration | **Approved** | 2026-12-03 |

## Phase 12: Security, deployment and optional Azure integration

Details, schema changes and verified results are in `PHASE12_REPORT.md`. The design and decisions H1–H14 are in `PHASE12_DESIGN.md`; the hardening and agent leakage review is `PHASE12_SECURITY_REVIEW.md`. Hosting decision D10: on-premises IIS. Nothing was provisioned or deployed.

**Done (verified 2026-12-03):**
- TOTP MFA with recovery codes and replay protection, absolute session limit, response headers, generic error page, security posture with enforcement (`/Admin/Security`), user MFA administration (`/Admin/Users`), on-demand audit-chain verification.
- Least-privilege SQL roles (`tools/sql/Grant-ReguAuditApp.sql`), backup/restore scripts and `ReguAuditOps verify`, Release publish profile.
- Three agent data leaks fixed (Restricted totals and file names withheld above the profile).
- Deployment, rollback, operations, backup/DR, costs and known-limitations documents.
- MSBuild: 0 errors, 0 warnings. `aspnet_compiler` precompiles every page.
- `dotnet test`: **656 passed, 0 failed** (63 more than Phase 11). Mutation checks: 4/4 caught.
- Migration `Phase12_Security` applied to `ReguAudit`.
- IIS Express end to end: **231/231** (Debug); published Release site over HTTPS: **17/17**. Backup → restore → verify on `ReguAudit_E2E`: OK (chain 215 events, 14/14 evidence files).

**For approval:** see section 4 of `PHASE12_REPORT.md`: not deployed to a real IIS server, CSP `unsafe-inline`, no QR code, no retention disposal, DPAPI keys tied to one server.

Phase 12 was approved on 2026-12-03.

## Phase 11: Synthetic test data and validation

Details, schema changes and verified results are in `PHASE11_REPORT.md`. The design and decisions V1–V5 are in `PHASE11_DESIGN.md`. The actual-versus-expected scorecard is `PHASE11_SCORECARD.md`.

**Done (verified 2026-12-02):**
- Watermarked synthetic pack with a hand-written ground-truth manifest (P1–P10, 11 clean controls, counts, totals, hashes); `ValidationRunTests` runs the complete flow and writes the scorecard.
- Rules `LOAN-SANCTION-EVIDENCE`, `LOAN-SANCTION-AUTHORITY`, `KYC-FIELDS`; datasets `LoanSanctions`, `CustomerKyc` (`datasets-2`); finding citations must apply to the engagement (stale clauses refused).
- MSBuild: 0 errors, 0 warnings. `aspnet_compiler` precompiles every page.
- `dotnet test`: **593 passed, 0 failed**. Scorecard: precision 1.00, recall 1.00, 16/16 locations, 10/10 populations.
- Migration `Phase11_Validation` applied to `ReguAudit`. Mutation checks: 3/3 caught.
- IIS Express end to end: **198/198** checks. Audit hash chains intact: `ReguAudit_E2E` 197 events, dev `ReguAudit` 672 events.

**For approval:** see section 4 of `PHASE11_REPORT.md`: no real-model accuracy figures, field extraction in the harness only, no performance evaluation.

Phase 11 was approved on 2026-12-02.

## Phase 10: Audit findings, remediation and report generation

Details, schema changes and verified results are in `PHASE10_REPORT.md`. The design and decisions F1–F6 are in `PHASE10_DESIGN.md`.

**Done (verified 2026-12-02):**
- Domain (`Regtech.Domain/Findings`: `FindingRules` `finding-rules-1`, `ReportTemplates` `report-templates-1`), `FindingService` (findings, review, escalation record, issue, responses, remediation, closure, tracker, reports), agent tools `list_findings`, `draft_report_summary`, `draft_remediation_action`; approved finding proposals now create AI-suggested draft findings.
- Pages: `/Findings/`, `/Findings/Finding`, `/Findings/Report`, `/Findings/Mine`, `/Findings/Tracker`, a link on the engagement page and nav entries on both master pages.
- MSBuild: 0 errors, 0 warnings, no new binding redirects. `aspnet_compiler` precompiles every page.
- `dotnet test`: **575 passed, 0 failed** (40 more than Phase 9).
- Migration `Phase10_Findings` (schema `fnd`, CHECKs for four-eyes, escalation, closure and signing) applied to `ReguAudit`.
- Mutation checks: 3/3 caught.
- IIS Express end to end: **175/175** checks on a fresh `ReguAudit_E2E` database.
- Audit hash chains intact: `ReguAudit_E2E` 141 events, dev `ReguAudit` 672 events.

**For approval:** see section 4 of `PHASE10_REPORT.md`: HTML-only report output, date-dependent overdue markers in the report, no evidence picker for verification yet, and escalation is a record only.

Phase 10 was approved on 2026-12-02.

## Phase 9: Transaction imports, audit analytics and sampling

Details, schema changes and verified results are in `PHASE9_REPORT.md`. The design and decisions T1–T11 are in `PHASE9_DESIGN.md`.

**Done (verified 2026-12-02):**
- Domain (`Regtech.Domain/Analytics`: `DatasetCatalogue` `datasets-1` with 12 datasets, `FieldParser`, `AnalyticsRules` `analytics-engine-1` with 12 rules, `PopulationSampler` `risk-strata-1`, `TriageEngine` `mad-z-1`), `TabularReader` (CSV and XLSX, no new package), `AnalyticsService`, and the agent tool `summarise_transaction_population` (read-only).
- Pages: `/Analytics/`, `/Analytics/Import`, `/Analytics/Run`, `/Analytics/Sample`, plus a link on the engagement page.
- MSBuild: 0 errors, 0 warnings, no new binding redirects. `aspnet_compiler` precompiles every page.
- `dotnet test`: **535 passed, 0 failed** (81 more than Phase 8). All 28 hand-written fixture scenarios match exactly, which meets the exit criterion: TEST-001…010 planted cases are found at the exact rows and the clean controls are not flagged.
- Migration `Phase9_Analytics` previewed: only `ana` objects. Applied to `ReguAudit`; one CHECK constraint on dev was widened by hand to match the edited migration (see the report).
- Mutation checks: 2/2 caught. The four-eyes mutation survived at first; the missing test was added.
- IIS Express end to end: **122/122** checks on a fresh `ReguAudit_E2E` database.
- Audit hash chains intact: `ReguAudit_E2E` 116 events, dev `ReguAudit` 672 events.

**For approval:** see section 5 of `PHASE9_REPORT.md`: TEST-011 and TEST-013 are not covered, dataset 12 was added, the triage signal is unvalidated (precision 0/2 on the fixtures), and the policy parameters and limits.

Phase 9 was approved on 2026-12-02.

## Phase 8: Banking audit procedures and workpapers

Details, schema changes and verified results are in `PHASE8_REPORT.md`. The design and decisions W1–W11 are in `PHASE8_DESIGN.md`.

**Done (verified 2026-12-02):**
- Domain (`Regtech.Domain/Workpapers`: `SamplingEngine` `seeded-sha256-1`, `WorkpaperRules`, `ConcurrentAuditRules`, para 11 starter), `WorkpaperService`, agent tools `list_workpapers` / `draft_workpaper_narrative`.
- Pages: `/Audit/Procedures`, `/Audit/Procedure`, `/Audit/Auditors`, `/Engagements/Workpapers`, `/Engagements/Workpaper`. There is a Workpapers link on the engagement page and a nav entry on both master pages.
- Fix: `GetWorkpaper.CanSignOff` now also excludes the person who recorded physical verification, matching `SignOffWorkpaper`.
- MSBuild: 0 errors, 0 warnings, no new binding redirects. `aspnet_compiler` precompiles every page; a planted markup error was caught.
- `dotnet test`: **454 passed, 0 failed** (70 more than Phase 7).
- Migration `Phase8_Workpapers` previewed: only `wp` CREATE/ALTER statements, plus the `agent.Approvals` kind CHECK constraint widened to 1–5 (drop and re-add, no data change). Applied to `ReguAudit`.

- Mutation checks: 3/3 caught (branch tenure limit, sampling seed, author approving their own procedure).
- IIS Express end to end: **80/80** checks on a fresh `ReguAudit_E2E` database, using test accounts created through the app.
- Audit hash chains intact: `ReguAudit_E2E` 95 events, dev `ReguAudit` 672 events.

**For approval:** see section 5 of `PHASE8_REPORT.md` (W1–W11, the tenure and age readings, AI narrative adoption).

Phase 8 was approved on 2026-12-02.

## Phase 7: RBIA risk assessment and audit planning

Details, schema changes and verified results are in `PHASE7_REPORT.md`. The regulatory basis, decisions R1–R13, permissions and pages are in `PHASE7_DESIGN.md`.

**Verified on 2026-11-29:**
- MSBuild: 0 errors, 0 warnings, no new binding redirects.
- `dotnet test`: **384 passed, 0 failed** (53 more than Phase 6). These cover engine reproducibility, formula version, entity applicability, permissions (including tenant isolation) and workflows.
- Exit criteria met:
  - The methodology is seeded from the RBI 2026 matrix (para 17, from the official HTML text) for commercial banks only.
  - Same inputs give the same score, formula hash and inputs hash.
  - The AAP needs partner publication with a Board / ACB reference.
- Five mutation checks were caught.
- Migration `Phase7_RiskPlanning` previewed (only `risk` CREATE/ALTER statements, no DROP/DELETE), then applied to `ReguAudit`.
- IIS Express end to end: 46/46 checks (one check corrected after the first run; see the report).
- Dev audit hash chain intact (672 events).

**Regulatory content:** no frequencies, maximum interval or thresholds are taken from RBI, because the directions prescribe none. They must come from the bank's Board-approved policy. The RBI PDF and matrix image have still not been compared.

**For approval:** see section 5 of `PHASE7_REPORT.md` (formula and scale, default thresholds, the cell G surprise-testing reading, applicability, agent programme drafts).

Phase 7 was approved on 2026-12-02.

## Phase 6: Bounded agent workflow foundation

Details, schema changes and verified results are in `PHASE6_REPORT.md`. The design, decisions A1–A14, the tools and the agents are in `PHASE6_DESIGN.md`. The runtime choice is in ADR-0005 (**Proposed, needs approval**).

**Verified on 2026-11-29:**
- MSBuild: 0 errors, 0 warnings, no new binding redirects.
- `dotnet test`: **331 passed, 0 failed** (47 new).
  - Exit criteria met: tool calls cannot exceed the user's permissions (permission, surfaced-reference and tenant tests), and an injection document plus an obedient model writes nothing (only a flagged, pending proposal).
- Three mutation checks were caught: surfaced-reference rule, allow-list, approver check.
- Migration `Phase6_AgentWorkflows` previewed (only `agent` CREATE/ALTER statements), then applied to `ReguAudit`.
- IIS Express end to end: 34/34 checks, using the offline `fake-agent-script` model.
- Dev audit hash chain intact (566 events).

**Integrations:** no live model has run an agent. Only mocks (custom contract and Gemini wire format) and the offline script were used.

**For approval:**
- ADR-0005: in-house bounded loop instead of Microsoft Agent Framework.
- In process (ADR-0002), not a separate service.
- Runs execute inside the web request, in 240-second slices.
- The initiator may approve their own run's proposals if they are the lead or a partner.
- Limited agents until Phases 7 and 9.
- New `list_evidence_files` tool and evidence text extraction.

Phase 6 was approved on 2026-11-29.

## Phase 5: Provider-neutral AI gateway

Details, schema changes, reversal and verified results are in `PHASE5_REPORT.md`. The compatibility check, design and decisions G1–G16 are in `PHASE5_DESIGN.md`. The custom-model wire contract is in `CUSTOM_LLM_CONTRACT.md`.

**Verified on 2026-11-29:**
- Compatibility: Google.GenAI 2.2.0 and Microsoft.Extensions.AI 11.0.1 run in process on net472 (ADR-0002 Option A). No separate AI service was needed, and there were no new binding-redirect suggestions.
- MSBuild: 0 errors, 0 warnings.
- `dotnet test`: **284 passed, 0 failed** (91 new).
- Migration `Phase5_AiGateway` previewed (only `ai` CREATE/ALTER statements), then applied to `ReguAudit`. Reversibility is tested on a temporary database.
- IIS Express end to end: 36/36 checks on the third run. Earlier runs found a real bug (async pages returned 500 instead of 404 on access denial, now fixed) plus script errors; all are listed in the report.
- Dev audit hash chain intact (413 events).
- Three mutation checks were caught.

**Integrations:**
- **No live provider has been contacted.** No Gemini key is configured (D6), Ollama is not installed (D7), and no custom endpoint exists (D8).
- Gemini requests are verified against a mock of the SDK's HTTP traffic only. The SDK is confirmed to load and run inside IIS, against a loopback endpoint.
- The custom LLM adapter shows **Not configured** until an endpoint and credential are supplied.
- Secrets are held as DPAPI files under `%LOCALAPPDATA%\ReguAudit\secrets`, or in `REGUAUDIT_SECRET_<REF>` environment variables. The database holds only the reference name.

Phase 5 was approved on 2026-11-29.

## Phase 4: Audit document and evidence workspace

Details, schema changes, reversal and verified results are in `PHASE4_REPORT.md`. The design, decisions E1–E12 and the permissions are in `PHASE4_DESIGN.md`.

**Verified on 2026-11-29:**
- MSBuild: 0 errors, 0 warnings.
- `dotnet test`: **193 passed, 0 failed**.
- Migration `Phase4_EvidenceWorkspace` applied to `ReguAudit`. The rollback was previewed as a script, and reversibility is tested on a temporary database.
- IIS Express end to end: 33/33 checks (one was re-verified after correcting a script error).
- Dev audit hash chain intact (323 events).
- Two mutation checks were caught.

**Exit criteria met:**
- Upload and download authorisation is enforced on the server and tested, including cross-tenant and client-contributor cases.
- The SHA-256 is recorded at upload and checked again before every download.
- Missing, overdue and unreadable evidence is listed on the workspace.

**Integrations:**
- Microsoft Defender command-line scanning is live on this machine and verified against a clean file. A production malware scanning service is a **required deployment dependency**: Release refuses uploads without one.
- Local file store under `%LOCALAPPDATA%\ReguAudit\evidence`, outside the web root, behind `IEvidenceStore` (Azure Blob can be added later).
- No AI calls; Gemini is still not configured.

Phase 4 was approved on 2026-11-29.

## Phase 3: Versioned regulatory library

Details, schema changes, reversal and verified results: `PHASE3_REPORT.md`. Design, decisions R1–R11 and permissions: `PHASE3_DESIGN.md`.

Verified (2026-11-28): MSBuild 0 errors / 0 warnings; `dotnet test` **94 passed, 0 failed**; migration `Phase3_RegulatoryLibrary` applied to `ReguAudit` (rollback previewed, reversibility tested on a temporary database); IIS Express end-to-end 37/37 Phase 3 checks plus the Phase 2 script (22 passed, 1 skipped, 0 failed); dev audit hash chain intact (258 events); two mutation checks caught.

Exit criterion met: each clause traces to document + version + page/para (with file and text SHA-256), and superseded or repealed versions are flagged by date.

Integrations: PdfPig 0.1.16 text extraction live (no OCR); file store under `App_Data\library`; no AI calls (Gemini still not configured).

Needs a decision: **R1**, the library is platform-wide rather than per tenant. No real RBI/ICAI content has been published. The starter catalogue (draft metadata only) can be imported from `/Library/`.

Phase 3 was approved on 2026-11-29.

## Phase 2: Organisations, entity profiles, engagements, identity

Details, schema changes, reversal and verified results: `PHASE2_REPORT.md`. Design and permission matrix: `PHASE2_DESIGN.md`.

Verified (2026-11-28): MSBuild 0 errors / 0 warnings; `dotnet test` **57 passed, 0 failed**; migration `Phase2_TenancyEngagementsIdentity` applied to `ReguAudit` and proven reversible on a temporary database; IIS Express end-to-end flow 24/24 checks; dev audit hash chain intact.

Exit criterion met: cross-tenant access fails closed (18 operations x 3 roles, plus a mutation check), and every write produces an audit event.

Integrations: SQL Server live; ASP.NET Identity 2 + OWIN cookie auth live (local accounts only, no MFA yet); Serilog file logging to `App_Data\logs`; Gemini still not configured.

Phase 2 was approved on 2026-11-28.

## Phase 1: Safe Web Forms foundation

Details: `BASELINE_REPORT.md`.

Completed:
- Baseline build fixed (reverted the stray `claude` text in `Default.aspx.cs`).
- `src/Regtech.Infrastructure` (EF6 6.5.2, explicit-only migrations, `InitialBaseline`, database health check).
- `src/Regtech.AI` (Microsoft.Extensions.AI 11.0.1, offline `FakeChatClient`, runtime probe; Gemini SDK referenced).
- `tests/Regtech.Tests` (xUnit 2.9.3, net472).
- `GET /Health.ashx` (JSON, 200/503, no detail leakage).
- Git-ignored `connectionStrings.config`; `hiddenSegments` for non-web folders; binding redirects; https CDN path; branding on both master pages.
- `tools/Update-Database.ps1`, `README.md`.
- ADR-0002 spike passed (Gemini SDK loads in the IIS net472 host once binding redirects are added).

Verified results (2026-11-28):
- `MSBuild Regtech.slnx -restore -p:Configuration=Debug`: success, 0 warnings, 0 errors.
- `dotnet test tests\Regtech.Tests`: **13 passed, 0 failed**.
- Dev database `ReguAudit` created by migration `202611281252205_InitialBaseline`.
- `/Health.ashx` returned 200 Healthy; `/`, `/About`, `/Contact` returned 200; config/source/docs/bin paths returned 404.

Integrations:
| Integration | State |
|---|---|
| SQL Server (local `.`) | **Live**, verified |
| Microsoft.Extensions.AI runtime | **Live in-process** (offline fake client only) |
| Gemini | **Not configured.** SDK load verified; no network call made |
| Custom LLM / Ollama / OpenAI | Not started (Phase 5) |

Deviations: Serilog and the global error page moved to Phase 2; EF provider is System.Data.SqlClient (ADR-0003 amendment); Domain/Application projects deferred until they have content.

Known limitations: mobile `<title>` empty (inherited from the template); integration tests require local SQL Server; `ReguAudit_Test` persists; deployment of `connectionStrings.config` not yet designed.

Still open from Phase 0: read the RBI PDFs (risk-matrix image), repeal circular Id=13663, the SFB/PB/UCB/LAB texts and the ICAI terms; the TeamMate page. (The master spec and phase prompts, 28 Nov versions, were added to `docs/` on 2026-12-02.)

Phase 2 was approved on 2026-11-28 and is now complete (above).
