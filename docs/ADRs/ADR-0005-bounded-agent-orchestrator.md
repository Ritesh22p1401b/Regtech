# ADR-0005: Bounded in-process agent orchestrator over the AI gateway, with a JSON action protocol

- Status: **Proposed** (Phase 6, 2026-11-29; needs approval)

## Context
Phase 6 needs a coordinator and bounded specialist agents. They must:
- use the Phase 5 gateway, so they can be switched between Gemini and the future custom LLM without changing audit logic;
- call only narrow, permission-checked tools;
- have every material write approved by a human.

I checked nuget.org on 2026-11-29. Microsoft.Agents.AI 1.28.0 (Microsoft Agent Framework) is the latest stable version and ships a net472 build. However:
- Its net472 dependency group adds nine more packages to the web project's graph (Microsoft.Extensions.AI 10.11, Microsoft.ML.Tokenizers 2.0, Microsoft.Extensions.VectorData.Abstractions, Compliance.Abstractions, FileSystemGlobbing, DependencyInjection and Logging abstractions, among others). Each one needs a manual binding redirect in this packages.config web project (ADR-0002). Its Microsoft.Extensions.AI 10.11 dependency also sits below our 11.0.1.
- Its agents call tools through the provider's **native function calling**. The custom-model contract v1, and the OpenAI-compatible and Ollama adapters we ship, implement no tool calling (Phase 5, G4). Agents would then behave differently depending on the provider, which is exactly what the Phase 6 prompt rules out.
- Its orchestration (the model decides, the framework invokes the function) puts the tool loop inside library code. Here we need each step to pass server-side checks and be persisted before anything runs.

## Decision
1. Build a small orchestrator in `Regtech.Application/Agents`. It runs in process (ADR-0002) and has no new packages.
2. **Action protocol.** Each model turn must return one JSON object, requested through the gateway's structured output: `{"action":"call_tool","tool":...,"arguments":{...},"reason":...}` or `{"action":"final","summary":...,"citations":[...]}`. Any provider with structured output works: Gemini, the custom LLM, OpenAI-compatible and Ollama.
3. **The server, not the model, executes tools.** For each turn it parses the action and checks it against the agent's allow-list and the tool's argument rules, including the rule that ids must have been surfaced earlier in the run (Phase 6 design A7). It then runs the tool as the signed-in user through the ordinary application services, and persists the step before the next model turn.
4. **Bounded runs.** There is a step budget per run, one level of delegation (the coordinator can hand work to specialists; specialists cannot delegate), a time slice per request, and a stop after repeated invalid replies.
5. Re-evaluate Microsoft Agent Framework when the web tier can take its dependency graph, or once native tool calling is in every configured provider's contract. The tool registry and run store are framework-neutral, so a later move only replaces the loop.

## Consequences
+ The same agent logic runs on every provider. Switching is a profile choice, and it is tested with Gemini (through the SDK) and the custom LLM (both mocked).
+ Every step is checked and persisted before it takes effect. There is no hidden tool loop.
− No parallel tool calls and no streaming. A turn costs one full model call.
− We maintain the loop ourselves, which is about 600 lines and covered by tests.
