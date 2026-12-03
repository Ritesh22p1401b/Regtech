# Known limitations

As of Phase 12 (2026-12-03). Items from earlier phase reports that still apply are summarised at the end.

## Security and deployment

1. **CSP allows inline script and style.** Web Forms and the MsAjax bundle emit inline script (`__doPostBack`, WebForm_* handlers),
   so `script-src` needs `'unsafe-inline'`. XSS protection rests on output encoding, request validation and the other CSP directives.
   Removing it needs nonces on every inline block, which Web Forms does not support without rewriting the page pipeline.
2. **No QR code for MFA enrolment.** Users type the 32-character key or open the `otpauth://` link. Adding a QR image needs a QR
   library (a new package) or a hand-written encoder; deferred.
3. **No retention or disposal.** Nothing is deleted except diagnostic log files. Retention periods must come from the bank's
   Board-approved policy and the applicable law; disposal needs its own design (legal hold, four-eyes, audit event, evidence and
   backups together).
4. **DPAPI ties authenticator keys and AI secrets to one server profile.** After restoring on another server, every user's MFA must be
   reset and AI credentials re-entered (`BACKUP_RESTORE_DR.md` §4). A farm or Azure needs a different key protector.
5. **MFA reset reaches other sessions within 5 minutes,** not instantly (security-stamp check interval).
6. **No IP throttling in the application.** Account lockout (5 failures, 15 minutes) applies per account; rate limiting by source is
   left to IIS Dynamic IP Restrictions.
7. **Local accounts only.** No SSO/OIDC (Entra ID, AD FS). No password-reset e-mail; an administrator handles resets.
8. **No SQL Server row-level security.** Tenant isolation is enforced in the application layer and tested (`TenantIsolationTests`);
   RLS as defence in depth was not added.
9. **No SIEM connector or alerting.** The audit table, log files and the health endpoint are the integration points.
10. **Single-server design.** No farm configuration was tested (machine key, shared stores, DPAPI).
11. **Not deployed.** The Release package was checked under IIS Express over HTTPS on a development machine, not on Windows Server
    IIS. TLS protocol and cipher settings, app-pool identity rights, `aspnet_regiis` encryption and the SQL logins were not exercised.
12. **Least-privilege SQL is a script, not enforced by the app.** If the app connects as db_owner, the database will not stop it
    from changing audit rows (the hash chain verification would still reveal it).
13. **Agent data classification is per file, not per sentence.** Text people write into findings, narratives or request titles has no
    class of its own and travels under the Confidential baseline (`PHASE12_SECURITY_REVIEW.md` residual risks).

## Carried over from earlier phases

- Prompt-injection detection is heuristic; structural controls limit impact (Phase 6).
- No real-model accuracy figures; the scripted model measures the guards, not an AI (Phase 11).
- Report output is HTML only; escalation is a record, nothing is sent (Phase 10).
- Triage is not validated beyond synthetic fixtures (Phase 9).
- RBI prescribes no frequencies, intervals or thresholds; the product ships none as RBI values (Phase 7).
- Integration tests need a local SQL Server; `ReguAudit_Test` persists between runs (Phase 1).
