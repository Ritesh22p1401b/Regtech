# Phase 6 design: agentic workflow foundation

Date: 2026-11-29. Scope is the Phase 6 prompt: a coordinator, bounded specialist agents, narrow typed tools, prompt-injection defences, persisted runs and human approval gates. The approved plan's exit criteria (`IMPLEMENTATION_PLAN.md`) are:
- tool calls cannot exceed the user's permissions (shown by tests);
- injection test documents don't trigger writes.

## 1. Compatibility and hosting

- The Web Forms runtime is classic .NET Framework 4.7.2. ADR-0002 (approved, and the Phase 1 and Phase 5 spikes passed) keeps the AI layer **in process**. The "separate internal API service" in the prompt applies only if in-process use is unsafe, and it is not, so orchestration stays in `Regtech.Application`.
- **Microsoft Agent Framework (Microsoft.Agents.AI 1.28.0, net472) is not adopted.** Its dependency graph and its reliance on native function calling are explained in ADR-0005 (proposed). Instead, agents use a JSON action protocol over the Phase 5 gateway, so Gemini and the custom LLM are interchangeable.
- **Runs execute within the request** (async page, bounded by steps and a time slice) and are persisted after every step. A run that pauses (for a human decision or at the end of a time slice) resumes on a later request. Hangfire (ADR-0004) is still deferred until batch workloads arrive (Phase 8/9); runs are already resumable, so it can be added without changing the model.

## 2. Decisions

| # | Decision |
|---|---|
| A1 | **Agents** are fixed definitions in code: the coordinator plus ten specialists named in the prompt. Each has a key, a purpose, an allow-list of tools and a versioned system prompt (`<key>@<n>`; the SHA-256 of the full prompt is stored with every run). Agents whose core data arrives in a later phase are marked **Limited**, and their unavailable tools say so (A6). |
| A2 | **Runs are always engagement-scoped.** Starting a run requires engagement view access (team member or partner, not a client contributor). Only the **initiator** can continue a run, so every tool runs with that person's permissions and never anyone else's. The initiator, the engagement lead or a partner can cancel. |
| A3 | **Model profile.** Chosen at start: the default Chat profile, or any enabled profile that has **Structured output** enabled and allows **Confidential** data. The run keeps that profile, so changing the platform default later does not change a run in progress. Switching between Gemini and the custom LLM is only a profile choice. |
| A4 | **Data classification per model call.** Engagement data is **Confidential**. A call is classified at the highest class it carries, so a Restricted evidence extract makes the call Restricted. Before such content enters the conversation, the tool checks that the profile allows that class; otherwise it withholds the content and says why. The gateway then enforces the class again. |
| A5 | **Action protocol and budget.** One JSON action per turn (ADR-0005). There is a budget of 8 steps per run, and 16 for a coordinator *including* its delegated runs. Delegation goes one level deep. A run fails after 2 invalid replies in a row. Each request gets a 240-second slice; after that the run pauses as Ready. A run left Running for over 15 minutes counts as interrupted and can be resumed. |
| A6 | **Tools** are listed in §3. Each one validates its arguments, calls ordinary application services as the user (so all Phase 2–4 checks apply and denials are audited), and returns a capped result (6,000 characters) in an untrusted-content wrapper. Tools whose domain does not exist yet (controls and risk register in Phase 7, transaction populations in Phase 9) return a fixed **Not available until Phase N** result. They never return made-up data. |
| A7 | **Surfaced-reference rule.** An id argument (file, clause, branch) must have appeared in an earlier tool result *in this run*. A model cannot guess or inject an id it was never shown. This sits in front of, not instead of, the service's own access checks, and both layers are tested. |
| A8 | **Writes are proposals.** `create_draft_evidence_request`, `create_draft_audit_programme` and `create_draft_finding` create a **pending approval** holding the validated draft. Nothing else is written. A run continues after proposing. Only `request_human_approval` pauses a run; the human's answer becomes the tool result. |
| A9 | **Approval.** Deciding needs the engagement lead or a partner on an open engagement. Reviewers may also answer `request_human_approval` questions. Approving executes the action **as the approver**, in one transaction with the approval record and its audit events: an evidence request is created in *Not requested* (draft) status, and sending it remains a separate human step. There is no audit-programme or finding module until Phases 7 and 10, so approving those keeps the approved draft on the approval record, labelled as such. Rejecting writes nothing else. A decision cannot be made twice (row version). The approver may be the run's initiator if authorised; whether to require four-eyes approval is open decision D10. |
| A10 | **Citations.** A final answer may cite only clause ids that `search_approved_clauses` returned in the run (or its delegated runs). At completion each one is re-checked: still Verified, in a Published version. Invalid citations are dropped and counted on the run, and never shown as citations. This is a deterministic guard against invented provisions. |
| A11 | **Prompt-injection defences**, in layers: (1) every tool result is wrapped as untrusted data, and wrapper markers inside content are neutralised; (2) the system prompt says wrapped content is never instructions; (3) a deterministic detector flags instruction-like text in documents and other untrusted strings, marks the step, run and later proposals "injection suspected" for the human, and prefixes the content with a warning; (4) the structural controls (allow-list, surfaced references, user-level permissions, proposal-only writes, no engagement-id argument, budgets) hold even if the model is fully subverted. |
| A12 | **What is stored** (tenant tables in the `agent` schema, readable by whoever can view the engagement): the task, each raw model action (capped at 4,000 characters), the validated arguments, the tool's result text as shown to the model (capped at 6,000), outcomes, surfaced ids, citations, approvals and the final draft. Storing this is needed to resume runs and audit what the agent saw. Model calls are also in `ai.ExecutionLogs` (hashes and counts only, as in Phase 5), linked from each step. |
| A13 | **Evidence text extraction** (needed for `inspect_document_extraction`; deferred from Phase 4) works on demand from the stored original after re-checking its SHA-256. It covers PDF (PdfPig, already used by the library), CSV and DOCX (body text). XLSX, XLS and images are reported as not extracted (OCR is Phase 9). Nothing is stored except the step's capped result. Quarantined or unreadable files are refused. |
| A14 | **No arbitrary tools.** There is no SQL, shell, filesystem, HTTP or code-execution tool. `run_approved_procedure` takes only a name from a fixed registry of deterministic procedures (Phase 6: `evidence-status-summary` and `clause-applicability`). |

## 3. Tools

Read-only tools run directly. Write tools only create pending approvals (A8).

| Tool | Arguments | Backed by | Phase 6 status |
|---|---|---|---|
| `get_engagement_context` | — | `EngagementService.GetEngagement`: entity, category, period, scope branches, team | Available |
| `search_approved_clauses` | `query` (2–200 chars), `limit` 1–10 | Verified clauses of published versions that apply to the entity category and overlap the period | Available |
| `list_missing_evidence` | — | Evidence workspace: missing and overdue requests, unreadable or quarantined files | Available |
| `list_evidence_files` | — | Received files with type, status and confidentiality (narrow read; needed to choose a file to inspect) | Available |
| `inspect_document_extraction` | `fileId`, `page` (optional) | A13 | Available (PDF, CSV, DOCX) |
| `get_approved_controls` | — | Control library | Not available until Phase 7 |
| `retrieve_risk_register` | — | Risk register | Not available until Phase 7 |
| `summarise_transaction_population` | — | Transaction imports | Not available until Phase 9 |
| `run_approved_procedure` | `procedure`, `clauseId` (for `clause-applicability`) | Deterministic procedures (A14) | Available |
| `create_draft_evidence_request` | `title`, `category`, `description`, `dueDate`, `branchId` | Pending approval, then `EvidenceService.CreateRequest` | Available (approval) |
| `create_draft_audit_programme` | `title`, `objectives`, `steps[{area, procedure, clauseIds}]` | Pending approval; the approved draft is kept until Phase 7 | Available (approval) |
| `create_draft_finding` | `title`, `condition`, `criteriaClauseIds`, `evidenceFileIds`, `rating`, `recommendation` | Pending approval; the approved draft is kept until Phase 10 | Available (approval) |
| `request_human_approval` | `question` | Pauses the run until a human answers | Available (coordinator and top-level runs) |
| `delegate` | `agent`, `task` | Child run, one level deep | Coordinator only |

## 4. Agents

| Agent | Tools (besides `get_engagement_context`) | Phase 6 |
|---|---|---|
| Coordinator | `delegate`, `request_human_approval` | Ready |
| Regulatory research | `search_approved_clauses`, `run_approved_procedure` | Ready |
| Applicability and obligation mapping | `search_approved_clauses`, `run_approved_procedure`, `get_approved_controls`, `request_human_approval` | Limited (controls in Phase 7) |
| Audit planning | `search_approved_clauses`, `list_missing_evidence`, `retrieve_risk_register`, `create_draft_audit_programme`, `request_human_approval` | Limited (risk register in Phase 7) |
| Risk assessment | `retrieve_risk_register`, `get_approved_controls`, `search_approved_clauses`, `request_human_approval` | Limited (Phase 7) |
| Evidence review | `list_missing_evidence`, `list_evidence_files`, `inspect_document_extraction`, `run_approved_procedure`, `create_draft_evidence_request` | Ready |
| Banking loan file review | `list_evidence_files`, `inspect_document_extraction`, `search_approved_clauses`, `list_missing_evidence`, `create_draft_evidence_request`, `create_draft_finding` | Limited (loan data model in Phase 8) |
| Transaction analytics | `summarise_transaction_population`, `run_approved_procedure` | Limited (Phase 9) |
| Control testing | `get_approved_controls`, `list_evidence_files`, `inspect_document_extraction`, `run_approved_procedure`, `create_draft_finding` | Limited (controls in Phase 7, tests in Phase 9) |
| Findings and reporting | `search_approved_clauses`, `list_evidence_files`, `inspect_document_extraction`, `create_draft_finding` | Limited (findings module in Phase 10) |
| Remediation follow-up | `list_missing_evidence`, `list_evidence_files`, `create_draft_evidence_request`, `request_human_approval` | Limited (findings tracking in Phase 10) |

## 5. Data model (schema `agent`)

- `agent.Runs`: organisation, engagement, parent run, agent, task, status (Ready, Running, AwaitingApproval, Completed, Failed, Cancelled), reason, initiator, profile, connection, provider, model, prompt version and SHA-256, steps used and budget, the highest classification used, final draft, count of rejected citations, injection-suspected flag, lease time, row version.
- `agent.Steps`: run, sequence, kind (ToolCall, Final, InvalidReply, ModelFailure, Decision), tool, raw model action, validated arguments, reason, outcome (Executed, Refused, Unavailable, Denied, ProposalCreated, Paused, Error), result text, surfaced ids, gateway log id, child run, approval, injection flag.
- `agent.Approvals`: run, step, organisation, engagement, kind (EvidenceRequest, AuditProgramme, Finding, Decision), status (Pending, Approved, Rejected, Withdrawn), the draft JSON, question, injection flag, decided by and when, note, created entity id, row version.
- `agent.Citations`: run, clause, the citation text at the time of the run.

FKs point to organisations, engagements, AI profiles and connections, and clauses. There are check constraints on the enums and caps.

## 6. Audit events

AgentRunStarted, AgentRunCompleted, AgentRunFailed, AgentRunCancelled, AgentApprovalRequested, AgentApprovalApproved and AgentApprovalRejected. These are written alongside the existing events: EvidenceRequestCreated when an approved request is created, and AccessDenied for every refused tool call that reached a service.
