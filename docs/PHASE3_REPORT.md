# Phase 3 report: versioned regulatory library

Date: 2026-11-28. Design and decisions R1–R11: `PHASE3_DESIGN.md`. Status: **complete, awaiting approval**.

## 1. What was built

| Layer | Project | Contents |
|---|---|---|
| Domain | `src/Regtech.Domain/Regulatory` | `RegulatoryDocument`, `DocumentVersion`, `VersionEntityScope`, `VersionPage`, `Clause`, `Obligation`, `ObligationCitation` and their enums. `RegulatoryRules`: legal status on a date (not yet effective / in force / superseded / repealed / effective date unknown), overlap with an engagement period, explicit category scope, official-source URL check. `ClauseSegmenter` (numbered paragraphs, chapter headings, page numbers) and `ObligationCandidateFinder` (verbatim modal-verb sentences). All pure and deterministic |
| Infrastructure | `src/Regtech.Infrastructure` | `reg` schema mapping; migration `Phase3_RegulatoryLibrary`; `PdfTextExtractor` (PdfPig 0.1.16, Apache-2.0, text layer only, 500-page limit, flags scanned PDFs as "no text layer"); `FileSignature` (PDF magic bytes, UTF-8 text); `FileSystemDocumentStore` (generated file names, path-traversal checks) |
| Application | `src/Regtech.Application/Library` | `RegulatoryLibraryService` behind `ReguAuditApplication.Library`: search, documents, versions, scope, upload + extraction, segmentation, clause transcription/correction/verification, publish, repeal, obligations (propose, rule-based suggest, edit, review), review queue, engagement applicability, starter catalogue, library-role administration |
| Web host | `src/Regtech.WebHost` | Store path from appSetting `ReguAudit.LibraryStorePath` (default `~/App_Data/library`, git-ignored, never served) |
| Web Forms | `Library/`, `Admin/LibraryRoles`, `Engagements/Detail` | Pages below; "Regulatory library" in both master pages' navigation |

Pages: `/Library/` (search by text, issuer, category, as-of date, in-force only), `/Library/NewDocument`, `/Library/Document` (metadata, versions, add version, edit, record repeal), `/Library/Version` (dates, scope, source link, file + SHA-256, publication gaps, publish, upload, segment, transcribe clause, edit), `/Library/Clause` (citation, verbatim text, verify, suggest, propose), `/Library/Obligation` (statement with provenance label, cited verbatim clauses, review, edit), `/Library/Review` (queue, own work marked), `/Library/Source` (download as attachment), `/Admin/LibraryRoles`. `/Engagements/Detail` now lists the regulatory sources for the engagement's period, the sources excluded for the entity's category, and a no-coverage warning.

Rules enforced on the server:
- **Roles.** Platform-wide Identity roles `RegulatoryLibrarian` (prepares) and `RegulatoryReviewer` (verifies, publishes, records repeals, approves). Only a platform administrator grants them, and holding platform administration does not grant library authority. Active members of any active organisation can read **published** content only. Drafts, unverified clauses and unapproved obligations are visible to curators only. Everyone else gets 404, and an `AccessDenied` event is recorded.
- **Segregation of duties.** A reviewer cannot verify a clause they extracted, transcribed or edited, cannot publish a version they created, and cannot review an obligation they proposed. The last of these is also a database CHECK constraint.
- **Entity scope.** A version applies only to the categories it lists. An empty scope applies to nobody. Commercial-bank directions are never applied to SFB, PB, UCB, LAB, RRB or NBFC entities: the engagement view lists them as "not applied" instead.
- **Effective dates.** In force on D means published, `EffectiveFrom ≤ D ≤ EffectiveTo`, and D is before the document's repeal date. A version with no effective-from date never applies. Published versions of one document may not overlap. An engagement spanning an amendment gets each version for its own part of the period.
- **Publication** requires a source-stated effective-from date, an official source link (https on rbi.org.in or icai.org for those issuers), at least one category, at least one clause and every clause verified. Published versions and verified clauses are immutable; changes need a new version.
- **Traceability.** Clause → page → version → document, with the source file's SHA-256 and each clause's text SHA-256. Citations take the form "RBI/…, version '…', para N, page P".
- **Provenance.** Verbatim clause text (extracted or transcribed) is separate from obligation statements. Obligations are labelled Human-authored, Rule-based suggestion or AI suggestion. Every obligation, AI included, must cite at least one verified clause of the same version and must record the rule or model that suggested it. Rule-based suggestions are the source sentence verbatim and cannot be reworded. No AI generation runs in this phase (R7).
- Every write appends an audit event in the same transaction; optimistic concurrency on documents, versions, clauses and obligations.

**Starter catalogue** (`ImportStarterCatalogue`, librarian, idempotent): metadata only, all **Draft**, from `docs/RESEARCH/REGULATORY_RESEARCH.md`. It includes the Commercial Banks IAF and CA Directions 2026 (two versions each: as issued and updated as on 1 Oct 2026, with the second superseding the first), the repeal circular DoS.CO.PPG.66 (title, effective date and scope unknown and left empty), the 2021 RBIA circular (status unconfirmed, no effective date) and the ICAI Guidance Note 2025 (guidance, no scope). It contains no clause text and no obligations, and nothing applies until a reviewer verifies and publishes it. It has **not** been imported into the dev database.

## 2. Schema changes (migration `202611281354035_Phase3_RegulatoryLibrary`)

New schema `reg`. No existing table was altered.

| Table | Purpose | Key constraints |
|---|---|---|
| `reg.RegulatoryDocuments` | Document identity (issuer, type, title, reference, jurisdiction, issued, repeal) | Unique (Issuer, Title); jurisdiction check; rowversion |
| `reg.DocumentVersions` | Version with publication/effective dates, source link, amendment, supersedes, file metadata, status | Unique (Document, Label); FK to document and to the superseded version; `CK_…_EffectiveRange`, `CK_…_Status`, `CK_…_PublishedComplete` |
| `reg.VersionEntityScopes` | Stated applicability per category | PK (Version, Category); FK |
| `reg.VersionPages` | Extracted text by page | PK (Version, Page); FK |
| `reg.Clauses` | Verbatim clause, page, sequence, text hash, verification | Unique (Version, Sequence); FK; `CK_Clauses_Status` (verified requires verifier) |
| `reg.Obligations` | Candidate obligation, provenance, conditions, risks, controls, evidence, review | FK; `CK_Obligations_Review` (reviewed requires a reviewer other than the proposer) |
| `reg.ObligationCitations` | Obligation ↔ clause | PK; FKs to obligation and clause |

No cascades. **Reversal:** `Down()` removes all of the above. Rollback drops all library data, so it needs explicit approval. To preview the SQL (see `PHASE2_REPORT.md` for the config file EF6 needs):

```powershell
& "$env:USERPROFILE\.nuget\packages\entityframework\6.5.2\tools\net45\any\ef6.exe" database update `
  --target 202611281320143_Phase2_TenancyEngagementsIdentity --script `
  --assembly src\Regtech.Infrastructure\bin\Debug\net472\Regtech.Infrastructure.dll `
  --migrations-config Regtech.Infrastructure.Persistence.Migrations.Configuration `
  --config C:\path\outside\repo\ef-design.config
```

Verified on 2026-11-28: the script contains 7 `DROP TABLE` (all `reg`) and nothing on other schemas, and the database was unchanged afterwards.

## 3. Verified results (2026-11-28)

| Check | Result |
|---|---|
| `MSBuild Regtech.slnx -restore /p:Configuration=Debug` | Success, 0 errors, 0 warnings (after adding the `System.Buffers` 4.0.5.0 redirect from MSB3247) |
| `dotnet test tests\Regtech.Tests` | **94 passed, 0 failed** (57 from Phase 2 + 37 new) |
| Version selection / effective dates | In-force version chosen by date; boundaries inclusive; superseded, not-yet-effective and unknown-date statuses; engagement spanning an amendment gets both versions with clipped dates |
| Entity scope | Commercial-bank-only source not applied to SFB or UCB engagements and listed as excluded; empty scope applies to no category; NBFC engagement gets the no-coverage warning |
| Superseded / repealed | Overlapping published versions refused; repeal ends application the day before the repeal date; only reviewers record repeals |
| Source traceability | Clause → page → version → document; file and text SHA-256 match; stored file byte-identical; synthetic 2-page PDF built with PdfPig extracts by page |
| Permissions | Outsider, member, platform admin, librarian and reviewer each limited to their operations; 13 denials recorded in one test; cross-tenant applicability query added to `TenantIsolationTests` |
| Suggestions | Uncited, unverified, other-version, unknown-clause and unattributed suggestions refused; rule suggestions are verbatim and idempotent; self-approval denied; rejection needs a reason |
| Mutation checks | Removing the self-verification guard made 1 test fail; letting commercial-bank scope leak to other categories made 3 tests fail (both restored) |
| Migration | Reversibility test passes with Phase 3 included; applied to dev `ReguAudit` after a `-Script` preview showed only `reg` CREATEs |
| IIS Express end to end (HTTPS, scripted) | **37/37** Phase 3 checks: role grant, document with encoded title, markup rejected by request validation, version, scope, fake PDF refused, text upload with SHA-256, segmentation into 3 clauses, download is an attachment and byte-identical, librarian cannot verify, reviewer verifies and publishes, read-only after publish, citation text, 2 rule suggestions, rejection without reason refused, approval, commercial-bank engagement lists the source 31 Jul–30 Sep 2026 (part of period), SFB engagement excludes it, member search, member 404s on review queue / add page / draft version / unknown clause, member sees approved obligation only, forged post rejected. Phase 2 script re-run: 22 passed, 1 skipped (setup already done), 0 failed |
| Dev audit chain | 258 events, intact |

Development data added to `ReguAudit` during verification (all synthetic, `*.example.test`): three test organisations with users, and one **published synthetic library document**, "SYNTHETIC E2E Direction … (a < b & 'c')" (issuer Other, scope Commercial Bank, link on example.test), with one approved rule suggestion and one draft version. Because the library is platform-wide, this synthetic source appears on commercial-bank engagements in the dev database. Nothing was deleted. Removing it needs your approval.

## 4. Deviations and known limitations

- **R1 needs your confirmation:** the library is platform-wide (one curated copy for all tenants), not per organisation.
- No OCR. Scanned PDFs are flagged and their clauses must be transcribed by hand. Extraction is synchronous (25 MB / 500 pages).
- Segmentation recognises top-level numbered paragraphs only. Sub-clauses such as (a) and (i) stay inside their paragraph, and tables and footnotes are not structured. Reviewers correct draft clauses before verifying.
- No AI suggestions are generated yet. The model supports the AI provenance label and enforces citations for it.
- Applicability is by entity category and date only. Finer conditions (for example asset size) are free-text "applicability conditions" for humans and are not evaluated.
- Delete is not offered for library records. Correction is by new version, repeal or rejection.
- Search loads document metadata into memory. That is fine at catalogue scale; revisit if the library grows to thousands of documents.
- Request validation rejects markup-like input (for example `<b>`) with a 500 error page rather than a friendly message.
- Phase 0 open items remain: read the official PDFs, repeal circular Id=13663, the SFB/PB/UCB/LAB texts and the ICAI terms before anything real is published.
