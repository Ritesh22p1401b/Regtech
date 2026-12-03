# Implementation Plan

Status: Phase 0 draft, awaiting approval. Date: 2026-11-28. Nothing in the application has been changed.

## 8. Phased plan with exit criteria (Web Forms roadmap, §22.10)

| Phase | Deliverable | Testable exit criteria |
|---|---|---|
| **0** (this) | Inspection, research, ADRs, plan | You approve this report and the ADRs |
| **1** Safe foundation | Revert the broken line; spike the AI package plumbing (ADR-0002); add `Domain`/`Application`/`Infrastructure` libraries plus a test project; connection string via git-ignored include; EF6 (or DbUp) baseline migration creating the `ReguAudit` DB; `/health` handler (DB check); Serilog; global error page; new nav shell in **both** master pages | `msbuild` succeeds; tests pass; migration applies to a clean DB; `/health` returns 200 with DB OK; no secrets in Git |
| **2** Orgs, engagements, identity | Auth, roles, organisations, branches, engagements, append-only audit events | Cross-tenant access tests fail closed; every write produces an audit event |
| **3** Regulatory library | Manual upload of RBI PDFs, versions, effective/superseded dates, clause segmentation with para refs, human review | Each clause traces to document + version + page/para; superseded versions are flagged |
| **4** Evidence workspace | PBC checklist (11 states), secure upload, SHA-256, duplicates, extraction status, reviewer queue | Upload/download authorisation tests; hash stable; missing/unreadable items listed |
| **5** AI gateway | Provider/profile registry, capability gate, Gemini adapter, Fake adapter, custom-LLM contract, health check, settings page | Same use case runs on Fake + Gemini by config alone (or Gemini marked unavailable if no key); secrets never in responses/logs |
| **6** Agent foundation | Agent Framework workflows, typed permission-checked tools, run history, approval gates | Tool calls cannot exceed the user's permissions (tests); injection test documents don't trigger writes |
| **7** RBIA risk & planning | Configurable methodology seeded with the RBI 2026 matrix (**after PDF check**), deterministic scoring, AAP draft + approval | Same inputs give the same score and version; plan needs approval |
| **8** Banking execution | Concurrent-audit checklist from para 11 areas, workpapers, rotation-limit checks | Rotation violations detected in tests |
| **9** Analytics & sampling | CSV/XLSX import, reconciliation, deterministic rules, seeded sampling | TEST-001…010 planted cases detected; clean cases not flagged |
| **10** Findings & reporting | Structured findings, management responses, report drafts, sign-off | Drafts labelled; sign-off requires role |
| **11** Synthetic validation | Ground-truth manifest, scorecard | Actual vs expected report produced |
| **12** Deployment hardening | Hosting, secrets, backup, monitoring docs | Reviewed; **no provisioning without approval** |

---

## 9. Unresolved decisions (need your input)

| # | Decision | My recommendation |
|---|---|---|
| D1 | In-process AI (Option A) vs separate service (Option B) | A, subject to the Phase 1 spike |
| D2 | Data access: EF6 code-first migrations vs Dapper + DbUp SQL scripts | EF6 6.5 (migrations, LINQ); Dapper for heavy analytics reads |
| D3 | Identity: ASP.NET Identity 2 (local accounts + TOTP) vs Entra ID (OIDC) vs Windows auth | Identity 2 for standalone dev/demo; keep OIDC pluggable |
| D4 | Convert the web project from `packages.config` to `PackageReference`? | Not by default; new libraries are SDK-style. Revisit if the spike shows redirect problems |
| D5 | Evidence storage location in dev (e.g. `C:\ReguAuditData\evidence`, outside the repo) | Yes, a configurable path outside the webroot |
| D6 | Gemini: a paid-tier key available? Which model IDs? | Needed before the Phase 5 live test |
| D7 | Ollama: install locally (needs a suitable GPU/RAM) or skip? | Optional; the Fake adapter covers tests |
| D8 | Custom LLM: endpoint shape, auth scheme, timeline | Contract only until you supply details |
| D9 | Target bank category for the MVP | Commercial banks (matches the 2026 Directions); SFB/PB/LAB/UCB as later packs |
| D10 | Hosting target for production (on-prem IIS vs Azure App Service) | **Decided 2026-12-03: on-premises IIS.** Azure documented as a future option only (`DEPLOYMENT_GUIDE.md` §9) |
| D11 | Commit the master spec into `docs/`? | Yes |

## 10. External configuration requirements

- Gemini API key (paid tier for anything beyond synthetic data) → env var / git-ignored include.
- SQL Server login for the app (least privilege; no `sa`). Windows auth is fine locally.
- Optional: Ollama install plus a pulled model; Python 3.12+ (Phase 9+).
- Official RBI PDFs downloaded manually for Phase 3 (no scraping).
- ICAI Guidance Note: check its terms of use before storing extracts.
