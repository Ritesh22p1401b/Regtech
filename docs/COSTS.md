# Costs

No prices are given here: licence and provider prices change and differ by agreement, region and the bank's existing contracts. This
lists what costs money so it can be priced by procurement. Nothing has been bought or provisioned.

## 1. On-premises (decision D10)

| Item | Driver | Notes |
|---|---|---|
| Windows Server licence | per core / per server | IIS and .NET Framework are included with Windows Server |
| SQL Server licence | edition and cores | Express is free but limited (database size cap, no backup compression, limited memory). Standard is the usual choice for production; check the bank's existing licences first |
| TLS certificate | per host name | Internal CA certificate if users are internal only |
| Storage | evidence volume grows with engagements; nothing is deleted (retention not designed) | Size for the evidence store plus backup copies off-site |
| Backup media / off-site copy | backup size × retention chosen by the bank | |
| Malware scanning | Microsoft Defender is included with Windows Server | Another scanner needs a new `IMalwareScanner` |
| Monitoring / log platform | the bank's existing stack | ReguAudit adds log files, the health endpoint and audit rows only |
| Operations time | patching, backups, restore tests, user administration | See `OPERATIONS_MONITORING.md` routine tasks |

## 2. AI providers (optional)

The platform runs without any AI provider (the Fake provider is offline and is for testing only). When a real provider is configured:

| Item | Driver | Where to see usage |
|---|---|---|
| Hosted model API (Gemini, OpenAI-compatible endpoints) | input + output tokens per call, model tier | `ai.ExecutionLogs` holds token counts per call, profile and engagement |
| Self-hosted model (Ollama / custom endpoint) | GPU server hardware, power, administration | same log |
| Data terms | free or consumer tiers may use prompts for training | Use only tiers the bank has approved for the data class the profile allows (`PHASE12_SECURITY_REVIEW.md`) |

Each profile's token estimate and timeout cap a single call; there is no monthly budget cap in the product.

## 3. Azure (future option, not costed)

If D10 is revisited: App Service plan, Azure SQL, Blob Storage, Key Vault, Defender for Storage, Application Insights/Log Analytics,
egress. Price with the Azure pricing calculator for the chosen region at that time.
