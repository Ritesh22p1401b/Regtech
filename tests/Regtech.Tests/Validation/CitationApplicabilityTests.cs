using System;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Regtech.Application.Agents;
using Regtech.Application.Common;
using Regtech.Domain.Agents;
using Regtech.Domain.Entities;
using Regtech.Tests.Agents;
using Regtech.Tests.Findings;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Regtech.Tests.Workpapers;
using Xunit;
using static Regtech.Tests.Agents.ScriptedModel;

namespace Regtech.Tests.Validation
{
    /// <summary>
    /// Phase 11 (P10): a finding may cite only a verified clause of a published version that applies to the engagement: the
    /// entity's category is in the version's scope and the version was in force during the engagement period. Superseded,
    /// not-yet-effective and other-category clauses are refused, re-checked at approval and dropped from AI proposals.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class CitationApplicabilityTests
    {
        private static ValidationFailedException Invalid(Action action) => Assert.Throws<ValidationFailedException>(action);

        [Fact]
        public void Superseded_future_and_other_category_clauses_are_refused_with_the_reason()
        {
            var w = FindingWorld.Create();   // engagement period 2026-07-01..2026-09-30, commercial bank
            var superseded = FindingWorld.PublishedClause("2. Keep the synthetic cash register (2024 text).", new DateTime(2024, 1, 1), new DateTime(2025, 12, 31));
            var future = FindingWorld.PublishedClause("2. Keep the synthetic cash register (2027 text).", new DateTime(2027, 1, 1));
            var ucb = FindingWorld.PublishedClause("2. Keep the synthetic cash register (UCB text).", category: EntityCategory.UrbanCooperativeBank);
            var endsInPeriod = FindingWorld.PublishedClause("2. Keep the synthetic cash register (ends mid-period).", new DateTime(2025, 1, 1), new DateTime(2026, 7, 31));
            using (var app = FindingWorld.As(w.T.Auditor))
            {
                var id = app.Findings.CreateFinding(w.Engagement, FindingWorld.Input());
                Assert.Contains("not in force during the engagement period", Invalid(() => app.Findings.AddClause(id, superseded)).Message);
                Assert.Contains("not in force during the engagement period", Invalid(() => app.Findings.AddClause(id, future)).Message);
                Assert.Contains("scope does not include the entity's category", Invalid(() => app.Findings.AddClause(id, ucb)).Message);
                Assert.Contains("not a verified clause", Invalid(() => app.Findings.AddClause(id, Guid.NewGuid())).Message);
                app.Findings.AddClause(id, endsInPeriod);   // in force for part of the period: applicable
                app.Findings.AddClause(id, w.Clause);
                Assert.Equal(2, app.Findings.GetFinding(id).Clauses.Count(c => c.Valid));
            }
        }

        [Fact]
        public void Approval_rechecks_applicability_and_the_finding_view_marks_a_stale_citation()
        {
            var w = FindingWorld.Create();
            var superseded = FindingWorld.PublishedClause("2. Keep the synthetic cash register (2024 text).", new DateTime(2024, 1, 1), new DateTime(2025, 12, 31));
            var id = w.Submitted();
            // A citation that bypassed the service (for example, data from before Phase 11).
            WorkWorld.Sql("INSERT INTO fnd.FindingClauses (FindingId, ClauseId) VALUES (@f, @c)", new SqlParameter("@f", id), new SqlParameter("@c", superseded));
            var view = w.Get(w.T.Manager, id).Clauses.Single(c => c.ClauseId == superseded);
            Assert.False(view.Valid);
            Assert.Contains("not valid for this engagement", view.Citation);
            using (var app = FindingWorld.As(w.T.Manager))
                Assert.Contains("not in force during the engagement period", Invalid(() => app.Findings.ApproveFinding(id, app.Findings.GetFinding(id).RowVersion)).Message);
        }

        [Fact]
        public async Task An_ai_proposal_whose_clause_is_not_applicable_becomes_a_draft_without_that_clause()
        {
            var aw = AgentWorld.Create(library: true);
            var superseded = FindingWorld.PublishedClause("2. Keep the synthetic cash register (2024 text).", new DateTime(2024, 1, 1), new DateTime(2025, 12, 31));
            var m = new ScriptedModel()
                .Then(Tool("search_approved_clauses", new { query = aw.Token }))
                .Then(body => Tool("list_evidence_files"))
                .Then(body => Tool("create_draft_finding", new
                {
                    title = "Synthetic register not reviewed monthly", condition = "The synthetic register was not reviewed in two sampled months.", rating = "High",
                    recommendation = "Review the register monthly.", criteriaClauseIds = new[] { aw.ClauseId.ToString() }, evidenceFileIds = new[] { aw.PdfFile.ToString() }
                }))
                .Then(Final("Synthetic finding proposed."));
            Guid runId;
            using (var app = aw.As(aw.T.Auditor, m)) runId = await app.Agents.StartRunAsync(aw.Run(AgentKind.FindingsReporting, aw.Profile(m)));
            AgentApprovalView approval;
            using (var app = aw.As(aw.T.Manager, m)) approval = app.Agents.GetRun(runId).Approvals.Single();
            // The stored proposal now names a clause that is not applicable (as if the library changed after the proposal).
            WorkWorld.Sql("UPDATE agent.Approvals SET PayloadJson = REPLACE(PayloadJson, @old, @new) WHERE Id = @id",
                new SqlParameter("@old", aw.ClauseId.ToString()), new SqlParameter("@new", superseded.ToString()), new SqlParameter("@id", approval.Id));
            using (var app = aw.As(aw.T.Manager, m))
            {
                approval = app.Agents.GetRun(runId).Approvals.Single();
                app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion);
                var findingId = app.Agents.GetRun(runId).Approvals.Single().CreatedEntityId.Value;
                Assert.Empty(app.Findings.GetFinding(findingId).Clauses);
                Assert.Single(app.Findings.GetFinding(findingId).Links);
                var id = findingId.ToString();
                using (var db = new Regtech.Infrastructure.Persistence.ReguAuditDbContext(TestWorld.ConnectionString))
                    Assert.Contains("; Clauses=0/1", db.AuditEvents.Single(e => e.EntityType == "Finding" && e.EntityId == id).Details);
            }
        }
    }
}
