using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Regtech.Domain.Analytics;
using Regtech.Tests.Evidence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Analytics
{
    /// <summary>
    /// The Phase 9 exit criterion: every planted scenario (TEST-001…010, plus 012, 014 and a limit check) is detected at exactly the
    /// hand-written rows, and every clean control is not flagged. Each scenario runs end to end: evidence upload (scanned and
    /// hashed), import, mapping, validation, acceptance, recorded parameters, the rule run and its reproduction.
    /// </summary>
    public class AnalyticsFixtureTests
    {
        private static readonly Lazy<Tenant> SharedTenant = new Lazy<Tenant>(() => TestWorld.CreateTenant());

        public static IEnumerable<object[]> Scenarios() => FixtureManifest.Scenarios.Select(s => new object[] { s.Name });

        [Fact]
        public void Fixture_files_match_the_manifest_hashes_and_every_file_is_listed()
        {
            var folder = Path.GetDirectoryName(AnalyticsWorld.FixturePath("manifest.json"));
            var onDisk = Directory.GetFiles(folder).Select(Path.GetFileName).Where(n => n != "manifest.json").OrderBy(n => n).ToList();
            Assert.Equal(FixtureManifest.Files.Keys.OrderBy(n => n), onDisk);
            using (var sha = SHA256.Create())
                foreach (var kv in FixtureManifest.Files)
                    Assert.True(kv.Value == string.Concat(sha.ComputeHash(AnalyticsWorld.Fixture(kv.Key)).Select(b => b.ToString("x2"))), kv.Key + " differs from its manifest hash");
        }

        [Fact]
        public void Manifest_covers_test_001_to_010_with_a_planted_and_a_clean_case_each()
        {
            for (var i = 1; i <= 10; i++)
            {
                var id = "TEST-" + i.ToString("000");
                Assert.Contains(FixtureManifest.Scenarios, s => s.Id == id && s.Variant.StartsWith("planted") && s.Expected.Count > 0);
                Assert.Contains(FixtureManifest.Scenarios, s => s.Id == id && s.Variant == "clean" && s.Expected.Count == 0);
            }
            Assert.All(FixtureManifest.Scenarios, s => Assert.NotNull(AnalyticsRules.Get(s.Rule)));
        }

        [Theory]
        [MemberData(nameof(Scenarios))]
        public void Scenario_gives_exactly_the_hand_written_result(string name)
        {
            var s = FixtureManifest.Scenarios.Single(x => x.Name == name);
            var w = AnalyticsWorld.Create(SharedTenant.Value);
            foreach (var file in s.Evidence) w.Upload(file, SampleFiles.Pdf("SYNTHETIC invoice copy " + file));
            foreach (var i in s.Imports) w.ImportFixture(i.File, i.Dataset, i.Sheet, i.HeaderRow);
            if (s.Parameters.Count > 0) w.Parameters(s.Rule, s.Parameters);

            var run = w.GetRun(w.Run(s.Rule), w.T.ReviewerManager);

            Assert.Equal(s.ExpectedStatus, run.Status);
            Assert.Equal(s.Expected, AnalyticsWorld.Shape(run));
            Assert.All(run.Exceptions, e => Assert.Equal(s.Category, e.Category));
            Assert.All(run.Exceptions, e => Assert.Equal(AnalyticsDisposition.Open, e.Disposition));
            Assert.True(run.Reproduced, run.ReproductionDetail);
            Assert.Equal(s.Imports.Count, run.Inputs.Count);
            Assert.True(run.RowsEvaluated > 0);
            foreach (var e in run.Exceptions)
            {
                Assert.False(string.IsNullOrWhiteSpace(e.Rationale));
                Assert.DoesNotContain("fraud", e.Title + " " + e.Rationale + " " + e.Features, StringComparison.OrdinalIgnoreCase);
            }
            Assert.DoesNotContain("fraud", run.Message ?? "", StringComparison.OrdinalIgnoreCase);
        }
    }
}
