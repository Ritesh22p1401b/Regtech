using System;
using System.Collections.Generic;
using System.Linq;
using Regtech.Domain.Entities;
using Regtech.Domain.Risk;
using Xunit;

namespace Regtech.Tests.Risk
{
    /// <summary>
    /// Phase 7: the RBIA calculation is pure, deterministic, versioned and explainable. No database; synthetic inputs only.
    /// </summary>
    public class RbiaEngineTests
    {
        private static readonly Guid F1 = new Guid("00000000-0000-0000-0000-000000000001");
        private static readonly Guid F2 = new Guid("00000000-0000-0000-0000-000000000002");
        private static readonly Guid F3 = new Guid("00000000-0000-0000-0000-000000000003");

        private static EngineMethodology Rbi(params (Guid Id, int Weight)[] factors) => new EngineMethodology
        {
            Factors = (factors.Length == 0 ? new[] { (F1, 1) } : factors).Select(f => new EngineFactor(f.Item1, "Factor " + f.Item1.ToString().Last(), f.Item2)).ToList(),
            Cells = RbiaTemplates.Para17Cells,
            InherentLowMax = RbiaTemplates.DefaultLowMax, InherentMediumMax = RbiaTemplates.DefaultMediumMax,
            ControlLowMax = RbiaTemplates.DefaultLowMax, ControlMediumMax = RbiaTemplates.DefaultMediumMax,
            DesignWeight = 1, OperatingWeight = 1, UntestedOperatingScore = 1
        };

        private static EngineInput Input(int score, int design, int? operating, RiskTrend trend = RiskTrend.Stable) =>
            new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = score }, DesignScore = design, OperatingScore = operating, Trend = trend };

        [Fact]
        public void Para17_cells_are_exactly_the_published_matrix()
        {
            // RBI (Commercial Banks - Internal Audit Function) Directions, 2026, para 17, as read on 2026-11-29.
            var expected = new[]
            {
                ("A", RiskLevel.High, RiskLevel.Low, OverallRating.High), ("B", RiskLevel.High, RiskLevel.Medium, OverallRating.VeryHigh),
                ("C", RiskLevel.High, RiskLevel.High, OverallRating.ExtremelyHigh), ("D", RiskLevel.Medium, RiskLevel.Low, OverallRating.Medium),
                ("E", RiskLevel.Medium, RiskLevel.Medium, OverallRating.High), ("F", RiskLevel.Medium, RiskLevel.High, OverallRating.VeryHigh),
                ("G", RiskLevel.Low, RiskLevel.Low, OverallRating.Low), ("H", RiskLevel.Low, RiskLevel.Medium, OverallRating.Medium),
                ("I", RiskLevel.Low, RiskLevel.High, OverallRating.High)
            };
            Assert.Equal(expected, RbiaTemplates.Para17Cells.Select(c => (c.Label, c.Inherent, c.Control, c.Rating)));
            Assert.Equal(new[] { "C" }, RbiaTemplates.Para17Cells.Where(c => c.FullTesting).Select(c => c.Label));
            Assert.Equal(new[] { "B", "F" }, RbiaTemplates.Para17Cells.Where(c => c.EscalateOnIncreasingTrend).Select(c => c.Label));
            Assert.Equal(9, RbiaTemplates.Para21Factors.Count);
            Assert.Empty(RbiaEngine.Problems(Rbi()));
        }

        [Theory]
        // inherent score 1/3/5 → Low/Medium/High; design=operating 4/3/1 → control risk 2.00/3.00/5.00 → Low/Medium/High.
        [InlineData(5, 4, "A", OverallRating.High)]
        [InlineData(5, 3, "B", OverallRating.VeryHigh)]
        [InlineData(5, 1, "C", OverallRating.ExtremelyHigh)]
        [InlineData(3, 4, "D", OverallRating.Medium)]
        [InlineData(3, 3, "E", OverallRating.High)]
        [InlineData(3, 1, "F", OverallRating.VeryHigh)]
        [InlineData(1, 4, "G", OverallRating.Low)]
        [InlineData(1, 3, "H", OverallRating.Medium)]
        [InlineData(1, 1, "I", OverallRating.High)]
        public void Every_cell_is_reachable_and_rated_as_published(int inherent, int effectiveness, string label, OverallRating rating)
        {
            var r = RbiaEngine.Calculate(Rbi(), Input(inherent, effectiveness, effectiveness));
            Assert.Equal(label, r.CellLabel);
            Assert.Equal(rating, r.Rating);
            Assert.Equal(label == "C", r.FullTesting);
            Assert.Contains(r.Explanation, l => l.StartsWith("Matrix cell " + label + " "));
        }

        [Fact]
        public void Same_inputs_give_the_same_scores_hashes_and_explanation()
        {
            var m = Rbi((F1, 3), (F2, 1), (F3, 2));
            var input = new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = 4, [F2] = 2, [F3] = 5 }, DesignScore = 3, OperatingScore = 2, Trend = RiskTrend.Increasing };
            var a = RbiaEngine.Calculate(m, input);
            // Different object instances, different factor and dictionary order: same result.
            var m2 = Rbi((F3, 2), (F1, 3), (F2, 1));
            var input2 = new EngineInput { Scores = new Dictionary<Guid, int> { [F3] = 5, [F2] = 2, [F1] = 4 }, DesignScore = 3, OperatingScore = 2, Trend = RiskTrend.Increasing };
            var b = RbiaEngine.Calculate(m2, input2);
            Assert.Equal(a.MethodologySha256, b.MethodologySha256);
            Assert.Equal(a.InputsSha256, b.InputsSha256);
            Assert.Equal(a.InherentScore, b.InherentScore);
            Assert.Equal(a.ControlScore, b.ControlScore);
            Assert.Equal(a.Rating, b.Rating);
            Assert.Equal(RbiaEngine.Version, a.EngineVersion);
            Assert.Equal(64, a.MethodologySha256.Length);
            // (3×4 + 1×2 + 2×5) / 6 = 24/6 = 4.00 High; control = 6 − (3+2)/2 = 3.50 Medium → B, increasing → escalated.
            Assert.Equal(4.00m, a.InherentScore);
            Assert.Equal(3.50m, a.ControlScore);
            Assert.Equal("B", a.CellLabel);
            Assert.True(a.Escalated);
            Assert.Contains(a.Explanation, l => l == "Inherent score = 24 / 6 = 4.00 → High (low ≤ 2.33, medium ≤ 3.67).");
        }

        [Fact]
        public void Changing_a_weight_threshold_or_cell_changes_the_formula_version()
        {
            var baseline = Rbi((F1, 1), (F2, 1)).Sha256();
            Assert.NotEqual(baseline, Rbi((F1, 2), (F2, 1)).Sha256());
            var threshold = Rbi((F1, 1), (F2, 1)); threshold.InherentLowMax = 2.34m;
            Assert.NotEqual(baseline, threshold.Sha256());
            var cells = Rbi((F1, 1), (F2, 1)); cells.Cells = RbiaTemplates.NeutralCells();
            Assert.NotEqual(baseline, cells.Sha256());
            Assert.Equal(baseline, Rbi((F2, 1), (F1, 1)).Sha256());
        }

        [Fact]
        public void Different_inputs_give_a_different_inputs_hash()
        {
            var m = Rbi();
            Assert.NotEqual(RbiaEngine.Calculate(m, Input(3, 3, 3)).InputsSha256, RbiaEngine.Calculate(m, Input(3, 3, 4)).InputsSha256);
            Assert.NotEqual(RbiaEngine.Calculate(m, Input(3, 3, null)).InputsSha256, RbiaEngine.Calculate(m, Input(3, 3, 1)).InputsSha256);
            Assert.NotEqual(RbiaEngine.Calculate(m, Input(3, 3, 3, RiskTrend.Increasing)).InputsSha256, RbiaEngine.Calculate(m, Input(3, 3, 3)).InputsSha256);
        }

        [Fact]
        public void Rounding_is_two_places_half_away_from_zero_and_thresholds_are_inclusive()
        {
            Assert.Equal(2.35m, RbiaEngine.Round(2.345m));
            Assert.Equal(2.34m, RbiaEngine.Round(2.3449m));
            var m = Rbi((F1, 1), (F2, 1), (F3, 1));
            var third = RbiaEngine.Calculate(m, new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = 1, [F2] = 1, [F3] = 2 }, DesignScore = 5, OperatingScore = 5 });
            Assert.Equal(1.33m, third.InherentScore);
            var twoThirds = RbiaEngine.Calculate(m, new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = 2, [F2] = 2, [F3] = 1 }, DesignScore = 5, OperatingScore = 5 });
            Assert.Equal(1.67m, twoThirds.InherentScore);
            Assert.Equal(RiskLevel.Low, RbiaEngine.Level(2.33m, 2.33m, 3.67m));
            Assert.Equal(RiskLevel.Medium, RbiaEngine.Level(2.34m, 2.33m, 3.67m));
            Assert.Equal(RiskLevel.Medium, RbiaEngine.Level(3.67m, 2.33m, 3.67m));
            Assert.Equal(RiskLevel.High, RbiaEngine.Level(3.68m, 2.33m, 3.67m));
        }

        [Fact]
        public void Untested_operating_effectiveness_uses_the_methodology_score_and_says_so()
        {
            var m = Rbi();
            var r = RbiaEngine.Calculate(m, Input(3, 5, null));
            Assert.Equal(3.00m, r.ControlScore); // 6 − (5 + 1)/2
            Assert.Contains(r.Explanation, l => l.StartsWith("Operating effectiveness not tested"));
            m.UntestedOperatingScore = 3;
            Assert.Equal(2.00m, RbiaEngine.Calculate(m, Input(3, 5, null)).ControlScore);
        }

        [Fact]
        public void Escalation_applies_only_to_cells_that_ask_for_it_with_an_increasing_trend()
        {
            var m = Rbi();
            Assert.True(RbiaEngine.Calculate(m, Input(3, 1, 1, RiskTrend.Increasing)).Escalated);   // F
            Assert.False(RbiaEngine.Calculate(m, Input(3, 1, 1, RiskTrend.Stable)).Escalated);      // F, stable
            Assert.False(RbiaEngine.Calculate(m, Input(3, 3, 3, RiskTrend.Increasing)).Escalated);  // E
            Assert.True(RbiaEngine.Calculate(m, Input(1, 4, 4)).SurpriseTesting);                   // G
        }

        [Fact]
        public void Incomplete_or_out_of_range_inputs_are_refused_not_guessed()
        {
            var m = Rbi((F1, 1), (F2, 1));
            Assert.Throws<ArgumentException>(() => RbiaEngine.Calculate(m, new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = 3 }, DesignScore = 3 }));
            Assert.Throws<ArgumentException>(() => RbiaEngine.Calculate(m, new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = 3, [F2] = 6 }, DesignScore = 3 }));
            Assert.Throws<ArgumentException>(() => RbiaEngine.Calculate(m, new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = 3, [F2] = 3, [F3] = 3 }, DesignScore = 3 }));
            Assert.Throws<ArgumentException>(() => RbiaEngine.Calculate(m, new EngineInput { Scores = new Dictionary<Guid, int> { [F1] = 3, [F2] = 3 }, DesignScore = 0 }));
            var broken = Rbi(); broken.Cells = RbiaTemplates.Para17Cells.Skip(1).ToList();
            Assert.Contains(RbiaEngine.Problems(broken), p => p.Contains("exactly one cell"));
            Assert.Throws<ArgumentException>(() => RbiaEngine.Calculate(broken, Input(3, 3, 3)));
        }

        [Fact]
        public void Frequency_due_date_and_quarter_are_deterministic()
        {
            Assert.Equal(6, RbiaEngine.FrequencyMonths(6, 24));
            Assert.Equal(24, RbiaEngine.FrequencyMonths(36, 24));
            Assert.Equal(24, RbiaEngine.FrequencyMonths(null, 24));
            Assert.Null(RbiaEngine.FrequencyMonths(null, null));
            var start = new DateTime(2027, 4, 1);
            Assert.Equal(start, RbiaEngine.DueDate(null, 12, start));
            Assert.Equal(new DateTime(2027, 9, 15), RbiaEngine.DueDate(new DateTime(2026, 9, 15), 12, start));
            Assert.Equal(1, RbiaEngine.QuarterOf(new DateTime(2026, 1, 1), start));
            Assert.Equal(1, RbiaEngine.QuarterOf(new DateTime(2027, 6, 30), start));
            Assert.Equal(2, RbiaEngine.QuarterOf(new DateTime(2027, 7, 1), start));
            Assert.Equal(4, RbiaEngine.QuarterOf(new DateTime(2028, 3, 31), start));
            Assert.Equal(4, RbiaEngine.QuarterOf(new DateTime(2029, 1, 1), start));
        }

        [Fact]
        public void Rbi_basis_applies_only_to_commercial_banks()
        {
            Assert.True(RbiaTemplates.RbiBasisApplies(EntityCategory.CommercialBank));
            foreach (var c in new[] { EntityCategory.SmallFinanceBank, EntityCategory.PaymentsBank, EntityCategory.LocalAreaBank, EntityCategory.UrbanCooperativeBank,
                                      EntityCategory.RegionalRuralBank, EntityCategory.Nbfc, EntityCategory.Company, EntityCategory.Other })
            {
                Assert.False(RbiaTemplates.RbiBasisApplies(c));
                Assert.Contains("do not apply", RbiaTemplates.ApplicabilityNote(c));
            }
            Assert.All(RbiaTemplates.NeutralCells(), c => Assert.False(c.FullTesting || c.EscalateOnIncreasingTrend || c.SurpriseTesting));
        }
    }
}
