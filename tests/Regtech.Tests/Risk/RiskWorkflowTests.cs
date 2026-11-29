using System;
using System.Collections.Generic;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Application.Risk;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Risk;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Risk
{
    /// <summary>
    /// Phase 7 exit gate: configurable methodology seeded from the RBI 2026 directions (commercial banks only), deterministic
    /// and reproducible scoring, Risk Management kept separate from Internal Audit, four-eyes approval of methodology,
    /// assessments, overrides, controls, the Annual Audit Plan and programmes. Synthetic data only.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class RiskWorkflowTests
    {
        private static void Denied(Action action)
        {
            var ex = Assert.Throws<AccessDeniedException>(action);
            Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
        }

        // ------------------------------------------------------------------ applicability and methodology

        [Fact]
        public void Rbi_basis_is_refused_for_a_small_finance_bank_and_bank_policy_basis_is_allowed()
        {
            var w = RiskWorld.Create();
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => app.Risk.CreateMethodology(w.SfbEntity, MethodologyBasis.RbiIafDirections2026, "Synthetic"));
                Assert.Contains(ex.Errors, e => e.Contains("do not apply"));
                var id = app.Risk.CreateMethodology(w.SfbEntity, MethodologyBasis.BankPolicy, "Synthetic SFB policy");
                var d = app.Risk.GetMethodology(id);
                Assert.False(d.Header.RbiBasisApplies);
                Assert.Empty(d.Factors);
                Assert.Null(d.SourceReference);
                Assert.All(d.Cells, c => Assert.Contains("not from a regulation", c.Explanation));
                Assert.Contains(d.Problems, p => p.Contains("factor"));
            }
        }

        [Fact]
        public void Rbi_methodology_is_seeded_with_cited_factors_and_cells_but_no_invented_frequencies()
        {
            var w = RiskWorld.Create();
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var id = app.Risk.CreateMethodology(w.T.EntityId, MethodologyBasis.RbiIafDirections2026, "Synthetic");
                var d = app.Risk.GetMethodology(id);
                Assert.Equal(1, d.VersionNumber);
                Assert.Equal(9, d.Factors.Count);
                Assert.All(d.Factors, f => Assert.StartsWith("Para 21(", f.SourceReference));
                Assert.Equal(9, d.Cells.Count);
                Assert.All(d.Cells, c => Assert.StartsWith("Para 17:", c.Explanation));
                Assert.Contains("BS_ViewMasDirections.aspx?id=13640", d.SourceReference);
                Assert.Equal(new DateTime(2026, 7, 31), d.SourceEffectiveFrom);
                Assert.Null(d.Settings.MaxIntervalMonths);
                Assert.Null(d.Settings.FrequencyExtremelyHighMonths);
                Assert.Contains(d.Problems, p => p.Contains("para 10"));
                Assert.Contains(d.Problems, p => p.Contains("para 23"));
                var ex = Assert.Throws<ValidationFailedException>(() => app.Risk.SubmitMethodology(id, d.RowVersion));
                Assert.Contains(ex.Errors, e => e.Contains("maximum interval"));
            }
        }

        [Fact]
        public void Methodology_needs_a_different_partner_and_a_board_reference_and_is_then_immutable()
        {
            var w = RiskWorld.Create();
            Guid id;
            using (var app = RiskWorld.As(w.T.Manager))
            {
                id = app.Risk.CreateMethodology(w.T.EntityId, MethodologyBasis.RbiIafDirections2026, "Synthetic");
                var d = app.Risk.GetMethodology(id);
                var s = d.Settings;
                s.MaxIntervalMonths = 24; s.FrequencyLowMonths = 12; s.FrequencyMediumMonths = 24; s.FrequencyHighMonths = 12; s.FrequencyVeryHighMonths = 6; s.FrequencyExtremelyHighMonths = 3;
                app.Risk.UpdateMethodology(id, s, d.RowVersion);
                Assert.Contains(app.Risk.GetMethodology(id).Problems, p => p.Contains("less often"));
                s.FrequencyLowMonths = 24;
                app.Risk.UpdateMethodology(id, s, app.Risk.GetMethodology(id).RowVersion);
                Assert.Empty(app.Risk.GetMethodology(id).Problems);
                app.Risk.SubmitMethodology(id, app.Risk.GetMethodology(id).RowVersion);
                // A manager is not a publisher.
                Denied(() => app.Risk.DecideMethodology(id, true, "X", DateTime.UtcNow.Date, null, null));
            }
            using (var app = RiskWorld.As(w.T.Auditor)) Denied(() => app.Risk.DecideMethodology(id, true, "X", DateTime.UtcNow.Date, null, null));
            using (var app = RiskWorld.As(w.T.Partner))
            {
                var rv = app.Risk.GetMethodology(id).RowVersion;
                Assert.Throws<ValidationFailedException>(() => app.Risk.DecideMethodology(id, true, null, DateTime.UtcNow.Date, null, rv));
                Assert.Throws<ValidationFailedException>(() => app.Risk.DecideMethodology(id, true, "X", DateTime.UtcNow.Date.AddDays(3), null, rv));
                app.Risk.DecideMethodology(id, true, RiskWorld.SyntheticBoardRef, DateTime.UtcNow.Date, null, rv);
                var d = app.Risk.GetMethodology(id);
                Assert.Equal(MethodologyStatus.Approved, d.Status);
                Assert.Equal(64, d.MethodologySha256.Length);
                Assert.False(d.CanEdit);
                Assert.True(d.CanCopy);
            }
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var d = app.Risk.GetMethodology(id);
                Assert.Throws<ValidationFailedException>(() => app.Risk.UpdateMethodology(id, d.Settings, d.RowVersion));
                Assert.Throws<ValidationFailedException>(() => app.Risk.UpdateFactor(id, d.Factors[0].Id, new FactorInput { Name = "X", Weight = 5 }));
                Assert.Throws<ValidationFailedException>(() => app.Risk.UpdateCell(id, new CellInput { Inherent = RiskLevel.Low, Control = RiskLevel.Low, Label = "G", Rating = OverallRating.High }));
            }
            Assert.True(TestWorld.CountEventsFor("Methodology", id) >= 5);
        }

        [Fact]
        public void A_partner_who_submitted_a_methodology_cannot_approve_it()
        {
            var w = RiskWorld.Create();
            using (var app = RiskWorld.As(w.T.Partner))
            {
                var id = app.Risk.CreateMethodology(w.T.EntityId, MethodologyBasis.RbiIafDirections2026, "Synthetic");
                var d = app.Risk.GetMethodology(id);
                var s = d.Settings;
                s.MaxIntervalMonths = 24; s.FrequencyLowMonths = 24; s.FrequencyMediumMonths = 24; s.FrequencyHighMonths = 12; s.FrequencyVeryHighMonths = 6; s.FrequencyExtremelyHighMonths = 3;
                app.Risk.UpdateMethodology(id, s, d.RowVersion);
                app.Risk.SubmitMethodology(id, app.Risk.GetMethodology(id).RowVersion);
                Assert.False(app.Risk.GetMethodology(id).CanDecide);
                var before = TestWorld.CountEvents(AuditActions.AccessDenied, w.T.Partner);
                Denied(() => app.Risk.DecideMethodology(id, true, "X", DateTime.UtcNow.Date, null, app.Risk.GetMethodology(id).RowVersion));
                Assert.True(TestWorld.CountEvents(AuditActions.AccessDenied, w.T.Partner) > before);
            }
        }

        [Fact]
        public void A_new_methodology_version_supersedes_the_old_one_and_existing_results_keep_their_formula_version()
        {
            var w = RiskWorld.Create();
            var v1 = w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            var a1 = w.ApprovedAssessment(item, 3, 3, 3);
            string sha1;
            using (var app = RiskWorld.As(w.T.Manager)) sha1 = app.Risk.GetAssessment(a1).MethodologySha256;

            Guid v2;
            using (var app = RiskWorld.As(w.T.Manager))
            {
                v2 = app.Risk.CreateMethodology(w.T.EntityId, MethodologyBasis.RbiIafDirections2026, "Synthetic v2", copyFrom: v1);
                var d = app.Risk.GetMethodology(v2);
                Assert.Equal(2, d.VersionNumber);
                Assert.Equal(24, d.Settings.FrequencyMediumMonths);
                app.Risk.UpdateFactor(v2, d.Factors[0].Id, new FactorInput { Name = d.Factors[0].Name, Weight = 3, SourceReference = d.Factors[0].SourceReference });
                app.Risk.SubmitMethodology(v2, app.Risk.GetMethodology(v2).RowVersion);
            }
            using (var app = RiskWorld.As(w.T.Partner))
                app.Risk.DecideMethodology(v2, true, RiskWorld.SyntheticBoardRef, DateTime.UtcNow.Date, null, app.Risk.GetMethodology(v2).RowVersion);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                Assert.Equal(MethodologyStatus.Superseded, app.Risk.GetMethodology(v1).Status);
                Assert.NotEqual(app.Risk.GetMethodology(v1).MethodologySha256, app.Risk.GetMethodology(v2).MethodologySha256);
                var old = app.Risk.GetAssessment(a1);
                Assert.Equal(sha1, old.MethodologySha256);
                Assert.Equal(v1, old.MethodologyId);
                // A new assessment uses the new version.
                var a2 = app.Risk.StartAssessment(item);
                Assert.Equal(v2, app.Risk.GetAssessment(a2).MethodologyId);
            }
        }

        // ------------------------------------------------------------------ assessments

        [Fact]
        public void Assessment_result_is_the_engine_result_and_same_inputs_reproduce_it()
        {
            var w = RiskWorld.Create();
            var m = w.ApprovedMethodology();
            var a = w.SubmittedAssessment(w.Item("PRC-01"), 4, 2, null, RiskTrend.Increasing);
            var b = w.SubmittedAssessment(w.Item("PRC-02"), 4, 2, null, RiskTrend.Increasing);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var x = app.Risk.GetAssessment(a);
                var y = app.Risk.GetAssessment(b);
                // 4.00 High; control = 6 − (2 + untested 1)/2 = 4.50 High → C, 100 per cent testing.
                Assert.Equal(4.00m, x.InherentScore);
                Assert.Equal(4.50m, x.ControlScore);
                Assert.Equal("C", x.CellLabel);
                Assert.Equal(OverallRating.ExtremelyHigh, x.CalculatedRating);
                Assert.True(x.FullTesting);
                Assert.Equal(RbiaEngine.Version, x.EngineVersion);
                Assert.Equal(app.Risk.GetMethodology(m).MethodologySha256, x.MethodologySha256);
                Assert.Equal(x.MethodologySha256, y.MethodologySha256);
                Assert.Equal(x.CalculatedRating, y.CalculatedRating);
                Assert.Equal(x.Explanation, y.Explanation);
                Assert.Contains(x.Explanation, l => l.StartsWith("Operating effectiveness not tested"));
                Assert.Equal(x.InputsSha256, y.InputsSha256);
            }
        }

        [Fact]
        public void Incomplete_assessment_has_no_result_and_cannot_be_submitted()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            using (var app = RiskWorld.As(w.T.Auditor))
            {
                var id = app.Risk.StartAssessment(item);
                var d = app.Risk.GetAssessment(id);
                var input = new AssessmentInput { AsOfDate = DateTime.UtcNow.Date, DesignScore = 3 };
                input.Scores[d.Scores[0].FactorId] = new FactorScoreInput { Score = 3 };
                app.Risk.SaveAssessment(id, input, d.RowVersion);
                d = app.Risk.GetAssessment(id);
                Assert.Null(d.CalculatedRating);
                Assert.Null(d.InputsSha256);
                Assert.False(d.CanSubmit);
                Assert.Throws<ValidationFailedException>(() => app.Risk.SubmitAssessment(id, d.RowVersion));
                input.Scores[d.Scores[1].FactorId] = new FactorScoreInput { Score = 9 };
                Assert.Throws<ValidationFailedException>(() => app.Risk.SaveAssessment(id, input, d.RowVersion));
            }
        }

        [Fact]
        public void Assessment_approval_is_four_eyes_and_approved_assessments_are_immutable()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            var id = w.SubmittedAssessment(item, 3, 3, 3, preparer: w.T.Manager);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                Assert.False(app.Risk.GetAssessment(id).CanDecide);
                Denied(() => app.Risk.DecideAssessment(id, true, null, app.Risk.GetAssessment(id).RowVersion));
            }
            using (var app = RiskWorld.As(w.T.Auditor)) Denied(() => app.Risk.DecideAssessment(id, true, null, null));
            using (var app = RiskWorld.As(w.RiskManager)) Denied(() => app.Risk.DecideAssessment(id, true, null, null));
            using (var app = RiskWorld.As(w.T.ReviewerManager))
            {
                var rv = app.Risk.GetAssessment(id).RowVersion;
                Assert.Throws<ValidationFailedException>(() => app.Risk.DecideAssessment(id, false, null, rv));
                app.Risk.DecideAssessment(id, true, null, rv);
                var d = app.Risk.GetAssessment(id);
                Assert.Equal(AssessmentStatus.Approved, d.Status);
                Assert.Equal(OverallRating.High, d.EffectiveRating); // E
                Assert.Throws<ValidationFailedException>(() => RiskWorld.Save(app, id, 5, 1, 1));
            }
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var row = app.Risk.GetUniverse(w.T.EntityId).Items.Single();
                Assert.Equal(OverallRating.High, row.Rating);
                Assert.Equal("E", row.CellLabel);
                Assert.False(row.IsStale);
            }
        }

        [Fact]
        public void A_returned_assessment_goes_back_to_draft_with_the_reason()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var id = w.SubmittedAssessment(w.Item("PRC-01"), 3, 3, 3);
            using (var app = RiskWorld.As(w.T.Manager)) app.Risk.DecideAssessment(id, false, "Synthetic: rescore factor 4.", app.Risk.GetAssessment(id).RowVersion);
            using (var app = RiskWorld.As(w.T.Auditor))
            {
                var d = app.Risk.GetAssessment(id);
                Assert.Equal(AssessmentStatus.Draft, d.Status);
                Assert.Equal("Synthetic: rescore factor 4.", d.ReturnNote);
                Assert.True(d.CanEdit);
            }
        }

        // ------------------------------------------------------------------ overrides

        [Fact]
        public void Override_changes_nothing_until_another_approver_accepts_it_and_never_touches_the_calculated_rating()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            var id = w.ApprovedAssessment(item, 3, 3, 3); // E → High
            using (var app = RiskWorld.As(w.T.Auditor))
            {
                var rv = app.Risk.GetAssessment(id).RowVersion;
                Assert.Throws<ValidationFailedException>(() => app.Risk.ProposeOverride(id, OverallRating.High, "Same as calculated.", rv));
                Assert.Throws<ValidationFailedException>(() => app.Risk.ProposeOverride(id, OverallRating.VeryHigh, " ", rv));
                app.Risk.ProposeOverride(id, OverallRating.VeryHigh, "Synthetic: recent fraud at a peer branch.", rv);
                var d = app.Risk.GetAssessment(id);
                Assert.Equal(OverrideStatus.Pending, d.OverrideStatus);
                Assert.Equal(OverallRating.High, d.EffectiveRating);
                Assert.Equal(OverallRating.High, d.CalculatedRating);
                Assert.False(d.CanDecideOverride);
                Denied(() => app.Risk.DecideOverride(id, true, null, d.RowVersion));
            }
            using (var app = RiskWorld.As(w.T.Manager))
            {
                Assert.Equal(OverallRating.High, app.Risk.GetUniverse(w.T.EntityId).Items.Single().Rating);
                var rv = app.Risk.GetAssessment(id).RowVersion;
                Assert.Throws<ValidationFailedException>(() => app.Risk.DecideOverride(id, false, null, rv));
                app.Risk.DecideOverride(id, true, "Synthetic: agreed.", rv);
                var d = app.Risk.GetAssessment(id);
                Assert.Equal(OverrideStatus.Approved, d.OverrideStatus);
                Assert.Equal(OverallRating.VeryHigh, d.EffectiveRating);
                Assert.Equal(OverallRating.High, d.CalculatedRating);
                Assert.Equal("E", d.CellLabel);
                var row = app.Risk.GetUniverse(w.T.EntityId).Items.Single();
                Assert.Equal(OverallRating.VeryHigh, row.Rating);
                Assert.True(row.OverrideApplied);
                Assert.Equal(6, row.FrequencyMonths);
                Assert.Throws<ValidationFailedException>(() => app.Risk.ProposeOverride(id, OverallRating.Low, "Again.", d.RowVersion));
            }
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.RiskOverrideApproved, w.T.Manager));
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.RiskOverrideProposed, w.T.Auditor));
        }

        [Fact]
        public void A_pending_override_blocks_assessment_approval()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var id = w.SubmittedAssessment(w.Item("PRC-01"), 3, 3, 3);
            using (var app = RiskWorld.As(w.T.Auditor))
                app.Risk.ProposeOverride(id, OverallRating.Medium, "Synthetic reason.", app.Risk.GetAssessment(id).RowVersion);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                Assert.False(app.Risk.GetAssessment(id).CanDecide);
                Assert.Throws<ValidationFailedException>(() => app.Risk.DecideAssessment(id, true, null, app.Risk.GetAssessment(id).RowVersion));
                app.Risk.DecideOverride(id, false, "Synthetic: not justified.", app.Risk.GetAssessment(id).RowVersion);
                app.Risk.DecideAssessment(id, true, null, app.Risk.GetAssessment(id).RowVersion);
                Assert.Equal(OverallRating.High, app.Risk.GetAssessment(id).EffectiveRating);
            }
        }

        // ------------------------------------------------------------------ Risk Management vs Internal Audit

        [Fact]
        public void Risk_management_rating_is_separate_from_the_internal_audit_assessment()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            Guid risk;
            using (var app = RiskWorld.As(w.T.Auditor)) risk = app.Risk.AddRisk(item, new RiskEntryInput { Title = "Synthetic cash shortage risk", Category = "Operational" });
            using (var app = RiskWorld.As(w.T.Auditor))
            {
                Denied(() => app.Risk.SetRiskManagementRating(risk, RiskLevel.Low, "IA must not set this.", null));
            }
            using (var app = RiskWorld.As(w.RiskManager))
            {
                var rv = app.Risk.GetUniverseItem(item).Risks.Single().RowVersion;
                app.Risk.SetRiskManagementRating(risk, RiskLevel.Low, "Synthetic RM view.", rv);
                Assert.False(app.Risk.GetDashboard(w.T.EntityId).Header.Permissions.CanPrepare);
                Denied(() => app.Risk.StartAssessment(item));
                Denied(() => app.Risk.AddRisk(item, new RiskEntryInput { Title = "X" }));
                Denied(() => app.Risk.CreateMethodology(w.T.EntityId, MethodologyBasis.BankPolicy, "X"));
            }
            var id = w.ApprovedAssessment(item, 5, 1, 1); // C regardless of the RM rating
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var detail = app.Risk.GetUniverseItem(item);
                Assert.Equal(RiskLevel.Low, detail.Risks.Single().RmRating);
                Assert.Equal(OverallRating.ExtremelyHigh, app.Risk.GetAssessment(id).EffectiveRating);
                Denied(() => app.Risk.SetRiskManagementRating(risk, RiskLevel.High, "Manager is not RM.", null));
            }
        }

        // ------------------------------------------------------------------ permissions

        [Fact]
        public void Client_contributors_are_denied_and_read_only_reviewers_can_only_view()
        {
            var w = RiskWorld.Create();
            var m = w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            using (var app = RiskWorld.As(w.T.Client))
            {
                Denied(() => app.Risk.GetDashboard(w.T.EntityId));
                Denied(() => app.Risk.GetUniverse(w.T.EntityId));
                Denied(() => app.Risk.GetMethodology(m));
                Denied(() => app.Risk.GetUniverseItem(item));
                Assert.DoesNotContain(app.Risk.ListEntities(), e => e.EntityId == w.T.EntityId);
            }
            using (var app = RiskWorld.As(w.ReadOnly))
            {
                var dash = app.Risk.GetDashboard(w.T.EntityId);
                Assert.False(dash.Header.Permissions.CanPrepare || dash.Header.Permissions.CanApprove || dash.Header.Permissions.CanPublish);
                Assert.NotNull(app.Risk.GetMethodology(m));
                Denied(() => app.Risk.CreateUniverseItem(w.T.EntityId, new UniverseItemInput { Kind = UniverseItemKind.Process, Code = "X", Name = "X" }));
                Denied(() => app.Risk.StartAssessment(item));
                Denied(() => app.Risk.CreateControl(w.T.EntityId, new ControlInput { Code = "X", Title = "X", ControlType = ControlType.Preventive, Nature = ControlNature.Manual }));
                Denied(() => app.Risk.CreatePlan(w.T.EntityId, new PlanInput { Title = "X", PeriodStart = new DateTime(2027, 4, 1), PeriodEnd = new DateTime(2028, 3, 31) }));
            }
        }

        [Fact]
        public void Controls_need_approval_by_someone_other_than_their_creator()
        {
            var w = RiskWorld.Create();
            Guid control;
            using (var app = RiskWorld.As(w.T.Manager))
            {
                control = app.Risk.CreateControl(w.T.EntityId, new ControlInput { Code = "CTL-01", Title = "Synthetic dual custody of cash", ControlType = ControlType.Preventive, Nature = ControlNature.Manual });
                var c = app.Risk.GetControls(w.T.EntityId).Controls.Single();
                Assert.False(c.CanApprove);
                Denied(() => app.Risk.ApproveControl(control, c.RowVersion));
                Assert.Throws<ValidationFailedException>(() => app.Risk.CreateControl(w.T.EntityId, new ControlInput { Code = "CTL-01", Title = "Duplicate", ControlType = ControlType.Detective, Nature = ControlNature.Manual }));
            }
            using (var app = RiskWorld.As(w.T.Auditor)) Denied(() => app.Risk.ApproveControl(control, null));
            using (var app = RiskWorld.As(w.T.ReviewerManager))
            {
                app.Risk.ApproveControl(control, app.Risk.GetControls(w.T.EntityId).Controls.Single().RowVersion);
                var c = app.Risk.GetControls(w.T.EntityId).Controls.Single();
                Assert.Equal(ControlStatus.Approved, c.Status);
                Assert.Throws<ValidationFailedException>(() => app.Risk.UpdateControl(control, new ControlInput { Code = "CTL-01", Title = "Changed", ControlType = ControlType.Preventive, Nature = ControlNature.Manual }, c.RowVersion));
            }
        }

        [Fact]
        public void Coverage_must_reference_an_engagement_of_the_same_entity_and_drives_the_due_date()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            var engagement = TestWorld.CreateEngagement(w.T);
            Guid sfbEngagement;
            using (var app = RiskWorld.As(w.T.Manager))
            {
                sfbEngagement = TestWorld.CreateEngagement(w.T, entityId: w.SfbEntity);
                Assert.Throws<ValidationFailedException>(() => app.Risk.RecordCoverage(item, new CoverageInput
                {
                    EngagementId = sfbEngagement, PeriodFrom = new DateTime(2025, 1, 1), PeriodTo = new DateTime(2025, 3, 31), CompletedOn = new DateTime(2025, 4, 30)
                }));
                app.Risk.RecordCoverage(item, new CoverageInput { EngagementId = engagement, PeriodFrom = new DateTime(2025, 1, 1), PeriodTo = new DateTime(2025, 3, 31), CompletedOn = new DateTime(2025, 4, 30) });
            }
            w.ApprovedAssessment(item, 3, 3, 3); // High → 12 months
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var row = app.Risk.GetUniverse(w.T.EntityId).Items.Single();
                Assert.Equal(new DateTime(2025, 4, 30), row.LastAudited);
                Assert.Equal(12, row.FrequencyMonths);
                Assert.Equal(new DateTime(2026, 4, 30), row.DueDate);
                Assert.True(row.IsOverdue);
            }
        }

        // ------------------------------------------------------------------ Annual Audit Plan

        private static Guid NewPlan(RiskWorld w)
        {
            using (var app = RiskWorld.As(w.T.Manager))
                return app.Risk.CreatePlan(w.T.EntityId, new PlanInput { Title = "Synthetic AAP 2027-28", PeriodStart = new DateTime(2027, 4, 1), PeriodEnd = new DateTime(2028, 3, 31) });
        }

        [Fact]
        public void Plan_generation_is_deterministic_and_explains_each_item()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var c = w.Item("PRC-01");
            var g = w.Item("PRC-02");
            var never = w.Item("PRC-03");
            w.ApprovedAssessment(c, 5, 1, 1); // C → Q1, 100 per cent testing
            w.ApprovedAssessment(g, 1, 4, 4); // G → Low, 36 months
            w.ApprovedAssessment(never, 3, 3, 3);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                // G was audited recently, so it is not due within the plan period.
                app.Risk.RecordCoverage(g, new CoverageInput { PeriodFrom = new DateTime(2026, 1, 1), PeriodTo = new DateTime(2026, 3, 31), CompletedOn = new DateTime(2026, 5, 15) });
            }
            var plan = NewPlan(w);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                app.Risk.GeneratePlan(plan, app.Risk.GetPlan(plan).RowVersion);
                var first = app.Risk.GetPlan(plan);
                app.Risk.GeneratePlan(plan, first.RowVersion);
                var second = app.Risk.GetPlan(plan);
                string Shape(PlanDetail p) => string.Join("\n", p.Items.Select(i => i.ItemCode + "|" + i.Rating + "|" + i.CellLabel + "|" + i.DueDate?.ToString("yyyy-MM-dd") + "|Q" + i.Quarter + "|" + i.Included + "|" + i.Rationale));
                Assert.Equal(Shape(first), Shape(second));
                Assert.Equal(new[] { "PRC-01", "PRC-02", "PRC-03" }, second.Items.Select(i => i.ItemCode));
                var ci = second.Items[0];
                Assert.True(ci.Included);
                Assert.Equal(1, ci.Quarter);
                Assert.Contains("100 per cent", ci.Rationale);
                var gi = second.Items[1];
                Assert.False(gi.Included);
                Assert.Equal(new DateTime(2029, 5, 15), gi.DueDate);
                Assert.Contains("Not due by 2028-03-31", gi.Rationale);
                var ni = second.Items[2];
                Assert.True(ni.Included);
                Assert.Contains("Never audited", ni.Rationale);
                Assert.Empty(second.Gaps);
            }
        }

        [Fact]
        public void Unassessed_items_block_plan_submission()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            w.ApprovedAssessment(w.Item("PRC-01"), 3, 3, 3);
            w.Item("PRC-02");
            var plan = NewPlan(w);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                app.Risk.GeneratePlan(plan, app.Risk.GetPlan(plan).RowVersion);
                var d = app.Risk.GetPlan(plan);
                Assert.Contains(d.Gaps, g => g.Contains("PRC-02") && g.Contains("para 13"));
                Assert.False(d.CanSubmit);
                Assert.Throws<ValidationFailedException>(() => app.Risk.SubmitPlan(plan, d.RowVersion));
                var item = d.Items.Single(i => i.ItemCode == "PRC-02");
                Assert.Throws<ValidationFailedException>(() => app.Risk.UpdatePlanItem(plan, item.Id, 2, false, "Try to exclude.", d.RowVersion));
            }
        }

        [Fact]
        public void Plan_publication_needs_a_different_partner_and_a_board_reference_and_then_the_plan_is_frozen()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            w.ApprovedAssessment(w.Item("PRC-01"), 3, 3, 3);
            var plan = NewPlan(w);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                app.Risk.GeneratePlan(plan, app.Risk.GetPlan(plan).RowVersion);
                var d = app.Risk.GetPlan(plan);
                Assert.Throws<ValidationFailedException>(() => app.Risk.UpdatePlanItem(plan, d.Items[0].Id, 3, true, " ", d.RowVersion));
                app.Risk.UpdatePlanItem(plan, d.Items[0].Id, 3, true, "Synthetic: align with branch inspection calendar.", d.RowVersion);
                d = app.Risk.GetPlan(plan);
                Assert.Equal(3, d.Items[0].Quarter);
                Assert.Equal("Synthetic: align with branch inspection calendar.", d.Items[0].ChangeNote);
                app.Risk.SubmitPlan(plan, d.RowVersion);
                Denied(() => app.Risk.DecidePlan(plan, true, "X", DateTime.UtcNow.Date, null, app.Risk.GetPlan(plan).RowVersion));
            }
            using (var app = RiskWorld.As(w.T.Partner))
            {
                var rv = app.Risk.GetPlan(plan).RowVersion;
                Assert.True(app.Risk.GetPlan(plan).CanPublish);
                Assert.Throws<ValidationFailedException>(() => app.Risk.DecidePlan(plan, true, null, null, null, rv));
                app.Risk.DecidePlan(plan, true, RiskWorld.SyntheticBoardRef, DateTime.UtcNow.Date, null, rv);
                var d = app.Risk.GetPlan(plan);
                Assert.Equal(PlanStatus.Published, d.Status);
                Assert.Equal(RiskWorld.SyntheticBoardRef, d.BoardApprovalReference);
                Assert.Throws<ValidationFailedException>(() => app.Risk.GeneratePlan(plan, d.RowVersion));
                Assert.Throws<ValidationFailedException>(() => app.Risk.UpdatePlanItem(plan, d.Items[0].Id, 1, true, "Change after publication.", d.RowVersion));
            }
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.AuditPlanPublished, w.T.Partner));
        }

        [Fact]
        public void A_partner_who_submitted_the_plan_cannot_publish_it()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            w.ApprovedAssessment(w.Item("PRC-01"), 3, 3, 3);
            Guid plan;
            using (var app = RiskWorld.As(w.T.Partner))
            {
                plan = app.Risk.CreatePlan(w.T.EntityId, new PlanInput { Title = "Synthetic AAP", PeriodStart = new DateTime(2027, 4, 1), PeriodEnd = new DateTime(2028, 3, 31) });
                app.Risk.GeneratePlan(plan, app.Risk.GetPlan(plan).RowVersion);
                app.Risk.SubmitPlan(plan, app.Risk.GetPlan(plan).RowVersion);
                Assert.False(app.Risk.GetPlan(plan).CanPublish);
                Denied(() => app.Risk.DecidePlan(plan, true, RiskWorld.SyntheticBoardRef, DateTime.UtcNow.Date, null, app.Risk.GetPlan(plan).RowVersion));
            }
        }

        [Fact]
        public void A_plan_generated_before_an_assessment_changed_must_be_regenerated()
        {
            var w = RiskWorld.Create();
            w.ApprovedMethodology();
            var item = w.Item("PRC-01");
            w.ApprovedAssessment(item, 3, 3, 3);
            var plan = NewPlan(w);
            using (var app = RiskWorld.As(w.T.Manager)) app.Risk.GeneratePlan(plan, app.Risk.GetPlan(plan).RowVersion);
            w.ApprovedAssessment(item, 5, 1, 1);
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var d = app.Risk.GetPlan(plan);
                Assert.Contains(d.Gaps, g => g.Contains("changed after generation"));
                Assert.Throws<ValidationFailedException>(() => app.Risk.SubmitPlan(plan, d.RowVersion));
                app.Risk.GeneratePlan(plan, d.RowVersion);
                Assert.Equal("C", app.Risk.GetPlan(plan).Items.Single().CellLabel);
            }
        }

        // ------------------------------------------------------------------ programmes

        [Fact]
        public void Programme_needs_a_team_member_to_prepare_and_the_lead_to_approve_with_verified_citations_only()
        {
            var w = RiskWorld.Create();
            var engagement = TestWorld.CreateEngagement(w.T);
            var item = w.Item("PRC-01");
            using (var app = RiskWorld.As(w.T.Manager)) app.Engagements.AddTeamMember(engagement, w.T.Auditor, EngagementRole.Auditor);
            Guid programme;
            using (var app = RiskWorld.As(w.T.Auditor))
            {
                programme = app.Risk.CreateProgramme(engagement, "Synthetic cash programme", "Synthetic objectives.");
                Assert.Throws<ValidationFailedException>(() => app.Risk.AddProgrammeStep(programme, new ProgrammeStepInput { Area = "Cash", Procedure = "Count.", ClauseIds = new[] { Guid.NewGuid() } }));
                app.Risk.AddProgrammeStep(programme, new ProgrammeStepInput { Area = "Cash", Procedure = "Count the synthetic cash.", UniverseItemId = item });
                Denied(() => app.Risk.ApproveProgramme(programme, null));
            }
            using (var app = RiskWorld.As(w.T.OutsideAuditor))
            {
                Denied(() => app.Risk.GetProgrammes(engagement));
                Denied(() => app.Risk.CreateProgramme(engagement, "X", null));
                Denied(() => app.Risk.AddProgrammeStep(programme, new ProgrammeStepInput { Area = "X", Procedure = "X" }));
            }
            using (var app = RiskWorld.As(w.T.Client)) Denied(() => app.Risk.GetProgrammes(engagement));
            using (var app = RiskWorld.As(w.T.Manager))
            {
                var p = app.Risk.GetProgrammes(engagement).Programmes.Single();
                Assert.True(p.CanApprove);
                Assert.Equal("PRC-01 Synthetic PRC-01", p.Steps.Single().UniverseItem);
                app.Risk.ApproveProgramme(programme, p.RowVersion);
                Assert.Equal(ProgrammeStatus.Approved, app.Risk.GetProgrammes(engagement).Programmes.Single().Status);
            }
            using (var app = RiskWorld.As(w.T.Auditor))
                Assert.Throws<ValidationFailedException>(() => app.Risk.AddProgrammeStep(programme, new ProgrammeStepInput { Area = "X", Procedure = "X" }));
        }

        [Fact]
        public void Programme_step_cannot_reference_another_entitys_universe_item()
        {
            var w = RiskWorld.Create();
            var engagement = TestWorld.CreateEngagement(w.T);
            Guid sfbItem;
            using (var app = RiskWorld.As(w.T.Manager))
            {
                sfbItem = app.Risk.CreateUniverseItem(w.SfbEntity, new UniverseItemInput { Kind = UniverseItemKind.Process, Code = "SFB-01", Name = "Synthetic SFB item" });
                var programme = app.Risk.CreateProgramme(engagement, "Synthetic", null);
                Assert.Throws<ValidationFailedException>(() => app.Risk.AddProgrammeStep(programme, new ProgrammeStepInput { Area = "X", Procedure = "X", UniverseItemId = sfbItem }));
            }
        }
    }
}
