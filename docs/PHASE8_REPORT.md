# Phase 8 report: banking audit procedures and workpapers

The design, regulatory basis and decisions W1–W11 are in `PHASE8_DESIGN.md`. Synthetic data only; no live AI.

## 1. What was built

- **Domain** (`src/Regtech.Domain/Workpapers`):
  - `SamplingEngine` (`seeded-sha256-1`): a seeded partial Fisher–Yates shuffle over SHA-256, with rejection sampling.
  - `WorkpaperRules` (`workpaper-rules-1`): amount comparison with tolerance, the conclusion and its inputs hash, disposition rules, and the physical-verification claim filter.
  - `ConcurrentAuditRules`: paras 14, 15, 18(1)–(3), commercial banks only.
  - The para 11 starter: 14 draft areas.
- **Application** (`WorkpaperService`, `App.Workpapers`):
  - procedure library (Draft → Approved → Retired, with versions);
  - workpapers: population, sampling, results, exceptions and dispositions, evidence links, citations, physical verification, narrative and AI-draft adoption, submission, review notes, return and sign-off;
  - the concurrent-auditor register, policy and assignments.
  - All authorisation is in the service, and every write is audited.
- **Agents:** read tool `list_workpapers`, and write tool `draft_workpaper_narrative`. That tool only makes a proposal, which becomes an AI draft once approved and must then be adopted by a human.
- **Pages:**
  - `/Audit/Procedures`, `/Audit/Procedure`, `/Audit/Auditors`;
  - `/Engagements/Workpapers`, `/Engagements/Workpaper`;
  - a Workpapers link on the engagement page, and "Audit procedures" in the desktop and mobile menus.
- **Fix found while building the pages:** `GetWorkpaper.CanSignOff` showed the sign-off button to the person who recorded physical verification, although `SignOffWorkpaper` refuses them. The flag now matches the service rule.
- **Wording:** the workpaper page's help text no longer contains the word "fraud" (W7).

## 2. Schema changes (migration `202611291134208_Phase8_Workpapers`)

- New schema `wp`:
  - tables `Procedures`, `Workpapers`, `SampleItems`, `Exceptions`, `WorkpaperEvidence`, `ReviewNotes`, `ConcurrentAuditPolicies`, `ConcurrentAuditors`, `AuditorAssignments`;
  - foreign keys, unique indexes, and CHECK constraints for the four-eyes rules.
- The `agent.Approvals` CHECK constraint `CK_AgentApprovals_Values` is dropped and re-added with `Kind BETWEEN 1 AND 5`, for the narrative proposal. No data changes.
- Previewed with `Update-Database.ps1 -Script`: only these CREATE/ALTER statements, and no DROP TABLE or DELETE. Applied to `ReguAudit`.
- Applied from scratch, together with all earlier migrations, to a new `ReguAudit_E2E` database (twice).

## 3. Verified results (2026-12-02)

- **MSBuild:** 0 errors, 0 warnings, no new binding redirects (`MSB3247`).
- **`aspnet_compiler`:** every page precompiles. A planted markup error in `Workpaper.aspx` was reported, which proves the check works; it was then removed.
- **`dotnet test`:** **454 passed, 0 failed** (70 more than Phase 7).
- **Mutation checks (3/3 caught):**

  | Mutation | Tests failed |
  |---|---|
  | Branch tenure limit 3 → 4 years | 5 |
  | Sampling seed ignored | 3 |
  | Author allowed to approve their own procedure | 1 |

- **IIS Express end to end: 80/80 checks** on a fresh `ReguAudit_E2E` database.
  - The driver (`tools/e2e`) is a C# Web Forms client that posts real forms with ViewState and event validation.
  - Accounts were created through the app: platform admin via `/Setup`, two organisations, partner, lead and reviewer (audit managers), auditor, client contributor, and an outsider in the other organisation.
  - Covered:
    - Navigation (desktop and mobile master) and sign-in redirects for anonymous users.
    - Starter: 14 drafts, re-run adds none; an incomplete draft cannot be approved.
    - Procedure written by the auditor:
      - the author cannot approve, and an unverified clause is refused;
      - the manager approves, the approved version is read-only, and v2 is a draft.
    - Only the approved, applicable procedure is offered for a workpaper.
    - Sampling:
      - seed 42 gives the same 5 items on redraw, and seed 43 gives different ones;
      - submission is blocked while items are untested.
    - Results and exceptions:
      - a difference within tolerance is computed as Pass; one beyond it is computed as Exception, even when Pass is chosen by hand;
      - Not applicable without a note is refused;
      - a Major, suspected exception cannot be "rectified on the spot", and is referred for investigation with a reference;
      - no "fraud" wording appears on the page.
    - Submission and review:
      - physical verification is recorded by the auditor; then narrative, then submit (Exceptions Noted, hash matches);
      - the preparer cannot review; an open review note hides sign-off;
      - return, response, resubmit, clear, then sign-off by the reviewer; a reviewed workpaper is read-only.
    - Register:
      - the auditor can view only; a manager edits; only a partner records the policy;
      - violations of para 18(2) (branch over 3 years), 18(1) (bank over 5 years) and 18(3) (retired staff over 70) are flagged and counted;
      - editing and removal work, and the as-of date recheck works;
      - the SFB shows "not evaluated" (para 3).
    - 404 for the client contributor and the other organisation on the library, procedure, workpaper, workpaper list and register. An unknown edit id is also 404. Health returns 200.
  - The first attempt stopped on two driver bugs: an ISO jurisdiction value, and link parsing that missed single-quoted `href`s. No application changes were needed.
- **Audit:**
  - Nine `AccessDenied` events in `ReguAudit_E2E`, one per service-level 404 check.
  - Every Phase 8 write has its event.
  - Hash chains are intact: `ReguAudit_E2E` (95 events) and dev `ReguAudit` (672 events, unchanged).

## 4. Deviations and known limitations

- **Regulatory content.**
  - The para 11 areas are a paraphrase from the official HTML page (`id=13644`), not RBI text, and the PDF was not read. Starter drafts say so.
  - No sample sizes are seeded; the bank sets them.
- **Readings that need confirmation:**
  - "exceeds five years" and "exceeds 70 years" (design §2, W11);
  - with no policy recorded, no gap breaks continuity (the strictest reading).
- **Pages.**
  - Clause ids are typed as GUIDs; there is no clause picker (as in Phase 7).
  - The workpaper citation box replaces the whole list.
  - The auditor edit form finds the home unit by its display text.
- **Test tooling.**
  - The end-to-end driver is in `tools/e2e` (see its README).
  - `ReguAudit_E2E` is left on the local server with synthetic data. It can be dropped.
- **AI:** no live model was used. The narrative tool is covered by unit tests with scripted models.

## 5. For approval

- W1–W11 as implemented, in particular:
  - Minor/Major severity and the disposition rules;
  - sign-off excludes the preparer, the submitter, testers and the physical-verification recorder;
  - rotation violations are reported, not blocked.
- The tenure and age readings above.
- An AI narrative is only a draft until a team member adopts it.
- **Next (needs approval):** Phase 9.
