using System.Collections.Generic;
using System.Linq;

namespace Regtech.Domain.Engagements
{
    /// <summary>
    /// Pure engagement status rules. This class decides which moves exist and what each requires;
    /// the application layer decides who may make them.
    /// </summary>
    public static class EngagementWorkflow
    {
        private static readonly Dictionary<EngagementStatus, EngagementStatus[]> Allowed = new Dictionary<EngagementStatus, EngagementStatus[]>
        {
            [EngagementStatus.Draft] = new[] { EngagementStatus.Planned, EngagementStatus.Cancelled },
            [EngagementStatus.Planned] = new[] { EngagementStatus.InProgress, EngagementStatus.Cancelled },
            [EngagementStatus.InProgress] = new[] { EngagementStatus.InReview, EngagementStatus.Cancelled },
            [EngagementStatus.InReview] = new[] { EngagementStatus.InProgress, EngagementStatus.Closed, EngagementStatus.Cancelled },
            [EngagementStatus.Closed] = new EngagementStatus[0],
            [EngagementStatus.Cancelled] = new EngagementStatus[0]
        };

        public static bool IsAllowed(EngagementStatus from, EngagementStatus to) =>
            Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

        public static IReadOnlyList<EngagementStatus> NextStatuses(EngagementStatus from) =>
            Allowed.TryGetValue(from, out var targets) ? targets : new EngagementStatus[0];

        /// <summary>Returns the reasons an engagement is not ready to be planned (empty when ready).</summary>
        public static IReadOnlyList<string> PlanningGaps(
            Engagement engagement, int scopeUnitCount, IEnumerable<EngagementRole> teamRoles)
        {
            var roles = teamRoles.ToList();
            var gaps = new List<string>();
            if (string.IsNullOrWhiteSpace(engagement.Objectives)) gaps.Add("Objectives are required.");
            if (string.IsNullOrWhiteSpace(engagement.Scope)) gaps.Add("Scope is required.");
            if (scopeUnitCount == 0) gaps.Add("At least one business unit must be in scope.");
            if (!roles.Contains(EngagementRole.Lead)) gaps.Add("A Lead must be assigned.");
            if (!roles.Contains(EngagementRole.Reviewer)) gaps.Add("A Reviewer must be assigned.");
            return gaps;
        }
    }
}
