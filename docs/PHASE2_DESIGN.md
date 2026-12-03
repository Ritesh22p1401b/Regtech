# Phase 2 Design: Organisations, entity profiles, engagements, identity

Status: approved scope (2026-11-28). This file is the reference for Phase 2 behaviour and its tests.

## 1. Projects

| Project | Target | Role |
|---|---|---|
| `Regtech.Domain` | netstandard2.0 | POCO entities, enums, pure rules (engagement workflow). No EF, no System.Web. |
| `Regtech.Infrastructure` | net472 | EF6 context (now an `IdentityDbContext`), migrations, audit-event chain, password hasher, Serilog wrapper |
| `Regtech.Application` | net472 | Use-case services, authorisation, validation, audit-event writing. The only API the web tier calls. |
| `Regtech.WebHost` | net472 | OWIN startup (cookie auth), sign-in/out, `HttpUserContext`. Keeps OWIN/Identity types out of Web Forms code. |
| Web (`Regtech.csproj`) | net472 | Pages call `ReguAuditApplication` only |

Layering: Domain ← Infrastructure ← Application ← WebHost ← Web. This is a pragmatic layered design, not strict clean architecture. EF6 entities are domain POCOs mapped with the fluent API.

## 2. Tenancy model

- **Organisation** = tenant: an audit firm, or a regulated entity's own internal audit department.
- **RegulatedEntity** = the auditee (bank, NBFC, company), owned by one organisation. An audit firm can hold several.
- **BusinessUnit** = HO / zone / region / branch / CPC / department of a regulated entity (hierarchy by `ParentId`).
- **Engagement** belongs to one organisation and one regulated entity.
- Every tenant-owned row carries `OrganisationId`. Services resolve it from the target row, never from caller input, then authorise.

`EntityCategory` is stored explicitly (CommercialBank, SmallFinanceBank, PaymentsBank, LocalAreaBank, UrbanCooperativeBank, RegionalRuralBank, Nbfc, Company, Other). **Nothing is inferred from names.** Regulatory applicability is Phase 3.

## 3. Roles

Platform level (Identity role): **PlatformAdministrator** can create organisations and their first organisation administrator. It has **no access to tenant engagement data** (least privilege).

Organisation level (`OrganisationMember.Roles`, a flags enum, so a person can hold several):
OrganisationAdministrator, EngagementPartner, AuditManager, Auditor, ComplianceOfficer, RiskManager, ReadOnlyReviewer, ClientContributor.

Engagement level (`EngagementTeamMember.Role`): Lead, Auditor, Reviewer, ReadOnly.

## 4. Permission matrix (enforced in `Regtech.Application`, fail-closed)

| Action | Who |
|---|---|
| Create organisation; create its first org admin | PlatformAdministrator |
| View organisation profile, members list | Any active member |
| Add members / change roles / deactivate | OrganisationAdministrator |
| Create/edit regulated entities and business units | OrganisationAdministrator |
| View entities/units | Any active member except ClientContributor |
| Create engagement | EngagementPartner, AuditManager (creator becomes Lead) |
| List / view engagement | EngagementPartner (all in org); otherwise team members only |
| Edit details / scope / team | EngagementPartner, or team Lead; only while Draft/Planned/InProgress |
| Draft→Planned, Planned→InProgress, InProgress→InReview | Lead or EngagementPartner |
| InReview→InProgress (return for rework) | Team Reviewer or EngagementPartner |
| InReview→Closed | Team Reviewer or EngagementPartner, and **not** a Lead of the engagement (segregation) |
| Any open status → Cancelled (reason required) | EngagementPartner |

Team role eligibility: Lead needs AuditManager or EngagementPartner. Reviewer needs AuditManager or EngagementPartner and cannot also be a Lead. Auditor needs Auditor, AuditManager, ComplianceOfficer or RiskManager. ReadOnly can be any member except ClientContributor. ClientContributor has no engagement access in Phase 2 (evidence upload comes in Phase 4).

Planned requires: objectives, scope text, at least one business unit in scope, at least one Lead and at least one Reviewer.

Denied or nonexistent targets give the same `AccessDeniedException` ("not found or access denied"), to prevent ID probing. Each denial is written as an `AccessDenied` audit event in its own transaction.

## 5. Audit events

`sec.AuditEvents`: append-only, SHA-256 hash-chained (`Hash = SHA256(PreviousHash | canonical fields)`).
- Written in the **same transaction** as the change it records. Chain order is serialised with `sp_getapplock`.
- An `INSTEAD OF UPDATE, DELETE` trigger rejects modification. In production the app login also gets no UPDATE/DELETE grant (Phase 12).
- `AuditChainVerifier` recomputes the chain and reports the first broken link.
- Details hold identifiers and changed field names, never passwords, and no document content.

## 6. Identity

ASP.NET Identity 2.2.4 + OWIN cookie authentication (decision D3).
- Email is the user name.
- Passwords: at least 12 characters with upper, lower, digit and symbol. Lockout after 5 failures for 15 minutes.
- **Custom PBKDF2-HMAC-SHA256 hasher (600,000 iterations)**, replacing Identity 2's default PBKDF2-SHA1 with 1,000 iterations.
- Security-stamp validation every 5 minutes, so password changes revoke other sessions.
- Cookie: HttpOnly, SameSite=Lax, Secure=SameAsRequest in Debug and Always in Release.
- First platform admin: `/Setup` works only when (a) the `ReguAudit.FirstRunSetupEnabled` appSetting is true (false in Release), (b) the request is local, and (c) no users exist.
- MFA (TOTP) is supported by Identity 2 but **not wired up in Phase 2**. Tracked for the security hardening phase.
- CSRF: `ViewStateUserKey` + anti-XSRF cookie/ViewState check in the base page, plus ViewState MAC.

## 7. Deferred (explicitly out of Phase 2)

SQL Server Row-Level Security (defence in depth, Phase 12); MFA UI; email confirmation and password reset by email; org-wide audit-log viewer (engagement history only); Hangfire.
