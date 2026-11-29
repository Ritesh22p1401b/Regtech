using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace Regtech.AI
{
    /// <summary>
    /// Offline, deterministic stand-in for a model in agent runs (model id <see cref="ModelId"/> on the Fake provider).
    /// It does not reason: it calls the tools listed in the system prompt in a fixed order, once each, and then returns
    /// a final answer that says it is a fake. It exists to exercise the orchestrator, approvals and UI without a model.
    /// </summary>
    public static class FakeAgentScript
    {
        public const string ModelId = "fake-agent-script";

        private static readonly Regex ToolLine = new Regex(@"^- ([a-z_]+): ", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        private static readonly Regex FileId = new Regex(@"fileId=([0-9a-fA-F-]{36})", RegexOptions.CultureInvariant);
        private static readonly Regex ClauseId = new Regex(@"clauseId=([0-9a-fA-F-]{36})", RegexOptions.CultureInvariant);

        private static readonly string[] Plan =
        {
            "get_engagement_context", "delegate", "search_approved_clauses", "list_evidence_files", "inspect_document_extraction",
            "create_draft_evidence_request", "request_human_approval"
        };

        public static string Respond(IReadOnlyList<ChatMessage> messages)
        {
            var system = messages.FirstOrDefault(m => m.Role == ChatRole.System)?.Text ?? string.Empty;
            var toolsSection = system.Contains("\nTools:\n") ? system.Substring(system.IndexOf("\nTools:\n", StringComparison.Ordinal)) : string.Empty;
            var available = new HashSet<string>(ToolLine.Matches(toolsSection).Cast<Match>().Select(m => m.Groups[1].Value));
            var called = new HashSet<string>(messages.Where(m => m.Role == ChatRole.Assistant).Select(m => ToolOf(m.Text)).Where(t => t != null).Select(t => t!));
            var results = string.Join("\n", messages.Where(m => m.Role == ChatRole.User).Select(m => m.Text));

            foreach (var tool in Plan)
            {
                if (!available.Contains(tool) || called.Contains(tool)) continue;
                var args = new Dictionary<string, object>();
                switch (tool)
                {
                    case "delegate":
                        args["agent"] = "evidence-review";
                        args["task"] = "Synthetic delegated check of the evidence received.";
                        break;
                    case "search_approved_clauses":
                        args["query"] = "audit";
                        args["limit"] = 3;
                        break;
                    case "inspect_document_extraction":
                        var file = FileId.Match(results);
                        if (!file.Success) continue;
                        args["fileId"] = file.Groups[1].Value;
                        break;
                    case "create_draft_evidence_request":
                        args["title"] = "Synthetic follow-up request (fake agent)";
                        args["category"] = "Synthetic";
                        args["description"] = "Proposed by the offline fake agent model for testing.";
                        break;
                    case "request_human_approval":
                        args["question"] = "Synthetic check from the fake agent: may this draft proceed?";
                        break;
                }
                return JsonSerializer.Serialize(new Dictionary<string, object>
                {
                    ["action"] = "call_tool", ["tool"] = tool, ["arguments"] = args, ["reason"] = "Fixed offline script step."
                });
            }

            var citations = ClauseId.Matches(results).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().Take(3).ToList();
            return JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["action"] = "final",
                ["summary"] = "FAKE AGENT (offline test model, not an AI): called " + called.Count + " tool(s): " +
                              (called.Count == 0 ? "none" : string.Join(", ", called.OrderBy(t => t))) + ". No analysis was performed.",
                ["citations"] = citations
            });
        }

        private static string? ToolOf(string? assistantText)
        {
            try
            {
                using (var doc = JsonDocument.Parse(assistantText ?? string.Empty))
                {
                    return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("tool", out var t) && t.ValueKind == JsonValueKind.String
                        ? t.GetString() : null;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
