# Phase 4 design: audit document and evidence workspace

Date: 2026-11-29. Status: implemented; verified results in `PHASE4_REPORT.md`.

## 1. Decisions

| # | Decision | Reason |
|---|---|---|
| E1 | Evidence is **tenant data owned by an engagement**. Every row carries `OrganisationId` and `EngagementId`, and every service call re-checks engagement access (Phase 2 rules) | Bank evidence is confidential to one engagement |
| E2 | Evidence is requested through **requests** (PBC items). A request has a category, branch (a business unit in scope), period covered, due date, confidentiality class, an optional assigned client contributor, and any number of files | The prompt's checklist model; multiple files per request |
| E3 | Checklists are **organisation-level templates** (category, title, description, default confidentiality), applied to an engagement to create requests. An optional starter template lists the 14 concurrent-audit areas of the Commercial Banks CA Directions 2026 para 11 as categories, using the area names recorded in the Phase 0 research, with generic wording. It does not prescribe specific documents | Configurable; no invented audit requirements |
| E4 | Statuses: Not Requested, Requested, Received, Partially Received, Processing, Needs Review, Accepted, Rejected, Unreadable, Not Applicable are stored. **Overdue is derived**: a due date in the past while the request awaits the client (Requested, Partially Received, Rejected, Unreadable). It is shown wherever status is shown | Deterministic. A stored Overdue would hide the underlying state and go stale |
| E5 | Upload → **Received** → **Processing** → **Needs Review** or **Unreadable** (or quarantined), each step in its own transaction with its own audit event. Processing runs synchronously after the upload (Hangfire, ADR-0004, is not yet needed) and can be re-run with *Reprocess* | Real states, recoverable if processing fails part-way |
| E6 | Accepted formats: PDF, DOCX, XLSX, XLS (stored; legacy binary, no content inspection), CSV, PNG, JPEG. The extension, the leading bytes and (for DOCX/XLSX) the package structure must agree. Macro-enabled packages (`vbaProject.bin`) and ZIP bombs (more than 10,000 entries or 500 MB uncompressed) are refused. The browser's content type is recorded but never trusted | Prompt; `SECURITY_ASSESSMENT.md` |
| E7 | Readability check per type: PDF opens and counts pages (encrypted or corrupt → Unreadable; no text layer → readable, flagged "scanned"); DOCX/XLSX parse; CSV counts rows (must be UTF-8); images decode their dimensions. Content is not extracted or interpreted in this phase | Phase 6 does the reading; Phase 4 tells people what is missing or unreadable |
| E8 | **Storage abstraction** `IEvidenceStore`, with a local file implementation in a configured folder **outside the web root** (default `%LOCALAPPDATA%\ReguAudit\evidence`; appSetting `ReguAudit.EvidenceStorePath`). Keys are generated (`{org}/{yyyy}/{guid}.bin`, no original extension), resolved with traversal checks, and written once (originals never modified; new versions are new objects). Azure Blob or other approved storage plugs in later | Prompt; D5 |
| E9 | **Malware scanning** through `IMalwareScanner`. `MicrosoftDefenderScanner` (MpCmdRun, custom scan of one file, no remediation) or `NoMalwareScanner` (status *Not scanned*), selected by `ReguAudit.MalwareScanner`. Infected → file Quarantined, never downloadable. Scanner failure → *Scan failed*, download blocked. In Release, `ReguAudit.RequireMalwareScan=true` refuses uploads when no scanner is configured. A production malware scanning service is a **required deployment dependency** | Prompt |
| E10 | Downloads go through an authorised page only, as attachments, with the content type derived from the detected type. The stored SHA-256 is re-verified on every download (a mismatch is refused and logged). Every download and denial is audited | Prompt |
| E11 | Duplicate files (same SHA-256 in the same engagement) are stored but flagged, with a link to the earlier file | Originals preserved; duplicates visible |
| E12 | Versions: an upload can replace a file in the same request, giving version N+1 of the same logical document. Older versions stay downloadable | Preserve originals |

## 2. Permissions (all enforced in `Regtech.Application`)

| Action | Who |
|---|---|
| View requests, files, download | Engagement viewers (Phase 2: partners and team members) and the client contributor assigned to that request (their requests only) |
| Manage checklist templates | Organisation administrators, engagement partners, audit managers |
| Create/edit requests, apply a template, send (Not Requested → Requested), mark Not Applicable, assign client | Engagement Lead or partner, while the engagement is open for editing |
| Upload | Lead, Auditor and Reviewer team members, partners, and the assigned client contributor. Not while the engagement is Closed or Cancelled, and not on Accepted or Not Applicable requests |
| Accept / reject a file; accept, reject or mark a request partially received | Lead, Reviewer or partner, **never for files they uploaded themselves** |

Foreign or missing ids give `AccessDeniedException` (404) and an `AccessDenied` audit event.

## 3. Model (schema `evid`)

`ChecklistTemplates`, `ChecklistTemplateItems`, `EvidenceRequests`, `EvidenceFiles` (one row per stored version; `DocumentKey` groups versions). See the migration for constraints.
