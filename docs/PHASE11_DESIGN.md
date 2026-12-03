# Phase 11 design: synthetic test pack and end-to-end validation

Phase prompt (`REGUAUDIT_AI_PHASE_PROMPTS.md`, Phase 11): a synthetic bank and company test environment, independent ground-truth
manifests for clean cases and planted exceptions with exact source locations, the complete flow tested end to end, and accuracy
measured separately for deterministic rules, source locations, population completeness, AI citations and provider failures.
Plan exit criterion (`IMPLEMENTATION_PLAN.md` §8): **an actual-versus-expected report is produced.**

All data is fictional. No real Aadhaar, PAN, account number, IFSC, customer, bank or confidential data. Every generated file carries
`SYNTHETIC TEST DATA — NOT FOR OFFICIAL USE`.

## 1. Mapping the ten planted cases to the platform

| # | Planted case | Detected by | Exists? |
|---|---|---|---|
| P1 | Missing loan sanction evidence | `LOAN-SANCTION-EVIDENCE` (new) | **new rule** |
| P2 | Sanction authority mismatch | `LOAN-SANCTION-AUTHORITY` (new) | **new rule** |
| P3 | Overdue / repayment inconsistency | `LOAN-DPD` | Phase 9 |
| P4 | Duplicate transaction | `TXN-DUPLICATE` | Phase 9 |
| P5 | Unreconciled GL (cash book) entry | `RECON-BANK-CASH` | Phase 9 |
| P6 | Missing KYC field | `KYC-FIELDS` (new) | **new rule** |
| P7 | Cash difference | cash-verification workpaper (tolerance, computed result) | Phase 8 |
| P8 | Duplicate invoice | `INV-DUPLICATE` | Phase 9 |
| P9 | Unbalanced journal | `JE-BALANCE` | Phase 9 |
| P10 | Stale / superseded regulatory clause | citation applicability check (new) | **gap found** |

P10 is a real gap: findings and approved AI finding proposals accept any verified clause of any published version, even one whose
effective dates end before the engagement period (a superseded version). Phase 11 closes it (V3).

## 2. Decisions

### V1. The pack (`tests/Regtech.Tests/Validation/Pack`)

- **Generated, committed, reproducible.** `PackGenerator` (in the test project, fixed seed, invariant culture) writes every file.
  A test regenerates the pack in memory and requires byte-for-byte equality with the committed files and their SHA-256 in the
  manifest. Changing a file therefore means changing the generator and the manifest together.
- **Fictional world:** "Synthetic Test Bank Ltd (FICTIONAL)", branches `SYN-BR01`…`SYN-BR04`, customers `SYNC0001`…, loan accounts
  `SYNLN0001`…, identity references `SYN-ID-0001`… (not shaped like PAN or Aadhaar), a fictional company ledger.
- **Watermark:** CSV line 1 is the watermark and the header is row 2 (imports set header row 2); PDFs and text files contain it.
- **Files:** customers and KYC, loan sanctions, loan accounts, loan repayments, account transactions (two extracts), bank statement,
  cash book, journal lines, purchase invoices, branch cash verification, sanction-letter PDFs (one per loan except the planted gaps),
  and two versions of a synthetic direction (v1 in force 2024–2025, superseded by v2 from 2026).
- **Independent ground truth.** `manifest.json` is written by hand from the plant list, not from rule output: for each case the
  file, the exact row (or file and paragraph), the identifying value and the expected outcome; plus clean controls (rows that look
  similar but must not be flagged) and expected population counts and totals. A test cross-checks that each manifest location really
  holds the planted value, so a wrong manifest fails before any rule runs.

### V2. Three new rules and two datasets (`datasets-2`)

- Datasets: `LoanSanctions` (13: account, customer, sanctioned amount and date, sanctioning authority code, branch) and `CustomerKyc`
  (14: customer id plus optional name, date of birth, address, identity document type and reference, risk category, KYC updated on).
- `LOAN-SANCTION-EVIDENCE` (`loan-sanction-evidence-1`): each sanction (at or above a minimum amount) needs an engagement evidence file
  whose name contains the loan account (letters and digits, upper case), like `EVIDENCE-GAP`.
- `LOAN-SANCTION-AUTHORITY` (`loan-sanction-authority-1`): the sanctioned amount must not exceed the limit of the sanctioning
  authority in the bank's **delegation-of-powers matrix**, a required policy parameter (`BM=500000; RM=2500000; …`) recorded with its
  source. An authority missing from the matrix is an exception too. No product default; never an RBI value.
- `KYC-FIELDS` (`kyc-fields-1`): each customer must have every field listed in the required-fields parameter (from the bank's KYC
  policy, with a source). No product default and no claim about what RBI requires.
- Two parameter types: `LimitMatrix` and `FieldList` (validated against the dataset's field keys). Migration widens the dataset
  CHECK to 1–14.

### V3. Citation applicability (P10)

- A clause cited in a finding must belong to a published version that **applies to the engagement**: the entity's category is in the
  version's scope and its effective dates overlap the engagement period (`GetEngagementApplicability` rules).
- `AddClause` refuses an inapplicable clause with a message naming the reason; `ApproveFinding` re-checks; the finding view marks an
  existing inapplicable citation; `CreateFromAiApproval` drops inapplicable clauses and records the count in the audit details.

### V4. End-to-end validation and the scorecard

`Regtech.Tests.Validation` runs the complete flow through the application services on the test database:

1. create the engagement (synthetic commercial bank, period 2026-07-01…09-30), apply an evidence checklist, send the requests;
2. upload the pack (FakeScanner); check extraction (text layer and watermark found in every PDF);
3. completeness: the two loans without sanction letters show as missing evidence; nothing else;
4. regulation: applicability lists v2 and not v1; citing the v1 clause is refused (P10);
5. imports: every CSV imported at header row 2, validated and accepted; rows and totals match the manifest (population completeness);
6. policy parameters recorded with sources; every rule run; exceptions compared with the manifest;
7. cash verification workpaper (P7) from the branch cash file;
8. agent (scripted model): proposes a finding citing one valid clause, the stale clause and an evidence file; the approval keeps the
   valid clause, drops the stale one (AI citation correctness); a second run against a failing provider is recorded as failed with
   no proposals (provider failures);
9. human review: confirm, submit, approve, issue; report generated and signed by a partner.

Metrics, computed and reported **separately**:

| Metric | How |
|---|---|
| Deterministic accuracy | per rule: true positives, false positives, missed (by identifying value) → precision and recall |
| Source-location accuracy | true positives whose cited file and row equal the manifest |
| Population completeness | rows read, accepted, rejected and amount totals against the manifest |
| Evidence completeness | missing-evidence list against the manifest |
| Regulation | applicability and stale-citation refusal |
| AI citation correctness | citations kept or dropped correctly by the guards (the scripted model is not an AI; this measures the guards) |
| Provider failures | runs against a failing provider: status, no proposals, logged |

The test writes the scorecard (Markdown) to `%TEMP%\ReguAuditTests\validation-scorecard.md` and asserts every expected value. The
report for approval copies the scorecard from a real run. Nothing is claimed as passed unless the run produced it.

### V5. End-to-end UI check

`tools/e2e/Checks.Phase11.cs` uploads the loan-sanction and KYC pack files, imports them at header row 2, records the two policy
parameters and runs the three new rules through the pages, checking the planted exceptions and the watermark on the files.

## 3. Out of scope

- No real-provider AI accuracy figures: there is no live provider in tests (a real-model evaluation needs your provider and data).
- Field extraction from documents is text extraction only; there is no OCR or field parser.
- Workpaper citations keep the Phase 8 rule (verified and published); only findings get the applicability check.
- No performance or load testing beyond the existing limits.
