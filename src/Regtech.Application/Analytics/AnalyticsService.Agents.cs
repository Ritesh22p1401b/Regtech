using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using Regtech.Domain.Analytics;

namespace Regtech.Application.Analytics
{
    /// <summary>The read-only agent view of the engagement's transaction populations (counts and statuses, never row values).</summary>
    public sealed partial class AnalyticsService
    {
        internal IReadOnlyList<string> PopulationForAgent(Guid engagementId, int max)
        {
            Access.LoadEngagement(engagementId, "AgentTransactionPopulation");
            var lines = new List<string>();
            var imports = Db.AnalyticsImports.AsNoTracking().Where(i => i.EngagementId == engagementId).OrderBy(i => i.Number).Take(max).ToList();
            lines.Add("Imports (" + imports.Count + "):");
            if (imports.Count == 0) lines.Add("- (none yet)");
            foreach (var i in imports)
            {
                var control = ImportRules.ControlStatus(i, out var detail);
                lines.Add("- import " + i.Number + " | " + DatasetCatalogue.Get(i.Dataset).Name + " | file " + i.FileName + " | status " + i.Status +
                          " | rows read " + i.RowsRead + ", accepted " + i.RowsAccepted + ", rejected " + i.RowsRejected +
                          " | totals " + (string.IsNullOrEmpty(i.AmountTotals) ? "-" : i.AmountTotals.Replace("\n", ", ")) + " " + i.Currency +
                          " | control totals " + control + (detail == null ? "" : " (" + detail + ")") +
                          (i.Status == ImportStatus.Accepted && control != ControlTotalStatus.Matched ? " | completeness note recorded" : ""));
            }

            var runs = Db.AnalyticsRuns.AsNoTracking().Where(r => r.EngagementId == engagementId).ToList();
            var runIds = runs.Select(r => r.Id).ToList();
            var dispositions = Db.AnalyticsExceptions.AsNoTracking().Where(x => runIds.Contains(x.RunId)).GroupBy(x => new { x.RunId, x.Disposition })
                .Select(g => new { g.Key.RunId, g.Key.Disposition, Count = g.Count() }).ToList();
            lines.Add("Rules (latest run each):");
            foreach (var rule in AnalyticsRules.All)
            {
                var latest = runs.Where(r => r.RuleCode == rule.Code).OrderByDescending(r => r.Number).FirstOrDefault();
                if (latest == null) { lines.Add("- " + rule.Code + " (" + rule.Name + "): never run"); continue; }
                var counts = dispositions.Where(d => d.RunId == latest.Id).OrderBy(d => d.Disposition).Select(d => d.Disposition + " " + d.Count).ToList();
                lines.Add("- " + rule.Code + " (" + rule.Name + ", " + latest.RuleVersion + "): run " + latest.Number + " status " + latest.Status +
                          " | rows " + latest.RowsEvaluated + " | exceptions " + latest.ExceptionCount + (counts.Count == 0 ? "" : " (" + string.Join(", ", counts) + ")"));
            }

            var signals = Db.AnalyticsTriageSignals.AsNoTracking().Where(t => t.EngagementId == engagementId).GroupBy(t => t.ImportId).Select(g => new { g.Key, Count = g.Count() }).ToList();
            if (signals.Count > 0)
                lines.Add("Triage signals (" + TriageEngine.Version + ", unusual patterns, not exceptions; " + TriageEngine.ValidationStatus + "): " +
                          string.Join(", ", signals.Select(s => "import " + imports.Where(i => i.Id == s.Key).Select(i => i.Number.ToString(CultureInfo.InvariantCulture)).FirstOrDefault() + ": " + s.Count)));
            var samples = Db.AnalyticsSamples.AsNoTracking().Count(s => s.EngagementId == engagementId);
            lines.Add("Samples drawn: " + samples + ".");
            return lines;
        }
    }
}
