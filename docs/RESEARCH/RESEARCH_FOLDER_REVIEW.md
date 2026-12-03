# Review of the user's research folder (`F:\research docs`)

Reviewed: 2026-11-29. Read-only: no file from the folder was copied into the repository, and nothing in this review changes the product. Text was extracted locally with `pdftotext` (xpdf 4.06). Five PDFs gave no text because they are image-only (Bradesco audit committee report, CMN Resolutions 4,879 / 4,893 / 4,968, Deloitte Omnia press release) and were **not read**.

Evidence tiers used below:
- **P (primary, binding):** an RBI direction or circular.
- **P-W (primary, withdrawn):** an RBI circular whose PDF carries RBI's "Withdrawn" watermark. Useful for history and wording, but not current law. The withdrawal date could not be read from the extracted text.
- **O (official, not binding):** a report or staff paper from a regulator or authority.
- **S (secondary):** bank disclosures, vendor case studies, academic papers.
- **D (draft or AI-assisted research notes):** the folder's own `.md` reports and the Chapter 6 drafts. These are not evidence and are cited for nothing.

## 1. Indian sources

| Source | Tier | What it says that matters to the product |
|---|---|---|
| Guidance Note on RBIA, DBS.CO.PP.BC.10/11.01.005/2002-03, 27 Dec 2002 | P (superseded in substance by the 2026 Directions) | The origin of the 3×3 matrix (cells A–I) and the B/F "increasing trend" escalation. 100 % transaction testing for cell C, and to be considered for B/F with an increasing trend. "Transaction-testing with an element of surprise in respect of **low risk areas** which would be audited at relatively longer intervals." The Board-approved annual audit plan includes "the schedule and the rationale". Higher risk "may be audited at shorter intervals", with no numbers given. |
| RBIA Framework: Strengthening Governance Arrangements, DoS.CO.PPG./SEC.04/11.01.005/2020-21, 7 Jan 2021 (SCBs excl. RRBs, LABs, SFBs, PBs) | P-W | Head of Internal Audit (HIA): a senior executive, preferred minimum tenure of three years, reports to the ACB or MD & CEO/WTD; the ACB meets the HIA quarterly without management present; no business targets. IA is not outsourced, and "ownership of audit reports" stays with regular IA staff. |
| RBIA for specified NBFCs and UCBs, DoS.CO.PPG./SEC.05/11.01.005/2020-21, 3 Feb 2021 | P-W | Extended RBIA to all deposit-taking NBFCs, non-deposit NBFCs ≥ ₹5,000 crore, and UCBs ≥ ₹500 crore. Smaller, Salary Earners', Unit and All-Inclusive-Directions UCBs stay on the 2015 Master Circular. Its Annex gives: RM vs RBIA demarcation (A.4); annual risk assessment of every activity and location, including risk management and compliance (B.2); "maximum time period" for low-risk areas set by policy (B.2); level **and trend** basis spelt out (D.VII.5); ten risk-assessment parameters (D.VII.7); a six-step Risk Audit Matrix priority order (D.VII.10); pending high- and medium-risk paras reported to the ACB/Board (D.VII.13); compliance monitoring (D.VII.14). |
| RBIA for specified HFCs, DoS.CO.PPG.SEC/03/11.01.005/2021-22, 11 Jun 2021 | P-W | Applied the 3 Feb 2021 circular to deposit-taking HFCs and non-deposit HFCs ≥ ₹5,000 crore, from 30 Jun 2022. |
| Concurrent Audit System in Commercial Banks, DBS.CO.ARS.No.BC.2/08.91.021/2015-16, 16 Jul 2015 | P-W | Branch selection by risk profile: high-risk branches are covered irrespective of size, along with specialised branches, CPUs/LPUs, data centres, treasury/forex and critical HO departments. Coverage of at least 50 % of advances and 50 % of deposits. Minor irregularities are rectified on the spot; serious ones are reported straight away; fraud goes to HO I&A and the CVO. There is a quarterly review to the ACB, and external firms are appointed for one year, extendable to three. **Annex II (minimum coverage items) is not in this PDF.** The repo already records the 2026 Concurrent Audit Directions (`REGULATORY_RESEARCH.md` §2); these 2015 rules are background only. |
| Master Circular on Inspection & Audit Systems in UCBs, DCBR.CO.BPD.(PCB).MC.No.3/12.05.001/2015-16, 1 Jul 2015 | P-W | Branch internal audit "at least once in every 12 months", "of surprise character". Also supplementary short inspections, revenue audit, credit-portfolio audit and investment-portfolio audit. Includes concurrent, EDP and IS audit, and the ACB. |
| Master Direction on IT Governance, Risk, Controls and Assurance Practices, DoS.CO.CSITEG/SEC.7/31.01.015/2023-24, 7 Nov 2023 (effective 1 Apr 2024) | P-W | Para 30 (IS Audit): ACB oversight; an IS Audit Policy approved by the ACB and reviewed at least annually, covering "audit universe, periodicity"; skilled IS audit resources within IA; risk-based IS audit planning; continuous auditing "wherever possible" for critical systems. |
| FREE-AI Committee Report (RBI committee, 2025) | O | Seven Sutras and 26 recommendations, none binding. Relevant ones: Rec 14 (Board-approved AI policy), 15 (data lifecycle governance, DPDP Act), 16 (model lifecycle governance and human oversight for autonomous AI), 20 (red teaming), 21 (BCP for AI), 22 (AI incident reporting), **23 (AI inventory, updated at least half-yearly, available for inspection and audit)**, **24 (risk-based AI audit framework covering input data, model, and outputs; reviewed at least biennially)**, 25 (disclosures). §4.4.74: "mechanisms exist to stop, pause or unwind AI-driven processes" and "human oversight and override mechanisms … for critical decisions". |
| NFRA Staff Series on Technology in Audit 01, July 2026 | O (addressed to statutory auditors of PIEs) | Ten principles: technology neutrality, non-delegable auditor responsibility, audit evidence standards, professional scepticism (automation bias), a risk-based approach, explainability, governance, data stewardship, transparency, continuous monitoring. |
| RBI risk-based supervision material (2019), HLSC report (2012), annual reports and trend reports (2008, 2021, 2022) | O | Supervisory (RBI-side) context. Nothing here is a requirement on a bank's internal audit; not used for product rules. Two files ("HLSC 2012" and "Trend and Progress 2021") are byte-identical (same MD5), so one is probably misnamed. |
| IS Audit guidance material (2011) | O, superseded by the 2023 MD | Background only. |
| SBI / other Indian bank annual reports | S | Implementation evidence only. Not read in detail for product rules. |

## 2. Other jurisdictions (comparative only)

These do not govern Indian banks. They are useful for design benchmarks, not for rules.
- **United States:** 12 CFR Part 30 Appendices A and D (OCC safety and soundness, heightened standards), FFIEC IT Handbook (Audit), OCC Comptroller's Handbook (Internal and External Audits), Fed SR 13-1, OCC Bulletin 2026-13a, GAO-25-107197, JPMorgan annual report and CIB letter.
- **EU and Spain:** EBA Guidelines on internal governance under CRD, Regulation (EU) 2024/1689 (AI Act), OJ L 333/2022 (DORA/NIS2 issue), BOE-A-2016-1238, ECB SSM supervisory priorities, BBVA material.
- **Brazil:** CMN Res. 4,557, BCB Circulars 3,978 and 3,979, BCB FSR, Bradesco financial statements and AILA material. The CMN Resolutions 4,879, 4,893 and 4,968 PDFs are image-only and were not read.

## 3. What this means for ReguAudit AI

Checked against the current code (Phase 7, `adec22d`):

1. **The 2026 Directions remain the right basis for commercial banks.** Every RBIA circular in the folder that applies to banks carries a "Withdrawn" watermark, which fits their consolidation into the 2026 Directions (repeal circular Id=13663, whose list has still not been read).
2. **The cell G reading of "surprise testing" is supported.** The 2002 note attaches surprise testing to "low risk areas audited at relatively longer intervals". In the 3×3 matrix the only cell with an overall rating of Low is G, so the Phase 7 choice matches the text. A bank may still choose to apply it more widely.
3. **No RBI frequencies or thresholds anywhere.** None of the sources gives numeric audit frequencies, maximum intervals or score thresholds, except the withdrawn UCB master circular's "at least once in every 12 months" for branches. Phase 7's rule (frequencies come from Board-approved policy, none seeded) stands.
4. **Gaps the research exposes.** These are not implemented; they are proposals for later phases and need approval:
   - **Risk Audit Matrix (magnitude × frequency).** The 2021 NBFC/UCB Annex D.VII.10 gives the six-step priority order in words. The 2002 note lists a different five-step order. Phase 7 does not model it; the 2026 Directions' version (paras 24–25, an image) is still unread.
   - **Pending high and medium audit paras reported to the ACB, and compliance status** (2021 Annex D.VII.13–14). This belongs to the findings and compliance phase.
   - **Consolidated annual position of major risks to the ACB** (2021 Annex C.3). This is a later reporting pack.
   - **Concurrent-audit branch selection** (high-risk branches regardless of size; 50 % of advances and deposits). The current rule must come from the 2026 Concurrent Audit Directions, not the 2015 circular.
   - **IS audit universe and periodicity in the IS Audit Policy** (2023 MD para 30). Phase 7's universe already holds functions and processes; an IS-audit item type could follow.
   - **AI governance for the platform's own AI** (FREE-AI Recs 14, 16, 23, 24; NFRA Principles 2, 6 and 7):
     - Already in place: every AI call logged (hashes and counts), human approval of every agent write, no AI change to scores.
     - Missing: an exportable AI inventory (models and use cases per tenant), a per-tenant kill switch to stop or pause agent runs, and a record of AI-assisted versus human-authored content on work papers.
5. **Bank categories.** The 2021 circulars confirm that RBIA reached NBFCs, HFCs and larger UCBs under a separate RBI instrument. The 2026 per-category directions (UCB, SFB, PB, LAB, NBFC) remain unread, so Phase 7's bank-policy basis for those categories is still correct.

## 4. Still not verified

- The withdrawal dates on the watermarked circulars.
- The repeal list in circular Id=13663.
- The 2026 directions for SFBs, PBs, LABs, UCBs and NBFCs.
- The Risk Audit Matrix image in the 2026 IAF Directions.
- The five image-only PDFs listed at the top.
