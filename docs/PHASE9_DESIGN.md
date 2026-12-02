# Phase 9 design: transaction imports, audit analytics and sampling

Status: implemented and approved on 2026-12-02. Results, deviations and open points are in `PHASE9_REPORT.md`.

**Phase prompt** (`REGUAUDIT_AI_PHASE_PROMPTS.md`, 28 Nov version, Phase 9):
- Controlled CSV/XLSX import of approved banking and accounting populations.
- Validation of schema, mappings, dates, currency, duplicates, row counts, control totals, rejected rows and completeness.
- The original file, its hash and source row references are kept.
- Deterministic procedures: debit/credit balance, duplicates, unusual timing, threshold/limit breaches, overdue/repayment inconsistencies, reconciliation, journal patterns, sequence gaps and approved control rules.
- Reproducible risk-based sampling with a documented population, method, size, seed and exclusions.
- Statistical anomaly detection only as a separately versioned triage signal, never labelled as fraud.
- Every exception links to the exact file, sheet, row and transaction, the rule version, a rationale and the reviewer's disposition.
- Clean as well as planted fixtures.

**Plan exit criterion** (`IMPLEMENTATION_PLAN.md` §8): TEST-001…010 planted cases are detected, and clean cases are not flagged. The cases are defined in master spec §20, with the result contract in §20.9 and the data controls in §7.1.

## 1. Decisions

### T1. Imports read engagement evidence, not a new upload path
- An import starts from an evidence file of the engagement that is downloadable (scanned, not quarantined) and is CSV or XLSX.
- The original stays in `IEvidenceStore`. Its SHA-256 is checked again before parsing, as for downloads.
- The import records the file id, its hash, the source system, the extraction time, the timezone and the declared currency (§7.1).
- No new upload code: Phase 4's allow-list, signature, package and malware checks all apply.

### T2. Dataset catalogue (`DatasetCatalogue`, version `datasets-1`)
- A fixed set of canonical datasets. Each field has a type (text, decimal, date, date-time, integer) and a required flag.

  | Dataset | Key fields |
  |---|---|
  | Journal lines | journal id, line, posting date-time, account, debit, credit, prepared by, approved by |
  | Trial balance / ledger control | account, balance |
  | Purchase invoices | vendor, invoice ref, date, amount, PO number, item, quantity, unit price |
  | Sales invoices | invoice ref, date, customer, amount |
  | Purchase orders | PO, item, quantity, unit price |
  | Goods receipts | GRN, PO, item, quantity |
  | Bank statement | transaction id, date, amount, reference |
  | Cash book | entry id, date, amount, reference |
  | Account transactions | transaction id, account, date-time, amount, channel/type |
  | Loan accounts | account, EMI, first EMI date, reported DPD |
  | Loan repayments | account, date, amount |
  | Fixed asset register | asset id, cost, accumulated depreciation, net book value (added during the build for TEST-012) |

- Adding a dataset is a code change with a version bump. Users cannot define schemas, because schema control is part of the audit trail.

### T3. Mapping and parsing
- The user picks the sheet (XLSX), the header row, the delimiter (CSV), the date format (one of a fixed list) and the currency, then maps each canonical field to a source column. Matching names are suggested automatically, and suggested again whenever a new sheet or header row changes the columns.
- Code names: the disposition enum is `AnalyticsDisposition` and the rule result is `AnalyticsRuleResult`, to avoid clashing with the Phase 8 workpaper types.
- **Parsers** live in Infrastructure, with no new NuGet package:
  - CSV follows RFC 4180, UTF-8 with or without BOM.
  - XLSX is read with `ZipArchive` and `XmlReader`, with DTDs prohibited. It handles shared and inline strings, and date cells via number formats. Formulas give their cached values and are never evaluated.
- **Amounts:** grouping commas are removed (Indian 1,00,000.00 and Western), and parentheses mean negative.
- **Limits:** 50,000 data rows per import and 60 columns. Rows are written with `SqlBulkCopy` inside the service transaction.
- **Row results:** each row is Accepted or Rejected, with reasons (missing required field, unparseable value, currency differing from the declared one). Every stored row keeps its sheet and 1-based row number from the source, which serves as the row reference.

### T4. Data controls and completeness (§7.1)
- **Counts:** rows read, accepted and rejected, and the totals of the dataset's amount fields.
- **Control totals:** the preparer enters the expected row count and amount total from the source system report. The result is *Matched*, *Differs (difference shown)* or *Not provided*.
- **Completeness is never assumed.** An import can be accepted only with matching control totals or a completeness note. Unmatched totals stay visible.
- **Duplicate files:** a file whose SHA-256 is already in an accepted import of the same engagement and dataset is refused as a duplicate import (TEST-005, file level).
- **Lifecycle:** Draft (mapping) → Validated (rows parsed, can be re-validated) → Accepted (locked; rules can use it) → Withdrawn (with a reason; runs that used it are marked as based on a withdrawn import).

### T5. Rules (`AnalyticsRules`, pure Domain code, each versioned)
- Inputs are accepted imports plus a parameter set. Output is a result plus exceptions, with no side effects.
- Decimal arithmetic. Deterministic ordering: by import, then row number.

| Code | TEST | What it checks | Parameters (from the bank's policy) | Category |
|---|---|---|---|---|
| `JE-BALANCE` | 002 | Per journal, Σ debit = Σ credit, within tolerance | tolerance (default 0) | Data inconsistency |
| `JE-HOURS` | 009 | Journal posted outside working hours, on a non-working day or on a listed holiday | start/end time, working days, holidays, timezone | Investigation lead |
| `JE-SOD` | 010 | Same person prepared and approved (trimmed, case-insensitive) | `prohibitSelfApproval` must be recorded | Potential control exception |
| `INV-DUPLICATE` | 001 | Purchase invoices with the same vendor and normalised invoice reference; date and amount compared and reported | – | Investigation lead |
| `INV-SEQUENCE` | 003 | Gaps in a numbered series (prefix + number), per series, between the lowest and highest | – | Investigation lead |
| `TXN-DUPLICATE` | 005 | Same transaction id across the accepted imports of a dataset, or all mapped values equal (matching policy recorded) | policy: id / all-values | Data inconsistency |
| `RECON-BANK-CASH` | 004 | One-to-one matching of bank statement and cash book: equal amount, date within ± N days, reference equal when both present; unmatched items on either side | date window (default 3) | Reconciliation exception |
| `RECON-CONTROL` | 007, 012 | Sub-ledger total (sales invoices, or any dataset amount) against a trial-balance control account | control account, tolerance | Reconciliation exception |
| `THREE-WAY` | 008 | Invoice against PO and GRN by PO and item: quantity and unit price differences beyond tolerance, or missing PO/GRN | quantity and price tolerance | Potential control exception |
| `EVIDENCE-GAP` | 006 | A purchase invoice (above an optional amount) with no engagement evidence file whose name contains the normalised invoice reference | minimum amount | Potential control exception |
| `TXN-THRESHOLD` | – | Account transactions at or above a limit, optionally by channel | limit, channel | Investigation lead |
| `LOAN-DPD` | 014 | Days past due computed from EMIs and repayments (FIFO) against the reported DPD | tolerance in days, as-of date | Data inconsistency (classification review) |

- A rule returns `Completed`, `Not run` (a parameter it needs is not recorded), `Blocked – missing data` (no accepted import of a required dataset, or a required field not mapped) or `Inconclusive` (for example, every row was rejected). An empty input never counts as a clean result (§20.9).
- **Parameters** are recorded per engagement (lead or partner) with a source reference (for example "Board policy FIN-12 §4"). Nothing is presented as an RBI value; RBI sets no such hours or thresholds.

### T6. Runs (§20.9 result contract)
- A run records:
  - the rule code and version, and the parameters with their hash;
  - each input import with its file SHA-256;
  - the population, exclusions, rows evaluated and rows rejected;
  - result counts, start/end time and the person who ran it;
  - a result hash over the canonical exceptions.
- Re-running with the same inputs must give the same result hash; the page shows whether it reproduces.

### T7. Exceptions
- Each exception records the rule and version, the category, a severity (Low/Medium/High, the rule default, which parameters may change), a rationale built from a fixed template with the calculation, the input features as JSON, and one or more **source references** (import, file name, sheet, row number, transaction key).
- **Dispositions:**
  - Open
  - Confirmed exception
  - Explained (with a note)
  - False positive (with a reason)
  - Referred for investigation (with a reference)
- The disposition is made by the engagement reviewer, the lead or a partner, and never by the person who ran the rule.
- The words "fraud" and "fraudulent" are never generated (§7.2): the wording is "exception", "unusual pattern" or "requires investigation".

### T8. Sampling (`PopulationSampler`, version `risk-strata-1`, reusing `SamplingEngine` `seeded-sha256-1`)
- The population is the accepted rows of one import, minus documented exclusions (an amount below a de-minimis value, and rejected rows, which are always excluded).
- **Methods:**
  - *Random*, with a seed.
  - *Risk-based*: a key stratum (amount at or above a key-item threshold, and optionally rows with open exceptions) is taken 100 %, plus a seeded random sample of the rest.
- Recorded: the population hash, size, exclusions, method, size, seed and versions. The same inputs and seed always give the same rows.

### T9. Triage signal (`mad-z-1`)
- A robust z-score of amounts per account or vendor (median and MAD), with a threshold of 3.5.
- It is listed apart from exceptions, as an "unusual pattern (triage, not an exception)". It never creates exceptions, and its validation status is shown ("synthetic fixtures only").
- Precision and recall on the planted fixtures are recorded in the report.

### T10. AI
- `summarise_transaction_population` becomes available, read-only: imports with counts, control-total status, rejected rows, and per rule the latest run status with exception counts by disposition.
- Agents cannot import, run rules, sample or dispose.

### T11. Fixtures and ground truth
- `tests/Regtech.Tests/Analytics/Fixtures` holds synthetic CSV and XLSX files and a `manifest.json`. For each scenario the manifest gives: id, files with SHA-256, planted exceptions at exact rows, the expected rule outcome, the category, and the matching clean control.
- The expected results are written by hand, not computed at test time.

## 2. Permissions (all checked in `AnalyticsService`)

| Action | Allowed |
|---|---|
| View imports, runs, exceptions, samples | Engagement team, or a partner; never a client contributor |
| Create, map, validate, accept or withdraw an import; run rules; draw samples | Non-read-only team member, engagement active |
| Record analytics parameters | Engagement lead or partner |
| Dispose an exception | Engagement reviewer, lead or partner, not the person who ran the rule |

Foreign and missing ids give 404, and the denial is audited.

## 3. Data model (schema `ana`)

`Imports`, `ImportRows`, `ParameterSets`, `Runs`, `RunInputs`, `Exceptions`, `ExceptionSources`, `Samples`, `SampleRows`, `TriageSignals`.

## 4. Pages

| Page | Purpose |
|---|---|
| `/Analytics/?engagement=` | Imports, parameters, rule catalogue with the latest run, triage, samples |
| `/Analytics/Import?id=` | Mapping, validation results, rejected rows, control totals, accept / withdraw |
| `/Analytics/Run?id=` | Run record, reproducibility check, exceptions with sources and disposition |
| `/Analytics/Sample?id=` | Sample record and selected rows |
