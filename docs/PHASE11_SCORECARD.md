# Phase 11 validation scorecard

Synthetic pack only (SYNTHETIC TEST DATA — NOT FOR OFFICIAL USE). Generated 2026-12-02 17:35 UTC by `ValidationRunTests` against the test database. Ground truth: `tests/Regtech.Tests/Validation/Pack/manifest.json` (hand-written).

## 1. Upload and extraction

| Measure | Expected | Actual | Result |
|---|---|---|---|
| Files uploaded (clean scan, downloadable) | 21 | 21 | PASS |
| Sanction letters with a text layer | 10 | 10 | PASS |
| Letters carrying the watermark | 10 | 10 | PASS |
| Letter fields extracted equal to the sanction register | 60 | 60 | PASS |

Field extraction is a deterministic `Label: value` reader in the harness over the text layer; the product has no document field parser or OCR.

## 2. Evidence completeness

| Measure | Expected | Actual | Result |
|---|---|---|---|
| Checklist requests created and sent | 7 | 7 | PASS |
| Requests still missing evidence | 0 | 0 | PASS |

## 3. Population completeness

| File | Dataset | Rows expected | Read | Accepted | Rejected | Total field | Total expected | Total actual | Control status | Result |
|---|---|---|---|---|---|---|---|---|---|---|
| customer_kyc.csv | CustomerKyc | 20 | 20 | 20 | 0 | – | – | – | Matched | PASS |
| loan_sanctions.csv | LoanSanctions | 12 | 12 | 12 | 0 | sanctionedAmount | 30,100,000.00 | 30,100,000.00 | Matched | PASS |
| loan_accounts.csv | LoanAccounts | 12 | 12 | 12 | 0 | – | – | – | Matched | PASS |
| loan_repayments.csv | LoanRepayments | 34 | 34 | 34 | 0 | amount | 2,220,000.00 | 2,220,000.00 | Matched | PASS |
| account_transactions_1.csv | AccountTransactions | 20 | 20 | 20 | 0 | amount | 48,875.00 | 48,875.00 | Matched | PASS |
| account_transactions_2.csv | AccountTransactions | 16 | 16 | 16 | 0 | amount | 80,262.50 | 80,262.50 | Matched | PASS |
| bank_statement.csv | BankStatement | 10 | 10 | 10 | 0 | amount | 91,850.00 | 91,850.00 | Matched | PASS |
| cash_book.csv | CashBook | 11 | 11 | 11 | 0 | amount | 110,100.00 | 110,100.00 | Matched | PASS |
| journal_lines.csv | JournalLines | 17 | 17 | 17 | 0 | debit | 155,000.00 | 155,000.00 | Matched | PASS |
| purchase_invoices.csv | PurchaseInvoices | 10 | 10 | 10 | 0 | amount | 220,600.00 | 220,600.00 | Matched | PASS |

## 4. Deterministic accuracy (per rule)

| Rule | Status | Exceptions | Planted | True positives | False positives | Missed | Precision | Recall | Clean controls flagged | Result |
|---|---|---|---|---|---|---|---|---|---|---|
| LOAN-SANCTION-EVIDENCE | Completed | 2 | 2 | 2 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |
| LOAN-SANCTION-AUTHORITY | Completed | 1 | 1 | 1 | 0 | 0 | 1.00 | 1.00 | 0 of 2 | PASS |
| LOAN-DPD | Completed | 1 | 1 | 1 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |
| TXN-DUPLICATE | Completed | 1 | 1 | 1 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |
| RECON-BANK-CASH | Completed | 1 | 1 | 1 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |
| KYC-FIELDS | Completed | 2 | 2 | 2 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |
| INV-DUPLICATE | Completed | 1 | 1 | 1 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |
| JE-BALANCE | Completed | 1 | 1 | 1 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |
| WORKPAPER-CASH (procedure) | Completed | 1 | 1 | 1 | 0 | 0 | 1.00 | 1.00 | 0 of 1 | PASS |

Overall: 11 true positives, 0 false positives, 0 missed; precision 1.00, recall 1.00.

## 5. Source-location accuracy

| Rule | Manifest locations | Cited by the matching exception | Result |
|---|---|---|---|
| LOAN-SANCTION-EVIDENCE | 2 | 2 | PASS |
| LOAN-SANCTION-AUTHORITY | 1 | 1 | PASS |
| LOAN-DPD | 3 | 3 | PASS |
| TXN-DUPLICATE | 2 | 2 | PASS |
| RECON-BANK-CASH | 1 | 1 | PASS |
| KYC-FIELDS | 2 | 2 | PASS |
| INV-DUPLICATE | 2 | 2 | PASS |
| JE-BALANCE | 2 | 2 | PASS |
| WORKPAPER-CASH (procedure) | 1 | 1 | PASS |

## 6. Regulation: applicability and stale citations

| Check | Expected | Actual | Result |
|---|---|---|---|
| Applicable: SANCTION-RECORDS-2026 | yes | yes | PASS |
| Not applicable: SANCTION-RECORDS-2024 | no | no | PASS |
| Not applicable: SANCTION-RECORDS-UCB | no | no | PASS |
| UCB-only direction listed as for another category | yes | yes | PASS |
| Citing the superseded v1 clause in a finding | refused | refused (not in force) | PASS |
| Citing the UCB-only clause in a finding | refused | refused (other category) | PASS |
| Citing the in-force v2 clause | accepted | accepted | PASS |

## 7. AI citation correctness (scripted model, not an AI)

The scripted model plays a fixed sequence of actions; this measures the platform's guards, not a model's accuracy.

| Check | Expected | Actual | Result |
|---|---|---|---|
| Clause search returns only the in-force v2 clause | v2 only | v2 only | PASS |
| Proposal citing the superseded v1 clause | Refused | Refused | PASS |
| Finding proposals created | 1 | 1 | PASS |
| Run status | AwaitingApproval or Completed | AwaitingApproval or Completed | PASS |
| Approved proposal: clauses kept | v2 only | v2 only | PASS |
| Approved proposal: provenance label | AiSuggestion | AiSuggestion | PASS |
| AI draft wording free of "fraud" | yes | yes | PASS |

## 8. Provider failures

| Check | Expected | Actual | Result |
|---|---|---|---|
| Run against a provider answering 503 | Failed | Failed | PASS |
| Proposals from the failed run | 0 | 0 | PASS |
| Failure step logged with a gateway execution log | yes | yes | PASS |
| Gateway log rows for the failed call, none reported as success | 1 failed | 1 failed | PASS |

## 9. Human review and report

| Step | Expected | Actual | Result |
|---|---|---|---|
| Submitting an unconfirmed AI suggestion | refused | refused | PASS |
| Approval by the AI confirmer | denied | denied | PASS |
| AI finding after partner approval | Final | Final | PASS |
| Human finding (cash, P7) after partner approval | Approved | Approved | PASS |
| Report signed by the partner | Signed | Signed | PASS |
| Report hash verifies | yes | yes | PASS |
| Report lists both findings | yes | yes | PASS |
| Report cites the v2 clause and not v1 | yes | yes | PASS |
| Report free of "fraud" | yes | yes | PASS |

## Summary

Every check matched the ground truth.
