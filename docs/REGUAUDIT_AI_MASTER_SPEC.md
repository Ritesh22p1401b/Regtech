# ReguAudit AI --- Enterprise RegTech & Risk-Based Audit Platform

## Product Requirements, Architecture, AI Provider Strategy, and Copilot Build Instructions

**Document type:** Product + technical implementation specification\
**Product name:** ReguAudit AI (working name)\
**Primary jurisdiction:** India\
**Initial industry:** Banking\
**Initial audit capabilities:** Risk-Based Internal Audit (RBIA) and
Concurrent Audit\
**Future expansion:** Indian corporate/statutory audit and configurable
multi-country regulatory packs\
**Target development environment:** Existing Visual Studio ASP.NET Web Forms project + Claude Code/Claude assistant\
**Primary application stack:** Existing C# ASP.NET Web Forms project (inspect its actual .NET Framework target first), Microsoft SQL Server; optional separately hosted AI/orchestration API after architecture review\
**AI provider strategy:** Provider-agnostic; Google Gemini API, Ollama, and a future user-hosted/custom LLM endpoint must be selectable by configuration. OpenAI/Azure may remain optional adapters, not prerequisites.

------------------------------------------------------------------------

# 0. Instructions to GitHub Copilot

You are acting as a principal enterprise architect, senior .NET
engineer, AI platform engineer, database architect, security engineer,
and test engineer.

Build **ReguAudit AI** as a secure, maintainable, modular enterprise
application. This document is the product and engineering source of
truth.

## 0.1 Required working method

1.  Inspect the repository and existing workspace before changing
    anything.
2.  Read this entire specification before implementation.
3.  Produce a phased implementation plan and architecture decision
    records (ADRs).
4.  Identify assumptions, unresolved decisions, external dependencies,
    and costs.
5.  Implement one vertical slice at a time.
6.  Build and test after every meaningful change.
7.  Do not generate the entire system in one large, unreviewable change.
8.  Never claim that a feature, integration, test, migration, or
    deployment works unless it has actually been executed and verified.
9.  Do not deploy Azure resources, incur charges, delete data, run
    destructive SQL, or expose secrets without explicit human approval.
10. Prefer stable, supported package versions compatible with the
    selected .NET target. Verify package names and APIs against current
    official documentation before adding dependencies.
11. If a proposed library or API is preview/experimental, document that
    fact and isolate it behind an abstraction.
12. Keep the application runnable locally without requiring an Azure
    subscription or paid LLM API.
13. Do not hard-code one LLM vendor, model name, API endpoint, or
    provider-specific request shape into domain/business logic.
14. Do not put API keys, connection strings, credentials, customer
    documents, or sensitive financial data into source control.
15. Do not invent RBI provisions, legal obligations, regulatory
    citations, audit results, financial data, or test evidence.

## 0.2 Required deliverables

Maintain these project documents:

-   `README.md`
-   `docs/PRODUCT_REQUIREMENTS.md`
-   `docs/SYSTEM_ARCHITECTURE.md`
-   `docs/DATABASE_DESIGN.md`
-   `docs/AI_PROVIDER_ARCHITECTURE.md`
-   `docs/SECURITY_AND_PRIVACY.md`
-   `docs/REGULATORY_DATA_GOVERNANCE.md`
-   `docs/API_CONTRACTS.md`
-   `docs/TEST_STRATEGY.md`
-   `docs/DEPLOYMENT_GUIDE.md`
-   `docs/ADRs/`
-   `docs/IMPLEMENTATION_STATUS.md`

At the end of each phase, update `IMPLEMENTATION_STATUS.md` with
completed work, test results, known limitations, and next steps.

------------------------------------------------------------------------

# 1. Product vision

ReguAudit AI is an AI-assisted regulatory intelligence, risk-based
audit, compliance monitoring, and audit automation platform for banks,
financial institutions, and audit firms.

The platform must let authorised users configure an organisation's
jurisdiction, industry, entity type, audit type, financial year, and
applicable regulatory framework. It then helps users ingest regulatory
material, identify potential obligations, map obligations to risks and
controls, prepare risk-based audit plans, analyse financial
transactions, organise evidence, execute control tests, draft findings,
and prepare reports for human review.

The system is **not** an autonomous auditor and must not make final
legal, compliance, or audit-sign-off decisions. AI outputs are
recommendations or drafts until reviewed and approved by an
appropriately authorised person.

## 1.1 Product principles

-   Regulation-aware, not merely a generic chatbot.
-   Provider-agnostic AI architecture.
-   Deterministic calculations for financial and risk rules wherever
    possible.
-   Source-grounded regulatory answers with provision-level citations.
-   Human approval for material compliance and audit conclusions.
-   Full traceability from regulation to obligation, risk, control,
    test, evidence, finding, and remediation.
-   Configurable jurisdiction and industry packs.
-   Strong tenant isolation and client confidentiality.
-   Reproducible audit workflows and immutable audit-event history.
-   Incremental delivery: useful working software before advanced
    automation.

## 1.2 Initial product scope

Start with:

-   Country: India.
-   Industry: Banking.
-   Regulatory authority: Reserve Bank of India (RBI).
-   Audit types: Risk-Based Internal Audit (RBIA) and Concurrent Audit.
-   Client types: configurable bank/financial institution entities and
    audit firms.
-   Regulatory content: official RBI documents and client-provided
    internal policies/manuals.
-   Data input: CSV/XLSX transaction exports and PDF/DOCX supporting
    evidence.
-   AI use cases: regulatory extraction, grounded Q&A, obligation
    mapping suggestions, risk explanations, document extraction, anomaly
    explanations, audit programme drafts, and audit report drafts.

Do not assume every RBI document applies to every regulated entity.
Applicability must be modelled and reviewed.

## 1.3 Future scope

Design extension points for:

-   Indian corporate audit.
-   Companies Act and MCA materials.
-   ICAI Standards on Auditing and applicable guidance.
-   Ind AS and other accounting frameworks.
-   GST and income-tax audit/compliance workflows.
-   NBFC, insurance, securities, and other regulated industries.
-   Additional jurisdictions such as the UK and USA.
-   Additional regulatory authorities and accounting standards.

Do not implement all future packs in the MVP.

------------------------------------------------------------------------

# 2. Users, roles, and permissions

Implement organisation-scoped, role-based and policy-based
authorisation.

Initial roles:

1.  **Platform Administrator** --- platform configuration and tenant
    provisioning.
2.  **Organisation Administrator** --- organisation profile, users,
    access, and configuration.
3.  **Engagement Partner / Audit Head** --- engagement oversight, scope
    approval, final review.
4.  **Audit Manager** --- audit planning, assignments, review, findings,
    remediation.
5.  **Auditor** --- evidence review, audit procedures, testing, draft
    observations.
6.  **Compliance Officer** --- regulatory applicability, obligation and
    control review.
7.  **Risk Manager** --- risk taxonomy, risk assessments, and treatment.
8.  **Read-only Reviewer** --- read-only access to permitted engagement
    information.
9.  **Client Contributor** --- uploads requested evidence and responds
    to observations.

Enforce tenant and engagement-level access on the server. Never rely on
frontend hiding as a security control.

Use least privilege. All important actions must be authorised by policy,
logged, and attributable to a human or service identity.

------------------------------------------------------------------------

# 3. Recommended technology architecture

## 3.1 Primary application

-   C# and ASP.NET Core on .NET 10 LTS.
-   Clean Architecture with a modular monolith initially.
-   Entity Framework Core.
-   Microsoft SQL Server for local development and Azure SQL Database
    for production.
-   React + TypeScript frontend.
-   Material UI or a consistent enterprise design system.
-   REST APIs with OpenAPI.
-   ASP.NET Core Identity or an appropriately configured identity
    provider.
-   Serilog or Microsoft logging abstractions.
-   OpenTelemetry for traces, metrics, and logs.
-   Background workers for ingestion, analytics, notifications, and
    report generation.
-   Docker for local service composition.
-   Azure deployment only after local tests and security review.

## 3.2 AI layer

Use a provider-neutral AI integration architecture based on:

-   `Microsoft.Extensions.AI` abstractions such as `IChatClient` where
    suitable.
-   Microsoft Agent Framework for agent definitions and workflows where
    its current .NET APIs fit the requirement.
-   Provider-specific adapters isolated in infrastructure.
-   MCP clients/servers only for well-defined tool interoperability
    needs.
-   A separate Python service for ML/document processing where Python
    libraries provide a clear advantage.

Important: do not assume every provider has identical capabilities.
Function calling, structured output, multimodal input, embeddings,
streaming, token usage, and tool-call semantics vary by provider and
model. Implement capability checks and provider-specific fallbacks.

## 3.3 Python services

Use Python + FastAPI for specialised tasks such as:

-   Data profiling and large-scale transaction analytics.
-   Pandas/Polars processing.
-   Scikit-learn and XGBoost models.
-   OCR/document layout extraction where appropriate.
-   Document table extraction.
-   Experimental anomaly-detection models.

C# remains the owner of authoritative business workflows, permissions,
audit engagement state, regulatory records, and approval state.

## 3.4 Data and infrastructure

-   SQL Server / Azure SQL: authoritative relational data.
-   Azure Blob Storage or compatible object storage: original documents
    and generated artefacts.
-   Redis: caching and short-lived coordination only where needed.
-   Azure Service Bus or another message broker: durable asynchronous
    work in production.
-   Search/vector service: abstract behind interfaces. Evaluate Azure AI
    Search for Azure deployment; do not assume SQL Server provides
    pgvector.
-   Key Vault or equivalent secrets manager in production.
-   Local development secrets through .NET user-secrets/environment
    variables.

------------------------------------------------------------------------

# 4. Critical AI provider architecture

## 4.1 Product requirement: user-selectable model providers

The platform must support these AI providers:

1.  **Ollama** --- local or privately hosted open-source models; also
    consider an Ollama-hosted cloud endpoint where separately
    configured.
2.  **Google Gemini API** --- direct Google AI API access using an API
    key.
3.  **OpenAI API** --- direct OpenAI API access using an API key.
4.  **Azure OpenAI / Microsoft Foundry model endpoint** --- optional
    enterprise deployment provider.
5.  **Future providers** --- must be addable through adapters without
    rewriting domain logic.

The product administrator or an authorised organisation administrator
can configure provider connections. An engagement may select an approved
model profile, subject to organisation policy.

Never require all providers to be configured. The application must run
with one configured provider and must also run in a no-LLM mode for
deterministic workflows and tests.

## 4.2 Provider-neutral architecture

Create the following conceptual components:

``` text
AI Application Layer
    |
    +-- IAIProviderRegistry
    +-- IModelProfileService
    +-- IChatCompletionService
    +-- IEmbeddingService
    +-- IStructuredOutputService
    +-- IAIExecutionService
    +-- IProviderHealthService
    |
    +-- Ollama Adapter
    +-- Google Gemini Adapter
    +-- OpenAI Adapter
    +-- Azure OpenAI / Foundry Adapter
```

Use Microsoft.Extensions.AI interfaces where they provide a reliable
common abstraction. Add custom interfaces only for application-specific
requirements not covered by the framework.

Keep provider-specific types out of Domain and Application projects.

Recommended conceptual interfaces:

``` csharp
public interface IAIProviderRegistry
{
    Task<IChatCompletionService> ResolveChatServiceAsync(
        string modelProfileId,
        CancellationToken cancellationToken);
}

public interface IChatCompletionService
{
    Task<AIChatResult> CompleteAsync(
        AIChatRequest request,
        CancellationToken cancellationToken);
}

public interface IEmbeddingService
{
    Task<IReadOnlyList<float[]>> EmbedAsync(
        IReadOnlyList<string> inputs,
        string embeddingProfileId,
        CancellationToken cancellationToken);
}

public interface IProviderHealthService
{
    Task<ProviderHealthResult> CheckAsync(
        string providerConfigurationId,
        CancellationToken cancellationToken);
}
```

These are design examples. Adjust to the actual
`Microsoft.Extensions.AI` APIs and avoid duplicating existing interfaces
unnecessarily.

## 4.3 Provider configuration model

Store non-secret configuration in the database and secrets in a secure
secret store.

A provider configuration should include:

-   Provider ID.
-   Display name.
-   Provider type: Ollama, Gemini, OpenAI, Azure OpenAI, Foundry.
-   Endpoint/base URL.
-   Default chat model.
-   Optional embedding model.
-   API version where required.
-   Authentication method.
-   Secret reference, not the secret itself.
-   Enabled/disabled status.
-   Organisation scope.
-   Allowed use cases.
-   Timeout.
-   Retry policy.
-   Rate-limit configuration.
-   Context-window metadata if known.
-   Capability flags.
-   Last health-check status/time.
-   Created/updated by.

A model profile should include:

-   Model profile ID.
-   Provider configuration ID.
-   Model identifier/deployment name.
-   Task type: chat, extraction, summarisation, classification,
    embeddings, multimodal.
-   Temperature and output limit where supported.
-   Structured-output requirement.
-   Tool-calling requirement.
-   Data sensitivity classification allowed.
-   Fallback profile.
-   Enabled status.

Do not expose secret values in API responses or logs. Show only masked
status, such as `Configured` or `Not configured`.

## 4.4 Provider-specific configuration

### A. Ollama

Support two distinct development patterns:

**Pattern 1: Local Ollama**

-   Local endpoint commonly uses `http://localhost:11434`.
-   No cloud API key is normally required for local inference.
-   Model names must match locally available model tags.
-   Health-check the endpoint and confirm the model is available before
    executing work.

**Pattern 2: Ollama running remotely or in Google Colab**

-   Treat the remote endpoint as an external network service.
-   Require an authenticated, protected connection.
-   Do not expose an unauthenticated Ollama port to the public internet.
-   Use a secure private network, VPN, authenticated gateway, or
    short-lived development tunnel.
-   Do not store ephemeral Colab URLs as permanent production
    configuration.
-   Colab runtimes can disconnect and change; display provider health as
    unavailable when the runtime is offline.
-   Never use a development tunnel as a production hosting strategy.
-   Use TLS where traffic crosses an untrusted network.

Ollama exposes a native API and offers partial OpenAI-compatible
endpoints. Prefer a supported native or dedicated integration when
advanced capabilities are needed. Treat OpenAI-compatible support as a
compatibility option, not a guarantee of identical feature support.

Configuration example (illustrative):

``` json
{
  "Provider": "Ollama",
  "BaseUrl": "http://localhost:11434",
  "Model": "your-installed-model",
  "Authentication": "NoneForLocalOnly"
}
```

Never assume a specific model is installed. Provide a model
discovery/validation action.

### B. Google Gemini API

Support the official Gemini Developer API through a provider adapter or
a supported .NET AI integration.

-   Store the API key in a secret store or development user-secrets.
-   Configure the model ID separately from the provider.
-   Do not hard-code a model name in application code.
-   Respect provider rate limits, quotas, supported input types, and
    safety responses.
-   Handle `429`, timeout, quota exhaustion, invalid key, and
    model-unavailable errors.
-   Check the current official SDK and model documentation before
    selecting a package/version.
-   Do not assume Gemini's OpenAI-compatible interface supports every
    Gemini feature.

Configuration example:

``` json
{
  "Provider": "Gemini",
  "Model": "configured-gemini-model",
  "ApiKeySecretReference": "secret-store-reference"
}
```

### C. OpenAI API

Support the official OpenAI API through the official .NET SDK or a
supported `IChatClient` integration.

-   Store the API key securely.
-   Configure model identifiers externally.
-   Support request timeout, cancellation, rate-limit handling, and
    usage telemetry.
-   Prefer the API and endpoint appropriate to the required feature.
-   Do not assume Chat Completions and Responses APIs have identical
    capabilities.
-   Never log prompts or outputs containing customer confidential
    information unless explicitly approved by policy.

Configuration example:

``` json
{
  "Provider": "OpenAI",
  "Model": "configured-openai-model",
  "ApiKeySecretReference": "secret-store-reference"
}
```

### D. Azure OpenAI / Microsoft Foundry

Keep this as an optional enterprise provider.

-   Prefer managed identity where supported.
-   Configure resource endpoint, deployment/model identifier, and API
    version as required.
-   Use Key Vault for secrets if key-based authentication is used.
-   Apply network controls, private endpoints, regional/data processing
    review, and organisation policy as required.
-   Treat model deployment names as configuration, not code constants.

## 4.5 Provider selection and routing

Implement an explicit model-routing policy.

Example use-case routing:

  -----------------------------------------------------------------------
  AI task                 Preferred profile       Alternative
  ----------------------- ----------------------- -----------------------
  Regulatory clause       High-accuracy approved  Another approved hosted
  extraction              model                   model

  Regulatory Q&A          Strong reasoning +      Approved local model
                          retrieval               

  Simple classification   Low-cost/fast model     Deterministic rules

  Transaction anomaly     Python ML + SQL         Deterministic checks
  detection                                       

  Audit report drafting   High-quality approved   Alternate hosted model
                          model                   

  Embeddings              One consistent          Re-embed index before
                          embedding model         switching

  Sensitive local-only    Approved private Ollama No external provider
  processing              model                   
  -----------------------------------------------------------------------

Do not silently switch providers if doing so violates data residency,
confidentiality, or organisation policy.

A fallback is allowed only when: - The fallback profile is explicitly
configured. - It is approved for the same data classification. - The
task's required capabilities are supported. - The fallback event is
logged. - The user can see which model actually handled the task.

Do not send the same sensitive prompt to multiple providers for fallback
or evaluation unless policy explicitly permits it.

## 4.6 Capability registry

Create a provider/model capability registry. Track, at minimum:

-   Chat completion.
-   Streaming.
-   Tool/function calling.
-   Structured output / JSON schema.
-   Image input.
-   PDF/file input, if supported through the chosen API.
-   Audio input, if required in future.
-   Embeddings.
-   Maximum context size (only when verified).
-   Token usage reporting.
-   Cancellation support.
-   Provider-side conversation state.

Before an agent runs, validate that its selected model profile supports
the required capabilities.

Example: - A tool-using agent must not be assigned a model profile that
cannot reliably call tools. - An embedding model must be selected
independently from a chat model. - If the model cannot enforce
structured output, validate JSON with a schema and use a bounded
repair/retry strategy. - If tool calling is unsupported, use a
deterministic workflow or another approved model profile.

## 4.7 Embedding and vector index policy

Do not mix embeddings from incompatible models in the same vector index.

Store: - Embedding provider. - Embedding model identifier. - Embedding
dimension. - Embedding version. - Chunking strategy version. - Source
document/version ID. - Metadata and access scope.

When changing embedding models, create a new index/version and re-embed
documents. Do not silently query vectors produced by another embedding
model.

For the first implementation, abstract the vector store behind
`IRegulatorySearchService`. Evaluate Azure AI Search for production
Azure deployment. Keep SQL Server as the authoritative store for
regulation metadata and relationships.

------------------------------------------------------------------------

# 5. Regulatory intelligence and document ingestion

## 5.1 Regulatory sources

Initial sources should be official and curated:

-   RBI official website and publications.
-   MCA official website.
-   ICAI official standards and guidance.
-   Other official Indian regulators when relevant.

The system must support manual upload of client-provided regulations,
circulars, policies, manuals, and procedures.

Do not scrape sources in violation of their terms. Do not represent a
third-party summary as the official legal text.

## 5.2 Document ingestion workflow

``` text
Upload
  -> Malware/type/size validation
  -> Store original document
  -> Calculate cryptographic hash
  -> Extract text and tables
  -> OCR scanned pages if required
  -> Detect document metadata
  -> Split into structured sections/clauses
  -> Human review of extraction
  -> Generate embeddings
  -> Index with jurisdiction and access metadata
  -> Publish approved regulatory version
```

Preserve the original file and page numbering.

Every extracted clause must link to: - Original document. - Document
version. - Page number or section. - Extraction method. - Extraction
timestamp. - Review status. - Confidence/quality indicators where
meaningful.

## 5.3 Regulatory data model

A regulation record should contain:

-   Jurisdiction.
-   Regulator.
-   Industry.
-   Entity types.
-   Document title.
-   Document identifier/reference.
-   Issue date.
-   Effective date.
-   Superseded/repealed status.
-   Source URL.
-   Original file hash.
-   Version.
-   Language.
-   Review/approval status.

An obligation record should contain:

-   Obligation text (faithful summary, not an invented quotation).
-   Original clause reference.
-   Requirement type.
-   Applicability conditions.
-   Responsible function.
-   Frequency/deadline where stated.
-   Evidence expected.
-   Related risks.
-   Related controls.
-   Suggested audit procedures.
-   Reviewer and approval state.

Distinguish clearly between: - Verbatim regulatory text. - AI-generated
summary. - AI-inferred candidate obligation. - Human-approved
obligation. - Internal policy requirement.

## 5.4 Regulatory applicability

Applicability must consider: - Jurisdiction. - Regulated entity
category. - Licence/registration type. - Industry/sub-industry. -
Business activity. - Size/threshold where relevant. - Effective date. -
Exemptions and transitional provisions. - Entity-specific facts.

AI may suggest applicability, but authorised compliance personnel must
approve material applicability decisions.

## 5.5 RAG requirements

Regulatory RAG must: - Filter by tenant, jurisdiction, regulator,
industry, entity type, audit period, and document version. - Retrieve
exact clauses and adjacent context. - Return source references and
page/section details. - Display whether content is current, superseded,
or awaiting review. - State when evidence is insufficient. - Never
fabricate citations. - Respect document permissions. - Keep retrieval
logs and model/profile metadata.

Use hybrid retrieval (keyword + semantic) where appropriate. Evaluate
retrieval quality using a curated question-and-answer test set.

------------------------------------------------------------------------

# 6. Risk-based audit engine

## 6.1 Risk framework

Support: - Risk categories and subcategories. - Inherent risk. - Control
design effectiveness. - Control operating effectiveness. - Residual
risk. - Risk appetite/tolerance. - Risk owner. - Historical findings. -
Risk treatment. - Risk review date.

Risk scoring must be deterministic, versioned, configurable, and
explainable.

Example conceptual model:

``` text
InherentRisk = likelihood × impact
ResidualRisk = approved model combining inherent risk and control effectiveness
```

Do not hard-code a universal formula or weights as legal requirements.
Let an organisation configure an approved methodology.

Record: - Formula/version. - Input values. - Data sources. - Calculation
timestamp. - Override reason. - Reviewer/approver.

AI can summarise risk evidence and recommend areas for attention. It
must not silently change the numeric score.

## 6.2 Audit planning

Generate draft audit plans using: - Approved risk assessments. -
Regulatory obligations. - Previous findings. - Branch/business-unit
profile. - Transaction population and exception trends. - Audit coverage
history. - Available audit resources.

The plan must show why an area was selected and which sources support
the recommendation.

Human approval is required before publishing an audit plan.

------------------------------------------------------------------------

# 7. Transaction analytics and anomaly detection

Support CSV/XLSX imports initially. Design future connectors for core
banking systems, ERP, general ledger, and other authorised systems.

## 7.1 Data controls

-   Validate schema and column mappings.
-   Record source system and extraction time.
-   Preserve original uploaded file.
-   Record file hash.
-   Detect duplicate imports.
-   Reconcile imported row counts and totals.
-   Report rejected rows and parsing errors.
-   Record currency, timezone, date format, and account identifiers.
-   Do not assume an uploaded file is a complete population.

## 7.2 Detection techniques

Start with transparent, testable techniques: - Duplicate transaction
rules. - Threshold and limit rules. - Out-of-hours activity. -
Round-amount patterns. - Unusual frequency/velocity. - Unusual
counterparties. - Repeated reversals. - Journal entry rules. -
Statistical outlier detection. - Isolation Forest or other ML methods
only after validation.

Use SQL/Python for numerical calculations. Use LLMs to explain candidate
exceptions and map them to relevant controls.

Each exception must include: - Transaction ID. - Detection rule/model
and version. - Reason. - Relevant input features. - Severity. -
Supporting data. - False-positive review outcome. - Auditor disposition.

Never label a transaction as fraud solely because an anomaly model flags
it. Use terms such as "exception", "unusual pattern", or "requires
investigation".

------------------------------------------------------------------------

# 8. Evidence and control testing

## 8.1 Evidence handling

Support: - PDF, DOCX, XLSX, CSV, and permitted image formats. - Secure
upload and malware scanning. - Document classification. - OCR and table
extraction. - Field extraction. - Page-level evidence references. -
Evidence-to-obligation/control/test mapping. - Versioning and integrity
hash. - Retention policy. - Access log.

Do not use a model's confidence score as proof that evidence is genuine
or complete.

## 8.2 Control testing

A control definition should specify: - Control objective. - Risk
addressed. - Owner. - Frequency. - Population. - Expected evidence. -
Test procedure. - Expected result. - Exception criteria. - Reviewer.

Use deterministic tests wherever possible. AI may assist with document
interpretation and draft conclusions.

Record test population, sample selection method, sample size,
exclusions, test results, exceptions, evidence, and reviewer.

------------------------------------------------------------------------

# 9. Audit findings and reporting

A draft finding should include:

-   Finding ID.
-   Engagement.
-   Business unit/branch.
-   Observation.
-   Applicable criterion/control.
-   Condition.
-   Cause (if established).
-   Effect/risk.
-   Recommendation.
-   Risk rating.
-   Evidence references.
-   Management response.
-   Action owner.
-   Target date.
-   Auditor reviewer.
-   Approval state.

Use a recognised finding structure such as criteria, condition, cause,
and effect where appropriate.

AI-generated reports must: - Be marked as drafts. - Cite evidence and
regulatory sources. - Distinguish facts from inference. - Avoid
inventing root causes. - Avoid inventing management responses. - Require
authorised review and sign-off.

------------------------------------------------------------------------

# 10. AI agent design

Create specialised agents only where agentic reasoning/tool selection
adds value. Prefer deterministic application services for calculations
and predictable workflows.

Initial agent candidates:

1.  Regulatory Intelligence Agent.
2.  Regulatory Mapping Agent.
3.  Risk Assessment Assistant.
4.  Audit Planning Assistant.
5.  Evidence Review Assistant.
6.  Control Testing Assistant.
7.  Audit Reporting Assistant.
8.  Regulatory Change Impact Assistant.

Each agent requires: - Name and purpose. - Instructions/system prompt. -
Allowed tools. - Input/output schemas. - Model profile requirement. -
Data classification limit. - Timeout and retry limits. - Maximum
tool-call/step budget. - Approval policy. - Observability. - Evaluation
tests.

Do not create a generic unrestricted agent with access to every database
table and file.

## 10.1 Tool execution

Expose narrow application tools such as: - `GetApplicableRegulations` -
`SearchRegulatoryClauses` - `GetApprovedControls` -
`GetBranchRiskProfile` - `GetTransactionExceptions` -
`GetEvidenceMetadata` - `CreateDraftAuditObservation` -
`RequestEvidence` - `GenerateDraftAuditProgramme`

Tools must call application services and enforce authorisation. They
must not accept arbitrary SQL, arbitrary filesystem paths, or arbitrary
HTTP requests from an LLM.

Read-only tools should be the default. Write operations should create
drafts or requests requiring human approval.

## 10.2 Agent workflow

Example "prepare branch audit" workflow:

1.  Validate user access and engagement scope.
2.  Retrieve approved regulatory pack and applicability.
3.  Retrieve branch profile and previous findings.
4.  Retrieve approved risk methodology and assessment inputs.
5.  Calculate risk using deterministic services.
6.  Retrieve relevant controls and audit procedures.
7.  Analyse imported transaction data.
8.  Identify evidence gaps.
9.  Prepare a draft audit programme.
10. Present rationale and sources.
11. Obtain audit manager approval.
12. Store approved plan and execution history.

Use explicit workflow state and durable persistence for long-running
work. Handle cancellation, retries, timeouts, and resumability.

------------------------------------------------------------------------

# 11. SQL Server database design

Use SQL Server as the authoritative relational database.

Suggested domains/tables (refine normalisation and naming during
design):

## Identity and tenancy

-   Organisations
-   OrganisationUsers
-   Users / Identity tables
-   Roles
-   Permissions
-   OrganisationSettings
-   EngagementAccess

## Regulatory

-   Jurisdictions
-   Regulators
-   RegulatoryFrameworks
-   RegulatoryDocuments
-   RegulatoryDocumentVersions
-   RegulatoryClauses
-   Obligations
-   ApplicabilityRules
-   ObligationReviews
-   RegulatoryChangeEvents

## Risk and controls

-   RiskCategories
-   Risks
-   RiskMethodologies
-   RiskAssessments
-   RiskAssessmentFactors
-   Controls
-   ControlVersions
-   ObligationControlMappings
-   ControlTests

## Audit

-   AuditEngagements
-   AuditPeriods
-   AuditPlans
-   AuditPlanItems
-   AuditProcedures
-   AuditAssignments
-   AuditWorkpapers
-   AuditTests
-   AuditFindings
-   ManagementResponses
-   RemediationActions
-   Approvals

## Evidence and transactions

-   EvidenceDocuments
-   EvidenceVersions
-   EvidenceExtractions
-   EvidenceLinks
-   DataImports
-   DataImportRows or staged data tables
-   Transactions / transaction staging
-   TransactionExceptions
-   AnalyticsRuns

## AI governance

-   AIProviderConfigurations
-   AIModelProfiles
-   AIModelCapabilities
-   AIExecutionRecords
-   AIPromptVersions
-   AIToolExecutionRecords
-   AIFeedback
-   AIApprovalRecords

Do not store API keys directly in these tables. Store secret references.

## Audit and security

-   AuditEvents
-   AccessEvents
-   SecurityEvents
-   DataRetentionPolicies

Use: - Foreign keys. - Unique constraints. - Appropriate indexes. -
RowVersion/concurrency control where needed. - UTC timestamps. - Decimal
types with explicit precision for money. - Tenant and engagement filters
enforced server-side. - Database migrations under source control. - Seed
data only for non-sensitive reference data.

Consider SQL Server Row-Level Security as defence in depth, not as a
replacement for application authorisation.

------------------------------------------------------------------------

# 12. Frontend modules

Create a professional financial-services interface.

Navigation:

1.  Executive Dashboard
2.  Organisations and Clients
3.  Regulatory Library
4.  Regulatory Obligations
5.  Regulatory Change Monitor
6.  Compliance and Controls
7.  Risk Assessment
8.  Audit Engagements
9.  Banking Audit
10. Transaction Analytics
11. Evidence Workspace
12. Audit Findings
13. Remediation Tracking
14. AI Audit Copilot
15. AI Provider Settings
16. Reports
17. User and Role Administration
18. System Audit Logs

The AI Provider Settings page must allow an authorised administrator
to: - Add provider configuration. - Select provider type. - Configure
endpoint and model ID. - Add/update API key through a secure secret
workflow. - Test provider connection. - Check model capabilities. -
Select approved model profiles for use cases. - Enable/disable
profiles. - View last health check and errors. - See masked credentials
only.

Never display saved API keys again after submission.

------------------------------------------------------------------------

# 13. API design

Use versioned REST APIs such as `/api/v1/...`.

Suggested groups:

-   `/api/v1/organisations`
-   `/api/v1/users`
-   `/api/v1/regulatory-documents`
-   `/api/v1/regulatory-clauses`
-   `/api/v1/obligations`
-   `/api/v1/applicability`
-   `/api/v1/controls`
-   `/api/v1/risks`
-   `/api/v1/engagements`
-   `/api/v1/audit-plans`
-   `/api/v1/data-imports`
-   `/api/v1/transactions`
-   `/api/v1/exceptions`
-   `/api/v1/evidence`
-   `/api/v1/findings`
-   `/api/v1/remediation`
-   `/api/v1/ai/providers`
-   `/api/v1/ai/model-profiles`
-   `/api/v1/ai/health`
-   `/api/v1/ai/executions`
-   `/api/v1/ai/copilot`

Use DTOs, validation, pagination, filtering, cancellation tokens,
idempotency where appropriate, consistent error responses, and OpenAPI
documentation.

------------------------------------------------------------------------

# 14. Security, privacy, and governance

This is a sensitive financial/regulatory product.

Mandatory requirements:

-   Secure authentication and MFA support through the chosen identity
    provider.
-   RBAC and policy-based authorisation.
-   Tenant isolation.
-   Engagement-level access checks.
-   Encryption in transit and at rest.
-   Secure secret management.
-   File malware scanning.
-   Upload size/type restrictions.
-   Rate limiting.
-   CSRF/CORS protections appropriate to deployment.
-   Input validation and output encoding.
-   SQL parameterisation/EF Core safe query patterns.
-   No arbitrary LLM-generated SQL execution.
-   No unrestricted LLM web browsing or filesystem access.
-   Immutable or tamper-evident audit-event design.
-   Data retention and deletion policies.
-   Backup and recovery procedures.
-   Security testing and dependency scanning.

## 14.1 AI data governance

Before sending data to an external provider: - Classify the data. -
Check organisation policy. - Check provider and model profile
approval. - Minimise or redact personal and confidential data where
possible. - Record provider, model, purpose, and execution metadata. -
Do not send customer financial data to an unapproved public endpoint. -
Do not use client data for model training unless explicitly authorised
and contractually permitted.

For Ollama hosted in Colab: - Treat it as a temporary development
endpoint. - Colab runtime and tunnel URLs are ephemeral. - Never expose
port 11434 publicly without a secure authenticated gateway. - Do not
upload real bank/customer information to a personal Colab session. - Do
not treat Colab as a production inference environment.

## 14.2 Human approval

Require human approval for: - Regulatory applicability decisions. -
Publication of extracted obligations. - Changes to approved controls. -
Audit plan publication. - Material risk overrides. - Final audit
findings. - Final audit report sign-off. - Remediation closure.

------------------------------------------------------------------------

# 15. Observability, evaluation, and quality

Record every AI execution with: - Execution ID. - Tenant and engagement
scope (non-sensitive identifiers). - Agent/workflow name. - Provider and
model profile. - Prompt/template version. - Tool names and outcomes. -
Start/end time. - Latency. - Token usage where returned. - Error
category. - Approval state. - Output reference, not necessarily raw
output.

Avoid logging full sensitive prompts or documents by default.

Create evaluation datasets for: - Regulatory clause extraction
accuracy. - Citation correctness. - Applicability recommendation
quality. - RAG retrieval recall/precision. - Structured output
validity. - Tool-call correctness. - Transaction anomaly
precision/recall. - False-positive rate. - Report factuality. - Latency
and cost by provider/model.

Every AI feature must have test cases and a documented limitation
statement.

------------------------------------------------------------------------

# 16. Implementation roadmap

Build in the following phases. Do not skip ahead.

## Phase 0 --- Discovery and architecture

-   Inspect workspace.
-   Confirm SDK versions and supported provider packages.
-   Create architecture diagrams.
-   Create ADRs.
-   Create threat model.
-   Create phased plan and dependency inventory.

Exit criteria: architecture reviewed and agreed.

## Phase 1 --- Solution foundation

-   Create .NET solution.
-   Create Domain, Application, Infrastructure, API, and test projects.
-   Configure SQL Server.
-   Configure EF Core.
-   Add health checks and OpenAPI.
-   Add logging and exception handling.
-   Create React application.
-   Create local Docker Compose if useful.

Exit criteria: application starts locally, database connects, migrations
apply, frontend calls health endpoint, tests pass.

## Phase 2 --- Identity and tenancy

-   Authentication.
-   Roles and policies.
-   Organisations.
-   Users and memberships.
-   Tenant isolation.
-   Audit-event foundation.

Exit criteria: cross-tenant access tests prove isolation.

## Phase 3 --- AI provider foundation

Implement: - Provider registry. - Model profile registry. - Secret
reference abstraction. - Provider health checks. - Capability
registry. - One working provider adapter first. - Provider configuration
UI. - AI execution audit record. - No-provider/test-double mode.

Then add adapters one at a time: 1. Ollama. 2. Gemini. 3. OpenAI. 4.
Azure OpenAI / Foundry if required.

Do not implement every provider simultaneously.

Exit criteria: - Same application use case can be executed against at
least two configured providers. - Provider switch requires configuration
only, not domain-code changes. - Errors, timeouts, unsupported features,
and health failures are handled. - Secrets do not appear in logs or
responses.

## Phase 4 --- Regulatory document library

-   Secure uploads.
-   Document metadata.
-   Text extraction.
-   OCR integration.
-   Versioning and hash.
-   Clause segmentation.
-   Human review.

Exit criteria: a document can be ingested and each extracted clause can
be traced to a source page/section.

## Phase 5 --- RAG and regulatory Q&A

-   Embedding provider abstraction.
-   Vector/search adapter.
-   Hybrid retrieval.
-   Metadata filters.
-   Citation output.
-   Evaluation dataset.
-   Access filtering.

Exit criteria: answers cite real indexed clauses and abstain when
evidence is insufficient.

## Phase 6 --- Obligation and control mapping

-   Obligation extraction.
-   Applicability candidate generation.
-   Control library.
-   Mapping suggestions.
-   Human review and approval.

Exit criteria: approved obligation-control mappings are stored with
traceability.

## Phase 7 --- Risk and audit planning

-   Risk methodology configuration.
-   Deterministic risk scoring.
-   Branch/business unit profiles.
-   Historical findings.
-   Draft audit programme.
-   Approval workflow.

Exit criteria: reproducible risk score and approved draft audit plan.

## Phase 8 --- Transaction analytics

-   CSV/XLSX import.
-   Data validation and reconciliation.
-   Duplicate/threshold rules.
-   Anomaly detection.
-   Python service integration.
-   Exception review.

Exit criteria: complete import reconciliation and explainable
exceptions.

## Phase 9 --- Evidence and control testing

-   Evidence library.
-   OCR/extraction.
-   Control test execution.
-   Missing evidence detection.
-   Draft observations.
-   Auditor review.

Exit criteria: a test result is traceable to population, sample,
procedure, evidence, and reviewer.

## Phase 10 --- Agent workflows and reporting

-   Specialised agents.
-   Approved tools.
-   Workflow persistence.
-   Human approval.
-   Report drafting.
-   Execution traces.

Exit criteria: a branch audit workflow can complete in a test
environment with auditable intermediate states.

## Phase 11 --- Azure production readiness

-   Azure SQL.
-   Blob Storage.
-   Key Vault.
-   Managed identity.
-   Service Bus if needed.
-   App hosting.
-   Monitoring.
-   Backup/restore.
-   Security review.
-   Load and resilience testing.

Exit criteria: documented deployment, rollback, monitoring, and recovery
procedures. Do not deploy until explicitly approved.

------------------------------------------------------------------------

# 17. First Copilot task

Start by inspecting the repository and producing a plan. Do not create
the entire application immediately.

Use this exact first task:

> Read `REGUAUDIT_AI_MASTER_SPEC.md` completely. Inspect the current
> repository and environment. Do not implement the full application yet.
> Produce: 1. A proposed solution/project structure. 2. A system
> architecture diagram. 3. A database domain map. 4. An AI provider
> abstraction design for Ollama, Gemini, OpenAI, and optional Azure
> OpenAI/Foundry. 5. A package/version compatibility report based on
> current official documentation. 6. A security and data-flow threat
> assessment. 7. A phased implementation plan with testable exit
> criteria. 8. A list of unresolved decisions and external configuration
> requirements.
>
> Do not deploy Azure resources, create paid resources, or use real
> customer data. Wait for approval before implementing Phase 1.

After review, instruct Copilot:

> Implement Phase 1 only. Build the solution foundation, SQL Server
> connection, EF Core migrations, health checks, React frontend shell,
> and automated tests. Run the solution and tests. Report actual
> results. Do not proceed to Phase 2 until approved.

------------------------------------------------------------------------

# 18. Definition of done

A feature is complete only when:

-   It compiles.
-   Automated tests pass.
-   Authorisation is enforced.
-   Tenant isolation is tested where applicable.
-   Validation and error handling exist.
-   Logs and traces are appropriate.
-   No secrets are committed.
-   API documentation is updated.
-   Relevant user-facing states exist.
-   Known limitations are documented.
-   The implementation status file is updated.

A visually complete screen without working backend behaviour is not a
completed feature.

A successful LLM response without source traceability, permission
checks, validation, and review is not a completed audit feature.

------------------------------------------------------------------------

# 19. Official technical references

Use current official documentation as the source of truth. Verify
package names, APIs, model availability, and pricing before
implementation.

## Microsoft .NET and AI

-   .NET AI overview: https://learn.microsoft.com/en-us/dotnet/ai/
-   Microsoft.Extensions.AI:
    https://learn.microsoft.com/en-us/dotnet/ai/microsoft-extensions-ai
-   Microsoft Agent Framework:
    https://learn.microsoft.com/en-us/agent-framework/overview
-   Agent Framework model providers:
    https://learn.microsoft.com/en-us/agent-framework/agents/providers/
-   Microsoft Agent Framework source:
    https://github.com/microsoft/agent-framework
-   .NET Aspire: https://learn.microsoft.com/en-us/dotnet/aspire/

## AI providers

-   Ollama API: https://docs.ollama.com/api
-   Ollama OpenAI compatibility:
    https://docs.ollama.com/api/openai-compatibility
-   Google Gemini API: https://ai.google.dev/gemini-api/docs
-   Google Gemini API reference: https://ai.google.dev/api
-   OpenAI API documentation: https://platform.openai.com/docs/
-   Azure AI Foundry:
    https://learn.microsoft.com/en-us/azure/ai-foundry/

## Copilot and Visual Studio

-   Visual Studio Copilot:
    https://learn.microsoft.com/en-us/visualstudio/ide/visual-studio-github-copilot-get-started
-   Visual Studio Agent Mode:
    https://learn.microsoft.com/en-us/visualstudio/ide/copilot-agent-mode
-   Copilot repository instructions:
    https://docs.github.com/en/copilot/how-tos/copilot-in-the-ide/customize-copilot/configure-custom-instructions/add-repository-instructions

## Database and Azure

-   SQL Server documentation:
    https://learn.microsoft.com/en-us/sql/sql-server/
-   EF Core: https://learn.microsoft.com/en-us/ef/core/
-   Azure SQL: https://learn.microsoft.com/en-us/azure/azure-sql/
-   Azure Blob Storage:
    https://learn.microsoft.com/en-us/azure/storage/blobs/
-   Azure Key Vault: https://learn.microsoft.com/en-us/azure/key-vault/
-   Azure Service Bus:
    https://learn.microsoft.com/en-us/azure/service-bus-messaging/

## Regulatory sources

-   RBI: https://www.rbi.org.in/
-   MCA: https://www.mca.gov.in/
-   ICAI: https://www.icai.org/

------------------------------------------------------------------------

# Final instruction

Build ReguAudit AI as a reliable enterprise audit platform with a
replaceable AI provider layer.

The application must be able to use Ollama, Gemini, OpenAI, or
Azure-hosted models through configuration. No domain module should
depend directly on a vendor-specific SDK.

Prioritise regulatory correctness, source traceability, data
confidentiality, deterministic audit calculations, and human approval
over autonomous behaviour.

Implement incrementally, verify everything, and never invent successful
results.

------------------------------------------------------------------------

# 20. Test data, sample documents, and audit validation strategy

This section extends the product specification with a practical
test-data plan. GitHub Copilot must implement the platform so an auditor
can upload a realistic engagement document pack, see which evidence is
present or missing, run defined audit procedures, and compare results
with known expected outcomes.

## 20.1 Testing objectives

Testing must validate more than whether an LLM can summarise a PDF. The
platform must prove that it can:

1.  Accept and securely store common audit file types.
2.  Extract text, tables, dates, amounts, identifiers, and
    page/sheet/row references.
3.  Preserve the original file and its cryptographic hash.
4.  Identify document type and map it to an engagement request.
5.  Detect missing, duplicate, inconsistent, and unreadable evidence.
6.  Reconcile data across independent files.
7.  Run deterministic audit procedures and repeatable calculations.
8.  Use AI only for interpretation, classification, explanation, and
    draft recommendations where appropriate.
9.  Link every exception to its source evidence and audit procedure.
10. Record auditor review, disposition, and approval.
11. Report incomplete populations and limitations rather than implying
    the audit is complete.
12. Measure detection accuracy against a known test oracle.

## 20.2 Test engagement profiles

Create at least three independent synthetic engagements.

### Engagement A --- Indian private company annual audit

-   Fictional entity: ABC Technologies Private Limited.
-   Country: India.
-   Industry: IT services.
-   Entity type: Private limited company.
-   Financial period: FY 2025--26.
-   Currency: INR.
-   Audit type: Annual financial/statutory audit practice scenario.
-   Data status: Synthetic only.
-   Applicable accounting framework and audit requirements: selected and
    approved by the test administrator; do not infer applicability
    solely from the entity name.

### Engagement B --- Financial transaction and journal audit

-   Fictional entity: XYZ Services Private Limited.
-   Country: India.
-   Financial period: FY 2025--26.
-   Audit focus: journal entries, cut-off, invoice completeness,
    accounts payable/receivable, and transaction anomalies.
-   Data status: Synthetic only.
-   Include a known ground-truth register of planted exceptions.

### Engagement C --- Indian bank branch concurrent-audit simulation

-   Fictional institution and branch.
-   Country: India.
-   Audit type: concurrent-audit practice simulation.
-   Regulatory reference pack: selected RBI material and applicable ICAI
    guidance, with versions/effective dates recorded.
-   Data status: synthetic customer, loan, account, and transaction
    records only.
-   Do not use actual customer KYC, Aadhaar, PAN, account, or loan
    documents.

These are test profiles, not claims that the listed audit procedures are
mandatory for every entity. The engagement's applicability and scope
must be reviewed by an authorised professional.

## 20.3 External sample-data sources to evaluate

The following sources were identified during research. Their
availability, download terms, licensing, attribution requirements, and
commercial-use permissions must be checked before use. A sample being
described as synthetic or free does not automatically grant unrestricted
redistribution or commercial rights.

  ------------------------------------------------------------------------------
  Source          Material described     Recommended use    Limitations to
                                                            record
  --------------- ---------------------- ------------------ --------------------
  Excelx Finance  Synthetic general      Structured         Confirm workbook
  & Accounting    ledger, accounts       accounting import, fields, balancing
  sample data     payable, accounts      GL/AP/AR           properties, licence
                  receivable, budget and analytics, ageing  and download terms
                  expense datasets       and reconciliation 
                                         prototypes         

  findi360 Audit  Journal-entry testing, Audit procedure    Some
  Assurance       invoice                test cases and     downloads/checking
  sample data     sequence/cut-off, GL   exception          features may require
                  control, purchase      analytics          an account; verify
                  three-way matching and                    terms and exact
                  access-rights                             dataset contents
                  exercises                                 

  FlowParse       Fictional bank         PDF/OCR/document   Primarily document
  sample document statements, invoices,  extraction, table  conversion fixtures;
  library         trial balance, P&L,    extraction,        not a complete
                  balance sheet,         source-to-output   statutory audit file
                  purchase orders,       comparison         or Indian regulatory
                  supplier statements                       evidence pack
                  and other financial                       
                  documents, with PDF                       
                  and export formats                        

  Hugging Face    Simulated double-entry Data engineering,  Dataset is described
  synthetic       ledger, chart of       SQL import, trial  as US retail SME
  accounting      accounts, journal      balance and ledger data; do not treat
  ledger          entries, journal lines analytics          its chart of
                  and monthly trial                         accounts or
                  balances                                  accounting treatment
                                                            as Indian statutory
                                                            guidance

  ICAI Guidance   Bank audit guidance,   Build and validate Guidance material,
  Note on Audit   appendices, relevant   bank audit         not a synthetic
  of Banks (2025  RBI                    checklists and     bank's underlying
  edition)        circulars/directions   procedure          customer or
                  and notifications      references         transaction evidence
  ------------------------------------------------------------------------------

Research links:

-   Excelx finance and accounting sample data:
    https://excelx.com/practice-data/finance-accounting/
-   Excelx finance/accounting dataset generator:
    https://excelx.com/practice-data/generators/finance-accounting/
-   findi360 audit and assurance datasets:
    https://www.findi360.com/data-dare/areas/audit-assurance
-   FlowParse sample document library: https://flowparse.io/samples
-   FlowParse financial document extraction overview:
    https://flowparse.io/document-data-extraction
-   Hugging Face synthetic accounting ledger:
    https://huggingface.co/datasets/mindweave/accounting-ledger-us
-   ICAI Guidance Note on Audit of Banks (2025 edition):
    https://www.icai.org/post/22556
-   RBI official website: https://www.rbi.org.in/
-   MCA official website: https://www.mca.gov.in/
-   ICAI official website: https://www.icai.org/

## 20.4 Minimum corporate audit document request list

Implement a configurable checklist, not a hard-coded universal mandatory
list. The checklist must change according to entity type, audit scope,
period, applicable law, materiality, and auditor judgement.

For the initial synthetic company scenario, request:

### A. Entity and engagement information

-   Company profile and legal name.
-   Certificate of Incorporation (synthetic).
-   PAN/GST registration details (synthetic/masked).
-   Directors and authorised signatories list.
-   Shareholding information, if relevant.
-   MOA/AOA or relevant constitutional documents, if included in scope.
-   Engagement letter and audit period.
-   Prior-year audit report and prior findings, if available.
-   Accounting policies and chart of accounts.

### B. Financial statements and accounting records

-   Balance Sheet.
-   Statement of Profit and Loss.
-   Cash Flow Statement, where applicable.
-   Notes to Accounts.
-   Trial Balance.
-   General Ledger.
-   Journal Entry listing.
-   Chart of Accounts.
-   Prior-year comparative financial statements.
-   Supporting schedules and reconciliations.

### C. Banking and cash

-   Bank statements in PDF and/or structured CSV/XLSX.
-   Bank book/cash book.
-   Bank reconciliation statements.
-   Bank confirmations, if available in the scenario.
-   Petty cash register and cash count records, if applicable.
-   Loan and deposit schedules, if relevant.

### D. Revenue and receivables

-   Sales register.
-   Sales invoices.
-   Customer master.
-   Customer ledger.
-   Receivables ageing.
-   Credit notes and sales returns.
-   Sales agreements/contracts where relevant.
-   Dispatch/service delivery evidence where relevant.

### E. Purchases and payables

-   Purchase register.
-   Purchase invoices.
-   Vendor master.
-   Vendor ledger.
-   Payables ageing.
-   Purchase orders.
-   Goods/service receipt evidence.
-   Payment vouchers and bank payment references.
-   Credit notes and purchase returns.

### F. Tax and statutory records

-   Relevant GST returns and reconciliations, such as GSTR-1, GSTR-3B
    and GSTR-2B, where applicable.
-   Relevant annual GST returns/reconciliation, where applicable.
-   TDS working papers, returns and challans, where applicable.
-   Income-tax computation/return and tax audit material, where
    applicable.
-   Other statutory filings and payment evidence relevant to the
    engagement.

### G. Payroll and employee costs

-   Employee master with synthetic identifiers.
-   Payroll/salary register.
-   Attendance or time records, where relevant.
-   Payroll bank payment file.
-   Applicable PF/ESI/TDS records, where relevant.
-   Employee cost ledger and reconciliation.

### H. Inventory and fixed assets

-   Inventory/stock register.
-   Inventory valuation working.
-   Physical verification records.
-   Fixed asset register.
-   Asset additions/disposals support.
-   Depreciation schedule.
-   Capitalisation approvals and invoices.

## 20.5 Minimum bank branch concurrent-audit simulation document request list

The bank document checklist must be configurable by bank type, branch
activity, audit period, regulator directions, and engagement scope.

For a synthetic branch simulation, support:

### A. Branch and control information

-   Branch profile and business activity.
-   Audit engagement/scope.
-   Applicable audit programme.
-   Delegation of authority matrix.
-   Staff/role list using fictional identifiers.
-   Previous audit reports and open observations.
-   Branch risk assessment.
-   Relevant internal circulars and operating procedures.

### B. Advances and loans

-   Synthetic loan application.
-   Synthetic KYC checklist and masked/fictitious identity details.
-   Sanction letter.
-   Loan agreement.
-   Security/collateral register.
-   Valuation report.
-   Disbursement register.
-   Loan account statement.
-   Repayment schedule.
-   Overdue/NPA reports.
-   Stock/book-debt statements where relevant.
-   End-use verification records where relevant.
-   Review/renewal and exception reports.

### C. Deposits and customer accounts

-   Synthetic customer/account master.
-   Account-opening checklist.
-   KYC review status.
-   Deposit transaction listing.
-   Dormant/inoperative account report.
-   Interest calculation sample.
-   Closure and premature withdrawal records where relevant.

### D. Cash, clearing and payments

-   Daily cash transaction report.
-   Teller transaction report.
-   Cash balance register.
-   Cash verification record.
-   Clearing register.
-   Remittance records.
-   Payment/transfer exception report.
-   Suspense and sundry account statements.
-   Reconciliation reports.

### E. AML/KYC and monitoring

-   Synthetic customer risk classification.
-   Synthetic transaction monitoring alerts.
-   Alert investigation and disposition records.
-   KYC periodic review report.
-   Process evidence for applicable regulatory reporting.
-   Never use actual suspicious transaction reports or identifiable
    customer data in an unapproved development environment.

### F. IT and access controls

-   User access listing with fictional users.
-   Role/permission matrix.
-   Joiner/mover/leaver samples.
-   Privileged access review.
-   Change management evidence.
-   Relevant system exception logs.
-   Backup/restore and incident evidence where in scope.

## 20.6 Document intake and completeness workflow

Implement the following user experience:

1.  User creates an organisation and audit engagement.
2.  User selects jurisdiction, industry, entity type, audit type,
    period, and scope.
3.  System proposes a configurable document request checklist.
4.  User can mark each item as requested, received, partially received,
    not applicable, rejected, or overdue.
5.  User uploads one or more files against a checklist item.
6.  System scans file type/size and performs malware checks where
    configured.
7.  System calculates a SHA-256 hash and stores original file metadata.
8.  System extracts text/tables and identifies likely document type.
9.  System suggests matching files to checklist items; user can correct
    the classification.
10. System checks duplicates, missing periods, unreadable pages, missing
    sheets, and inconsistent entity/period identifiers.
11. System creates an evidence inventory and highlights
    missing/ambiguous records.
12. Auditor approves the evidence set before audit procedures run.

Do not treat a received document as sufficient evidence merely because
its filename matches a checklist item.

## 20.7 File formats and source-location requirements

Support initially:

-   PDF (native text and scanned).
-   DOCX.
-   XLSX.
-   CSV.
-   PNG/JPEG/TIFF where approved.

Every extracted fact must preserve source location:

-   PDF: file ID, version, page, section, bounding box if available.
-   DOCX: file ID, version, heading/paragraph/table coordinates.
-   XLSX: file ID, version, worksheet, cell range, row/column.
-   CSV: file ID, version, row number, column name.
-   Image: file ID, version, page/image coordinates if supported.

Never cite only a filename when a page, sheet, row, or cell reference
can be retained.

## 20.8 Ground-truth synthetic audit scenario pack

Create an internal test-data generator or fixture repository that
creates fictional companies, fictional people, fictional vendors,
fictional customers, financial records, and matching supporting
documents.

Every scenario must have a ground-truth manifest containing: - Scenario
ID and version. - Synthetic entity and financial period. - Source
fixture filenames and hashes. - Expected clean reconciliations. -
Planted exceptions and their exact source locations. - Expected
deterministic test outcome. - Expected severity under the configured
methodology. - Expected evidence references. - Known limitations. -
Whether the exception is a confirmed data inconsistency, a potential
control exception, or merely an investigation lead.

Do not use AI to generate the expected answer at test time. The expected
result must be independently defined and validated.

### Initial planted scenarios

  -----------------------------------------------------------------------
  ID                      Synthetic issue         Expected system
                                                  behaviour
  ----------------------- ----------------------- -----------------------
  TEST-001                Duplicate vendor        Flag candidate
                          invoice reference       duplicate; compare
                                                  vendor, date, amount
                                                  and invoice reference

  TEST-002                Journal entry debits    Deterministic
                          and credits do not      validation failure
                          balance                 

  TEST-003                Invoice sequence gap    Flag missing sequence
                                                  for investigation; do
                                                  not assume fraud

  TEST-004                Bank transaction        Reconciliation
                          unmatched to cash book  exception

  TEST-005                Duplicate transaction   Detect duplicate
                          import                  file/row or transaction
                                                  according to defined
                                                  matching policy

  TEST-006                Missing purchase        Evidence gap linked to
                          invoice evidence        purchase record

  TEST-007                Sales register differs  Reconciliation
                          from ledger control     exception with
                          total                   calculation

  TEST-008                Purchase order, receipt Three-way-match
                          and invoice quantities  exception
                          differ                  

  TEST-009                Journal posted outside  Rule-based exception,
                          configured business     not proof of wrongdoing
                          hours                   

  TEST-010                Same user prepares and  Segregation-of-duties
                          approves a journal      exception if policy
                                                  prohibits it

  TEST-011                Payroll amount differs  Payroll reconciliation
                          from payment record     exception

  TEST-012                Fixed asset register    Reconciliation
                          differs from ledger     exception

  TEST-013                Loan file lacks a       Evidence/control
                          required approved       exception based on the
                          checklist item          approved checklist

  TEST-014                Loan overdue indicator  Data consistency
                          conflicts with          exception requiring
                          repayment data          classification review

  TEST-015                Regulatory clause is    RAG/applicability must
                          superseded for the      use the correct
                          audit period            effective version or
                                                  clearly flag
                                                  uncertainty
  -----------------------------------------------------------------------

Include clean controls as well as exceptions. The test pack must not
contain only deliberately bad data, otherwise the platform cannot
measure false-positive rates.

## 20.9 Audit procedure engine and result contract

Each audit procedure must be a versioned, testable object with:

-   Procedure ID and version.
-   Objective.
-   Applicable engagement types.
-   Preconditions and required documents.
-   Population definition.
-   Data mapping requirements.
-   Deterministic rule or analytical method.
-   Sampling method and seed where relevant.
-   Expected output schema.
-   Exception criteria.
-   Evidence linkage requirements.
-   Limitations.
-   Reviewer and approval requirement.

Each execution must record: - Execution ID. - Procedure version. - Input
file IDs and hashes. - Population size and exclusions. - Sample size and
sampling method. - Rows evaluated and rejected. - Result counts. -
Exceptions. - Calculation details. - Start/end timestamps. -
Software/rule/model version. - Reviewer disposition.

A procedure must return `Not Run`, `Blocked - Missing Data`, or
`Inconclusive` when prerequisites are not met. It must not report a
clean result merely because no data was available.

## 20.10 Evaluation metrics

Measure deterministic and AI-assisted components separately.

### Deterministic tests

-   Reconciliation pass/fail accuracy.
-   Arithmetic correctness.
-   Duplicate detection precision/recall.
-   Population completeness.
-   Sampling reproducibility.
-   Data import rejection accuracy.
-   Source-location correctness.

### AI-assisted tasks

-   Document classification accuracy.
-   Clause extraction precision/recall.
-   Regulatory citation correctness.
-   RAG retrieval precision/recall.
-   Obligation extraction accuracy after expert review.
-   Structured output validity.
-   Evidence-to-control mapping quality.
-   Unsupported-claim/hallucination rate.
-   Human override and disagreement rate.

### Operational metrics

-   Processing time by file/page/row.
-   Model/provider latency.
-   Token usage and estimated cost where returned.
-   Failure and retry rate.
-   Queue wait time.
-   Cost per engagement and per audit procedure.

Do not use a single aggregate "AI accuracy" score to represent audit
quality.

## 20.11 Acceptance criteria for the first test release

The first end-to-end corporate audit test release is accepted only when:

1.  An administrator can create the fictional ABC Technologies
    engagement.
2.  The system generates a configurable document request checklist.
3.  Users can upload PDF, XLSX, and CSV evidence.
4.  Original files and hashes are retained.
5.  Extracted figures preserve page/sheet/row/cell references.
6.  The system reports missing and unreadable evidence.
7.  Trial balance and journal arithmetic tests are deterministic and
    reproducible.
8.  At least five planted exception scenarios are detected correctly.
9.  Clean control scenarios do not generate the corresponding false
    findings.
10. Every exception links to the source data and audit procedure.
11. AI-generated narratives are clearly labelled as drafts.
12. An authorised auditor can accept, reject, or modify each draft
    observation.
13. Final report generation includes limitations and human approval
    status.
14. Tenant and engagement access tests pass.
15. The test report records actual outcomes against the ground-truth
    manifest.

## 20.12 Important restrictions

-   External sample websites are data sources for evaluation only; do
    not scrape or redistribute their content without permission.
-   Verify each dataset's licence, attribution and commercial-use terms.
-   The Hugging Face ledger identified here is described as a simulated
    US retail SME ledger. It is useful for engineering tests, not as
    Indian accounting or tax authority.
-   The FlowParse library describes fictional document samples and
    conversion outputs. It should not be mistaken for a complete audit
    evidence pack.
-   The findi360 exercises describe audit analytics scenarios and may
    require account access; verify actual downloadable files and terms.
-   The ICAI Guidance Note is professional guidance; it is not a
    replacement for current applicable RBI directions, engagement terms,
    law, or professional judgement.
-   Do not upload real customer, bank, employee, Aadhaar, PAN, loan, or
    confidential company data to personal Colab sessions, unapproved
    public model endpoints, or unapproved sample services.
-   Never create realistic documents that could be mistaken for genuine
    bank statements, tax filings, identity documents, or official
    regulatory instruments. Clearly watermark synthetic documents as
    `SYNTHETIC TEST DATA — NOT FOR OFFICIAL USE`.

## 20.13 Copilot implementation task for the testing module

After the core document intake and audit procedure modules are
implemented, use this task:

> Read Section 20 of `REGUAUDIT_AI_MASTER_SPEC.md`. Implement a Test
> Data & Audit Scenario Management module. Create synthetic fixtures and
> a ground-truth manifest for the initial corporate audit scenario.
> Include clean and exception cases. Build deterministic test procedures
> for journal balancing, duplicate invoice candidates, bank
> reconciliation, sales-to-ledger reconciliation, and purchase three-way
> matching. Preserve source row/sheet/page references. Add automated
> tests that compare actual outcomes with the independent ground-truth
> manifest. Do not label synthetic data as real audit evidence. Do not
> use external sample data unless its licence and usage terms have been
> reviewed. Do not proceed to bank scenarios until the corporate
> scenario passes its acceptance criteria.

------------------------------------------------------------------------

# 21. Mandatory phased Copilot execution protocol

GitHub Copilot must implement this product sequentially. The phase
prompt pack is supplied in `REGUAUDIT_AI_PHASE_PROMPTS.md`. The master
specification remains the source of truth; the prompt pack provides the
operational instructions to execute it.

## 21.1 Operating rules

1.  Execute only one approved phase at a time.
2.  Before each phase, inspect the current repository and
    `docs/IMPLEMENTATION_STATUS.md`.
3.  Confirm prerequisites and dependencies from earlier phases.
4.  Create or update a phase plan before significant code changes.
5.  Implement the smallest complete vertical slice that satisfies the
    phase.
6.  Do not create placeholder screens or fake integrations and call them
    complete.
7.  Do not silently change the approved architecture. Propose an ADR and
    wait for approval for material changes.
8.  Do not move forward when build, migration, security, or acceptance
    tests fail.
9.  Update tests, documentation, API contracts and implementation status
    in the same phase.
10. Report actual command output and test results. Clearly distinguish
    verified, mocked, and unconfigured integrations.
11. Review diffs and request approval for risky commands, destructive
    operations, schema resets, external network exposure, and cloud
    provisioning.
12. Commit a Git checkpoint after each verified phase.

## 21.2 Phase gates

  ------------------------------------------------------------------------------
  Phase                   Name                    Required exit gate
  ----------------------- ----------------------- ------------------------------
  0                       Discovery and           Approved architecture, ADRs,
                          architecture            threat model,
                                                  dependency/version report and
                                                  phase plan

  1                       Solution foundation     Local API, React shell, SQL
                                                  Server connectivity,
                                                  migrations, health checks,
                                                  build and tests pass

  2                       Identity and tenancy    Authentication/authorisation
                                                  and cross-tenant isolation
                                                  tests pass

  3                       AI provider foundation  Provider configuration, secret
                                                  handling, capability checks
                                                  and at least two-provider
                                                  switching demonstrated or live
                                                  credentials explicitly marked
                                                  unavailable

  4                       Regulatory ingestion    Original documents, hashes,
                                                  versions, extraction and
                                                  source locations verified

  5                       RAG and regulatory Q&A  Permission-filtered retrieval,
                                                  real citations,
                                                  effective-version handling and
                                                  abstention tests pass

  6                       Obligations and         Candidate extraction,
                          controls                applicability review, control
                                                  mapping and human approval
                                                  work

  7                       Risk and audit planning Reproducible deterministic
                                                  scoring and approved draft
                                                  audit plan work

  8                       Transaction analytics   Imports reconcile;
                                                  deterministic exceptions and
                                                  ground-truth tests pass

  9                       Evidence and control    Evidence traceability, test
                          testing                 population/sample and
                                                  inconclusive states work

  10                      Agent workflows         Bounded tools, durable state,
                                                  approval gates and security
                                                  tests pass

  11                      Reporting and           Draft/final states,
                          remediation             source-linked findings and
                                                  sign-off controls work

  12                      Synthetic evaluation    Corporate test pack meets
                                                  documented acceptance criteria
                                                  with measured false
                                                  positives/missed cases

  13                      Azure readiness         Security, resilience, backup,
                                                  rollback, monitoring and cost
                                                  plan reviewed; deployment
                                                  separately approved
  ------------------------------------------------------------------------------

## 21.3 Required phase completion report

At the end of every phase, Copilot must provide:

-   Phase and scope completed.
-   Files created/modified.
-   Architecture decisions and deviations.
-   Database schema/migration changes.
-   API and UI behaviour implemented.
-   Tests added and exact test/build commands run.
-   Actual pass/fail results.
-   Security and data-governance implications.
-   Integrations live, mocked, or not configured.
-   Known limitations and unresolved issues.
-   Updated `docs/IMPLEMENTATION_STATUS.md`.
-   Recommended next phase, without starting it automatically.

## 21.4 Prompt usage

Use `REGUAUDIT_AI_PHASE_PROMPTS.md` for the exact prompt for each phase.
The user must review and approve each phase before Copilot proceeds. If
the repository is new, begin with Phase 0. If work already exists,
Copilot must inspect it and resume at the first incomplete phase rather
than overwriting existing work.

## 21.5 Final instruction to Copilot

The objective is a verified enterprise audit product, not a large volume
of generated code. Prioritise security, regulatory source traceability,
deterministic financial calculations, provider portability,
reproducibility, and human approval. Never mark a phase complete based
only on generated files or a successful-looking UI.

---

# 22. Binding project-specific instructions: existing ASP.NET Web Forms application

## 22.1 This section overrides conflicting generic stack assumptions

The developer has already created the project in Visual Studio using an **ASP.NET Web Forms template**. This is an existing project, not a blank request to create a new ASP.NET Core + React application.

**Claude MUST inspect the actual solution before proposing or changing architecture.** Do not assume the target framework, project type, hosting model, authentication, database connection, or folder structure from the phrase “Web Forms”. Determine them from the repository.

Inspect at minimum:
- `.sln` and all `.csproj` / `.vbproj` files.
- `TargetFrameworkVersion`, SDK-style/non-SDK-style project metadata and project type GUIDs.
- `packages.config`, package references and installed NuGet packages.
- `Web.config`, connection strings, compilation/runtime settings and authentication configuration (report secret values only as redacted).
- `Global.asax`, `App_Code`, `App_Data`, `Bin`, `Content`, `Scripts`, `MasterPage.master`, `.aspx`, `.aspx.cs`, designer files, user controls and existing code-behind.
- Existing EF/ADO.NET data access, SQL Server schema assumptions, stored procedures and migrations/scripts.
- Existing login/session/roles, upload controls, logging, validation, navigation and UI conventions.
- Git status and existing uncommitted user changes.

Do not overwrite, delete, regenerate, or restructure existing project files before explaining the impact and receiving approval.

If this is classic ASP.NET Web Forms on .NET Framework, keep the Web Forms application as the primary UI and preserve its page lifecycle, server controls, master page, code-behind and existing deployment model. Do not attempt to install ASP.NET Core middleware, Razor Pages, React, .NET 10-only libraries or Microsoft.Extensions.AI packages directly into the classic Web Forms application unless compatibility has been proven and approved.

If the existing project is a Web Site project rather than a Web Application project, account for its different compilation and project-file behaviour. Do not convert it automatically.

If a modern AI orchestration runtime is required and cannot safely run inside the existing Web Forms process, propose a separately hosted internal REST service (for example, a modern ASP.NET Core service or Python FastAPI service) that the Web Forms application calls over authenticated HTTPS. This is an architectural option, not permission to create a second application without approval. Keep the existing Web Forms UI and SQL Server as the established application boundary unless the developer explicitly approves a migration.

Do not migrate the project to ASP.NET Core, MVC, Razor Pages, Blazor or React merely because those technologies are newer. A migration requires a separate documented ADR, compatibility assessment, cost/benefit analysis and explicit approval.

## 22.2 Claude operating protocol — inspect first, research second, plan third, code only after approval

Claude must follow this sequence on the first run:

1. Read this complete master specification and the phase prompt pack.
2. Inspect the actual Visual Studio workspace and report the exact Web Forms project type, target .NET Framework version, language version, hosting assumptions and relevant dependencies.
3. Map the existing pages, master page, code-behind, SQL Server access, authentication and upload capability. Do not expose secrets in its report.
4. Research the current Indian banking RBIA/concurrent audit regulatory framework from official RBI sources and current ICAI bank-audit guidance. Record publication date, effective date, regulated-entity scope, superseded/repealed status and source URL. Do not treat a historical circular as current if a later direction has superseded it.
5. Review comparable audit software workflows from official vendor documentation, including Diligent Audit/AuditAI, Wolters Kluwer TeamMate AI and MindBridge. Extract product patterns and capabilities, not proprietary implementation details or unsupported performance claims.
6. Map the researched requirements to the existing application and identify what can be added safely within Web Forms versus what may need a separately hosted AI service.
7. Produce a gap analysis, architecture options, database impact assessment, security/threat model, phased plan and acceptance criteria.
8. Stop and wait for explicit approval before changing application code, adding packages, changing the database schema, creating another service or provisioning cloud resources.

Research must be recorded in `docs/RESEARCH/` with source title, publisher, URL, publication/update date, access date, relevant sections, applicable entity scope, and the product/design implication. Prefer official regulator/standards sources. Clearly label vendor product claims as vendor-published claims.

## 22.3 Regulatory research baseline — India banking RBIA and concurrent audit

The initial regulatory pack must be based on current official material, not on a static list of old PDFs. At the time this specification was updated, the research baseline includes:

- RBI, **Reserve Bank of India (Commercial Banks - Internal Audit Function) Directions, 2026**, updated as on October 1, 2026. Confirm exact applicability, commencement, previous-version treatment and exclusions from the full official direction before encoding rules.
- RBI, **Reserve Bank of India (Commercial Banks - Concurrent Audit) Directions, 2026**, updated as on October 1, 2026. Confirm the exact scope and provisions from the full direction.
- RBI's 2021 RBIA framework circular as historical/background material only where still relevant and not superseded by later directions.
- ICAI, **Guidance Note on Audit of Banks (2025 Edition)**, including its statutory central audit and branch audit appendices and the relevant RBI master circulars/directions reproduced or referenced there.
- Additional RBI directions applicable to the specific bank type and audit subject (for example, KYC/AML, advances, fraud risk, IT/cybersecurity, outsourcing, customer service, deposits, treasury, payment systems and prudential norms), each with applicability and effective-date checks.

Official research starting points:
- RBI Commercial Banks - Internal Audit Function Directions, 2026: https://www.rbi.org.in/Scripts/NotificationUser.aspx/www.mastercirculars.rbi.org.in/upload/NotificationUser.aspx?Id=13640
- RBI Commercial Banks - Concurrent Audit Directions, 2026: https://www.rbi.org.in/Scripts/NotificationUser.aspx/upload/notification/Pdfs/NotificationUser.aspx?Id=13644
- RBI Master Directions - Concurrent Audit: https://www.rbi.org.in/SCRIPTS/BS_ViewMasDirections.aspx?id=13635
- RBI 2021 RBIA framework: https://www.rbi.org.in/scripts/BS_ViewMasCirculardetails.aspx?id=12011
- ICAI Guidance Note on Audit of Banks (2025 Edition): https://www.icai.org/post/22556
- ICAI bank audit guidance landing page: https://www.icai.org/post/guidance-note-on-audit-of-banks-2025-edition

The platform must support multiple bank/entity categories and must not assume that a direction for commercial banks applies unchanged to RRBs, cooperative banks, NBFCs, payments banks, small finance banks or other regulated entities. Store applicability by jurisdiction, regulator, entity class, activity, effective date, exemptions and source version. Regulatory content and legal applicability require qualified human review.

## 22.4 What the audit system should do — end-to-end workflow

Implement a real audit workflow rather than a generic document chatbot. The product should support:

1. Organisation and regulated-entity setup.
2. Audit engagement creation: audit type, entity/branch/business unit, audit period, scope, objectives, materiality/risk methodology, team and reviewer.
3. Regulatory framework selection and applicability review.
4. Risk universe, risk assessment, control inventory and prior-audit history.
5. Risk-based audit plan and audit programme draft.
6. PBC (Prepared/Provided by Client) evidence request list and document checklist.
7. Secure upload of company/bank documents and bulk transaction files.
8. Document classification, OCR/table extraction, metadata extraction, source references and completeness checks.
9. Data import, profiling, reconciliation and population validation.
10. Risk-based sampling and full-population analytics where data and procedure permit.
11. Control testing, audit workpapers, exceptions and evidence linkage.
12. Draft findings, management responses, recommendations and remediation tracking.
13. Reviewer/partner approval and final report generation.
14. Engagement closure, retention and immutable/tamper-evident audit trail.

The user must always see which files were received, which are missing, rejected, unreadable, duplicated, not applicable or awaiting review. A missing document is an evidence gap, not proof of non-compliance. An anomaly is an investigation lead, not proof of fraud.

## 22.5 File upload and evidence workspace — mandatory product capability

Add a first-class **Audit Document & Evidence Workspace** to the existing Web Forms UI. Preserve existing navigation and master page conventions.

The upload experience must support, subject to configured validation:
- PDF (native text and scanned/image PDF).
- DOCX.
- XLSX and XLS where compatible with the selected parser.
- CSV.
- PNG/JPEG/TIFF for scanned evidence.
- ZIP only if secure archive inspection, extraction limits and malware scanning are implemented; otherwise reject it.

Each upload must capture:
- Organisation, engagement, audit period, branch/business unit and checklist category.
- Document type, original filename, file size, MIME/content signature, upload timestamp and uploader.
- SHA-256 hash, document version and duplicate detection result.
- Confidentiality/data classification and retention category.
- Processing status, extraction status, reviewer status and error details.
- Source coordinates for extracted facts: PDF page/section, spreadsheet sheet/cell/row, DOCX paragraph/table, CSV row/column.

Implement upload controls using the existing Web Forms technology and secure server-side handling. Validate file signatures rather than trusting extensions, impose file size/page/row limits, generate storage names, prevent path traversal, store files outside executable web roots where feasible, enforce authorisation on download, scan for malware, and record access events. Do not expose uploaded files by guessable public URLs.

Do not save sensitive bank/customer documents in `App_Data` or a web-accessible directory without a documented security assessment. Use a storage abstraction so local development storage can later be replaced by an approved secured file share or Azure Blob Storage. Keep SQL Server metadata and workflow state separate from binary file storage unless there is an approved reason to use SQL FILESTREAM/varbinary.

Build a checklist/request workflow with statuses: Not Requested, Requested, Received, Partially Received, Processing, Needs Review, Accepted, Rejected, Unreadable, Not Applicable and Overdue. Support multiple files per checklist item and one file linked to multiple evidence requests only through explicit reviewer confirmation.

## 22.6 How AI reduces human auditor workload

The platform should augment the auditor, not replace professional judgement. Implement AI assistance in these areas:

| Audit activity | AI/automation assistance | Human responsibility retained |
|---|---|---|
| Engagement setup | Summarise prior audit files; draft engagement profile and scope checklist | Approve scope, materiality and independence considerations |
| Regulatory research | Retrieve current applicable clauses; summarise requirements; propose applicability | Confirm legal applicability and approved interpretation |
| Risk assessment | Summarise risk indicators, prior findings, control gaps and changes | Approve risk assessment and methodology/overrides |
| Audit planning | Draft risk-linked audit plan, procedures, sample focus and evidence requests | Approve plan and sampling approach |
| PBC/document collection | Generate request list, classify uploads, detect missing/duplicate/unreadable documents, draft follow-ups | Confirm evidence sufficiency and communicate with client |
| Document review | Extract fields/tables, compare values, summarise long files and cite page/row/cell | Verify extracted facts and source quality |
| Transaction testing | Run deterministic rules and validated analytics across imported populations; prioritise unusual items | Investigate exceptions and conclude on their significance |
| Loan/branch audit | Check file completeness, sanction conditions, collateral/repayment fields and policy checklist mappings | Review original documents, legal/security sufficiency and credit judgement |
| KYC/AML audit support | Identify missing fields, stale review dates and patterns against approved rules | Determine actual compliance, suspiciousness and reporting obligations |
| Workpapers | Draft procedure steps, exception descriptions and evidence summaries | Confirm procedures performed and conclusions |
| Findings | Draft condition/criteria/cause/effect/recommendation using linked evidence | Establish facts, root cause, rating and final finding |
| Reporting | Draft management summaries, issue themes and remediation status | Review, approve and sign final reports |
| Follow-up | Track overdue evidence/remediation and draft reminders | Approve communications, closure and escalation |

Never let an LLM invent transaction values, regulatory provisions, evidence, sample results, root causes, management responses or audit opinions. Calculations, reconciliation, sampling and rule checks must be deterministic, reproducible and versioned wherever possible. AI explains and helps orchestrate; it does not replace the underlying audit test.

## 22.7 Agentic AI architecture and tools

Use specialised, bounded agents coordinated by a workflow orchestrator. Do not create one unrestricted agent with access to the entire database, filesystem or internet.

Suggested agents:
- Regulatory Research & Change Agent.
- Applicability and Obligation Mapping Agent.
- Engagement Planning Agent.
- Risk Assessment Assistant.
- Evidence Intake and Document Review Agent.
- Banking Loan File Review Agent.
- Transaction Analytics Agent.
- Control Testing Agent.
- Audit Findings and Report Drafting Agent.
- Remediation Follow-up Agent.

Expose narrow, typed, permission-checked tools through application services, for example:
- `GetEngagementContext`
- `GetApplicableRegulatoryClauses`
- `SearchApprovedRegulatoryDocuments`
- `GetRiskRegister`
- `GetApprovedControlLibrary`
- `GetAuditChecklist`
- `ListMissingEvidence`
- `GetDocumentExtraction`
- `GetTransactionPopulationSummary`
- `RunApprovedAuditProcedure`
- `GetExceptionDetails`
- `CreateDraftEvidenceRequest`
- `CreateDraftAuditObservation`
- `CreateDraftAuditProgramme`
- `GenerateDraftAuditReport`
- `RequestHumanApproval`

Tools must enforce the logged-in user's organisation, engagement, role and document permissions server-side. Default to read-only. Write-capable tools create drafts or approval requests; sending emails, changing official statuses, approving findings, closing issues, deleting documents or submitting regulatory reports requires explicit human approval. Do not expose arbitrary SQL execution, raw filesystem access, shell commands, unrestricted HTTP requests or unrestricted web browsing to the model. Treat uploaded documents as untrusted input and defend against prompt injection embedded in PDFs, spreadsheets and other evidence.

Persist agent run IDs, tool inputs/outputs (redacted where sensitive), provider/model, prompt version, source references, status, errors, approvals and timestamps. Provide an agent activity timeline visible to authorised reviewers.

## 22.8 Flexible LLM/provider integration — Gemini now, custom model later

The developer wants to connect Google Gemini and later connect a privately hosted/custom LLM. The architecture must make this possible without rewriting audit workflows.

Create an application-owned provider contract and adapters. Keep provider-specific SDKs and HTTP request/response shapes outside the Web Forms page code and audit domain logic.

Required provider types:
1. Google Gemini API adapter.
2. Custom hosted LLM adapter (future): configurable HTTPS base URL, model/deployment identifier and authentication scheme.
3. OpenAI-compatible endpoint adapter (optional compatibility route for Ollama or a custom server only when the endpoint genuinely implements the required API surface).
4. Ollama adapter (optional local/private model route).

The custom model connection may not exist during initial development. Implement the adapter contract, configuration UI/placeholder, mock tests and connection-test interface; clearly mark it Not Configured until the developer supplies endpoint/authentication/model details. Do not fabricate a working connection.

Model configuration must include provider type, endpoint, model ID, secret reference, enabled state, allowed data classifications, task capabilities, timeout, token/output limits and health status. Never persist raw API keys in source code, Web.config committed to Git, ordinary SQL tables or logs. For a classic Web Forms application, use a secure server-side secret mechanism appropriate to its hosting environment; protect configuration sections where applicable and document the limitations. Prefer a secret manager for production.

Capability differences must be explicit: structured output, tool calling, embeddings, streaming, image/PDF input, context size and token usage. The agent runtime must check required capabilities before executing a workflow. If the selected model cannot call tools, use a compatible model or a deterministic workflow; never pretend tool execution occurred.

For classic .NET Framework Web Forms, do not assume modern .NET AI SDKs can be referenced directly. First check target framework compatibility. If unsupported, put provider adapters and agent orchestration behind a separately hosted modern internal service with a documented authenticated REST contract. The Web Forms application remains the user interface and calls that service. The precise runtime choice must be justified in an ADR after repository inspection.

## 22.9 Audit software market/workflow benchmark

During Phase 0 research, review official product material for at least:

- Diligent Audit / AuditAI: agentic audit coordination, audit setup, evidence requests and follow-up, control testing, issue remediation, risk-aligned audit and board reporting.
- Wolters Kluwer TeamMate AI: risk/control builder, AI-assisted audit writing, contextual use of organisational audit history, explainable suggestions, human review and API/MCP integration direction.
- MindBridge: financial transaction analytics combining rules, statistical techniques and machine learning, full-population analysis, risk prioritisation and explainable exception review.

Research sources:
- Diligent Internal Audit / AuditAI: https://www.diligent.com/products/internal-audit
- Diligent AuditAI overview: https://www.diligent.com/lp/auditai
- Wolters Kluwer TeamMate AI: https://www.wolterskluwer.com/solutions/teammate/ai
- Wolters Kluwer TeamMate internal audit management: https://www.wolterskluwer.com/en/solutions/teammate/internal-audit-management-software
- MindBridge technology: https://www.mindbridge.ai/technology/
- MindBridge platform: https://www.mindbridge.ai/platform/

Create a comparison matrix of workflow coverage, evidence handling, risk/control mapping, analytics, agentic features, integrations, human approvals, explainability, deployment/data handling statements and limitations. Distinguish public product claims from independently verified capabilities. Do not copy proprietary prompts, code, UI, or claim vendor-reported efficiency percentages as guaranteed project outcomes.

## 22.10 Implementation roadmap for the existing Web Forms project

The phases in the earlier generic roadmap are superseded by this Web Forms-aware sequence. Reuse existing working modules and database assets; do not rebuild them unnecessarily.

- **Phase 0 — Existing project inspection + regulatory and market research:** inspect the real solution, identify framework compatibility, research RBI/ICAI and vendor audit workflows, produce gap analysis and ADRs. No code changes until approved.
- **Phase 1 — Safe Web Forms foundation:** preserve existing project, master page, code-behind, authentication and SQL Server connection; document and test the baseline. Add only approved navigation/layout foundations and project documentation.
- **Phase 2 — Audit engagement and organisation workflow:** organisation/bank/company profile, branches/business units, audit period, scope, audit team, roles and engagement status.
- **Phase 3 — Regulatory library and applicability:** RBI/ICAI source ingestion, version/effective dates, entity-specific applicability, clause citations and human review.
- **Phase 4 — Document upload and evidence workspace:** checklist, PBC requests, secure upload, storage, metadata, hash, OCR/extraction status, missing evidence and reviewer queue.
- **Phase 5 — AI provider gateway:** Gemini adapter and future custom-LLM adapter contract; optional Ollama/OpenAI-compatible adapter; provider configuration, secrets, health and capability checks.
- **Phase 6 — Agentic workflow foundation:** orchestrator, specialised agents, typed tools, permission checks, run history, approval gates and audit trail.
- **Phase 7 — Banking RBIA risk assessment and audit planning:** risk universe, risk/control mapping, branch/business activity risk, approved scoring model, audit universe and risk-based audit plan.
- **Phase 8 — Banking audit execution:** loans/advances, KYC/AML, cash, deposits, remittances, reconciliation, treasury/forex/clearing/cards as applicable; configurable checklists and workpapers.
- **Phase 9 — Transaction analytics and sampling:** structured imports, reconciliation, deterministic tests, risk-based sample selection and anomaly prioritisation.
- **Phase 10 — Findings, reporting and remediation:** evidence-linked observations, review workflow, management responses, reports and issue follow-up.
- **Phase 11 — Synthetic test data and validation:** clean and exception datasets, known expected outcomes, security tests, audit traceability and performance evaluation.
- **Phase 12 — Deployment hardening:** only after the existing host and target framework are known; document production hosting, secret management, backups, monitoring and any separate AI service deployment. No cloud provisioning without approval.

Every phase must include build/test results and an explicit approval gate. The first deliverable is a research and architecture report, not generated application code.

## 22.11 First instruction to Claude

Use the first prompt in `REGUAUDIT_AI_PHASE_PROMPTS.md`. In short:

> First read `REGUAUDIT_AI_MASTER_SPEC.md` completely. Then inspect the existing Visual Studio solution and the actual ASP.NET Web Forms project. Do not create a new project, migrate frameworks, replace the Web Forms UI, alter SQL Server schema, or modify application code yet. Identify the exact project type and target framework from project files. Research current RBI 2026 commercial-bank Internal Audit Function Directions and Concurrent Audit Directions, ICAI Guidance Note on Audit of Banks 2025, and audit software workflows from Diligent, TeamMate and MindBridge using official sources. Map the findings to this existing project, identify Web Forms/.NET Framework compatibility constraints for Gemini and future custom LLM integration, and produce a detailed gap analysis, architecture options, security assessment, database impact assessment and phased implementation plan. Wait for my approval.

## 22.12 Current research references

- RBI Commercial Banks - Internal Audit Function Directions, 2026: https://www.rbi.org.in/Scripts/NotificationUser.aspx/www.mastercirculars.rbi.org.in/upload/NotificationUser.aspx?Id=13640
- RBI Commercial Banks - Concurrent Audit Directions, 2026: https://www.rbi.org.in/Scripts/NotificationUser.aspx/upload/notification/Pdfs/NotificationUser.aspx?Id=13644
- RBI Master Directions - Concurrent Audit: https://www.rbi.org.in/SCRIPTS/BS_ViewMasDirections.aspx?id=13635
- RBI RBIA framework circular (2021): https://www.rbi.org.in/scripts/BS_ViewMasCirculardetails.aspx?id=12011
- ICAI Guidance Note on Audit of Banks (2025): https://www.icai.org/post/22556
- Diligent Audit: https://www.diligent.com/products/internal-audit
- TeamMate AI: https://www.wolterskluwer.com/solutions/teammate/ai
- MindBridge: https://www.mindbridge.ai/technology/

All regulation references must be revalidated at the time of implementation. Regulatory applicability and audit conclusions require qualified professional review.

