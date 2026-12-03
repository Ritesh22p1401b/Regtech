# Phase 6 report: bounded agent workflow foundation

Design, decisions A1–A14, the tools table and the agents table are in `PHASE6_DESIGN.md`. The runtime choice is in `ADRs/ADR-0005-bounded-agent-orchestrator.md` (Proposed; needs approval).

## 1. What was built

- **Agents (`App.Agents`, schema `agent`).** A coordinator and ten specialists: Regulatory Research, Applicability/Obligation Mapping, Audit Planning, Risk Assessment, Evidence Review, Loan File Review, Transaction Analytics, Control Testing, Findings/Reporting and Remediation Follow-up. Each has a fixed tool allow-list and a versioned prompt (`key@revision`). Agents whose data arrives later (controls and risk register in Phase 7, transaction populations in Phase 9) are marked **limited**. Their tools answer "not available" instead of returning data.
- **Orchestrator.** A bounded in-house loop in `AgentService`. Each turn is one gateway call with structured output, and the model replies with exactly one JSON action (`call_tool` or `final`). The server validates and executes the action, and persists the step before the next call.
  - Step budget: 8 per run, or 16 for the coordinator, including its children.
  - Delegation goes one level deep.
  - After 2 consecutive invalid replies the run fails.
  - Each request is a 240-second slice; when it ends, the run pauses as Ready and can be continued.
- **Provider switching.** Agents call only the Phase 5 gateway (`CompleteAsync`), so the profile decides between Gemini, the custom LLM or any other adapter. Tests run the same script on Gemini and the custom contract and get the same outcome.
- **Tools.** 14 narrow typed tools, each going through permission-checked application services:
  - `get_engagement_context`, `search_approved_clauses`, `list_missing_evidence`, `list_evidence_files`, `inspect_document_extraction`
  - `get_approved_controls` and `retrieve_risk_register` (Phase 7), `summarise_transaction_population` (Phase 9)
  - `run_approved_procedure` (deterministic: evidence status summary, clause applicability)
  - `create_draft_evidence_request`, `create_draft_audit_programme`, `create_draft_finding`, `request_human_approval`, `delegate`

  There is no SQL, shell, filesystem or HTTP tool.
- **Permissions.**
  - Tools run with the permissions of the person who started the run, and only that person can continue it.
  - Starting a run needs a non-read-only team member or a partner, on an active engagement.
  - Every id argument must have been returned by an earlier tool result in the same run (the surfaced-reference rule). Underneath that, the services re-check engagement access.
- **Approvals.**
  - All write tools create **proposals** (`agent.Approvals`). Nothing is written until an engagement lead or partner approves; rejecting needs a reason.
  - Approving an evidence request creates it as an unsent draft (Not requested), in the approver's transaction, with audit events.
  - Programme and finding drafts are kept on the approval until their modules exist (Phases 7 and 10).
  - `request_human_approval` pauses the run until a lead, partner or reviewer answers. The answer is fed back to the model.
- **Prompt injection.**
  - Every tool result is wrapped in untrusted-data markers. The document cannot forge the markers, and control characters are stripped.
  - The system prompt states that this content is data, not instructions.
  - A detector flags instruction-like text on the step, the run and any later proposal, so the approver sees the warning.
  - The structural controls (allow-list, surfaced ids, approval gate) hold whatever the model does.
- **Citations.** Only clause ids returned in the run (or in its children) are kept, and each is re-checked as Verified in a Published version. Everything else is dropped and counted.
- **Evidence extraction.** Text is extracted on demand from PDF, CSV and DOCX, after a SHA-256 re-check. Each read is audited. XLSX, XLS and images are deferred to Phase 9 (OCR).
- **Persistence.** The run records the agent, prompt version and hash, provider, model, status and reason, step count and budget, highest classification, final draft, citations and the injection flag. Each step records the tool, arguments, result, outcome and a link to its `ai.ExecutionLogs` row.
- **Classification.** Engagement data counts as Confidential. Reading a Restricted file raises the run's class, and Restricted content is withheld unless the profile allows Restricted. Agent profiles need Structured Output and Confidential.
- **UI.**
  - `/Agents/?engagement=` shows pending proposals, a start form, the runs and the catalogue.
  - `/Agents/Run?id=` shows the status, injection warning, draft, citations, approve/reject, child runs and the full step trace, with all text encoded.
  - The engagement page links to the agents workspace.
- **Offline model.** The Fake provider has a new model, `fake-agent-script`. It is a deterministic script, labelled as "not an AI", for the UI and the end-to-end test.
- **Other changes.** `ServiceBase.InTransaction` is now re-entrant, so approving can call `EvidenceService.CreateRequest` inside one transaction.

## 2. Schema changes (migration `202611290627103_Phase6_AgentWorkflows`)

- Four tables: `agent.Runs`, `agent.Steps`, `agent.Approvals`, `agent.Citations`.
- 14 foreign keys (to organisations, engagements, AI profiles, connections and execution logs, and to `reg.Clauses`), 8 CHECK constraints and 11 indexes.
- The change is additive only. `Down()` drops only the `agent` objects.

## 3. Verified results (2026-11-29)

- **Build.** MSBuild `Regtech.slnx`: 0 errors, 0 warnings, no MSB3247. No new packages, so no new binding redirects.
- **Tests.** `dotnet test`: **331 passed, 0 failed** (47 new). They cover:
  - tool permissions: non-team, client and read-only users; initiator-only continuation; removal from the team; cross-engagement files; foreign tenants
  - the approval gate: no write before approval, an auditor cannot approve, a reason is needed to reject, no double decisions, cancelling withdraws proposals
  - injection: an obedient model writes nothing, and the document cannot forge its wrapper
  - citations, classification, budget and invalid replies, provider failure, slice pause and resume, delegation limits, Gemini vs custom, the fake script
  - protocol and catalogue rules
  - four new `TenantIsolationTests` operations
- **Mutation checks**, each caught by 2 tests: surfaced-reference rule removed, allow-list removed, approver check widened to any team member.
- **Migration.** The script was previewed (only `agent` CREATE/ALTER statements, no DROP, DELETE or UPDATE), then applied to `ReguAudit`. The 4 tables and 8 CHECK constraints were confirmed.
- **IIS Express end to end:** **34/34** checks on the third run. It covered:
  - the fake profile needing Confidential and Structured Output
  - an evidence review run reading a client CSV that contains injection text, with the warning shown and the text encoded
  - the proposal waiting, no request existing before approval, and an auditor not being able to approve
  - 404 for non-team users and clients
  - approval creating one unsent draft request
  - the coordinator delegating, pausing for a decision, being answered, continued and completed
  - markup in a task being refused, and health still returning 200

  The two failed runs were script errors: a wrong status label in the check, then a broken fix to that check.
- **Audit chain.** The dev audit hash chain is intact (566 events).
- **Bug found by the tests and fixed:** when a slice timed out during a model call, the gateway re-threw the raw cancellation, so the run errored instead of pausing. It now pauses as Ready (top-level run) or fails (child run).

## 4. Deviations and known limitations

- **No agent framework (ADR-0005, needs approval).** Microsoft Agent Framework 1.28 supports net472, but it would add M.E.AI 10.x and several dependencies that each need manual binding redirects, and it relies on native function calling, which custom contract v1 and the JSON adapters lack. A JSON action protocol over structured output works with every adapter.
- **Not a separate service.** The phase prompt asks for a separate internal API on classic .NET Framework. ADR-0002 (approved in Phase 5) keeps AI in process because the SDKs run on net472. Agents follow the same decision, so there is no HTTPS hop.
- **Runs execute inside the web request**, in slices. There is no background queue yet (Hangfire was deferred).
- **Self-approval.** The person who started a run may approve its proposals if they are the lead or a partner. Stricter four-eyes rules can follow with Phase 10 review.
- **Limited agents.** Risk, controls and transaction tools return "not available" until Phases 7 and 9. Programme and finding drafts are kept only on the approval.
- **New items not in the prompt:** a `list_evidence_files` tool (needed to obtain file ids under the surfaced-reference rule), and text extraction from evidence.
- **No live model has been tested.** Only mocks and the offline script were used. The quality of real-model planning is unmeasured.
- **The injection detector is a heuristic** used for warnings. Security rests on the structural controls, not on detection.
