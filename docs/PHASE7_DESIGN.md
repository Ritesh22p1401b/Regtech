# Phase 7 design: RBIA risk assessment and audit planning

Status: implemented with Phase 7, awaiting approval. Date: 2026-11-29.

## 1. Regulatory basis (checked 2026-11-29)

The basis is the Reserve Bank of India (Commercial Banks – Internal Audit Function) Directions, 2026 (RBI/DoS/2026-27/413, 31 July 2026, updated as on 1 October 2026). The text was read from the official RBI HTML page (`BS_ViewMasDirections.aspx?id=13640`). The PDF link served an HTML page to a scripted download, so the PDF itself was not read. Para 17's matrix is described cell by cell in the HTML text, so its seed no longer depends on the image.

| Para | Used for | Seeded? |
|---|---|---|
| 3 | Applies to commercial banks; excludes SFB, PB and LAB | The RBI basis is offered only for `CommercialBank` entities (R2) |
| 4 | Board (or ACB by delegation) approves the methodology and the AAP (schedule and rationale) | Approval records the Board/ACB reference and date; plan items carry a rationale |
| 10 | Maximum interval for even low-risk units | `MaxIntervalMonths`, which must be set before approval. **No number is seeded.** |
| 13 | RM department vs independent IA assessment; every activity and location, including Risk Management, is assessed | Separate RM rating on the risk register; IA assessments only by IA roles; the plan blocks submission while any active item is unassessed |
| 17 | Inherent (L/M/H) × control risk (L/M/H), cells A–I with overall ratings; trend; 100% testing for C; consider 100% for B/F with an increasing trend; surprise testing for low-risk areas | Cells seeded **from the para 17 text** (table below) |
| 18 | Basis for level and trend spelt out | Factor guidance text, thresholds and explanation lines |
| 21 | Nine parameters | Seeded as inherent-risk factors, weight 1 each (weights are a bank choice and are labelled as such) |
| 22 | At least annual assessment | An assessment older than 12 months counts as stale on the dashboard |
| 23 | Higher-risk areas at shorter intervals | Frequency months per rating. **No numbers are seeded;** the bank must set them. |
| 24–25 | Optional Risk Audit Matrix (magnitude × frequency) | **Not built.** The para 24 matrix is an image that was not read. |

Para 17 cells (inherent × control → overall), as stated in the text:

| Inherent \ Control | Low | Medium | High |
|---|---|---|---|
| **High** | A High | B Very High | C Extremely High |
| **Medium** | D Medium | E High | F Very High |
| **Low** | G Low | H Medium | I High |

Seeded testing flags:
- C: 100% transaction testing ("shall").
- B and F: escalate, and consider 100% testing, when the trend is increasing ("may consider").
- G and other low-risk areas: consider surprise testing ("may consider").

The text is illustrative, so every cell stays editable while the methodology is a draft.

## 2. Decisions

- **R1. Per regulated entity.** The audit universe, methodologies, assessments, controls, register and plans belong to a regulated entity (the bank) within an organisation.
- **R2. Entity applicability.**
  - The "RBI IAF Directions 2026" basis is allowed only for `CommercialBank`.
  - Other categories get a "bank policy" basis with no RBI seed, plus a notice that these directions don't apply (para 3).
  - SFB, UCB and similar packs come later.
- **R3. Deterministic engine (`RbiaEngine`, version `rbia-matrix-1`).**
  - Integer factor scores 1–5 and integer weights 1–10.
  - Inherent score = Σ(w·s)/Σw. Control-risk score = 6 − (dw·design + ow·operating)/(dw+ow). Both use `decimal` arithmetic, rounded half away from zero to 2 places.
  - Levels come from the methodology's two thresholds (`score ≤ LowMax` → Low, `≤ MediumMax` → Medium, else High).
  - The cell lookup gives the rating, testing and escalation.
  - If operating effectiveness isn't tested, the methodology's `UntestedOperatingScore` applies (seed 1, the most conservative).
  - Results store the engine version, the methodology's SHA-256, the SHA-256 of the inputs, every output and the explanation lines. The same inputs and methodology give the same hash and outputs.
- **R4. Methodology lifecycle.**
  - Draft → Submitted → Approved (→ Superseded when a newer version is approved).
  - Approval needs an engagement partner who is not the submitter, and records the Board/ACB reference and date.
  - Approved versions are immutable. Changes go into a new version copied from it.
  - Approval is blocked until every frequency, the maximum interval and both thresholds are set.
- **R5. Assessment lifecycle.**
  - Draft → Submitted → Approved, or Returned (back to Draft with a note).
  - Prepared by IA roles (auditor, manager, partner); approved by a manager or partner other than the preparer.
  - Only an Approved methodology can be used.
  - Approved assessments are immutable. Reassessment creates a new one, and approving it supersedes the old one.
- **R6. Overrides.**
  - An override proposes a different overall rating with a reason. The calculated rating stays stored and shown.
  - A partner or manager other than the proposer approves or rejects it.
  - Until approved, the effective rating is the calculated rating. Pending overrides block assessment approval.
- **R7. Independence (para 13).**
  - The register's RM rating is set only by members with the `RiskManager` role. IA can't change it.
  - Members whose only audit-related role is `RiskManager` cannot prepare or approve IA assessments.
- **R8. Controls.** Library per entity: Draft → Approved → Retired. Approval needs a manager or partner other than the author. Controls link to register risks. Agents see Approved controls only.
- **R9. Coverage and frequency.**
  - Last audited = latest completed coverage record.
  - Frequency = min(frequency for the effective rating, `MaxIntervalMonths`); due = last audited + frequency.
  - Never audited means due at the start of the plan period. Overdue is derived, never stored.
- **R10. Annual Audit Plan.**
  - Deterministic generation from current approved assessments. An item is included when it is due by the plan end, the cell requires full testing, or it is escalated.
  - Each item gets a planned quarter and an auto-generated rationale.
  - Planners may move quarters or exclude items with a reason.
  - Draft → Submitted → Published (a partner other than the submitter, with the Board/ACB reference) or Returned.
  - Published plans are immutable.
- **R11. Audit programme (per engagement).**
  - Steps link to universe items, register risks, controls and verified clauses.
  - Draft → Approved by the lead or a partner other than the preparer.
  - An approved Phase 6 agent programme proposal now creates a **draft** programme; it is never auto-approved.
- **R12. AI.**
  - The `retrieve_risk_register` and `get_approved_controls` agent tools are now live (read-only, engagement-scoped).
  - No agent tool writes scores, ratings, overrides or plans. Approved numbers change only through the human workflows above.
- **R13. Prior findings** are recorded per universe item (reference, rating, dates, status). They inform the "previous internal audit reports and compliance" factor, which the assessor scores; they never feed the formula automatically.

## 3. Permissions (organisation roles; every check is in `RiskService`)

| Action | Allowed |
|---|---|
| View risk pages | Any active member except a client contributor alone |
| Edit universe, register (except RM rating), prior findings, coverage, draft controls | Auditor, manager, partner |
| Set RM rating | Risk manager |
| Draft or submit methodology | Manager, partner |
| Approve methodology, publish plan | Partner, not the submitter |
| Prepare or submit assessment, propose override | Auditor, manager, partner |
| Approve assessment or override, approve control | Manager or partner, not the preparer/proposer/author |
| Draft or submit plan | Manager, partner |
| Programme: draft | Non-read-only team member (engagement) |
| Programme: approve | Engagement lead or partner, not the preparer |

Foreign and missing ids give `AccessDeniedException` (404) and are audited.

## 4. Data model (schema `risk`)

`Methodologies`, `MethodologyFactors`, `MatrixCells`, `UniverseItems`, `RiskEntries`, `Controls`, `RiskControls`, `PriorFindings`, `Coverage`, `Assessments`, `AssessmentScores`, `Plans`, `PlanItems`, `Programmes`, `ProgrammeSteps`.

## 5. Pages

| Page | Purpose |
|---|---|
| `/Risk/` | Entity chooser, then a dashboard: matrix heat map, counts by rating, overdue and unassessed items, pending approvals |
| `/Risk/Universe?entity=` | Audit universe |
| `/Risk/Item?id=` | Register, prior findings, coverage, assessments |
| `/Risk/Methodology?id=` | Factors, thresholds, cells, frequencies, workflow |
| `/Risk/Assessment?id=` | Scores, calculated result with explanation, override, workflow |
| `/Risk/Controls?entity=` | Control library |
| `/Risk/Plan?id=` | AAP generation, edits, workflow |
| `/Engagements/Programme?engagement=` | Audit programme |
