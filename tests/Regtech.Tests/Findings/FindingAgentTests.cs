using System;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Regtech.Application.Agents;
using Regtech.Application.Common;
using Regtech.Application.Findings;
using Regtech.Domain.Agents;
using Regtech.Domain.Findings;
using Regtech.Tests.Agents;
using Regtech.Tests.Persistence;
using Regtech.Tests.Workpapers;
using Xunit;
using static Regtech.Tests.Agents.ScriptedModel;

namespace Regtech.Tests.Findings
{
    /// <summary>
    /// Phase 10 exit gate (agents): AI-drafted findings arrive only as labelled suggestions that an auditor must confirm and
    /// someone else approve; AI wording never says "fraud"; the report summary and remediation actions are drafts a human
    /// adopts or completes; approvals retained before Phase 10 can be converted once. Scripted model, synthetic data only.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class FindingAgentTests
    {
        private static void Denied(Action action)
        {
            var ex = Assert.Throws<AccessDeniedException>(action);
            Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
        }

        private static ValidationFailedException Invalid(Action action) => Assert.Throws<ValidationFailedException>(action);

        private static async Task<AgentRunDetail> RunAgent(AgentWorld aw, ScriptedModel m, AgentKind kind, string user)
        {
            Guid runId;
            using (var app = aw.As(user, m)) runId = await app.Agents.StartRunAsync(aw.Run(kind, aw.Profile(m)));
            using (var app = aw.As(user, m)) return app.Agents.GetRun(runId);
        }

        private static ScriptedModel FindingScript(AgentWorld aw, string condition = "The synthetic register was not reviewed in two sampled months.") =>
            new ScriptedModel()
                .Then(Tool("search_approved_clauses", new { query = aw.Token }))
                .Then(body => Tool("list_evidence_files"))
                .Then(body => Tool("create_draft_finding", new
                {
                    title = "Possible fraud in the synthetic register", condition, rating = "High", recommendation = "Review the register monthly.",
                    criteriaClauseIds = new[] { aw.ClauseId.ToString() }, evidenceFileIds = new[] { aw.PdfFile.ToString() }
                }))
                .Then(body => Tool("create_draft_finding", new
                {
                    title = "Synthetic register not reviewed monthly", condition, rating = "High", recommendation = "Review the register monthly and record sign-off.",
                    criteriaClauseIds = new[] { aw.ClauseId.ToString() }, evidenceFileIds = new[] { aw.PdfFile.ToString() }
                }))
                .Then(Final("Synthetic finding proposed."));

        [Fact]
        public async Task An_approved_ai_finding_is_a_labelled_suggestion_that_must_be_confirmed_and_approved_by_someone_else()
        {
            var aw = AgentWorld.Create(library: true);
            var w = FindingWorld.From(aw);
            var m = FindingScript(aw);
            var run = await RunAgent(aw, m, AgentKind.FindingsReporting, aw.T.Auditor);
            Assert.Contains(run.Steps, s => s.Outcome == AgentStepOutcome.Refused && s.ResultText.Contains("fraud"));
            var approval = run.Approvals.Single();
            Assert.Equal(AgentApprovalKind.Finding, approval.Kind);
            using (var app = FindingWorld.As(aw.T.Manager)) Assert.Empty(app.Findings.GetOverview(aw.Engagement).Findings);   // nothing before approval

            using (var app = aw.As(aw.T.Manager, m)) app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion);
            Guid id;
            using (var app = aw.As(aw.T.Manager, m))
            {
                var view = app.Agents.GetRun(run.Id).Approvals.Single();
                Assert.NotNull(view.CreatedEntityId);
                Assert.Null(view.RetainedNote);
                id = view.CreatedEntityId.Value;
            }

            var d = w.Get(aw.T.Auditor, id);
            Assert.Equal(FindingOrigin.AiSuggestion, d.Origin);
            Assert.Equal(ProvenanceLabel.AiSuggestion, d.Label);
            Assert.Equal(FindingStatus.Draft, d.Status);
            Assert.Null(d.Content.Cause);                                                          // the agent never writes a cause
            Assert.Null(d.Content.Effect);
            Assert.Single(d.Links);
            Assert.Single(d.Clauses);
            Assert.NotEmpty(d.AiDraft);
            Assert.True(d.CanConfirm);
            Assert.Contains(d.SubmissionProblems, p => p.StartsWith("Confirmation"));

            using (var app = FindingWorld.As(aw.T.Auditor))
            {
                var input = d.Content; input.Effect = "Errors in the synthetic register may go undetected.";
                app.Findings.UpdateFinding(id, input, d.RowVersion);
                Invalid(() => app.Findings.SubmitFinding(id, app.Findings.GetFinding(id).RowVersion));     // not confirmed
            }
            using (var app = FindingWorld.As(aw.T.Manager))
            {
                app.Findings.ConfirmAiSuggestion(id, app.Findings.GetFinding(id).RowVersion);
                Invalid(() => app.Findings.ConfirmAiSuggestion(id, app.Findings.GetFinding(id).RowVersion));
                Assert.Equal(ProvenanceLabel.AuditorConfirmed, app.Findings.GetFinding(id).Label);
            }
            using (var app = FindingWorld.As(aw.T.Auditor)) app.Findings.SubmitFinding(id, app.Findings.GetFinding(id).RowVersion);
            using (var app = FindingWorld.As(aw.T.Manager))
            {
                Assert.False(app.Findings.GetFinding(id).CanDecide);
                Denied(() => app.Findings.ApproveFinding(id, app.Findings.GetFinding(id).RowVersion));    // the confirmer
            }
            using (var app = FindingWorld.As(aw.T.Partner))
            {
                app.Findings.ApproveFinding(id, app.Findings.GetFinding(id).RowVersion);
                Assert.Equal(ProvenanceLabel.Final, app.Findings.GetFinding(id).Label);
            }
            // The database refuses approval of an AI suggestion that nobody confirmed.
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE fnd.Findings SET AiConfirmedByUserId = NULL WHERE Id = @id", new SqlParameter("@id", id)));
        }

        [Fact]
        public async Task List_findings_surfaces_ids_and_remediation_drafts_need_an_issued_finding_and_human_completion()
        {
            var aw = AgentWorld.Create(library: true);
            var w = FindingWorld.From(aw);
            var draft = w.Draft();
            var issued = w.Issued();
            var m = new ScriptedModel()
                .Then(Tool("list_findings"))
                .Then(body => Tool("draft_remediation_action", new { findingId = draft.ToString(), description = "Synthetic action for a draft finding." }))
                .Then(body => Tool("draft_remediation_action", new { findingId = issued.ToString(), description = "Possible fraud: investigate every entry." }))
                .Then(body => Tool("draft_remediation_action", new { findingId = issued.ToString(), description = "Synthetic: reconcile the register monthly and record the reviewer's sign-off." }))
                .Then(Final("Synthetic remediation proposed."));
            var run = await RunAgent(aw, m, AgentKind.RemediationFollowUp, aw.T.Auditor);
            Assert.Contains("findingId=" + issued, m.ChatBodies[1]);
            Assert.Contains("findingId=" + draft, m.ChatBodies[1]);
            Assert.Equal(2, run.Steps.Count(s => s.Outcome == AgentStepOutcome.Refused));
            var approval = run.Approvals.Single();
            Assert.Equal(AgentApprovalKind.RemediationAction, approval.Kind);
            Assert.Empty(w.Get(aw.T.Manager, issued).Actions);

            using (var app = aw.As(aw.T.Auditor, m)) Denied(() => app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion));
            using (var app = aw.As(aw.T.Manager, m)) app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion);
            var action = w.Get(aw.T.Client, issued).Actions.Single();
            Assert.True(action.FromAi);
            Assert.Equal(RemediationStatus.Open, action.Status);
            Assert.Null(action.Owner);                                                             // management fills owner and date
            Assert.Null(action.TargetDate);
            Assert.StartsWith("Synthetic: reconcile", action.Description);
        }

        [Fact]
        public async Task An_ai_report_summary_is_stored_as_a_draft_that_the_lead_adopts()
        {
            var aw = AgentWorld.Create(library: true);
            var w = FindingWorld.From(aw);
            w.Approved();
            const string text = "Synthetic summary: one high-rated observation on the synthetic register; management response awaited.";
            var m = new ScriptedModel()
                .Then(Tool("list_findings"))
                .Then(Tool("draft_report_summary", new { summary = "Too short." }))
                .Then(Tool("draft_report_summary", new { summary = "Synthetic summary: the auditors found fraudulent entries in the synthetic register." }))
                .Then(Tool("draft_report_summary", new { summary = text }))
                .Then(Final("Synthetic summary proposed."));
            var run = await RunAgent(aw, m, AgentKind.FindingsReporting, aw.T.Auditor);
            Assert.Equal(2, run.Steps.Count(s => s.Outcome == AgentStepOutcome.Refused));
            var approval = run.Approvals.Single();
            Assert.Equal(AgentApprovalKind.ReportSummary, approval.Kind);
            using (var app = aw.As(aw.T.Partner, m)) app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion);
            using (var app = FindingWorld.As(aw.T.Manager))
            {
                var reportId = app.Findings.GetOverview(aw.Engagement).Reports.Single().Id;
                var r = app.Findings.GetReport(reportId);
                Assert.True(r.IsDraft);
                Assert.Equal(text, r.AiDraftSummary);
                Assert.Null(r.ExecutiveSummary);                                                   // never adopted on its own
                app.Findings.AdoptAiSummary(reportId, r.RowVersion);
                r = app.Findings.GetReport(reportId);
                Assert.Equal(text, r.ExecutiveSummary);
                Assert.True(r.SummaryAdoptedFromAi);
                app.Findings.UpdateReportDraft(reportId, r.ExecutiveSummary, "Synthetic limitations.", r.RowVersion);
                app.Findings.GenerateReport(reportId, app.Findings.GetReport(reportId).RowVersion);
                Assert.Contains("Drafted by an AI agent, reviewed and adopted", app.Findings.GetReport(reportId).ContentHtml);
            }
        }

        [Fact]
        public async Task A_finding_approval_retained_before_phase_10_is_converted_once_by_the_lead()
        {
            var aw = AgentWorld.Create(library: true);
            var w = FindingWorld.From(aw);
            var m = FindingScript(aw);
            var run = await RunAgent(aw, m, AgentKind.FindingsReporting, aw.T.Auditor);
            var approval = run.Approvals.Single();
            using (var app = aw.As(aw.T.Manager, m)) app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion);
            // Simulate an approval decided before Phase 10: approved, payload retained, no finding created.
            WorkWorld.Sql("DELETE FROM fnd.FindingLinks WHERE FindingId IN (SELECT Id FROM fnd.Findings WHERE AiApprovalId = @a); " +
                          "DELETE FROM fnd.FindingClauses WHERE FindingId IN (SELECT Id FROM fnd.Findings WHERE AiApprovalId = @a); " +
                          "DELETE FROM fnd.Findings WHERE AiApprovalId = @a; UPDATE agent.Approvals SET CreatedEntityId = NULL WHERE Id = @a",
                new SqlParameter("@a", approval.Id));
            using (var app = aw.As(aw.T.Manager, m)) Assert.NotNull(app.Agents.GetRun(run.Id).Approvals.Single().RetainedNote);

            using (var app = FindingWorld.As(aw.T.Auditor))
            {
                Assert.Empty(app.Findings.ListRetainedApprovals(aw.Engagement));
                Denied(() => app.Findings.ConvertRetainedApproval(approval.Id));
            }
            using (var app = FindingWorld.As(aw.T.Manager))
            {
                Assert.Equal(1, app.Findings.GetOverview(aw.Engagement).RetainedAiDrafts);
                Assert.Single(app.Findings.ListRetainedApprovals(aw.Engagement), o => o.Value == approval.Id.ToString());
                var id = app.Findings.ConvertRetainedApproval(approval.Id);
                var d = app.Findings.GetFinding(id);
                Assert.Equal(FindingOrigin.AiSuggestion, d.Origin);
                Assert.Equal(TestWorld_DisplayName(aw.T.Auditor), d.PreparedBy);                   // the run's initiator prepared it
                Invalid(() => app.Findings.ConvertRetainedApproval(approval.Id));                  // once
                Assert.Empty(app.Findings.ListRetainedApprovals(aw.Engagement));
            }
        }

        private static string TestWorld_DisplayName(string userId)
        {
            using (var db = new Regtech.Infrastructure.Persistence.ReguAuditDbContext(Regtech.Tests.Scenarios.TestWorld.ConnectionString))
                return db.Users.Single(u => u.Id == userId).DisplayName;
        }
    }
}
