# ADR-0002: Host the AI provider layer in-process (net472) behind application interfaces, with a fallback to a separate service

- Status: **Accepted** (approved 2026-11-28; spike passed 2026-11-28, see Outcome)

## Context
Spec §22.8 assumed modern .NET AI SDKs might not run on .NET Framework. Checked against the nuget.org API on 2026-11-28:
- Microsoft.Extensions.AI 11.0.1 ships a net462 build.
- Microsoft.Agents.AI 1.28.0 ships a net472 build.
- Google.GenAI 2.2.0, OpenAI 2.15.0 and OllamaSharp 5.5.2 ship netstandard2.0 builds.

So it is API-compatible. The open risk is the dependency graph (System.Text.Json 10, Microsoft.Bcl.*, System.Diagnostics.DiagnosticSource 10) inside a packages.config web project, which needs manual binding redirects.

## Decision
1. Create `Regtech.AI` (SDK-style, net472, PackageReference) containing the adapters. Application code depends only on application-owned interfaces and `Microsoft.Extensions.AI.Abstractions`.
2. **Spike in Phase 1 (time-boxed to half a day):** reference `Regtech.AI` from the web project, call a Fake `IChatClient` and a Gemini client from an async page, and confirm the build, runtime binding and binding redirects.
3. If the spike fails, or if network isolation of credentials is required, switch to Option B: a .NET 10 ASP.NET Core internal service exposing the same contract over authenticated HTTPS. The callers don't change, because they use the same interface with an HTTP client implementation.

## Consequences
+ One deployable, one audit trail, one transaction boundary.
− Provider credentials live in the web worker process. LLM calls tie up IIS threads unless they run async or in Hangfire jobs (long runs must go to Hangfire).

## Outcome of the Phase 1 spike (2026-11-28)
- Without binding redirects: `FileLoadException` loading `Microsoft.Bcl.AsyncInterfaces 10.0.0.8` inside IIS Express.
- With six manual redirects in `Web.config` (M.E.AI.Abstractions, Bcl.AsyncInterfaces, System.Threading.Tasks.Extensions, System.Text.Json, System.Memory, System.Text.Encodings.Web): `Google.GenAI.Client(...).AsIChatClient(model)` constructed and returned metadata `gcp.gen_ai`.
- Still to prove in Phase 5: a live HTTPS call to Gemini.
- Rule: Web Forms code references only application-owned types from `Regtech.AI`. The old-style web project cannot compile against packages that only come in through the libraries, which enforces this boundary.
- Option B (separate service) stays the fallback; it is not needed now.
