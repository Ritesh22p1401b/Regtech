# Phase 10 design: audit findings, remediation and report generation

Status: being implemented, awaiting approval at the end of the phase. Date: 2026-12-02.

**Phase prompt** (`REGUAUDIT_AI_PHASE_PROMPTS.md`, Phase 10):
- Evidence-linked findings with criteria, condition, cause only if established, effect/risk, recommendation, risk rating, source documents and clauses, control and procedure, management response, owner, due date, reviewer and approval status.
- AI may draft observations, summarise workpapers, group repeat issues, prepare management summaries and draft remediation actions. It must not invent evidence, regulatory criteria, root causes, management responses or audit conclusions.
- AI suggestions, auditor-confirmed facts and final judgements are kept apart.
- Reviewer comments, a status workflow, remediation tracking, overdue follow-up and report templates.
- The final report needs authorised sign-off and includes scope, period, methodology, population and sample, limitations and unresolved items.
- Tests for traceability and approval.

**Plan exit criterion** (`IMPLEMENTATION_PLAN.md` §8): drafts are labelled, and sign-off requires the role.

**Spec:**
- §9 lists the finding fields and the report rules: drafts are marked, sources are cited, fact is kept apart from inference, and nothing is invented.
- §14.2 requires human approval of final findings, final report sign-off and remediation closure.
- §20.11 items 11–13: AI narratives are labelled as drafts; an auditor accepts, rejects or modifies each draft observation; the final report includes limitations and the approval status.

**Regulatory basis** (`RESEARCH/REGULATORY_RESEARCH.md`):
- IAF Directions para 28: serious deficiencies are reported as soon as identified.
- Concurrent Audit Directions:
  - para 21: findings in a structured format prescribed by the bank;
  - para 22: minor irregularities rectified on the spot, major ones reported immediately to the controlling office;
  - para 23: quarterly review;
  - para 24: suspected fraud is reported to the IAD, the CVO and the branch manager;
  - para 25: follow-up and rectification get high priority.
- RBI prescribes **no** finding rating scale, response deadline or report layout. They come from the bank and are never presented as RBI values.

## 1. Decisions

### F1. Finding record (schema `fnd`, per engagement)
- **Fields:**
  - number (`OBS-n`), title, branch/unit (from the engagement scope), area;
  - **criteria:** cited clauses (verified, in a published version) and/or a criteria source note (bank policy, procedure);
  - **condition** (required);
  - **cause:** empty means "not established". A cause can only be recorded together with its basis (what established it);
  - **effect/risk**, **recommendation**;
  - **rating:** `FindingRating` Low/Medium/High, reused from Phase 7;
  - **flags:** *serious* (para 28 / para 22 major) and *suspected irregularity* (para 24; never labelled fraud);
  - **repeat of:** an earlier finding for the same regulated entity.
- **Traceability links:**
  - evidence files of the engagement;
  - workpapers of the engagement (which carry the procedure);
  - workpaper exceptions and analytics exceptions of the engagement;
  - approved controls of the entity.
- **Evidence rule:** before submission a finding needs at least one evidence file, workpaper or exception link, and either a cited clause or a criteria source note.

### F2. Provenance: AI suggestion, auditor-confirmed, final judgement
- **Origin:** Human-authored, or AI suggestion (created when a lead or partner approves an agent's `create_draft_finding` proposal).
- **AI-suggested findings** keep the original AI text read-only, for comparison.
  - The finding shows "AI suggestion – not confirmed" until a team member *confirms* it. Confirming attests that they checked the condition against the linked evidence, and it records who and when.
  - It cannot be submitted until confirmed. Edits after confirmation are tracked by an "edited since AI draft" flag.
- **What AI never fills:** the cause, the management response, owners, dates or ratings it was not given. The agent tool has no cause field.
- **Labels on every page and in the report:**
  - **AI suggestion** (unconfirmed);
  - **Auditor-confirmed** (confirmed, or human-authored and submitted);
  - **Final** (approved by the lead or a partner).

### F3. Finding workflow
- **Statuses:** Draft → In review → Approved → Issued to management → Responded → Closed. Withdrawn is allowed from Draft or In review, with a reason.
- **Submit:** by a non-read-only team member. Needs no open review notes, the evidence rule (F1), and confirmation if AI-suggested.
- **Review notes:** reviewer, lead or partner raise; the preparer responds; the raiser or the lead clears. Approval is blocked while any note is open. Return to draft needs a note.
- **Approve:** lead or partner, **not the preparer** (four-eyes, also a database CHECK).
- **Issue:** lead or partner. Assigns the responding client contributor (an organisation member with that role) and a response due date.
- **Serious or suspected-irregularity findings:**
  - record an escalation (to whom, date, reference) before issue (para 22, 24, 28);
  - the system records that escalation took place; it sends nothing.

### F4. Management response and remediation
- The **management response** comes only from management:
  - the assigned client contributor enters it on `/Findings/Mine`; or
  - a team member records it on management's behalf with "received from / via / on". This is labelled "recorded by the audit team".
- The response is Agreed, Partially agreed or Not agreed, with text. Not agreed keeps the finding open, with the disagreement shown in the report.
- **Remediation actions** (one or more per finding):
  - description, owner (name and role, text), target date;
  - status: Open → In progress → Implemented (by management) → Closed (verified), or Risk accepted.
  - Management proposes; the team can also add them. An agent may only *propose* the description (no owner, no date).
- **Closing an action:** a reviewer, lead or partner records a verification note (and optionally an evidence file). They must not be the person who marked it implemented.
- **Risk acceptance** needs a partner and a reference (§14.2 remediation closure).
- **Finding closure:** the finding closes when all actions are Closed or Risk accepted, by the lead or a partner.
- **Overdue** is derived, never stored: a response past its due date, or an action past its target date and not closed.
- **After engagement closure:** responses and remediation continue on Closed engagements (follow-up outlives fieldwork). Cancelled engagements are read-only.

### F5. Reports (`ReportTemplates`, version `report-templates-1`)
- **Two built-in templates:**
  - internal audit (RBIA) report;
  - concurrent audit report, which adds lists of minor items rectified on the spot (para 22) and referrals (para 24).
- Organisation-defined templates are a later point (see §5 of the report).
- **Generate draft** (lead or partner) assembles a snapshot deterministically from the records:
  - engagement, scope, period, objectives;
  - methodology: the audit type and the approved risk methodology and plan where available;
  - population and sample: workpapers (population, method, size, seed) and analytics imports and samples;
  - findings: approved or later, in rating order, with criteria citations, evidence references and provenance labels;
  - **unresolved items** (computed): findings not yet approved, open review notes, missing responses, open and overdue actions, serious findings without an escalation record, and missing evidence;
  - an executive summary and **limitations** written by a human (both required for sign-off).
- The snapshot is stored as HTML with its SHA-256 and shown with a **DRAFT** watermark. AI may propose an executive summary, which is kept as an AI draft until a human adopts it.
- **Sign-off:**
  - by a member with the **Engagement partner** organisation role, who is not the report's preparer;
  - all included findings must be Approved or later, and limitations and the executive summary must be present;
  - the signer records a sign-off note and confirms the unresolved-items list.
- **Signed reports** are immutable; the hash is shown and re-verified on view. A new version supersedes rather than edits.
- Drafts are never labelled final; final reports never contain unconfirmed AI suggestions. Generation refuses if any included finding is still an AI suggestion.

### F6. AI (agents)
- **New read tool `list_findings`:** findings of this engagement and of earlier engagements for the same entity (number, title, rating, status, area, unit, response and action status). Used for grouping repeat issues as suggestions.
- **New write tools (proposals only):**
  - `draft_report_summary`: stored as the report's AI draft summary once approved;
  - `draft_remediation_action`: finding id and description; it becomes an *Open* action with no owner or date, which management or the team must complete.
- **`create_draft_finding` approvals now create AI-suggested findings.** Approvals retained since Phase 6 can be turned into findings by the lead or a partner, once each.
- **Agent tool lists:**
  - Findings and reporting: clause search, evidence files and extraction, workpapers, population summary, `list_findings`, `create_draft_finding`, `draft_report_summary`.
  - Remediation follow-up: `list_findings`, missing evidence, `draft_remediation_action`, evidence request drafts, questions.
- **Agents cannot:** confirm, submit, approve, issue, respond, close, generate or sign reports.

## 2. Permissions (all checked in `FindingService`)

| Action | Allowed |
|---|---|
| View findings, reports | Engagement team or a partner; a client contributor only for findings issued to them (no review notes, no AI drafts) |
| Create, edit, link, confirm, submit, withdraw | Non-read-only team member, engagement open (Draft–In review) |
| Raise review notes | Engagement reviewer, lead or partner |
| Approve, return, issue | Lead or partner, not the preparer |
| Respond | Assigned client contributor, or a team member recording on management's behalf |
| Remediation: add or update | Assigned client contributor or a non-read-only team member |
| Remediation: close (verify) | Reviewer, lead or partner, not the person who marked it implemented |
| Risk acceptance | Partner |
| Generate report draft, adopt summary | Lead or partner |
| Sign report | Organisation role Engagement partner, not the preparer |

Foreign and missing ids give 404, and the denial is audited.

## 3. Data model (schema `fnd`)

`Findings`, `FindingLinks` (kind + id), `FindingClauses`, `FindingReviewNotes`, `Responses`, `RemediationActions`, `Reports`. The agent approval kind CHECK is widened for two new proposal kinds.

## 4. Pages

| Page | Purpose |
|---|---|
| `/Findings/?engagement=` | Findings list with status, provenance and overdue markers; new finding; reports |
| `/Findings/Finding?id=` | Edit, links, confirm, review notes, workflow, escalation, response, remediation |
| `/Findings/Mine` | A client contributor's issued findings and actions |
| `/Findings/Report?id=` | Report draft or signed version, generate, summary and limitations, sign-off |
| `/Findings/Tracker?org=` | Open and overdue remediation across the engagements the user can view |
