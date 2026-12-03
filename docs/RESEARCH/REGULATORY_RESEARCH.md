# Regulatory Research — India banking RBIA, concurrent audit and bank audit guidance

- **Access date:** 2026-11-28
- **Method:** Read the official RBI HTML pages. The linked PDFs and embedded risk-matrix images were **not** read.
- **Status of this note:** An engineering summary, not legal advice. Every rule must be checked against the official PDF and reviewed by a qualified professional before it is encoded.

## 1. Reserve Bank of India (Commercial Banks – Internal Audit Function) Directions, 2026

| Field | Value |
|---|---|
| Publisher | Reserve Bank of India, Department of Supervision |
| URL | https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=13640 |
| Reference | RBI/DoS/2026-27/413; DoS.CO.PPG.7/11.01.005/2026-27 |
| Issued | 31 July 2026 |
| Updated as on | 1 October 2026 (text substituted w.e.f. 1 Oct 2026 following the Commercial Banks – Governance Amendment Directions, 2026; the page doesn't say which paras) |
| Commencement | Immediately on issue (para 2) |
| Applies to | Commercial Banks: banking companies, corresponding new banks and SBI (BR Act 1949 s.5(c), (da), (nc)) (para 3) |
| Excludes | Small Finance Banks, Payments Banks, Local Area Banks (para 3). Foreign banks appear to be covered (refs to Local Management in paras 4, 37). This is an inference to check. |
| Repeals | Existing IA directions/instructions for Commercial Banks (para 38), via circular DoS.CO.PPG.66/11.01.005/2026-27 dated 31 Jul 2026 (https://www.rbi.org.in/scripts/NotificationUser.aspx?Id=13663&Mode=0). The list of repealed items has **not yet been read**. |

Structure: Ch I (1–3), Ch II Board/Senior Mgmt (4–8), Ch III Policy (9–11), Independence (12–15), Risk Assessment (16–22), Scope (23–27), Communication (28), Performance Evaluation (29–30), Outsourcing (31–32), Ch IV Authority (33–35), Tenure (36), Reporting Line (37), Ch V Repeal/Saving/Interpretation (38–41).

### Requirements relevant to the product

| Para | Requirement (paraphrased) | Product implication |
|---|---|---|
| 4 | Board/ACB approves RBIA policy, risk-assessment methodology, and the Annual Audit Plan (schedule + rationale) | Approval workflow objects: Methodology, AAP; plan items must carry a rationale |
| 10 | A maximum period beyond which even low-risk units must be audited | Configurable `MaxAuditIntervalMonths` per risk rating; overdue alerts |
| 13 | All activities and locations, including Risk Management, are risk-assessed; IA assessment independent of the RM dept | Audit universe must be complete; flag unassessed units |
| 16, 19 | Assess at corporate/branch/portfolio/transaction levels, activity-wise and location-wise | Risk assessment keyed by (unit, activity) |
| 17 | Inherent risk (L/M/H) × control risk (L/M/H) → matrix cells A–I; trend stable/increasing/decreasing; matrix per business activity/location; 100% transaction testing for the "extremely high" cell (C); consider 100% for B/F with an increasing trend; surprise audits for low-risk units | Deterministic, versioned matrix calculator; testing-intensity rule. **Update 2026-11-29 (Phase 7):** para 17 states each cell's inherent level, control level and rating in words; the cells A–I (A High×Low→High, B High×Medium→Very High, C High×High→Extremely High, D Medium×Low→Medium, E Medium×Medium→High, F Medium×High→Very High, G Low×Low→Low, H Low×Medium→Medium, I Low×High→High) were seeded from that official HTML text. The PDF and the matrix image were still not read; compare them before production use. |
| 18 | Criteria for level and trend clearly spelt out; quantitative and qualitative inputs | Methodology stores criteria text plus scoring inputs |
| 21 | Nine assessment parameters (prior audit/compliance, business changes, management changes, supervisory results, external audit, industry trends, time since last audit, volume/complexity, budget variance) | Seed `RiskParameters` for the RBI methodology template |
| 22 | Risk assessment at least annually; MIS and data integrity | Annual reassessment reminder; data-quality checks |
| 24–25 | Optional Risk Audit Matrix (magnitude × frequency) with priority combinations | Optional second matrix |
| 26–27 | Minimum scope incl. control environment, fraud-prone gaps, MIS integrity, compliance, transaction testing, follow-up, AML controls | Default procedure library categories |
| 28 | Serious deficiencies reported as soon as identified; significant threats promptly to Board/ACB | Escalation workflow on findings |
| 29–30 | Annual performance review against the AAP; analyse variances | Plan-vs-actual report |
| 31–32 | IA not outsourced; contracted experts with defined scope, reporting, working-paper access | User type "Contracted Expert" with scoped access |
| 35–37 | HIA independent of business; reports to ACB / MD&CEO / WTD; ACB meets HIA quarterly without senior management | Reporting-line metadata on the organisation |
| 36 | HIA tenure preferably at least 3 years | Informational |

No numeric audit intervals, coverage percentages or day-count deadlines are prescribed. All must be bank-configurable.

## 2. Reserve Bank of India (Commercial Banks – Concurrent Audit) Directions, 2026

| Field | Value |
|---|---|
| URL | https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=13644 |
| Reference | RBI/DoS/2026-27/409; DoS.CO.ARG.3/08.91.021/2026-27 |
| Issued | 31 July 2026; updated as on 1 Oct 2026 (para 13 substituted w.e.f. 1 Oct 2026) |
| Commencement | Immediately (para 2) |
| Applies to / excludes | Same as IAF Directions: commercial banks; excludes SFB, PB, LAB |
| Repeals | Existing concurrent-audit instructions for Commercial Banks (para 26), same repeal circular |

### Requirements relevant to the product

| Para | Requirement (paraphrased) | Product implication |
|---|---|---|
| 6, 9 | ACB/LM approves detailed scope; HIA determines scope (activities, branches) | Scope approval object |
| 10 | Coverage based on unit risk; random transaction testing of a "sufficiently large sample" | Seeded, reproducible sampling; sample size is bank-configured |
| 11 | Minimum areas, as applicable: (1) cash incl. physical verification; (2) loans & advances (securities, sanction delegation, security creation, end-use, excess drawings, project monitoring); (3) KYC/AML (monitoring, FATCA/CRS, new/staff accounts, CTR/STR); (4) remittances & bills incl. SWIFT; (5) housekeeping/reconciliations/GL/parking accounts; (6) treasury; (7) non-fund-based; (8) forex; (9) clearing; (10) merchant banking; (11) credit/debit cards; (12) employee conduct; (13) mis-selling; (14) compliance with RBI directions and internal policies | Seed the concurrent-audit checklist template with 14 sections |
| 12 | Cover all Centralised Processing Centres | Unit type "CPC" in the audit universe |
| 13–15 | Board-approved appointment policy; CA-firm conflict (partner is a Director); auditor independent of the audited unit | Conflict checks at assignment |
| 16–17 | Accountability for external firms / in-house auditors | Auditor performance records |
| 18 | External auditor ≤5 years with the bank; ≤3 years for the same branch/unit; retired staff ≤70 years | **Rotation-limit validation rules** |
| 21 | Findings in a structured format prescribed by the bank | Configurable findings template |
| 22 | Minor irregularities rectified on the spot; major ones reported immediately to HO/controlling office | Finding severity → routing |
| 23 | Quarterly review to ACB/LM; zone-wise quarterly reporting | Quarterly report generator |
| 24 | Fraud reported immediately to IAD (HO), CVO and branch manager (unless involved) | "Suspected fraud" escalation path. The system flags for human escalation and never labels fraud itself. |
| 25 | Follow-up and rectification get high priority | Remediation tracker |

## 3. RBI circular "RBIA Framework – Strengthening Governance arrangements" (2021)

- URL: https://www.rbi.org.in/scripts/BS_ViewMasCirculardetails.aspx?id=12011
- RBI/2020-21/83; DoS.CO.PPG./SEC.04/11.01.005/2020-21; 7 Jan 2021. Addressed to SCBs (excl. RRBs), LABs, SFBs, PBs.
- Content: HIA authority, competence (incl. data analytics), staff rotation, HIA tenure (≥3 yrs preferred), reporting line, remuneration, no outsourcing, documentation.
- **Status: unconfirmed.** No repeal notice on the page, and the 2026 Directions don't name it. Repeal depends on the list in DoS.CO.PPG.66/11.01.005/2026-27. Because the 2026 Directions exclude SFBs/PBs/LABs, the 2021 circular, or separate 2026 directions for those bank types, may still govern them. RBI's draft-directions page shows separate versions for SFB, PB, LAB, UCB and NBFC.
- **Next step:** read circular Id=13663 and RBI's directions for SFB/PB/LAB.

## 3A. Applicability by entity category (as researched 2026-11-28)

RBI issued **separate** 2026 audit directions for each bank category, all dated 31 Jul 2026. The product must store applicability per category and never carry the commercial-bank rules over to another category.

| Entity category | Internal Audit Function | Concurrent Audit | Verification level |
|---|---|---|---|
| Commercial banks (banking companies, nationalised banks, SBI; foreign banks appear covered) | Commercial Banks IAF Directions 2026 (RBI/DoS/2026-27/413) | Commercial Banks CA Directions 2026 (RBI/DoS/2026-27/409) | **Official RBI page read** |
| Small Finance Banks | SFB IAF Directions 2026 (RBI/DoS/2026-27/422) | SFB CA Directions 2026 (RBI/DoS/2026-27/418) | Search results citing RBI notifications. Text **not read** |
| Payments Banks | PB IAF Directions 2026 (title only) | PB CA Directions 2026 (title only) | Secondary listing (Fintellix newsletter). **Unverified** |
| Urban Co-operative Banks | UCB IAF Directions 2026 (title only) | UCB CA Directions 2026 (issued under BR Act s.35A r/w s.56) | Secondary (taxguru). **Unverified** |
| Local Area Banks | Excluded from the commercial-bank directions. LAB-specific direction not yet located | Not yet located | **Open** |
| Regional Rural Banks | Not within the s.5(c)/(da)/(nc) definition cited by the commercial-bank directions (my inference) | — | **Open, needs review** |
| NBFCs | Not covered by the bank directions. A draft NBFC version was seen on RBI's draft-directions page | — | **Open** |

Statutory audit directions (Commercial Banks, PBs, UCBs) were also issued on 31 Jul 2026. They are relevant to a later statutory/branch-audit pack.

Sources: https://www.rbi.org.in/Scripts/BS_ViewREwiseDraftDirections.aspx ; https://taxguru.in/rbi/rbi-issues-small-finance-banks-concurrent-audit-directions-2026-risk-based-audit-framework.html ; https://taxguru.in/rbi/rbi-issues-urban-operative-banks-concurrent-audit-directions-2026.html ; https://fintellix.com/wp-content/uploads/2026/08/July26_RBI_Newsletter.pdf

Implication: the Phase 3 regulatory library is keyed by `(Regulator, EntityCategory, DocumentVersion, EffectiveFrom/To)`. The MVP seeds only the commercial-bank pack. The other categories get it only after their official texts are read.

## 4. Secondary-source discrepancy

taxguru.in cites "DoS.CO.PPG.66/11.01.005/2026-27" as the IAF Directions' reference. RBI's own page shows that number as the **repeal circular**; the Directions are DoS.CO.PPG.7/11.01.005/2026-27. Cite RBI directly.
## 5. ICAI — Guidance Note on Audit of Banks (2025 Edition)

| Field | Value |
|---|---|
| Publisher | Auditing and Assurance Standards Board (AASB), ICAI |
| URLs | https://www.icai.org/post/22556 ; https://www.icai.org/post/guidance-note-on-audit-of-banks-2025-edition |
| Published | 18 February 2025 (revised annually) |
| Nature | Professional **guidance** for statutory audit of banks and branches; not stated to be mandatory |
| Structure | A Foreword/Preface; B Text; C1 Appendices – Statutory Central Audit; C2 Appendices – Bank Branch Audit; D RBI Master Circulars; E RBI Master Directions; F Notifications/FAQs |
| Scope gap | Concurrent and internal audit are not mentioned on the landing pages. It was published **before** the RBI 2026 Directions, so the RBI material reproduced in it predates them. |
| Downloads | Free PDFs/RAR archives on resource.cdn.icai.org. The copyright/T&C pages (https://www.icai.org/post/16585, /16566) **have not been read**. Check them before storing extracts in the product. |

Product use: a source for the branch statutory-audit checklist (later pack). It is not the authority for RBIA or concurrent-audit rules.

