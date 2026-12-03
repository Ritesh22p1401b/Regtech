# Architecture Options

Status: Phase 0 draft, awaiting approval. Date: 2026-11-28. Nothing in the application has been changed.

## 3. Package / framework compatibility (verified against the nuget.org API, 2026-11-28)

The key finding changes the spec's assumption in §22.8: **the modern Microsoft AI stack does run on .NET Framework 4.7.2.**

| Package | Latest stable | Targets | Usable from net472? |
|---|---|---|---|
| Microsoft.Extensions.AI / .Abstractions | 11.0.1 | net462, netstandard2.0, net8–11 | **Yes (native net462 build)** |
| Microsoft.Agents.AI (Agent Framework) | 1.28.0 | **net472**, netstandard2.0, net8–10 | **Yes (native net472 build)** |
| Google.GenAI (official Gemini SDK) | 2.2.0 | netstandard2.0, net8.0 | Yes, via netstandard2.0. Depends on Google.Apis.Auth, M.E.AI.Abstractions, System.Text.Json 10 |
| OpenAI (official) | 2.15.0 | netstandard2.0, net8/10 | Yes |
| OllamaSharp | 5.5.2 | netstandard2.0/2.1, net8–10 | Yes |
| EntityFramework (EF6) | 6.5.2 | net40/45, netstandard2.1 | **Yes.** Use with `Microsoft.EntityFramework.SqlServer` 6.5.2 (Microsoft.Data.SqlClient provider) |
| Microsoft.EntityFrameworkCore.SqlServer | 11.0.0 | net11.0 only | **No** |
| Microsoft.Data.SqlClient | 8.0.0 | net462, netstandard2.0, net10 | Yes |
| Dapper | 2.1.100 | net461, netstandard2.0 | Yes |
| Hangfire.Core / .SqlServer | 1.8.25 | net451/46, netstandard2.0 | Yes (durable background jobs on SQL Server) |
| Microsoft.AspNet.Identity.Owin | 2.2.4 | net45 | Yes (maintenance mode) |
| Microsoft.Owin.Security.OpenIdConnect | 4.2.3 | net45 | Yes (Entra ID / OIDC) |
| DocumentFormat.OpenXml | 3.5.1 | net46, netstandard2.0 | Yes (DOCX/XLSX) |
| ClosedXML | 0.105.1 | netstandard2.0 | Yes |
| CsvHelper | 34.1.0 | net47, netstandard2.0 | Yes |
| Serilog | 4.4.0 | net462/471, netstandard2.0 | Yes |
| UglyToad.PdfPig | no stable release found | — | **To check** (PDF text with page coordinates) |

**The real risk is dependency plumbing, not API support.** A `packages.config` web project consuming the netstandard2.0 / System.Text.Json 10 / Microsoft.Bcl.* dependency graph needs many binding redirects in `Web.config`, and web projects don't generate them automatically. This needs a time-boxed spike before we commit (ADR-0002).

---

## 4. Architecture options

### Option A — In-process modular monolith (recommended, pending the spike)

```
┌────────────────────────── IIS / IIS Express (net472) ──────────────────────────┐
│ Regtech (Web Forms UI: pages, master, code-behind — thin)                      │
│    │ calls                                                                     │
│ Regtech.Application  (use cases, authorisation policies, DTOs)  net472/ns2.0   │
│    │                                                                           │
│ Regtech.Domain       (entities, risk-matrix calculators, rules) netstandard2.0 │
│    │                                                                           │
│ Regtech.Infrastructure (EF6 → SQL Server, file store, Hangfire, audit log)     │
│ Regtech.AI           (IChatClient adapters: Gemini, Ollama, OpenAI-compatible, │
│                       Custom; capability registry; execution records)          │
└───────────┬───────────────────────────────┬───────────────────────┬────────────┘
            │ SQL (TLS)                     │ HTTPS                 │ HTTP(S)
     SQL Server (MSSQLSERVER)        Gemini API (external)   Ollama / custom LLM
     + evidence store outside webroot                          (private network)
```

- Web Forms stays the only UI. No ASP.NET Core or React (§22.1).
- Domain logic lives in testable class libraries, not code-behind. Tests use xUnit/MSTest on net472 via the .NET SDK.
- The `Regtech.AI` contract is HTTP-ready, so it can be lifted out (Option B) later without changing callers.
- Long-running work (OCR, extraction, analytics, agent runs) goes to **Hangfire with SQL Server storage**, not page requests or `QueueBackgroundWorkItem`.

### Option B — Web Forms + separate internal AI service (.NET 10 ASP.NET Core)

Use this if the Option A spike fails, or if isolation is needed: separate deployment, separate egress controls, credentials kept away from the web tier. Costs: a second deployable, service-to-service auth, and a duplicated audit trail. Keep it as the fallback.

### Option C — Python FastAPI sidecar (later, Phase 9+)

Only for ML/OCR where Python is clearly better (Isolation Forest, layout extraction). Python isn't installed yet. Not needed for the MVP's deterministic tests.

**Rejected:** migrating to ASP.NET Core / Blazor / React now (§22.1 forbids it without an ADR; there is no business case yet).

---

## 5. Database domain map (proposed, nothing created)

New database `ReguAudit` on the local `MSSQLSERVER`. All tables carry `OrganisationId`, UTC timestamps, `RowVersion`, and `CreatedBy`/`UpdatedBy` where mutable.

| Schema | Tables (first cut) | Phase |
|---|---|---|
| `org` | Organisations, RegulatedEntities (entity class: Commercial/SFB/PB/LAB/UCB/RRB/NBFC), Branches/BusinessUnits, OrganisationUsers, Roles, Permissions, EngagementAccess | 2 |
| `audit` | Engagements, AuditPeriods, AuditPlans, AuditPlanItems, AuditProcedures (versioned), ProcedureExecutions, Workpapers, Findings, ManagementResponses, RemediationActions, Approvals | 2, 7–10 |
| `reg` | Jurisdictions, Regulators, RegulatoryDocuments, DocumentVersions (hash, issue/effective/updated-as-on, superseded-by), Clauses (para ref, verbatim vs summary flag), Obligations, ApplicabilityRules, ObligationReviews | 3 |
| `risk` | RiskMethodologies (versioned, e.g. "RBI IAF 2026 3×3 matrix"), RiskParameters, RiskAssessments, RiskAssessmentFactors, Controls, ControlVersions, ObligationControlMappings | 7 |
| `evid` | EvidenceRequests (PBC, 11-state status), EvidenceFiles (SHA-256, signature-sniffed MIME, storage key, classification), EvidenceFileVersions, EvidenceLinks, Extractions, ExtractedFacts (source locator: page/sheet/cell/row) | 4 |
| `data` | DataImports (hash, row counts, control totals), ImportRejects, staged transaction tables, AnalyticsRuns, TransactionExceptions | 9 |
| `ai` | ProviderConfigurations (**secret reference only**), ModelProfiles, ModelCapabilities, PromptVersions, AIExecutionRecords, ToolExecutionRecords, AIFeedback | 5–6 |
| `sec` | AuditEvents (append-only, hash-chained), AccessEvents, SecurityEvents, RetentionPolicies | 2 |

Migrations: EF6 code-first migrations under source control (or DbUp SQL scripts; see ADR-0003). **No schema is created until Phase 1 is approved.**

---

## 6. AI provider abstraction design

Build on `Microsoft.Extensions.AI` (`IChatClient`, `IEmbeddingGenerator`) instead of re-inventing it, and add a thin application-owned layer:

```csharp
// Regtech.Application (no vendor types)
public interface IModelProfileResolver {           // policy + capability gate
    Task<ResolvedModel> ResolveAsync(string useCase, DataClassification cls,
        ModelCapabilities required, CancellationToken ct);
}
public interface IAIExecutionService {             // the only entry point for features
    Task<AIResult<T>> RunStructuredAsync<T>(AIRequest req, CancellationToken ct);
}
public interface IProviderHealthService { Task<ProviderHealth> CheckAsync(Guid providerId, CancellationToken ct); }
public interface ISecretStore { Task<string> GetAsync(string secretRef, CancellationToken ct); } // never returns to UI
```

| Adapter | Implementation | Status in plan |
|---|---|---|
| Gemini | `Google.GenAI` client wrapped as `IChatClient` (check whether the SDK's own M.E.AI integration fits) | **First live adapter** (Phase 5) — needs your API key |
| Ollama | OllamaSharp (`IChatClient`) on native `/api` | Second. Needs Ollama installed or a private endpoint |
| OpenAI-compatible | `OpenAI` SDK with custom base URL | Only for endpoints that genuinely implement the API |
| Custom hosted LLM | Configurable HTTPS URL, model ID, auth scheme (API key header / bearer / mTLS) | Contract + mock tests; marked **Not Configured** |
| Azure OpenAI / Foundry | Optional | Deferred |
| No-LLM / Fake | Deterministic test double | Phase 5, used by all tests |

Rules enforced in `IAIExecutionService`: data classification vs provider approval; capability check before the run; no silent fallback (fallback only if configured, same classification, and logged); JSON-schema validation with bounded repair; an execution record (provider, model, prompt version, latency, tokens, outcome) without the raw sensitive prompt by default.

**Secrets on .NET Framework:** development uses environment variables or a `Web.config` `configSource`/`file=` include that is git-ignored. Production uses Windows DPAPI-protected config sections or an external secret manager (Key Vault via `Azure.Security.KeyVault.Secrets`, which supports netstandard2.0). The database stores `SecretReference` strings only.

---


## 7. How AI reduces auditor workload (and what stays human)

Rule throughout: **deterministic code produces every number and test result.** AI retrieves, extracts, classifies, explains and drafts. Each row names the component and phase that delivers it.

| Activity | Manual effort today | AI / automation assistance | Human keeps | Delivered by |
|---|---|---|---|---|
| Regulatory research | Reading circulars; tracking repeal and supersession | Retrieves clauses filtered by entity category and effective date; cited summaries; flags superseded versions | Applicability and interpretation | Regulatory Research agent + library (Ph 3, 6) |
| Risk assessment | Collating prior reports, MIS, supervisory findings into the risk matrix | Gathers and summarises the 9 RBI para-21 parameters per unit; proposes inherent/control ratings **with evidence** | Ratings, overrides, methodology | Risk Assessment assistant; deterministic matrix calculator (Ph 7) |
| Audit planning | Building the AAP and rationale by hand | Drafts AAP items ranked by matrix cell; flags units past their max interval; drafts rationale text | Board/ACB approval of plan | Planning agent (Ph 7) |
| PBC requests | Writing request lists, chasing clients | Generates the checklist from the 14 concurrent-audit areas / scope; drafts reminders; tracks overdue items | Sending communications; accepting evidence | Evidence workspace + Remediation agent (Ph 4, 6) |
| Document extraction | Re-keying sanction letters, statements, registers | Extracts fields/tables with page/sheet/cell references; compares against system data | Verifying extracted facts | Evidence Review agent; PdfPig/OpenXml/CsvHelper (Ph 4, 6) |
| Transaction analytics | Sample-based manual ticking | Full-population deterministic rules (duplicates, limits, timing, reconciliation); seeded sampling; LLM explains exceptions | Investigating and concluding | Analytics engine (Ph 9) |
| Control testing / loan files | Checklist walk-throughs per file | Completeness checks against the approved checklist; sanction-authority vs DoA matrix comparison | Credit and legal judgement; physical verification (**never inferred from documents**) | Loan File Review agent (Ph 8) |
| Workpapers | Writing narratives | Drafts procedure narratives from the execution record | Confirming work performed | Control Testing agent (Ph 8) |
| Findings | Drafting condition/criteria/cause/effect | Drafts from linked evidence and clauses; groups repeat issues | Facts, root cause, rating, final wording | Findings agent (Ph 10) |
| Reporting | Quarterly ACB / zone-wise reports | Assembles quarterly zone-wise summaries (CA para 23); remediation status | Sign-off | Reporting (Ph 10) |

Do not set efficiency targets from vendor claims. Measure time-on-task in the Phase 11 synthetic evaluation instead.

## 8. Is a separate modern AI service needed?

**Not on compatibility grounds.** Microsoft.Extensions.AI (net462), Microsoft Agent Framework (net472) and the Gemini/OpenAI/Ollama SDKs (netstandard2.0) can all load in this net472 application (see §3). A separate service remains the documented fallback (ADR-0002) if:
1. the Phase 1 dependency spike shows unresolvable binding conflicts in the packages.config web project; or
2. you want provider credentials and outbound LLM traffic isolated from the web tier (stronger network control); or
3. long agent runs need hosting independent of IIS app-pool recycling beyond what Hangfire gives.

The Gemini and custom-LLM adapters sit behind `IChatClient`. The custom adapter has a configurable base URL, model ID and auth scheme (API-key header, bearer token, or mTLS) and stays **Not Configured** until you supply details. Switching providers changes configuration only.
