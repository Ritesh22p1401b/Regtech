# Phase 9 report: transaction imports, audit analytics and sampling

The design and decisions T1–T11 are in `PHASE9_DESIGN.md`. Synthetic data only; no live AI.

## 1. What was built

- **Domain** (`src/Regtech.Domain/Analytics`):
  - `DatasetCatalogue` (`datasets-1`): 12 canonical datasets, including the fixed asset register (added for TEST-012), with typed and required fields. Limits: 50,000 rows, 60 columns, 400 characters per cell.
  - `FieldParser`: decimals (Indian and Western grouping, parentheses for negatives), dates in one declared format (never guessed), date-times, integers. `RowRules` adds per-dataset row checks (a journal line needs a debit or a credit, no negative quantities, EMI > 0, DPD ≥ 0).
  - `AnalyticsRules` (`analytics-engine-1`): the 12 rules in T5, each separately versioned. Each returns Completed, Not run, Blocked – missing data or Inconclusive, with a parameters hash and a result hash.
  - `PopulationSampler` (`risk-strata-1`, on `SamplingEngine` `seeded-sha256-1`), `TriageEngine` (`mad-z-1`), `RowCodec`, `ImportRules`.
- **Infrastructure:** `TabularReader`, with no new NuGet package.
  - CSV follows RFC 4180, in strict UTF-8 with or without BOM.
  - XLSX is read with `ZipArchive` and `XmlReader`, with DTDs prohibited and a 200 MB part limit. It handles shared and inline strings, date styles, the 1904 date system and cached formula values; formulas are never evaluated. Package and XML errors become format errors.
- **Application** (`AnalyticsService`, `App.Analytics`):
  - The import lifecycle Draft → Validated → Accepted → Withdrawn. Rows are bulk-inserted inside the service transaction.
  - The original is re-verified by SHA-256 before every read. A mismatch is audited as `EvidenceIntegrityFailure`.
  - Control totals and completeness notes, parameters with a source, rule runs with a reproduction check, dispositions, samples and triage.
  - All authorisation is in the service, and every write is audited (11 new audit actions).
- **Agents:** `summarise_transaction_population` is live and read-only: counts, statuses and exception counts, never row values. It was added to the loan-file-review and control-testing agents. Agents cannot import, run rules, sample or dispose.
- **Pages:**
  - `/Analytics/?engagement=`: imports, the rule catalogue with parameters and latest run, run history and samples.
  - `/Analytics/Import`: layout and mapping, validation, rejected rows, control totals, accept and withdraw, triage, drawing a sample.
  - `/Analytics/Run`: the run record, inputs and hashes, the reproduction banner, and exceptions with source rows and dispositions.
  - `/Analytics/Sample`: the sample record and selected rows.
  - A "Transaction analytics" link on the engagement page. There is no site-menu entry, because analytics is always per engagement.
- **Changes made while building the pages:**
  - Changing the sheet or header row now replaces the mapping with a fresh suggestion for the new columns. Before, a mapping made against the old columns was kept and silently pointed at the wrong data.
  - Cell text keeps line breaks inside quoted CSV values. Before, they were stripped as control characters.

## 2. Schema changes (migration `202612021209052_Phase9_Analytics`)

- **New schema `ana`:** `Imports`, `ImportRows`, `ParameterSets`, `Runs`, `RunInputs`, `Exceptions`, `ExceptionSources`, `Samples`, `SampleRows`, `TriageSignals`.
- **Hand-written constraints:** 16 foreign keys, plus CHECK constraints:
  - accepting needs a completeness note or control totals, and a differing row count needs the note;
  - withdrawal needs a reason and a person;
  - dispositions need their note or reference;
  - sample and triage value ranges.
- **Previewed** with `Update-Database.ps1 -Script`: only `ana` CREATE/ALTER statements and the history row. Applied to `ReguAudit`.
- **Hand correction on dev:** after TEST-012 needed a 12th dataset, I edited the migration's `CK_AnaImports_Values` to `Dataset BETWEEN 1 AND 12`. On the dev database I altered that one constraint by hand to match; the `ana` tables were empty. A fresh database gets it from the migration, as the E2E database did.

## 3. Verified results (2026-12-02)

- **MSBuild:** 0 errors, 0 warnings, no new binding redirects (`MSB3247`). **`aspnet_compiler`:** every page precompiles.
- **`dotnet test`:** **535 passed, 0 failed** (81 more than Phase 8). Migration drift and reversibility tests are included.
- **Exit criterion met:**
  - All 28 hand-written scenarios in `manifest.json` give exactly the expected result.
  - TEST-001…010 planted cases are detected at the exact source rows, and their clean controls give no exceptions.
  - Also covered: an XLSX variant of TEST-003, TEST-012, TEST-014 and a limit check.
  - Every run reproduces, and none contains the word "fraud".
- **Mutation checks (2/2 caught after a test fix):**

  | Mutation | Tests failed |
  |---|---|
  | JE-BALANCE: `<= tolerance` → `< tolerance` | 3 |
  | Runner allowed to dispose their own run's exceptions | 1 |

  The second mutation **survived at first**. The only runner in the tests was the auditor, who is refused anyway because only a reviewer, lead or partner may dispose. I added a case where the lead runs the rule and is refused; it now fails under the mutation and passes on the real code.
- **IIS Express end to end: 122/122 checks** (80 from Phase 8 plus 42 new) on a fresh `ReguAudit_E2E` database, dropped afterwards. `connectionStrings.config` was restored.
  - Evidence: the lead creates and sends a request, and the auditor uploads the CSV and XLSX extracts (multipart, real scanner path).
  - Import:
    - the suggested mapping is applied and all rows are validated;
    - Accept stays disabled until completeness is recorded;
    - after a completeness note the import is accepted, and sampling is offered.
  - XLSX: choosing the Register sheet and header row 3 re-suggests the mapping, and the 7 data rows validate.
  - Parameters: the auditor cannot save them; the lead is refused without a source and then saves them with one.
  - Runs:
    - JE-HOURS with no journal data is "Blocked – missing data";
    - INV-DUPLICATE gives two exceptions with source rows, and reproduces;
    - the runner gets no disposition controls;
    - the reviewer is refused a false positive without a reason, then records Explained.
  - Sample: random, seed 2026, three rows, reproduced.
  - Isolation:
    - the client contributor and the other organisation get 404 on the overview, import, run and sample pages;
    - unknown and malformed ids give 404;
    - anonymous users are redirected to sign-in.
- **Audit hash chains intact:** `ReguAudit_E2E` 116 events (12 analytics events, exactly the writes made, and none for the refused save); dev `ReguAudit` 672 events.

## 4. Triage signal (`mad-z-1`): precision and recall

Measured by running `TriageEngine` on every supported fixture, with the mapping suggested from the headers:

| Fixture set | Rows | Flagged | Planted amount outliers |
|---|---|---|---|
| journal planted | 12 | rows 2 and 3 (J001, 5,000.00; score 6.2) | none |
| 13 other planted and clean files | 3–11 each | none | none |
| unit-test synthetic group (6 rows, one at 5,000 against ~100) | 7 | the planted row only | 1 |

- **Precision on the Phase 9 fixtures: 0/2.** The two journal flags are just the largest amounts in a six-row group, not planted cases.
- **Recall is not measurable on these fixtures.** They were built for the rules and contain no planted amount outliers. Most groups have fewer than 5 rows, so triage skips them.
- On the one purpose-built synthetic group, recall is 1/1 with no false positives. That is not evidence of real-world performance.
- The page says triage is "validated on synthetic fixtures only". I recommend treating it as **unvalidated** until a dedicated, larger fixture with planted outliers exists. It never creates exceptions.

## 5. Gaps and points for approval

1. **TEST-011 (payroll) and TEST-013 (loan document checklist) are not covered.** There is no payroll dataset, and a document checklist is a workpaper procedure (Phase 8) rather than a population rule. Proposal: add a payroll dataset in a later phase if wanted; TEST-013 stays a Phase 8 procedure.
2. **Dataset 12 (fixed asset register)** was added beyond the design's 11, so that TEST-012 tests what it says (fixed asset register against ledger).
3. **Parameters:** none has a product default where policy is needed. JE-HOURS, JE-SOD, RECON-CONTROL, TXN-THRESHOLD and LOAN-DPD show "Not run" until the lead records the bank's values with a source. No RBI values are used.
4. **Duplicate-file rule:** the same file is refused for the same dataset in the same engagement, but allowed for a different dataset (a different question about the same data).
5. **Four-eyes on dispositions** is enforced in the service (and covered by the new test), but not by a database CHECK, because the runner is on another table.
6. **Triage** (section 4) needs its own validation before anyone relies on it.
7. **Limits:** 50,000 rows and 5,000 exceptions per run (beyond that the run is Inconclusive). Larger populations need batching in a later phase.
8. **Not committed.** `docs/RESEARCH/RESEARCH_FOLDER_REVIEW.md` is still uncommitted, awaiting your decision.
