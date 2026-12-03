# Audit Software Benchmark

Access date: 2026-11-28. All statements are vendor-published claims, not independently verified.


### Diligent Internal Audit / AuditAI
Sources: https://www.diligent.com/products/internal-audit , https://www.diligent.com/lp/auditai
- Orchestrator plus named agents (audit, risk, board reporter). Rolls forward prior audits and builds the project structure.
- Risk assessment by likelihood/impact/velocity; plan adapts to risk changes.
- Agent drafts evidence requests, sends follow-ups, escalates overdue items, assigns remediation owners.
- Executes control tests, drafts documentation, flags exceptions; continuous control monitoring.
- Natural-language analysis over "100% of data".
- "Every consequential action requires human approval"; explainable, overridable recommendations; audit trail.
- Claimed ~70% less request-management time and ~$10k saved per audit (**marketing figures, not project targets**).

### MindBridge
Sources: https://www.mindbridge.ai/technology/ , https://www.mindbridge.ai/platform/
- Transaction risk analytics: ensemble of business rules, statistical methods and unsupervised ML; 40+ control points; 100% of transactions; up to 1bn transactions.
- "Explainable and deterministic findings"; supports professional judgement.
- SOC 2/3, ISO 27001; developer portal; integrations (Fieldguide, Xero, Databricks, Validis).
- Not a planning/PBC/reporting tool.

### Wolters Kluwer TeamMate AI
- https://www.wolterskluwer.com/solutions/teammate/ai returned **HTTP 403** to automated fetch. **Not reviewed.** Read it manually in a browser, or skip.

## 3. Patterns adopted for ReguAudit AI

1. PBC request lifecycle with AI-drafted requests and reminders; a human approves sending.
2. Explainable exceptions: each one stores rule/model + version + inputs + reason.
3. Ensemble analytics, but deterministic rules first; ML only after validation.
4. Roll-forward of prior engagement structure and open findings.
5. Orchestrator + bounded specialist agents; approval on every consequential write.

Not adopted: "autonomous audit execution" framing. It conflicts with spec §1 and RBI's human-accountability model.
