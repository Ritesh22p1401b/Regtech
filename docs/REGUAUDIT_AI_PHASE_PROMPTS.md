# ReguAudit AI — Claude Phase-by-Phase Build Prompts

These prompts are designed for the EXISTING Visual Studio ASP.NET Web Forms project. Keep `REGUAUDIT_AI_MASTER_SPEC.md` in the repository root. Claude must inspect the actual project before making changes. Do not assume .NET Framework version or convert the application.

## How to use

1. Open the existing solution/project folder in Visual Studio and open Claude Code/Claude in the terminal or the Claude integration you use.
2. Ensure Claude can read the repository files. Keep both Markdown files in the repository root.
3. Start with Phase 0. It is research and inspection only; it must not modify application code.
4. Review the research, existing-project assessment and architecture proposal. Approve the architecture before Phase 1.
5. Submit one phase prompt at a time. Do not paste all prompts in one request.
6. Review every diff, especially Web.config, database scripts, upload/storage code and authentication changes.
7. Run the existing project and tests after each phase. Commit a Git checkpoint only after verified success.
8. Claude must not migrate Web Forms to ASP.NET Core/React or provision Azure resources without explicit approval.

## Important compatibility note

Classic ASP.NET Web Forms commonly targets .NET Framework. Modern .NET AI/agent SDKs may not be compatible with that runtime. Claude must inspect the actual target framework and, if needed, propose a separate authenticated AI orchestration API while preserving the Web Forms application as the UI. Gemini and the future custom LLM must be accessed through replaceable provider adapters. A custom LLM connection can remain unconfigured until you provide its endpoint and credentials.

---

## Phase 0 — Inspect the existing project, research regulations and audit software

```text
Read `REGUAUDIT_AI_MASTER_SPEC.md` completely. You are working in an EXISTING Visual Studio ASP.NET Web Forms project. Do not create a new solution or modify application code yet.

FIRST inspect the actual repository: solution and project files, project type (Web Application vs Web Site), target .NET Framework version, language version, packages.config/NuGet references, Web.config, Global.asax, master pages, .aspx/code-behind/designer files, existing authentication, SQL Server data access, upload components, and Git status. Redact secrets. Do not infer the framework from the template name.

SECOND research using official sources and record dated citations:
- RBI Commercial Banks - Internal Audit Function Directions, 2026 (updated 1 Oct 2026).
- RBI Commercial Banks - Concurrent Audit Directions, 2026 (updated 1 Oct 2026).
- RBI 2021 RBIA circular only as historical/background where not superseded.
- ICAI Guidance Note on Audit of Banks, 2025 edition.
- Diligent Audit/AuditAI, Wolters Kluwer TeamMate AI and MindBridge official product workflows.

Determine applicability by bank/entity category, effective dates and superseded status. Do not treat every RBI direction as applying to every bank or NBFC.

THIRD produce `docs/RESEARCH/REGULATORY_RESEARCH.md`, `docs/RESEARCH/AUDIT_SOFTWARE_BENCHMARK.md`, `docs/EXISTING_PROJECT_ASSESSMENT.md`, `docs/ARCHITECTURE_OPTIONS.md`, `docs/SECURITY_ASSESSMENT.md`, `docs/IMPLEMENTATION_PLAN.md` and `docs/IMPLEMENTATION_STATUS.md`.

Explain how AI can reduce manual auditor workload across regulatory research, risk assessment, audit planning, PBC requests, document extraction, transaction analytics, control testing, workpapers, findings and reporting. Design a flexible Gemini + future custom hosted LLM adapter architecture and identify whether a separate modern AI service is needed because classic Web Forms/.NET Framework may not support current AI SDKs.

Do not add packages, create projects, change SQL schema, migrate to ASP.NET Core/React, deploy Azure or change existing files beyond the requested documentation. Present options and wait for my approval.
```

---

## Phase 1 — Establish safe baseline in the existing Web Forms application

```text
Implement Phase 1 only after I approve the Phase 0 architecture. Preserve the existing ASP.NET Web Forms project, its target framework, master page, code-behind, authentication, SQL Server connection and deployment model. Do not migrate to ASP.NET Core, MVC, Razor, Blazor or React.

Create a baseline report of current pages, navigation, dependencies, SQL access and build process. Add or update documentation and tests compatible with the actual project framework. Fix only agreed baseline issues. If test infrastructure is missing, propose the smallest compatible test setup before adding it.

Do not reset databases or overwrite existing configuration. Use redacted examples for connection strings and secure secrets. Build the existing solution and report exact commands, target framework, warnings and test results. Wait for approval.
```

---

## Phase 2 — Audit organisations, bank/company profiles and engagements

```text
Implement Phase 2 only in the existing Web Forms architecture. Add the approved organisation/entity profile and audit engagement workflow, reusing existing SQL Server schema and identity where appropriate.

Support entity category (commercial bank, other bank type, NBFC, company etc. as configured), branches/business units, jurisdiction, audit type (RBIA, concurrent audit, statutory/branch audit where scoped), audit period, objectives, scope, audit team, reviewer, status and prior audit references. Do not assume regulatory applicability from entity name alone.

Use existing Web Forms controls, master page and code-behind conventions. Add server-side validation, permission checks, parameterised SQL/approved ORM patterns, audit events and compatible tests. Document every schema change and provide a reversible migration/script. Do not change the framework or create a separate frontend. Wait for approval.
```

---

## Phase 3 — RBI/ICAI regulatory library and applicability

```text
Implement Phase 3 only. Build a versioned regulatory library for India banking audit using the Phase 0 research. Ingest official RBI and ICAI source documents/URLs with title, issuer, reference number, publication date, effective date, regulated entity scope, jurisdiction, version, amendment/supersession/repeal status and source link.

Model clauses, candidate obligations, applicability conditions, related risks/controls, expected evidence and review status. Distinguish verbatim source text from summaries and AI suggestions. Support effective-date queries for the engagement period and entity-specific applicability. Never silently apply commercial-bank directions to other entity types.

Build Web Forms pages to search/filter regulations, inspect source clauses and review/approve extracted obligations. Every AI suggestion needs source citations and human approval. Add tests for version selection, effective dates, entity scope, superseded provisions, source traceability and permissions. Do not invent legal interpretations. Wait for approval.
```

---

## Phase 4 — Audit document request, upload and evidence workspace

```text
Implement Phase 4 only. Build a first-class Audit Document & Evidence Workspace in the existing Web Forms UI. Support secure upload of PDF, DOCX, XLSX/XLS where compatible, CSV and approved image formats. Preserve original files and calculate SHA-256 hashes. Capture organisation, engagement, period, branch, checklist category, uploader, timestamp, file size, detected type, version, confidentiality class and processing/review status.

Create configurable document request checklists and statuses: Not Requested, Requested, Received, Partially Received, Processing, Needs Review, Accepted, Rejected, Unreadable, Not Applicable and Overdue. Support multiple evidence files per request. Display missing and unreadable evidence clearly.

Validate file signatures, size, content type and extension; prevent path traversal; use generated storage names; store outside executable/public web paths where feasible; enforce authorised download; add malware scanning integration or clearly mark it as a required production dependency. Do not store bank evidence in a publicly accessible folder. Use a storage abstraction so approved secure file storage/Azure Blob can be added later. Add upload/download/access audit logs and tests. Wait for approval.
```

---

## Phase 5 — Flexible AI provider gateway: Gemini and future custom LLM

```text
Implement Phase 5 only. Design a provider-neutral server-side AI gateway separate from Web Forms page code. First inspect framework compatibility. If classic .NET Framework cannot safely use required modern SDKs, implement the approved separate internal AI API service; do not force incompatible NuGet packages into the Web Forms application.

Required provider adapters: Google Gemini API; future custom hosted LLM via configurable HTTPS endpoint and authentication; optional OpenAI-compatible endpoint and Ollama adapter. The custom model may not yet be connected: implement its adapter contract, configuration placeholder, health-test interface and mock tests, and mark it Not Configured until credentials/endpoint are supplied.

Keep API keys in secure server-side secret storage, not source control, ordinary SQL tables or logs. Add model profiles, capabilities (tool calling, structured output, embeddings, streaming, file/image input), timeouts, token limits, health checks, allowed data classifications and provider execution logs. Do not assume all providers support identical features. Build admin UI using existing Web Forms patterns. Prove the architecture with mock tests; run a live Gemini test only if the user has configured credentials. Do not invent a successful connection. Wait for approval.
```

---

## Phase 6 — Agentic AI orchestrator and specialist agents

```text
Implement Phase 6 only. Add an agentic workflow layer with a coordinator and bounded specialist agents: Regulatory Research, Applicability/Obligation Mapping, Audit Planning, Risk Assessment, Evidence Review, Banking Loan File Review, Transaction Analytics, Control Testing, Findings/Reporting and Remediation Follow-up.

Use a compatible agent framework/runtime based on the Phase 0 compatibility assessment. If the Web Forms runtime is classic .NET Framework, keep orchestration in the approved separate internal API service and call it through authenticated HTTPS. Agents must use the provider gateway from Phase 5 and be switchable between Gemini and the future custom LLM without changing audit business logic.

Expose only narrow typed tools through permission-checked application services: retrieve engagement context, search approved clauses, list missing evidence, inspect document extraction, get approved controls, retrieve risk register, summarise transaction population, run an approved deterministic procedure, create draft evidence request, create draft audit programme, create draft finding and request human approval. No arbitrary SQL, shell, filesystem or unrestricted HTTP tools. Treat uploaded documents as untrusted; defend against prompt injection. Persist agent run, model, prompt version, tools, citations, status, errors and approvals. All material write actions require human approval. Add tool permission and approval-gate tests. Wait for approval.
```

---

## Phase 7 — Banking RBIA risk universe, risk assessment and audit plan

```text
Implement Phase 7 only. Model the bank's audit universe across branches, business units, products, processes and functions. Build configurable inherent risk, control design effectiveness, operating effectiveness and residual risk methodology. Risk calculations must be deterministic, versioned and explainable; AI may summarise evidence and suggest risk factors but must not silently alter approved numeric scores.

Use current applicable RBI internal-audit directions and approved bank policy, with source/effective-date references. Distinguish Risk Management function from independent Internal Audit assessment. Support risk register, prior findings, control library, risk owners, audit coverage history, risk-based audit frequency, draft audit plan and audit programme. Require human approval for risk overrides and plan publication.

Create Web Forms dashboards and review pages consistent with the existing application. Add reproducibility, formula version, entity applicability, permission and workflow tests. Wait for approval.
```

---

## Phase 8 — Banking audit procedures and workpapers

```text
Implement Phase 8 only. Build configurable audit work programmes and workpapers aligned to the selected audit type and applicable RBI/ICAI sources. Support, where relevant to the engagement: advances/loans and sanction authority, collateral/security and end-use, overdue/NPA classification review, deposits, cash and physical cash verification, KYC/AML evidence, remittances/SWIFT, clearing, suspense/parking accounts and GL/SLG reconciliation, treasury, forex, non-fund-based business, cards, employee conduct, mis-selling and compliance with RBI/bank policies.

Each procedure must define objective, regulatory/control criterion, required evidence, population, sampling method, test steps, expected result, exception conditions, source links, limitations and reviewer. AI may prepare a draft checklist, extract fields, compare values and draft workpaper narratives. Deterministic calculations and explicit procedures produce the test result. An LLM must not claim physical verification occurred from documents alone. Add source-linked workpapers, exception disposition and review/sign-off. Wait for approval.
```

---

## Phase 9 — Transaction imports, audit analytics and sampling

```text
Implement Phase 9 only. Add controlled CSV/XLSX import for general ledger, journal entries, loan accounts, repayments, deposits, cash, customer/account transaction extracts and other approved banking populations. Validate schema, column mappings, dates, currency, duplicates, row counts, control totals, rejected rows and completeness. Preserve original file, hash and source row references.

Implement deterministic procedures for debit/credit balance, duplicate transaction candidates, unusual timing, threshold/limit breaches, overdue/repayment inconsistencies, reconciliation, journal patterns, sequence gaps and approved control rules. Add reproducible risk-based sampling with documented population, sample method, size, seed and exclusions. Use statistical/ML anomaly detection only as a separately versioned triage signal with validation metrics. Never label an anomaly as fraud by itself.

Every exception links to exact file/sheet/row/transaction, rule/model version, rationale and reviewer disposition. Add clean as well as planted exception fixtures. Wait for approval.
```

---

## Phase 10 — Audit findings, remediation and report generation

```text
Implement Phase 10 only. Create evidence-linked findings with criteria, condition, cause only if established, effect/risk, recommendation, risk rating, source documents/clauses, control and procedure, management response, owner, due date, reviewer and approval status.

AI can draft observations, summarise workpapers, group repeat issues, prepare management summaries and draft remediation actions. It must not invent evidence, regulatory criteria, root causes, management responses or audit conclusions. Distinguish AI suggestions, auditor-confirmed facts and final judgements. Support reviewer comments, status workflow, remediation tracking, overdue follow-up and report templates. Final report must require authorised sign-off and include scope, period, methodology, population/sample, limitations and unresolved items. Add tests for traceability and approval. Wait for approval.
```

---

## Phase 11 — Synthetic bank/company test pack and end-to-end validation

```text
Implement Phase 11 only. Create a synthetic test environment with fictional bank branches, customers, loan accounts, transactions, cash records, KYC checklists and company ledger records. Clearly watermark generated documents `SYNTHETIC TEST DATA — NOT FOR OFFICIAL USE`. Never use real Aadhaar, PAN, account numbers, customer or confidential bank data.

Create independent ground-truth manifests for clean cases and planted exceptions: missing loan sanction evidence, sanction authority mismatch, overdue/repayment inconsistency, duplicate transaction, unreconciled GL entry, missing KYC field, cash difference, duplicate invoice, unbalanced journal and stale/superseded regulatory clause. Include exact source locations and expected outcomes.

Test the complete flow: create engagement, generate checklist, upload files, extract fields, assess completeness, retrieve applicable regulation, run procedure, create exception, draft finding, human review and generate report. Measure deterministic accuracy, precision/recall, false positives, missed exceptions, source-location accuracy, population completeness, AI citation correctness and provider failures separately. Do not claim pass unless tests run. Wait for approval.
```

---

## Phase 12 — Security, deployment and optional Azure integration

```text
Implement Phase 12 only after the existing hosting model and target framework are confirmed. Harden Web Forms upload/session/authentication, SQL access, file storage, logs, secrets, TLS, role and engagement permissions, tenant boundaries, retention and audit trails. Review prompt injection and data leakage risks in agent tools. Add backup/restore and disaster recovery guidance.

If approved, document or prepare Azure integration appropriate to the existing app: hosting for the Web Forms application, Azure SQL if selected, Blob Storage for evidence, Key Vault/managed identity where supported by the hosting architecture, monitoring and a separately hosted AI orchestration service if needed. Do not provision or deploy anything without explicit user approval of resources, region, pricing and costs. Produce deployment, rollback, monitoring, cost and known-limitations documents. Run all tests and report actual results.
```
