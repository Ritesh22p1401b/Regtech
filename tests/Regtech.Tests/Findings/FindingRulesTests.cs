using System;
using System.Collections.Generic;
using System.Linq;
using Regtech.Domain.Findings;
using Xunit;

namespace Regtech.Tests.Findings
{
    /// <summary>Phase 10 pure rules: provenance labels, the evidence rule, overdue derivation, closure and AI wording.</summary>
    public class FindingRulesTests
    {
        private static Finding Complete() => new Finding
        {
            Title = "T", Condition = "C", Effect = "E", Recommendation = "R", Status = FindingStatus.Draft, Origin = FindingOrigin.HumanAuthored
        };

        [Fact]
        public void Submission_needs_condition_criteria_effect_recommendation_and_evidence()
        {
            Assert.Empty(FindingRules.SubmissionProblems(Complete(), 1, 1, 0));
            var p = FindingRules.SubmissionProblems(new Finding { Title = "T" }, 0, 0, 0);
            Assert.Contains(p, x => x.StartsWith("Condition"));
            Assert.Contains(p, x => x.StartsWith("Criteria"));
            Assert.Contains(p, x => x.StartsWith("Effect"));
            Assert.Contains(p, x => x.StartsWith("Recommendation"));
            Assert.Contains(p, x => x.StartsWith("Evidence"));

            var noteOnly = Complete(); noteOnly.CriteriaNote = "Bank cash policy CP-1 (synthetic)";
            Assert.Empty(FindingRules.SubmissionProblems(noteOnly, 1, 0, 0));            // a criteria note stands in for a clause
            Assert.Contains(FindingRules.SubmissionProblems(Complete(), 1, 0, 0), x => x.StartsWith("Criteria"));
            Assert.Contains(FindingRules.SubmissionProblems(Complete(), 1, 1, 2), x => x.StartsWith("Open review notes"));

            var cause = Complete(); cause.Cause = "Staff shortage";
            Assert.Contains(FindingRules.SubmissionProblems(cause, 1, 1, 0), x => x.StartsWith("Basis"));
        }

        [Fact]
        public void Ai_suggestions_are_labelled_until_confirmed_and_only_approval_makes_them_final()
        {
            var f = Complete(); f.Origin = FindingOrigin.AiSuggestion;
            Assert.Equal(ProvenanceLabel.AiSuggestion, FindingRules.Label(f));
            Assert.Contains(FindingRules.SubmissionProblems(f, 1, 1, 0), x => x.StartsWith("Confirmation"));
            f.AiConfirmedUtc = DateTime.UtcNow;
            Assert.Equal(ProvenanceLabel.AuditorConfirmed, FindingRules.Label(f));
            Assert.Empty(FindingRules.SubmissionProblems(f, 1, 1, 0));
            f.Status = FindingStatus.InReview;
            Assert.Equal(ProvenanceLabel.AuditorConfirmed, FindingRules.Label(f));
            foreach (var s in new[] { FindingStatus.Approved, FindingStatus.Issued, FindingStatus.Responded, FindingStatus.Closed })
            {
                f.Status = s;
                Assert.Equal(ProvenanceLabel.Final, FindingRules.Label(f));
            }

            var human = Complete();
            Assert.Equal(ProvenanceLabel.AuditorDraft, FindingRules.Label(human));
            human.Status = FindingStatus.InReview;
            Assert.Equal(ProvenanceLabel.AuditorConfirmed, FindingRules.Label(human));
            human.Status = FindingStatus.Withdrawn;
            Assert.NotEqual(ProvenanceLabel.Final, FindingRules.Label(human));
        }

        [Fact]
        public void Overdue_is_derived_from_dates_and_status()
        {
            var today = new DateTime(2026, 12, 2);
            var f = Complete(); f.Status = FindingStatus.Issued; f.ResponseDueDate = today.AddDays(-1);
            Assert.True(FindingRules.IsResponseOverdue(f, false, today));
            Assert.False(FindingRules.IsResponseOverdue(f, true, today));
            f.ResponseDueDate = today;
            Assert.False(FindingRules.IsResponseOverdue(f, false, today));                 // due today is not overdue

            var a = new RemediationAction { Status = RemediationStatus.InProgress, TargetDate = today.AddDays(-3) };
            Assert.True(FindingRules.IsOverdue(a, today));
            foreach (var s in new[] { RemediationStatus.Implemented, RemediationStatus.Closed, RemediationStatus.RiskAccepted })
            {
                a.Status = s;
                Assert.False(FindingRules.IsOverdue(a, today));
            }
            Assert.False(FindingRules.IsOverdue(new RemediationAction { Status = RemediationStatus.Open }, today));   // no date, not overdue
        }

        [Fact]
        public void Closure_needs_a_response_and_every_action_verified_or_risk_accepted()
        {
            var f = Complete(); f.Status = FindingStatus.Responded;
            var open = new List<RemediationAction> { new RemediationAction { Status = RemediationStatus.Implemented } };
            Assert.NotNull(FindingRules.ClosureProblem(f, true, open, true, "n"));
            var done = new List<RemediationAction> { new RemediationAction { Status = RemediationStatus.Closed }, new RemediationAction { Status = RemediationStatus.RiskAccepted } };
            Assert.Null(FindingRules.ClosureProblem(f, true, done, false, null));
            Assert.NotNull(FindingRules.ClosureProblem(f, false, done, false, null));
            var none = new List<RemediationAction>();
            Assert.NotNull(FindingRules.ClosureProblem(f, true, none, false, "note"));     // no actions: partner only
            Assert.NotNull(FindingRules.ClosureProblem(f, true, none, true, null));        // ... with a note
            Assert.Null(FindingRules.ClosureProblem(f, true, none, true, "Synthetic: management corrected the register; verified."));
            f.Status = FindingStatus.Issued;
            Assert.NotNull(FindingRules.ClosureProblem(f, true, done, true, "n"));
        }

        [Theory]
        [InlineData("Possible fraud in cash", true)]
        [InlineData("FRAUDULENT entries", true)]
        [InlineData("frauds were seen", true)]
        [InlineData("Suspected irregularity – requires investigation", false)]
        [InlineData("", false)]
        public void Ai_text_may_not_use_fraud_wording(string text, bool forbidden)
        {
            Assert.Equal(forbidden, FindingRules.UsesForbiddenWording(text));
        }

        [Fact]
        public void Concurrent_audit_template_adds_para_22_and_24_sections()
        {
            var ia = ReportTemplates.Sections(ReportTemplate.InternalAudit);
            var ca = ReportTemplates.Sections(ReportTemplate.ConcurrentAudit);
            Assert.Equal(8, ia.Count);
            Assert.Equal(10, ca.Count);
            Assert.Contains(ca, s => s.Contains("para 22"));
            Assert.Contains(ca, s => s.Contains("para 24"));
            Assert.Equal(ia.Last(), ca.Last());
            Assert.True(ca.ToList().IndexOf(ca.Single(s => s.Contains("para 22"))) > ca.ToList().IndexOf("5. Findings"));
        }
    }
}
