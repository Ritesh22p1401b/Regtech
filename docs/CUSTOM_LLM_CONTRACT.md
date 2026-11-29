# ReguAudit custom-model contract, version 1

Status: **draft contract, not yet connected.** This is what the `CustomHttps` adapter (`src/Regtech.AI/Providers`) sends and expects. Until a real endpoint and credential are configured, the connection shows **Not configured**. The adapter is covered by mock tests only.

A custom hosted model that already serves the OpenAI Chat Completions API (for example vLLM or TGI) can use the **OpenAI-compatible** adapter instead. In that case this contract is not needed.

## Transport and authentication

- HTTPS only. Plain HTTP is accepted only to `localhost`, for development.
- All paths are relative to the configured base URL. For example, with a base URL of `https://llm.bank.example/base`, the health check goes to `https://llm.bank.example/base/v1/health`.
- Authentication, one of the following. The credential is stored server-side, encrypted with DPAPI, or comes from the `REGUAUDIT_SECRET_<REF>` environment variable.
  - `Authorization: Bearer <token>`.
  - A named header, for example `X-Model-Key: <key>`. The header name is configurable.
- Unauthenticated access is allowed only to loopback.
- Redirects are not followed, so credentials are never re-sent to another host.
- Requests and responses are UTF-8 JSON (`Content-Type: application/json`).
- Error responses use a non-2xx status with `{"error": {"code": "<short_identifier>", "message": "..."}}`. The gateway records only the HTTP status and `code`, which must match `[A-Za-z0-9_.-]{1,40}`. It never records `message`, because it may echo prompt content.

## `GET v1/health`

```json
{ "status": "ok", "contractVersion": "1", "models": ["bank-llm-7b"] }
```

The connection is Healthy only if `contractVersion` is `"1"` and `status` is `"ok"`. The check must not consume model tokens.

## `POST v1/chat`

Request:

```json
{
  "contractVersion": "1",
  "model": "bank-llm-7b",
  "messages": [
    { "role": "system", "content": "..." },
    { "role": "user", "content": "..." }
  ],
  "maxOutputTokens": 1024,
  "temperature": 0,
  "responseFormat": { "type": "json", "schema": { } }
}
```

- `role` is `system`, `user` or `assistant`. Content is text only: no tools, images or files in v1.
- `responseFormat` is present only for structured output. `schema` is optional; it is a JSON Schema object when present. The gateway rejects a reply that is not valid JSON when structured output was requested.

Response:

```json
{
  "model": "bank-llm-7b",
  "content": "...",
  "finishReason": "stop",
  "usage": { "inputTokens": 120, "outputTokens": 45 }
}
```

- `finishReason` is `stop`, `length` or `content_filter`.
- `usage` is optional. When it is present, the counts are recorded in the execution log.

## `POST v1/embeddings` (optional)

Request:

```json
{ "contractVersion": "1", "model": "bank-embed-1", "inputs": ["text one", "text two"] }
```

Response:

```json
{ "model": "bank-embed-1", "embeddings": [[0.01, -0.2], [0.3, 0.04]], "usage": { "inputTokens": 6 } }
```

`embeddings` must contain one vector per input, in input order.

## What the gateway guarantees to the model service

- Each request has passed the gateway's checks before it is sent:
  - the profile is allowed to receive the request's data classification;
  - the capabilities it needs are enabled on the profile;
  - the input estimate is within the token limit.
- The gateway cancels the call at the profile timeout (5–600 seconds).
- Prompts and replies are not stored by ReguAudit. Only their SHA-256 hashes and character and token counts are kept.

## Still to agree with the model owner (decision D8)

- Exact endpoint, authentication scheme, and how keys are rotated.
- Whether client-certificate (mutual TLS) authentication is required. It is not implemented yet.
- Data residency, retention and logging on the model side.
- Model ids and their limits, and whether tool calling or streaming is needed. Both would need contract v2.
