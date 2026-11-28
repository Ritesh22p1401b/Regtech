# Phase 3 Design: Regulatory library and applicability

Status: implemented for approval. Scope comes from the Phase 3 prompt: a versioned regulatory library for India banking audit, entity-specific and effective-date applicability, clause citations and human review. Nothing here interprets law. The system stores what a source says, who checked it and when it applies by its own stated dates and scope.

## 1. Decisions

| # | Decision | Reason |
|---|---|---|
| R1 | The library is **platform-wide reference data**, not tenant data | RBI/ICAI texts are public and identical for every firm. One curated copy avoids divergent transcriptions |
| R2 | Curation uses two platform roles, **Regulatory Librarian** (prepares) and **Regulatory Reviewer** (verifies, publishes, approves), granted by a platform administrator. A reviewer may never verify or approve their own work | Four-eyes control on anything an auditor will rely on |
| R3 | Tenant users (any active organisation member) read **published** content only. Drafts are visible to curators only | Unreviewed text must not reach engagements |
| R4 | Applicability is an **explicit list of entity categories per version**. An empty list applies to nobody | "Never silently apply commercial-bank directions to other entity types" |
| R5 | Legal status (not yet effective / in force / superseded / repealed / effective date unknown) is **derived** from stated dates, never stored | One source of truth; queries for any date give consistent answers |
| R6 | Verbatim text, human summaries and machine suggestions are separate fields with a `Provenance` label. Every obligation must cite at least one **verified** clause of the same version, and approval is a human act | "Distinguish verbatim source text from summaries and AI suggestions" |
| R7 | Obligation candidates come from a **deterministic rule** (sentences containing *shall / must / should / is required to / are required to*). Each candidate is the verbatim sentence. No AI generation exists until the AI gateway phase; `AiSuggestion` provenance is modelled and tested so that phase plugs in | No interpretation is generated |
| R8 | Sources must be https links on the issuer's official domain (`rbi.org.in`, `icai.org` and their subdomains). Issuer "Other" accepts any https link | Prevents citing look-alike or secondary sites as the source |
| R9 | PDF text extraction uses **UglyToad.PdfPig 0.1.16** (Apache-2.0, net471 build), synchronously with a 25 MB / 500-page limit. PDFs without a text layer are marked *No text layer* for manual transcription. OCR is out of scope | RBI PDFs are text PDFs of a few MB. Hangfire (ADR-0004) is adopted when evidence-scale processing arrives (Phase 4) |
| R10 | Clause segmentation is deterministic (sequential numbered paragraphs, chapter headings). Every clause keeps page number, verbatim text and its SHA-256, and stays Draft until a reviewer verifies it against the source | Traceability: clause → page → version → document → source URL and file hash |
| R11 | The starter catalogue holds **only metadata verified in Phase 0** (`RESEARCH/REGULATORY_RESEARCH.md`), imported on demand by a librarian, as Drafts, with verification notes. No clause text is seeded and nothing is published | Do not invent provisions; nothing becomes applicable without the official PDF and a reviewer |

## 2. Model (schema `reg`)

- `RegulatoryDocuments`: issuer, type, title, reference number, jurisdiction, issue date, repeal date / reference / source link, notes.
- `DocumentVersions`: label, publication date, effective from/to, official source URL, amendment reference, the version it supersedes, verification note, status (Draft / Published), file (original name, generated stored name, content type, size, SHA-256), extraction status and page count.
- `VersionEntityScopes`: (version, entity category).
- `VersionPages`: extracted text per page (kept for traceability and re-segmentation).
- `Clauses`: version, reference (e.g. `17`), chapter heading, page, sequence, verbatim text, text SHA-256, text source (extracted / transcribed), status (Draft / Verified) and verifier.
- `Obligations` + `ObligationCitations`: statement, provenance, suggested-by (rule or model id), applicability conditions, related risks, related controls, expected evidence (free text until the control library exists), status (Proposed / Approved / Rejected / Retired), proposer, reviewer, comment.

## 3. Rules

- **Version in force on date D**: Published, `EffectiveFrom ≤ D`, (`EffectiveTo` empty or `D ≤ EffectiveTo`), and the document is not repealed on or before D.
- **Applicable to an engagement**: the version's scope contains the engagement entity's category **and** its effective range overlaps the engagement period. Results report the overlap dates. A version amended mid-period yields two rows.
- Engagements also list **library documents that exist but exclude the entity's category**, and warn when nothing applies. Absence is always shown, never hidden.
- Published versions of one document may not overlap in effective dates. Publishing requires: effective-from date, at least one category, an official source link, at least one clause, all clauses verified, and a reviewer other than the version's creator.
- Published versions and verified clauses are immutable. A correction is a new version.

## 4. Permissions

| Action | Who |
|---|---|
| Read published library, applicability for an engagement | Active organisation members (engagement access as in Phase 2); curators |
| Read drafts and the review queue | Librarian, Reviewer |
| Create/edit documents and draft versions, upload, extract, segment, edit draft clauses, propose obligations, import starter catalogue | Librarian |
| Verify clauses, publish versions, approve/reject obligations, record repeal | Reviewer (never on own work) |
| Grant/revoke library roles | Platform administrator |

All writes record audit events. All denials are recorded and return 404, as in Phase 2.
