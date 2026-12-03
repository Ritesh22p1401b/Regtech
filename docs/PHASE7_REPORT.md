# Phase 7 report: RBIA risk assessment and audit planning

Status: **complete, awaiting approval** (2026-11-29). Design and decisions R1–R13: `PHASE7_DESIGN.md`.

## 1. What was built

- **Domain** (`src/Regtech.Domain/Risk/Risk.cs`):
  - Entities for the audit universe, risk register, control library, risk–control links, prior findings, coverage history, methodologies (factors, matrix cells), assessments (factor scores), Annual Audit Plans (items) and audit programmes (steps).
  - `RbiaEngine` (`rbia-matrix-1`). It is pure and deterministic: integer inputs, decimal arithmetic, one rounding rule (2 places, half away from zero), and no clock, randomness or culture dependence.
    - Inherent score = Σ(weight × score) / Σweight.
    - Control-risk score = 6 − (design weight × design + operating weight × operating) / (sum of weights). Untested operating effectiveness uses the methodology's stated score.
    - Thresholds give Low / Medium / High, and the 3×3 cell gives the overall rating.
    - Every result carries its explanation lines, the engine version, the SHA-256 of the canonical methodology (the formula version) and the SHA-256 of the inputs.
  - `RbiaTemplates`:
    - The para 21 factors (9) and the para 17 cells A–I, as read from the official RBI text.
    - The applicability rule: the RBI basis applies to commercial banks only (para 3).
    - A neutral grid for the bank-policy basis.
- **Application** (`RiskService`, five partial files): every operation checks organisation membership and role on the server, audits inside a transaction, and denies foreign or missing ids as 404 (audited).
  - **Methodology:** create (RBI basis refused for non-commercial-bank categories), copy to a new version, edit settings, factors and cells (draft only), submit, then approve or return.
    - Submission is blocked until both thresholds, all five frequencies and the maximum interval are set. Two consistency rules also apply: higher risk must not be audited less often, and no frequency may exceed the maximum interval.
    - Approval needs a partner other than the submitter and records the Board / ACB reference and date. It fixes the formula hash and supersedes the previous version.
  - **Assessment:**
    - The universe item is scored against the current approved methodology, prefilled from the previous approved assessment. The result is recomputed on every save and cleared while incomplete.
    - Approval needs a manager or partner other than the preparer and the submitter. It re-runs the engine and refuses if the stored result does not reproduce, or if the methodology is no longer current. Approval supersedes the previous assessment.
    - Approved assessments are immutable.
  - **Override:**
    - Proposed with a reason by IA. The calculated rating is kept; the effective rating changes only after another approver accepts it.
    - A pending override blocks assessment approval. A second override after an approved one is refused: reassess instead.
  - **RM versus IA (para 13):** only `RiskManager` members set the register's RM rating. It is displayed, never used by the engine. Risk managers cannot prepare or approve IA work.
  - **Control library:** Draft → Approved (by someone other than the author) → Retired. Approved controls are not editable.
  - **Annual Audit Plan:**
    - Generation is deterministic, ordered by code. An item is included when due by the period end, or (in Q1) when the cell needs 100 % testing or is escalated by an increasing trend. Each item gets a rationale.
    - Item changes need a reason, and unassessed items cannot be excluded.
    - Submission is blocked by gaps: unassessed items (para 13), a newer methodology, new items, or assessments changed since generation.
    - Publication needs a partner other than the submitter plus the Board / ACB reference. Published plans are frozen.
  - **Audit programme (engagement):** prepared by non-read-only team members, approved by the lead or a partner other than the preparer. Cited clauses must be verified in a published library version, and links must belong to the engagement's entity.
- **Agents (Phase 6 integration):**
  - `retrieve_risk_register` (scope-filtered, approved IA rating, RM rating, linked controls) and `get_approved_controls` are now live and read-only.
  - Approving an agent's programme proposal now creates a **draft** programme prepared by the run's initiator, which still needs its own approval.
  - No agent tool can write scores, ratings, overrides or plans.
- **Pages** (Web Forms, Bootstrap, consistent with existing pages):
  - `/Risk/`: entity chooser, then the dashboard with heat map, counts, pending decisions, attention lists, methodologies and plans.
  - `/Risk/Universe`, `/Risk/Item`, `/Risk/Methodology`, `/Risk/Assessment`, `/Risk/Controls`, `/Risk/Plan` and `/Engagements/Programme`.
  - Navigation was added to `Site.Master` and `Site.Mobile.Master`, with a link from the engagement page. The agent run page now links a created programme.

## 2. Schema changes (migration `202611290939595_Phase7_RiskPlanning`)

- 15 tables in schema `risk`, 13 indexes, 39 foreign keys (no cascades) and 17 CHECK constraints.
- The constraints enforce enum ranges and four-eyes in the database as well:
  - the approver differs from the submitter (methodology), from the preparer and submitter (assessment), and from the creator (control, programme);
  - the override decider differs from the proposer;
  - the plan publisher differs from the submitter;
  - approved and published rows carry hashes or Board references.
- `Down()` reverses the hand-written section, then drops the tables.
- The preview script contained no DROP, DELETE, TRUNCATE or ALTER COLUMN statements. It was applied to the dev database `ReguAudit`; existing data was untouched.

## 3. Verified results (2026-11-29)

- **MSBuild** (whole solution): 0 errors, 0 warnings, no MSB3247 binding-redirect suggestions.
- **`dotnet test`: 384 passed, 0 failed** (53 more than Phase 6). New suites:
  - `RbiaEngineTests` (19 cases):
    - the para 17 table exactly as published, and every cell reachable;
    - reproducibility (same inputs in a different order give the same hashes, scores and explanation);
    - the formula version changes when a weight, threshold or cell changes;
    - rounding and inclusive thresholds, the untested operating score, escalation only for B/F with an increasing trend;
    - refusal of incomplete or out-of-range input;
    - frequency, due date and quarter;
    - RBI applicability per category.
  - `RiskWorkflowTests` (22):
    - SFB refused the RBI basis;
    - seeding with citations and no invented frequencies;
    - methodology four-eyes and Board reference, partner-submitter self-approval denied, version supersession keeping old formula hashes;
    - the engine result reproduced in the service;
    - incomplete assessments;
    - assessment four-eyes and immutability, return with reason;
    - override workflow, and a pending override blocking approval;
    - RM vs IA separation;
    - client and read-only permissions, control four-eyes, coverage entity check and due date;
    - deterministic plan generation, gaps, publication by a different partner, stale-plan regeneration;
    - programme permissions and citation and entity validation.
  - `TenantIsolationTests`:
    - 10 new cross-tenant operations in the theory (entity- and engagement-scoped);
    - a new test for 15 foreign risk object ids, each denied and audited for org admin, partner, manager and client.
  - `AgentTests`: the risk tools are live and later-phase tools are still unavailable; the register tool shows the approved rating, respects engagement scope, and the agent cannot change it; an approved programme proposal creates a draft programme.
  - Two Phase 6 tests that asserted "arrives in Phase 7" behaviour were updated to the new behaviour.
- **Mutation checks:** five were applied one at a time, and each was caught by the named tests before the code was restored:
  - assessment four-eyes removed;
  - engine weights ignored;
  - RBI applicability check removed;
  - pending override no longer blocking approval;
  - plan gaps no longer blocking submission.
- **IIS Express end to end:** 46/46 checks (`e2e7.sh`, synthetic data, no AI). The flow:
  - applicability on the dashboard;
  - RBI methodology seeding, frequency setup, submission, a refused approval without a Board reference, then partner approval with the formula hash;
  - universe from branches, register risk, RM rating by the risk manager;
  - assessment scored to cell E with the explanation, approved by another person;
  - override proposed and approved by another person;
  - control approved by another manager;
  - plan generated, submitted and published by a partner;
  - programme with an unverified clause refused, then approved by a partner;
  - 404 for the client, sign-in redirect for anonymous users, mobile master.
  - The first run had one failing check: a forged RBI option posted for the SFB was rejected by ASP.NET event validation (an error page) rather than by the service message. That is still a refusal. The check was corrected to accept either, plus a check that no methodology was created. The service-level refusal is covered by a unit test.
- **Dev audit hash chain:** intact (672 events checked). My verification script then crashed with a stack overflow in its own assembly-resolve handler while PowerShell exited; this is a script defect, not an application one.

## 4. Deviations and known limitations

- **Regulatory content.**
  - The para 17 cells and para 21 factors come from the official RBI HTML text (`BS_ViewMasDirections.aspx?id=13640`), read on 2026-11-29. The PDF download returned an HTML page, so the PDF itself was not compared.
  - The Risk Audit Matrix image (paras 24–25) is not modelled.
  - RBI prescribes no frequencies or maximum interval, so none are seeded; the bank must enter them from its Board-approved policy.
  - The default thresholds (2.33 / 3.67) are neutral equal thirds, labelled in the UI as not from RBI.
  - The para 17 "surprise testing for low-risk areas" note is attached to cell G (Low × Low) only; that is my reading and needs confirmation.
- **Other categories:**
  - SFBs, payments banks, local area banks, UCBs, RRBs and NBFCs use the bank-policy basis with a neutral placeholder matrix. Their own RBI directions are not modelled in this phase.
  - The frequency-ordering rule is a consistency check, not a cited RBI requirement.
- **Scale and formula choices** (1–5 scores, control risk = 6 − effectiveness, design/operating weighting) are the product's configurable method, not RBI text. They are recorded in the methodology and its hash.
- Prior findings are informational only; they do not change the score automatically (R13).
- The programme page takes clause ids as typed GUIDs; there is no clause picker yet.
- No live AI was used. Agent risk tools were exercised with scripted models only.

## 5. For approval

- The engine formula and 1–5 scale; the neutral default thresholds; the cell G reading of "surprise testing".
- The RBI basis is limited to commercial banks; other categories use the bank-policy basis.
- Four-eyes rules as implemented, including database CHECK constraints.
- An approved agent programme proposal creates a draft programme prepared by the run initiator.
- **Next (needs approval):** Phase 8.
