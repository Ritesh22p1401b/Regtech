# Phase 4 report: audit document and evidence workspace

Date: 2026-11-29. Design and decisions E1–E12: `PHASE4_DESIGN.md`.

## 1. What was built

- **Evidence requests (PBC checklist)** per engagement, numbered R-001, R-002 and so on. Each request has:
  - a checklist category, title and details;
  - a branch (a unit in the engagement scope), the period covered and a due date;
  - a confidentiality class (Internal, Confidential or Restricted) and, optionally, an assigned client contributor;
  - any number of files, each with versions.
- **Statuses:** Not Requested, Requested, Received, Partially Received, Processing, Needs Review, Accepted, Rejected, Unreadable and Not Applicable are stored. **Overdue** is derived on display: the due date has passed and the request is waiting on whoever provides the evidence (Requested, Partially Received, Rejected or Unreadable).
- **Configurable checklists** are organisation-level templates. Applying one creates unsent requests, and items already applied are skipped.
  - An optional **starter checklist** has one placeholder item for each of the 14 concurrent-audit areas, as named in the Phase 0 research (CA Directions 2026, para 11).
  - It does not say which documents to request; the team edits each item.
- **Secure upload**, in this order:
  1. The file name is reduced to a safe leaf name.
  2. The extension must be on the allow-list: `.pdf .docx .xlsx .xls .csv .png .jpg .jpeg`.
  3. The file is streamed to the store under a **generated key** (`{org}/{yyyy}/{guid}.bin`). It is hashed with SHA-256 as it is written, with a 25 MB limit (configurable), and marked read-only.
  4. The **leading bytes** must match the extension.
  5. DOCX and XLSX files must have a valid package structure. **Macro-enabled** packages and ZIP bombs (more than 10,000 entries or 500 MB uncompressed) are refused.
  6. A refused upload is deleted from the store and recorded as `EvidenceUploadRejected`.
  - The browser's content type is recorded but never trusted.
- **Processing:** each step commits separately, so a failure part-way stays visible and the file can be reprocessed. The steps are:
  1. Received.
  2. Processing.
  3. Malware scan.
  4. The SHA-256 is checked again.
  5. A readability check gives Readable, Unreadable or Quarantined.
  - **Readability checks:** PDF page count and text layer (scanned files are flagged); DOCX text; XLSX sheets and rows; CSV must be UTF-8 text; image dimensions are decoded. XLS is stored without inspecting its contents.
  - XML is read with DTDs prohibited.
  - The request then moves to Needs Review if a readable file exists, otherwise to Unreadable.
- **Malware scanning** goes through `IMalwareScanner`:
  - `MicrosoftDefenderScanner` runs a single-file MpCmdRun scan with no remediation. Infected files are **quarantined**, and a failed scan **holds** the file. Both block download.
  - `NoMalwareScanner` records "Not scanned", and the workspace shows a warning.
  - `Web.Release.config` sets `RequireMalwareScan=true`, so production refuses uploads until a scanner is configured. **A production malware scanning service is a required deployment dependency.**
- **Storage abstraction:** the `IEvidenceStore` interface, implemented by `LocalFileEvidenceStore`.
  - Keys are checked against a strict pattern and the resolved path must stay under the root, so path traversal is impossible.
  - Originals are written once and never modified; new versions are new objects.
  - The default folder is `%LOCALAPPDATA%\ReguAudit\evidence`. The site **refuses to start** with a store path inside the web root.
  - Azure Blob or other approved storage can be added later behind the same interface.
- **Authorised download** goes through `/Evidence/Download` only:
  - Access is re-checked, quarantine is enforced and the SHA-256 is verified again. A mismatch is refused and logged as `EvidenceIntegrityFailure`.
  - The response is an attachment with a content type taken from the detected type, plus `nosniff` and `no-store`.
  - Every download is audited.
- **Versions and duplicates:** an upload can replace a file in the same request as version N+1, and older versions stay downloadable. A file with the same SHA-256 as another in the same engagement is stored but flagged, with a link to the earlier upload.
- **Review:** reviewers accept or reject individual files (a rejection needs a reason), then accept the request, mark it partially received or reject it. Accepting needs at least one accepted file and no readable file left unreviewed. **Nobody reviews a file they uploaded**; this is enforced in the service and by the `CK_EvidenceFiles_Review` database constraint.
- **Pages:**
  - `/Evidence/?engagement=`: status counts, **Missing evidence**, **Unreadable or quarantined files**, all requests, checklist apply, send-all and add request.
  - `/Evidence/Request?id=`: details, files with hash, scan and processing state, upload, review, reprocess, manage and history.
  - `/Evidence/Mine`: client contributor list.
  - `/Evidence/Templates?org=` and `/Evidence/Template?id=`.
  - An "Evidence workspace" link on engagement detail, and "My evidence requests" in both master pages.
- **Audit events:**
  - Checklists: `ChecklistTemplateCreated`, `ChecklistTemplateUpdated`, `ChecklistTemplateApplied`.
  - Requests: `EvidenceRequestCreated`, `EvidenceRequestUpdated`, `EvidenceRequestStatusChanged`.
  - Files: `EvidenceFileUploaded`, `EvidenceUploadRejected`, `EvidenceFileProcessed`, `EvidenceFileQuarantined`, `EvidenceFileReviewed`, `EvidenceFileDownloaded`, `EvidenceIntegrityFailure`.
  - Denials are recorded as `AccessDenied`.
  - Event details hold identifiers, file names and hashes, never file content.

### Permissions (enforced in `EvidenceService`)

| Action | Who |
|---|---|
| View the workspace | Engagement partners and team members (Phase 2 rules) |
| View a request, upload to it and download its files | The above, plus the **client contributor assigned to that request**, once it has been sent |
| Create, edit, send, apply a checklist, mark not applicable, reopen | Engagement Lead or partner, while the engagement is open for editing |
| Upload | Partners; Lead, Auditor and Reviewer team members (not Read-only); the assigned client. Not on a Closed or Cancelled engagement, and not on an Accepted or Not Applicable request |
| Review files and decide requests | Lead, Reviewer or partner, never on their own uploads |
| Reprocess | Lead, reviewer or partner |
| Manage checklists | Organisation administrators, engagement partners, audit managers |

Foreign and missing ids both give a 404 and an `AccessDenied` event.

## 2. Schema changes (migration `202611290412361_Phase4_EvidenceWorkspace`)

New schema `evid`. No existing table was altered.

| Table | Purpose | Key constraints |
|---|---|---|
| `evid.ChecklistTemplates` | Organisation checklist | Unique (Organisation, Name); FK to organisation |
| `evid.ChecklistTemplateItems` | Checklist line | Unique (Template, Sequence); FK; confidentiality check |
| `evid.EvidenceRequests` | Request | Unique (Engagement, Number); FKs to organisation, engagement and business unit; status/class, period and "accepted needs a reviewer" checks |
| `evid.EvidenceFiles` | One row per stored version | Unique storage key; unique (DocumentKey, Version); FKs to request, engagement and duplicate-of; state, integrity (64-char lowercase hex SHA-256, size ≥ 0, version ≥ 1), "infected ⇒ quarantined" and "reviewer ≠ uploader" checks |

No cascades. **Reversal:** `Down()` removes all of the above. A rollback deletes evidence metadata but not the stored files, so it needs explicit approval. To preview it, run the command in `PHASE3_REPORT.md` with `--target 202611281354035_Phase3_RegulatoryLibrary`. Verified on 2026-11-29: the script contains 4 `DROP TABLE` and 16 `DROP CONSTRAINT`, all in `evid`, and nothing on other schemas. Only the script was generated.

## 3. Verified results (2026-11-29)

| Check | Result |
|---|---|
| `MSBuild Regtech.slnx -restore /p:Configuration=Debug` | Success, 0 errors, 0 warnings |
| `dotnet test tests\Regtech.Tests` | **193 passed, 0 failed** (94 before this phase + 99 new) |
| File checks | Every accepted format detected and read; an executable renamed to each of the 7 accepted types refused; PDF or ZIP renamed to CSV refused; macro-enabled, damaged and wrong-kind Office packages refused; a DTD (XXE) in XLSX not processed; Latin-1 CSV and damaged images reported unreadable with a reason |
| Storage | Generated keys; read-only originals; 6 traversal or foreign key forms rejected; oversized upload leaves nothing behind; store path inside the web root refused (5 cases) |
| Malware scanning | Microsoft Defender `MpCmdRun` scanned a clean file on this machine: exit 0, reported Clean. A missing scanner executable fails closed. Infected → quarantined and download refused. Scan failure → held, then reprocessed to Readable. "Scan required" with no scanner refuses uploads |
| Workflow | Client upload → Readable → reviewer accepts the file and the request → uploads closed. Unreadable evidence listed and counted as missing and overdue. Versions keep originals; duplicates flagged; superseded versions cannot be reviewed. Not applicable / reopen need reasons. Starter checklist gives 14 categories and applies once |
| Permissions | Outside auditor, other client, other tenant's partner and client, and platform admin each denied 4 operations with 4 `AccessDenied` events and no download event. Read-only member cannot upload; auditor cannot review or manage; uploader cannot review their own file; Cancelled engagement stops uploads. `TenantIsolationTests` has 7 new engagement- and organisation-level operations (× 3 roles), plus 10 request- and file-level operations (× 4 roles) |
| Integrity | A tampered stored file fails the download check, is logged as `EvidenceIntegrityFailure`, and no download is recorded |
| Mutation checks | Dropping the "assigned to this client" condition made 2 tests fail; removing the "not your own upload" review guard made 1 test fail (both restored byte-for-byte) |
| Migration | Reversibility test passes with Phase 4 included. Applied to dev `ReguAudit` after a `-Script` preview showed only `evid` CREATE and constraint statements; rollback previewed as script only |
| IIS Express end to end (HTTPS, scripted, `/Evidence/*`) | **33/33**: workspace, Defender shown as the scanner, starter checklist, checklist applied, request created, unsent request hidden from the client, request sent and shown overdue, client list, client cannot open the workspace, CSV upload hashed, scanned Clean and readable, disguised executable refused with a reason, corrupt PDF Unreadable, client download is an attachment and byte-identical with `nosniff`/`no-store`, other client / non-team auditor / platform admin get 404, malformed / unknown / traversal ids get 404, anonymous redirected to sign-in, reviewer accepts the file and the request, uploads closed, unreadable file listed, originals under `%LOCALAPPDATA%` with generated names, nothing written under the web root. One check (14 starter items) failed on the first run because of a script error: each item appears in both the grid and the remove list. It was re-verified by fetching the page (14 rows, 14 options), and the script was corrected |
| Dev audit chain | 323 events, intact |

Development data added during verification (all synthetic, `*.example.test`): one organisation ("Synthetic Evidence Firm …"), 7 users, an entity with one branch, an engagement with 15 requests, and 2 stored synthetic files (a 3-line CSV and a corrupt PDF) under `%LOCALAPPDATA%\ReguAudit\evidence`. Nothing was deleted.

## 4. Deviations and known limitations

- **Malware scanning in production:** Defender's command-line scan is a local or single-server integration. A production deployment needs an approved scanning service, for example Defender for Storage once evidence moves to Blob storage. Until one is configured, Release refuses uploads.
- Defender real-time protection may remove a malicious file before the explicit scan. The scanner then reports it as unreadable, and it is recorded as **Infected and quarantined**. The EICAR test file was not used here, to avoid raising alerts on this machine; malicious-file behaviour was verified with a substitute scanner in tests.
- Infected originals are kept (read-only, never downloadable) unless real-time protection removes them. Their disposal needs a retention decision.
- Processing is synchronous within the upload request (25 MB limit). Hangfire (ADR-0004) is not yet needed.
- No content extraction: there is no OCR, no text or table extraction, and image text is not read. That is Phase 6. The XLS format is accepted and stored but not inspected.
- Files cannot be deleted; correction is by a new version or by rejection. Retention and deletion policy is not implemented.
- There are no notifications or reminders; overdue items are shown on screen only.
- Metadata views are not audited. Content access (downloads), uploads, refusals, reviews, status changes and all denials are.
- File names are shown to everyone with access to the request. Users should not put personal data in file names.
- `LocalFileEvidenceStore` relies on the app-pool identity's NTFS permissions. In IIS, restrict the folder to that identity.
- Request validation still rejects markup-like text input with a 500 error page rather than a friendly message (as in Phase 3).
