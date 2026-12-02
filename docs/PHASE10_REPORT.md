# Phase 10 report: audit findings, remediation and report generation

The design and decisions F1–F6 are in `PHASE10_DESIGN.md`. Synthetic data only; no live AI.

## 1. What was built

- **Domain** (`src/Regtech.Domain/Findings`):
  - Entities `Finding`, `FindingLink`, `FindingClause`, `FindingReviewNote`, `FindingResponse`, `RemediationAction`, `AuditReport`.
  - `FindingRules` (`finding-rules-1`): provenance labels (AI suggestion – not confirmed / Auditor draft / Auditor-confirmed, awaiting approval / Final), the evidence rule (condition, criteria as a cited clause or a criteria note, effect, recommendation, at least one link, a basis for any cause, no open review notes, AI suggestions confirmed), derived overdue for responses and actions, the closure rule, and the forbidden-wording check ("fraud", "fraudulent").
  - `ReportTemplates` (`report-templates-1`): internal-audit report (8 sections) and concurrent-audit report (10 sections, adding the para 22 rectified-on-the-spot and para 24 referred-for-investigation listings).
- **Application** (`FindingService`, `App.Findings`):
  - Findings: create, edit while draft, link evidence files, workpapers, workpaper and analytics exceptions and approved controls of the engagement, cite verified published clauses, confirm AI suggestions, submit, withdraw with a reason.
  - Review: notes raised by the reviewer, lead or a partner (never the preparer), responded to by the team, cleared by the raiser or the lead; return; approval by the lead or a partner who did not prepare, submit or confirm it. Approval re-checks every citation.
  - Escalation of serious and suspected-irregularity findings is recorded (to whom, when, reference) before issue; nothing is sent.
  - Issue to one active client contributor with a due date. Responses are added, never overwritten, and labelled "Entered by management" or "Recorded by the audit team on management's behalf (who, how, when)".
  - Remediation: actions added by the client or the team; Implemented needs a note and records who; a reviewer, lead or partner other than the implementer verifies and closes; only a partner accepts the risk, with a reference. Closure needs a response and every action closed or risk-accepted; a finding with no actions is closed only by a partner with a note.
  - Follow-up continues on a Closed engagement (no new findings or approvals); a Cancelled engagement is read-only. `ListMine` for client contributors and `GetTracker` per organisation (partners: all engagements; others: their teams).
  - Reports: one draft at a time per engagement; the lead or a partner writes the summary and limitations and generates the content from the records (deterministic, every value HTML-encoded, SHA-256 stored). Sign-off by an Engagement partner who neither created nor generated the version, with a note and an acknowledgement of unresolved items; the content is rebuilt and must reproduce the hash. Signing supersedes the earlier signed version; signed reports are immutable; tampering shows an integrity failure and withholds the content.
  - 17 new audit actions; every write audited inside its transaction.
- **Agents:** `list_findings` (read-only; current-engagement ids may be referenced, earlier engagements of the same entity shown for repeat issues), `draft_report_summary` and `draft_remediation_action` (proposals only). Approving a `create_draft_finding` proposal now creates an AI-suggested draft finding (the run's initiator is the preparer); approving a summary stores it as the report's AI draft, which a lead or partner must adopt; approving a remediation proposal adds an Open action with no owner or date. Finding approvals retained before Phase 10 can be converted once by the lead or a partner. The findings-reporting and remediation-follow-up agents are now revision 2.
- **Pages:** `/Findings/?engagement=`, `/Findings/Finding`, `/Findings/Report`, `/Findings/Mine`, `/Findings/Tracker`; a "Findings and reports" link on the engagement page; "My audit findings" and "Remediation tracker" on both master pages. The report content is rendered as stored (PassThrough) only after its SHA-256 verifies; it is built by the service with every value encoded.

## 2. Schema changes (migration `202612021349086_Phase10_Findings`)

- **New schema `fnd`:** `Findings`, `FindingLinks`, `FindingClauses`, `ReviewNotes`, `Responses`, `RemediationActions`, `Reports`. Unique (EngagementId, Number), (FindingId, Sequence), (EngagementId, Version).
- **Hand-written:** foreign keys and CHECK constraints mirroring the rules: cause needs its basis; AI-origin rows carry the draft and approval id; the approver differs from the preparer, submitter and AI confirmer, and AI findings are confirmed; issued findings have issuer, responder and due date, plus an escalation record when serious or a suspected irregularity; closed and withdrawn rows carry who and why; a cleared note was not cleared by its responder; team-recorded responses say who gave them; closed actions have a verification note and a closer other than the implementer, risk acceptance has a reference; signed reports carry summary, limitations, content and hash, and the signer is not the generator.
- `CK_AgentApprovals_Values` widened to kinds 1–7 (`Down` restores 1–5).
- Applied to the dev `ReguAudit`; the test and E2E databases get it from the migration.

## 3. Verified results (2026-12-02)

- **MSBuild:** 0 errors, 0 warnings, no new binding redirects. **`aspnet_compiler`:** every page precompiles.
- **`dotnet test`:** **575 passed, 0 failed** (40 more than Phase 9): `FindingRulesTests`, `FindingWorkflowTests`, `FindingReportTests`, `FindingAgentTests`, five new cross-tenant operations and a cross-tenant finding/report/action/note id test. DB CHECKs are exercised directly by SQL.
- **Mutation checks (3/3 caught):**

  | Mutation | Tests failed |
  |---|---|
  | Four-eyes check removed from `ApproveFinding` | 2 |
  | Escalation-before-issue check removed | 1 |
  | Hash reproduction check removed from `SignReport` | 1 |

- **IIS Express end to end: 175/175 checks** (122 from Phases 8–9 plus 53 new) on a fresh `ReguAudit_E2E` database, dropped afterwards; `connectionStrings.config` restored.
  - Draft: submission refused without evidence; a cause without a basis refused; markup in the title encoded on the page and in the report.
  - Review: the reviewer raises a note, approval is refused while it is open, the raiser clears it, the lead approves; the preparer and the reviewer get no approve button.
  - Issue refused until the escalation of the serious finding is recorded; then issued to the client contributor.
  - Client: sees the finding without links, notes or escalation; records a response (labelled as management's); adds an action with a past date (overdue); "Implemented" refused without a note, then recorded; cannot verify.
  - Tracker: the partner sees the overdue action; the client is pointed to My audit findings.
  - The lead verifies and closes the action, then closes the finding.
  - Report: draft banner, concurrent-audit template with paras 22 and 24, verified hash, no "fraud"; the lead cannot sign; the partner signs; the signed version has no edit buttons.
  - Isolation: client and other organisation get 404 on the overview and report (the outsider also on the finding and tracker); unknown and malformed ids 404; anonymous users are redirected to sign-in.
- **Audit hash chains intact:** `ReguAudit_E2E` 141 events (18 Phase 10 events); dev `ReguAudit` 672 events.

## 4. Gaps and points for approval

1. **Report output is HTML on the page.** There is no PDF or Word export; print from the browser if needed. A signed export could be added later, hashed the same way.
2. **Report determinism depends on the date.** Overdue markers use today's date, so a report generated before midnight and signed after it must be generated again. Signing refuses the mismatch rather than signing changed content.
3. **Verification evidence:** `VerifyAction` accepts an evidence file, but the page does not yet offer a file picker; verification is recorded with a note only.
4. **Escalation is a record.** The system records who was told, when and the reference; it sends nothing.
5. **Criteria without a library clause:** a criteria source note (bank policy) satisfies the evidence rule, as in the design. The E2E world has no published clause, so it uses a note.
6. **Repeat findings** are suggested only by the agent listing and chosen by a human; there is no automatic matching.
7. **Not committed.** `docs/RESEARCH/RESEARCH_FOLDER_REVIEW.md`, `docs/REGUAUDIT_AI_MASTER_SPEC.md` and `docs/REGUAUDIT_AI_PHASE_PROMPTS.md` are still uncommitted, awaiting your decision.
