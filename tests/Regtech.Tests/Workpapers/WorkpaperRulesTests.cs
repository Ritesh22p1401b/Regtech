using System;
using System.Collections.Generic;
using System.Linq;
using Regtech.Domain.Entities;
using Regtech.Domain.Workpapers;
using Xunit;

namespace Regtech.Tests.Workpapers
{
    /// <summary>
    /// Phase 8: sampling, results, exception rules, the physical-verification guard and the concurrent-auditor rotation rules are
    /// pure and deterministic. No database; synthetic inputs only.
    /// </summary>
    public class WorkpaperRulesTests
    {
        // ------------------------------------------------------------------ sampling

        [Fact]
        public void Seeded_sample_is_reproducible_distinct_sorted_and_in_range()
        {
            var a = SamplingEngine.Select(5000, 60, 424242);
            var b = SamplingEngine.Select(5000, 60, 424242);
            Assert.Equal(a, b);
            Assert.Equal(60, a.Count);
            Assert.Equal(60, a.Distinct().Count());
            Assert.Equal(a.OrderBy(x => x), a);
            Assert.All(a, x => Assert.InRange(x, 1, 5000));
            Assert.NotEqual(a, SamplingEngine.Select(5000, 60, 424243));
        }

        [Fact]
        public void Seeded_sample_matches_the_pinned_output_of_this_engine_version()
        {
            // Regression pin: if this changes, the algorithm changed and SamplingEngine.Version must be bumped.
            Assert.Equal("seeded-sha256-1", SamplingEngine.Version);
            Assert.Equal(Pinned, string.Join(",", SamplingEngine.Select(1000, 10, 20261129)));
        }

        // Output of seeded-sha256-1 for (population 1000, sample 10, seed 20261129), recorded when the engine was written.
        private const string Pinned = "16,50,296,320,443,666,712,741,968,995";

        [Fact]
        public void Sample_equal_to_population_selects_every_item()
        {
            Assert.Equal(Enumerable.Range(1, 25), SamplingEngine.Select(25, 25, 7));
            Assert.Equal(Enumerable.Range(1, 40), SamplingEngine.Full(40));
        }

        [Fact]
        public void Every_item_can_be_selected_and_selection_is_roughly_uniform()
        {
            var counts = new int[11];
            for (var seed = 0; seed < 3000; seed++)
                foreach (var x in SamplingEngine.Select(10, 1, seed)) counts[x]++;
            for (var i = 1; i <= 10; i++) Assert.InRange(counts[i], 220, 380); // expected 300 each
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(10, 0)]
        [InlineData(10, 11)]
        [InlineData(10, 2001)]
        public void Invalid_sampling_requests_are_refused(int population, int sample)
        {
            Assert.Throws<ArgumentException>(() => SamplingEngine.Select(population, sample, 1));
        }

        [Fact]
        public void Full_testing_has_a_manual_testing_limit()
        {
            Assert.Throws<ArgumentException>(() => SamplingEngine.Full(SamplingEngine.MaxSample + 1));
        }

        // ------------------------------------------------------------------ results

        [Theory]
        [InlineData("100.00", "100.00", "0", SampleResult.Pass)]
        [InlineData("100.00", "100.01", "0", SampleResult.Exception)]
        [InlineData("100.00", "100.50", "0.50", SampleResult.Pass)]
        [InlineData("100.00", "99.49", "0.50", SampleResult.Exception)]
        public void Value_comparison_uses_the_tolerance(string expected, string observed, string tolerance, SampleResult result)
        {
            Assert.Equal(result, WorkpaperRules.Compare(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
                decimal.Parse(observed, System.Globalization.CultureInfo.InvariantCulture), decimal.Parse(tolerance, System.Globalization.CultureInfo.InvariantCulture)));
        }

        private static WorkpaperSampleItem Item(int seq, SampleResult r, decimal? exp = null, decimal? obs = null) =>
            new WorkpaperSampleItem { Sequence = seq, PopulationIndex = seq * 3, ItemReference = "SYN-" + seq, Result = r, ExpectedAmount = exp, ObservedAmount = obs };

        [Fact]
        public void Conclusion_is_deterministic_and_order_independent()
        {
            var items = new[] { Item(1, SampleResult.Pass), Item(2, SampleResult.Exception, 10m, 12m), Item(3, SampleResult.Pass), Item(4, SampleResult.NotApplicable) };
            var c1 = WorkpaperRules.Conclude(items);
            var c2 = WorkpaperRules.Conclude(Enumerable.Reverse(items));
            Assert.Equal(WorkpaperOutcome.ExceptionsNoted, c1.Outcome);
            Assert.Equal(3, c1.TestedCount);
            Assert.Equal(1, c1.ExceptionCount);
            Assert.Equal(1, c1.NotApplicableCount);
            Assert.Equal(33.33m, c1.ExceptionRatePercent);
            Assert.Equal(c1.InputsSha256, c2.InputsSha256);
            Assert.Equal(c1.Lines, c2.Lines);
            Assert.Matches("^[0-9a-f]{64}$", c1.InputsSha256);
        }

        [Fact]
        public void Conclusion_hash_changes_when_any_result_or_amount_changes()
        {
            var baseline = WorkpaperRules.Conclude(new[] { Item(1, SampleResult.Pass, 5m, 5m) }).InputsSha256;
            Assert.NotEqual(baseline, WorkpaperRules.Conclude(new[] { Item(1, SampleResult.Exception, 5m, 5m) }).InputsSha256);
            Assert.NotEqual(baseline, WorkpaperRules.Conclude(new[] { Item(1, SampleResult.Pass, 5m, 6m) }).InputsSha256);
        }

        [Fact]
        public void Conclusion_is_incomplete_until_every_item_has_a_result()
        {
            Assert.Equal(WorkpaperOutcome.Incomplete, WorkpaperRules.Conclude(new WorkpaperSampleItem[0]).Outcome);
            Assert.Equal(WorkpaperOutcome.Incomplete, WorkpaperRules.Conclude(new[] { Item(1, SampleResult.Pass), Item(2, SampleResult.NotTested) }).Outcome);
            Assert.Equal(WorkpaperOutcome.Incomplete, WorkpaperRules.Conclude(new[] { Item(1, SampleResult.NotApplicable) }).Outcome);
            Assert.Equal(WorkpaperOutcome.NoExceptions, WorkpaperRules.Conclude(new[] { Item(1, SampleResult.Pass) }).Outcome);
        }

        // ------------------------------------------------------------------ exceptions

        private static WorkpaperException Ex(ExceptionSeverity s, ExceptionDisposition d, bool suspected = false, string note = "Synthetic note.", string reference = null, DateTime? date = null) =>
            new WorkpaperException { Description = "Synthetic exception", Severity = s, Disposition = d, SuspectedIrregularity = suspected, DispositionNote = note, DispositionReference = reference, DispositionDate = date };

        [Fact]
        public void Disposition_rules_follow_paras_22_and_24()
        {
            var day = new DateTime(2026, 9, 1);
            Assert.NotEmpty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Minor, ExceptionDisposition.Open)));
            Assert.Empty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Minor, ExceptionDisposition.RectifiedOnSpot)));
            Assert.NotEmpty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Major, ExceptionDisposition.RectifiedOnSpot)));      // para 22: major goes to HO / controlling office
            Assert.NotEmpty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Major, ExceptionDisposition.ReportedToControllingOffice)));
            Assert.Empty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Major, ExceptionDisposition.ReportedToControllingOffice, reference: "SYN-CO-1", date: day)));
            Assert.NotEmpty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Major, ExceptionDisposition.ReportedToControllingOffice, true, reference: "SYN-CO-1", date: day))); // para 24
            Assert.Empty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Major, ExceptionDisposition.ReferredForInvestigation, true, date: day)));
            Assert.NotEmpty(WorkpaperRules.DispositionProblems(Ex(ExceptionSeverity.Minor, ExceptionDisposition.NotAnException, note: null)));
        }

        [Fact]
        public void Rule_text_never_labels_an_exception_as_fraud()
        {
            var texts = new List<string>();
            foreach (ExceptionSeverity s in Enum.GetValues(typeof(ExceptionSeverity)))
                foreach (ExceptionDisposition d in Enum.GetValues(typeof(ExceptionDisposition)))
                    foreach (var suspected in new[] { false, true })
                        texts.AddRange(WorkpaperRules.DispositionProblems(Ex(s, d, suspected, note: null)));
            Assert.NotEmpty(texts);
            Assert.DoesNotContain(texts, t => t.IndexOf("fraud", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        // ------------------------------------------------------------------ physical-verification guard

        [Theory]
        [InlineData("Cash in the vault was physically verified and agreed to the cash book.")]
        [InlineData("We counted the cash at close of business.")]
        [InlineData("The cash was counted and found correct.")]
        [InlineData("The auditor inspected the securities held in the safe.")]
        [InlineData("Physical verification of stock was carried out on 12 August.")]
        [InlineData("A site visit confirmed the project progress.")]
        [InlineData("A surprise check of the vault found no difference.")]
        [InlineData("Collateral verified physically at the godown.")]
        // Deliberately conservative: even a mention of physical verification is refused in an AI draft; the page shows the auditor's own record.
        [InlineData("The physical verification record is not part of the uploaded documents.")]
        public void Physical_verification_claims_are_detected(string text)
        {
            Assert.True(WorkpaperRules.ClaimsPhysicalVerification(text));
        }

        [Theory]
        [InlineData("The sanction letter for account SYN-001 is signed within delegated authority.")]
        [InlineData("Ten sampled vouchers agree to the general ledger; two differences were recorded as exceptions.")]
        [InlineData("Accounted entries in the parking account were reconciled by the branch.")]
        public void Document_descriptions_are_not_flagged(string text)
        {
            Assert.False(WorkpaperRules.ClaimsPhysicalVerification(text));
        }

        // ------------------------------------------------------------------ concurrent-auditor rules (para 14, 15, 18)

        private static readonly Guid U1 = new Guid("00000000-0000-0000-0000-0000000000a1");
        private static readonly Guid U2 = new Guid("00000000-0000-0000-0000-0000000000a2");
        private static readonly DateTime AsOf = new DateTime(2026, 11, 29);

        private static ConcurrentAuditor Auditor(AuditorKind kind, DateTime? dob = null, Guid? home = null, bool director = false) =>
            new ConcurrentAuditor { Id = Guid.NewGuid(), Name = "Synthetic auditor", Kind = kind, DateOfBirth = dob, HomeBusinessUnitId = home, PartnerIsBankDirector = director };

        private static AuditorAssignment A(Guid unit, string from, string to) => new AuditorAssignment
        {
            Id = Guid.NewGuid(), BusinessUnitId = unit, StartDate = DateTime.Parse(from, System.Globalization.CultureInfo.InvariantCulture),
            EndDate = to == null ? (DateTime?)null : DateTime.Parse(to, System.Globalization.CultureInfo.InvariantCulture)
        };

        private static ConcurrentAuditPolicy Policy(int breakMonths) => new ConcurrentAuditPolicy { PolicyReference = "SYNTHETIC-ACB-CA-POLICY", TenureBreakMonths = breakMonths };

        private static IReadOnlyList<RuleResult> Run(ConcurrentAuditor a, ConcurrentAuditPolicy p, params AuditorAssignment[] x) =>
            ConcurrentAuditRules.Evaluate(EntityCategory.CommercialBank, a, x, p, AsOf);

        private static IEnumerable<RuleResult> Violations(IEnumerable<RuleResult> r, string code) => r.Where(x => x.Severity == RuleSeverity.Violation && x.Code == code);

        [Fact]
        public void Limits_are_the_para_18_values()
        {
            Assert.Equal(5, ConcurrentAuditRules.ExternalTenureYears);
            Assert.Equal(3, ConcurrentAuditRules.UnitTenureYears);
            Assert.Equal(70, ConcurrentAuditRules.RetiredStaffMaxAge);
        }

        [Fact]
        public void External_tenure_of_exactly_five_years_is_allowed_and_one_day_more_is_a_violation()
        {
            var firm = Auditor(AuditorKind.ExternalFirm);
            // Rotating between branches every 2 years keeps para 18(2) clean, so only 18(1) is measured.
            var ok = Run(firm, Policy(12), A(U1, "2020-04-01", "2022-03-31"), A(U2, "2022-04-01", "2025-03-31"));
            Assert.Empty(Violations(ok, "CA-18-1"));
            var over = Run(firm, Policy(12), A(U1, "2020-04-01", "2022-03-31"), A(U2, "2022-04-01", "2025-04-01"));
            var v = Assert.Single(Violations(over, "CA-18-1"));
            Assert.Equal(new DateTime(2025, 4, 1), v.Date);
        }

        [Fact]
        public void A_gap_of_at_least_the_policy_break_ends_continuous_tenure()
        {
            var firm = Auditor(AuditorKind.ExternalFirm);
            var u = new[] { A(U1, "2018-04-01", "2021-03-31"), A(U2, "2022-04-01", "2024-03-31") }; // 12-month gap, 5 years of work over 6
            Assert.Empty(Violations(Run(firm, Policy(12), u), "CA-18-1"));               // gap of 12 months breaks continuity
            Assert.Single(Violations(Run(firm, Policy(13), u), "CA-18-1"));              // 13-month rule: still continuous, 6 years
        }

        [Fact]
        public void Without_a_policy_no_gap_breaks_continuity_and_a_warning_is_given()
        {
            var firm = Auditor(AuditorKind.ExternalFirm);
            var r = Run(firm, null, A(U1, "2018-04-01", "2019-03-31"), A(U2, "2022-04-01", "2023-06-30"));
            Assert.Single(Violations(r, "CA-18-1"));
            Assert.Contains(r, x => x.Code == "CA-POLICY" && x.Severity == RuleSeverity.Warning);
        }

        [Fact]
        public void Same_unit_beyond_three_years_is_a_violation_for_every_kind_of_auditor()
        {
            foreach (var kind in new[] { AuditorKind.ExternalFirm, AuditorKind.BankStaff, AuditorKind.RetiredBankStaff })
            {
                var a = Auditor(kind, dob: kind == AuditorKind.RetiredBankStaff ? new DateTime(1962, 1, 1) : (DateTime?)null, home: kind == AuditorKind.BankStaff ? U2 : (Guid?)null);
                Assert.Empty(Violations(Run(a, Policy(12), A(U1, "2023-01-01", "2025-12-31")), "CA-18-2"));
                var v = Assert.Single(Violations(Run(a, Policy(12), A(U1, "2023-01-01", "2026-01-01")), "CA-18-2"));
                Assert.Equal(U1, v.UnitId);
            }
        }

        [Fact]
        public void Back_to_back_assignments_to_the_same_unit_are_one_continuous_period()
        {
            var a = Auditor(AuditorKind.ExternalFirm);
            var r = Run(a, Policy(6), A(U1, "2022-04-01", "2023-03-31"), A(U1, "2023-04-01", "2024-03-31"), A(U1, "2024-04-01", "2025-06-30"));
            Assert.Single(Violations(r, "CA-18-2"));
        }

        [Fact]
        public void Open_ended_assignment_is_measured_to_the_as_of_date_and_a_planned_breach_is_flagged()
        {
            var a = Auditor(AuditorKind.ExternalFirm);
            var open = Run(a, Policy(12), A(U1, "2023-11-29", null));      // 3 years and one day by 2026-11-29 (inclusive)
            Assert.Single(Violations(open, "CA-18-2"));
            var planned = Run(a, Policy(12), A(U1, "2025-01-01", "2028-06-30"));
            var v = Assert.Single(Violations(planned, "CA-18-2"));
            Assert.True(v.Planned);
            Assert.Equal(new DateTime(2028, 1, 1), v.Date);
        }

        [Fact]
        public void Retired_staff_over_seventy_is_a_violation_and_date_of_birth_is_required()
        {
            var dob = new DateTime(1956, 6, 15);                      // 70th birthday 2026-06-15
            Assert.Empty(Violations(Run(Auditor(AuditorKind.RetiredBankStaff, dob), Policy(12), A(U1, "2026-01-01", "2026-06-15")), "CA-18-3"));
            var v = Assert.Single(Violations(Run(Auditor(AuditorKind.RetiredBankStaff, dob), Policy(12), A(U1, "2026-01-01", "2026-06-16")), "CA-18-3"));
            Assert.Equal(new DateTime(2026, 6, 16), v.Date);
            Assert.Single(Violations(Run(Auditor(AuditorKind.RetiredBankStaff), Policy(12), A(U1, "2026-01-01", "2026-03-31")), "CA-18-3"));
            Assert.Empty(Violations(Run(Auditor(AuditorKind.ExternalFirm), Policy(12), A(U1, "2026-01-01", "2026-03-31")), "CA-18-3"));
        }

        [Fact]
        public void Partner_director_conflict_and_own_unit_assignment_are_violations()
        {
            Assert.Single(Violations(Run(Auditor(AuditorKind.ExternalFirm, director: true), Policy(12), A(U1, "2026-04-01", "2026-09-30")), "CA-14"));
            Assert.Single(Violations(Run(Auditor(AuditorKind.BankStaff, home: U1), Policy(12), A(U1, "2026-04-01", "2026-09-30")), "CA-15"));
            Assert.Empty(Violations(Run(Auditor(AuditorKind.BankStaff, home: U2), Policy(12), A(U1, "2026-04-01", "2026-09-30")), "CA-15"));
            Assert.Contains(Run(Auditor(AuditorKind.BankStaff), Policy(12), A(U1, "2026-04-01", "2026-09-30")), x => x.Code == "CA-15" && x.Severity == RuleSeverity.Warning);
        }

        [Fact]
        public void A_compliant_rotation_has_no_violations()
        {
            var firm = Auditor(AuditorKind.ExternalFirm);
            var r = Run(firm, Policy(12), A(U1, "2023-04-01", "2025-03-31"), A(U2, "2025-04-01", "2027-03-31"));
            Assert.DoesNotContain(r, x => x.Severity == RuleSeverity.Violation);
        }

        [Theory]
        [InlineData(EntityCategory.SmallFinanceBank)]
        [InlineData(EntityCategory.PaymentsBank)]
        [InlineData(EntityCategory.LocalAreaBank)]
        [InlineData(EntityCategory.UrbanCooperativeBank)]
        [InlineData(EntityCategory.Nbfc)]
        public void Rules_are_not_applied_outside_commercial_banks(EntityCategory category)
        {
            var r = ConcurrentAuditRules.Evaluate(category, Auditor(AuditorKind.ExternalFirm, director: true), new[] { A(U1, "2010-01-01", "2026-01-01") }, null, AsOf);
            var only = Assert.Single(r);
            Assert.Equal(RuleSeverity.Info, only.Severity);
            Assert.False(ConcurrentAuditRules.Applies(category));
        }

        [Fact]
        public void Starter_covers_the_fourteen_para_11_areas_without_invented_content()
        {
            var s = ConcurrentAuditStarter.Procedures;
            Assert.Equal(Enumerable.Range(1, 14), s.Select(p => p.Item));
            Assert.Equal(14, s.Select(p => p.Code).Distinct().Count());
            Assert.True(s.Single(p => p.Item == 1).Physical);
            Assert.True(s.Single(p => p.Item == 2).Physical);
            Assert.Equal(2, s.Count(p => p.Physical));
            Assert.All(s, p => Assert.Contains("para 11(" + p.Item + ")", p.Source));
        }
    }
}
