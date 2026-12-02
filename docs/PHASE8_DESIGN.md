# Phase 8 design: banking audit procedures and workpapers

Status: implemented 2026-12-02, awaiting approval (see `PHASE8_REPORT.md`). Designed 2026-11-29.

Phase prompt (from `REGUAUDIT_AI_PHASE_PROMPTS.md`, the 28 Nov version): configurable audit work programmes and workpapers aligned to the audit type and the applicable RBI/ICAI sources. Each procedure defines objective, criterion, required evidence, population, sampling method, test steps, expected result, exception conditions, source links, limitations and reviewer. AI may draft checklists and narratives; deterministic calculations and explicit procedures produce the result; an LLM must not claim physical verification from documents. Source-linked workpapers, exception disposition, review and sign-off.

Plan exit criterion (`IMPLEMENTATION_PLAN.md` §8): concurrent-audit checklist from the para 11 areas, workpapers, rotation-limit checks; rotation violations detected in tests.

## 1. Regulatory basis (checked 2026-11-29)

Reserve Bank of India (Commercial Banks – Concurrent Audit) Directions, 2026: RBI/DoS/2026-27/409, DoS.CO.ARG.3/08.91.021/2026-27, 31 July 2026, updated as on 1 October 2026. Read from the official HTML page `BS_ViewMasDirections.aspx?id=13644` on 2026-11-29; the PDF was not read.

| Para | What it says (paraphrased unless quoted) | Used for |
|---|---|---|
| 3 | Applies to commercial banks (banking companies other than SFBs, PBs and LABs; corresponding new banks; SBI) | Starter procedures and rotation rules apply to `CommercialBank` only |
| 9, 10 | HIA sets the scope with prior ACB/LM approval; coverage by unit risk; "random transaction testing of sufficiently large sample" | Seeded random sampling; **no sample size is seeded** (the bank sets it) |
| 11 | Minimum areas, as applicable: (1) cash incl. physical verification of cash; (2) loans and advances: physical verification of securities, sanction delegation, creation of security interest, end use, excess drawings, project monitoring; (3) KYC/AML: transaction monitoring, FATCA/CRS, new and staff accounts, CTR/STR; (4) remittances and bills incl. SWIFT, overdue bills; (5) housekeeping: reconciliations, GL/SGL and parking accounts, opening of internal accounts; (6) treasury; (7) non-fund-based business; (8) forex; (9) clearing; (10) merchant banking; (11) credit and debit cards; (12) conduct of employees; (13) mis-selling; (14) compliance with RBI directions and internal policies | 14 **draft** starter procedures (area and sub-points only) |
| 14 | A partner of a CA firm cannot be concurrent auditor if a partner of that firm is a director on the bank's board | Conflict rule |
| 15 | Own officials must be experienced, trained, senior, and independent of the branch or unit audited | Independence rule (home unit) |
| 18 | (1) "the continuous tenure of an external concurrent auditor with the bank does not exceed five years"; (2) "no concurrent auditor shall be allowed to continue with a branch / business unit for a period of more than three years"; (3) "the age limit for retired staff engaged as concurrent auditors does not exceed 70 years" | Rotation and age rules |
| 21, 22 | Structured findings format; minor irregularities rectified on the spot, major ones reported immediately to HO or the controlling office | Exception severity (Minor/Major) and disposition rules |
| 24 | Fraud reported immediately to IAD (HO), the CVO and the branch manager (unless involved) | "Suspected irregularity: referred for investigation". The system never labels anything as fraud. |

The para 11 wording above is a paraphrase made by the fetching tool from the official page, not RBI text. Starter procedures say so and cite the para number.

## 2. Decisions

- **W1. Procedure library per organisation** (schema `wp`).
  - Every procedure has all the fields the prompt lists: objective, criterion, required evidence, population, sampling method, test steps, expected result, exception conditions, limitations, source note, cited clause ids, physical-verification flag, value tolerance, audit types and entity categories.
  - Lifecycle Draft → Approved → Retired. Approval needs a manager or partner other than the author, and every text field filled. Approved versions are immutable; changes go into a new version (same code, version + 1), and approving it retires the previous one. Workpapers keep the version they were created from.
  - Cited clauses must be verified in a published library version (as in Phase 7).
- **W2. Starter.** "Add concurrent-audit starter" creates the 14 para 11 areas as **drafts**: area, sub-points as test-step headings, source note, physical verification flagged for areas (1) and (2). Objective, criterion, population, expected result, exception conditions and limitations are left empty, so a human must write them before approval. Nothing is invented.
- **W3. Applicability.** A workpaper can use a procedure only if the procedure lists the engagement's audit type and the entity's category.
- **W4. Workpaper** (per engagement):
  - Created from an approved procedure, optionally linked to a step of an approved programme of the same engagement and to a branch or unit of the entity.
  - Records population description, source, size and a completeness note. The system never assumes a population is complete; the preparer states how completeness was checked.
  - Draft → Submitted → Reviewed (signed off), or Returned to Draft with a note.
- **W5. Sampling** (`SamplingEngine`, version `seeded-sha256-1`, pure):
  - Methods: Full (every item), Random (seeded), Judgemental (items chosen by the preparer, with a rationale), Inquiry/observation (test points entered by hand).
  - Random selection: a partial Fisher–Yates shuffle driven by SHA-256(seed, counter) with rejection sampling, so the same population size, sample size and seed always give the same items, on any machine.
  - The seed, engine version and time are stored. A sample can be redrawn only while no item has a result.
  - If the linked universe item's current approved assessment requires 100 % testing (Phase 7 cell C), the method must be Full.
- **W6. Results are deterministic.**
  - Each sample item is Pass, Exception or Not applicable, entered by a human. Where the procedure compares amounts, the item records expected and observed values and the result is computed: Pass if |observed − expected| ≤ tolerance, else Exception.
  - The conclusion (`WorkpaperRules.Conclude`) counts tested items and exceptions and gives No exceptions / Exceptions noted, with an inputs hash. It is stored at submission and recomputed at sign-off; a mismatch refuses sign-off.
- **W7. Exceptions.**
  - Every Exception item needs at least one exception record: description, severity Minor or Major (para 22), and an optional "suspected irregularity" flag.
  - Dispositions: Rectified on the spot (Minor only), Reported to the controlling office (reference and date), Referred for investigation (required when suspected), Not an exception (with a reason). Open exceptions block submission.
  - The words "fraud" and "fraudulent" are never generated by the system; a suspected irregularity is shown as referred for investigation.
- **W8. Physical verification.**
  - If the procedure requires it, submission needs a physical-verification record made by the team member who performed it: date, place, note. It is recorded by that user only, never by an agent, and never from documents.
  - The agent narrative tool refuses text that claims physical verification, counting or inspection (W10).
- **W9. Review and sign-off.**
  - Reviewers raise review notes on a submitted workpaper; the preparer responds after a return; the reviewer clears them.
  - Sign-off needs the engagement reviewer, lead or a partner who is not the preparer and did not record any sample result. No open notes. The conclusion must reproduce.
  - Reviewed workpapers are immutable. The database CHECK constraints repeat the four-eyes rules.
- **W10. AI.**
  - New read tool `list_workpapers` (status, procedure, sample and exception counts; no narratives).
  - New write tool `draft_workpaper_narrative`: a proposal that, once approved by the lead or a partner, is stored as an **AI draft** on a Draft workpaper. It is never the narrative. A human must adopt it (copy it into the narrative under their own name) before it counts.
  - The tool and the adoption both refuse physical-verification claims. Agents cannot record results, exceptions, dispositions, physical verification or sign-off.
- **W11. Concurrent-auditor register and rotation rules** (per entity, `ConcurrentAuditRules`, pure):
  - The register holds auditors (external firm, bank staff, retired bank staff), their assignments to branches or units (start and end dates), and the bank's Board/ACB-approved concurrent-audit policy (para 13) with the break that ends continuous tenure.
  - Rules, checked as of a date (planned end dates count as future breaches):
    - external auditor's continuous tenure with the bank > 5 years (para 18(1));
    - any auditor continuing with the same branch or unit > 3 years (para 18(2));
    - retired staff aged over 70 on any assignment day, or date of birth missing (para 18(3));
    - firm partner who is a director of the bank (para 14);
    - bank staff assigned to their own home unit (para 15).
  - "Exceeds five years" means the span ends after the day before the fifth anniversary of its start. "Exceeds 70 years" means any assignment day after the 70th birthday. These are my readings and need confirmation.
  - Continuity: spans are merged when the gap between them is shorter than the policy's break months. With no policy recorded, no gap breaks continuity (the strictest reading), and the page says so.
  - Violations are reported, not blocked, so historic data can be recorded.
  - The rules run only for `CommercialBank`; other categories show "not evaluated" (para 3).

## 3. Permissions (all checked in `WorkpaperService`)

| Action | Allowed |
|---|---|
| View procedures, register | Any active member except a client contributor alone |
| Draft or edit procedures, add starter | Auditor, manager, partner |
| Approve or retire a procedure | Manager or partner, not the author (approval) |
| Edit register and assignments | Manager, partner |
| Record the concurrent-audit policy | Partner |
| Create or edit workpapers, sample results, exceptions, physical verification | Non-read-only engagement team member, engagement active |
| Submit | The preparer (creator) or another non-read-only team member |
| Raise or clear review notes, return, sign off | Engagement reviewer, lead or partner, not the preparer (sign-off also not a tester) |
| Decide an AI narrative proposal | Engagement lead or partner (Phase 6 rule) |

Foreign and missing ids give `AccessDeniedException` (404) and are audited.

## 4. Data model (schema `wp`)

`Procedures`, `Workpapers`, `SampleItems`, `Exceptions`, `WorkpaperEvidence`, `ReviewNotes`, `ConcurrentAuditPolicies`, `ConcurrentAuditors`, `AuditorAssignments`.

## 5. Pages

| Page | Purpose |
|---|---|
| `/Audit/Procedures` | Organisation's procedure library, starter import |
| `/Audit/Procedure?id=` | Edit, approve, new version, retire |
| `/Audit/Auditors?entity=` | Concurrent-auditor register, policy, assignments, rule results |
| `/Engagements/Workpapers?engagement=` | Workpapers of an engagement; create from an approved procedure |
| `/Engagements/Workpaper?id=` | Population and sample, results, exceptions, evidence, physical verification, narrative, review notes, sign-off |
