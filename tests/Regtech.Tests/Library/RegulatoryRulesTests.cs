using System;
using System.Linq;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;
using Xunit;

namespace Regtech.Tests.Library
{
    /// <summary>Pure date, scope and segmentation rules (no database).</summary>
    public class RegulatoryRulesTests
    {
        private static readonly RegulatoryDocument Doc = new RegulatoryDocument();

        private static DocumentVersion Version(DateTime? from, DateTime? to, VersionStatus status = VersionStatus.Published) =>
            new DocumentVersion { EffectiveFrom = from, EffectiveTo = to, Status = status };

        [Theory]
        [InlineData("2026-07-30", LegalStatus.NotYetEffective)]
        [InlineData("2026-07-31", LegalStatus.InForce)]
        [InlineData("2026-09-30", LegalStatus.InForce)]
        [InlineData("2026-10-01", LegalStatus.Superseded)]
        public void Status_follows_effective_dates_inclusively(string date, LegalStatus expected)
        {
            var v = Version(new DateTime(2026, 7, 31), new DateTime(2026, 9, 30));
            Assert.Equal(expected, RegulatoryRules.StatusOn(v, Doc, DateTime.Parse(date)));
        }

        [Fact]
        public void Unknown_effective_date_is_never_in_force()
        {
            var v = Version(null, null);
            Assert.Equal(LegalStatus.EffectiveDateUnknown, RegulatoryRules.StatusOn(v, Doc, new DateTime(2026, 8, 1)));
            Assert.False(RegulatoryRules.IsInForce(v, Doc, new DateTime(2026, 8, 1)));
            Assert.Null(RegulatoryRules.OverlapWithPeriod(v, Doc, new DateTime(2026, 1, 1), new DateTime(2026, 12, 31)));
        }

        [Fact]
        public void Draft_versions_never_apply()
        {
            var v = Version(new DateTime(2026, 1, 1), null, VersionStatus.Draft);
            Assert.False(RegulatoryRules.IsInForce(v, Doc, new DateTime(2026, 8, 1)));
            Assert.Null(RegulatoryRules.OverlapWithPeriod(v, Doc, new DateTime(2026, 1, 1), new DateTime(2026, 12, 31)));
        }

        [Fact]
        public void Repeal_ends_application_the_day_before_the_repeal_date()
        {
            var doc = new RegulatoryDocument { RepealedOn = new DateTime(2026, 9, 1) };
            var v = Version(new DateTime(2026, 1, 1), null);
            Assert.Equal(LegalStatus.InForce, RegulatoryRules.StatusOn(v, doc, new DateTime(2026, 8, 31)));
            Assert.Equal(LegalStatus.Repealed, RegulatoryRules.StatusOn(v, doc, new DateTime(2026, 9, 1)));
            var overlap = RegulatoryRules.OverlapWithPeriod(v, doc, new DateTime(2026, 7, 1), new DateTime(2026, 9, 30));
            Assert.Equal(new DateTime(2026, 7, 1), overlap.Value.From);
            Assert.Equal(new DateTime(2026, 8, 31), overlap.Value.To);
        }

        [Fact]
        public void Overlap_is_clipped_to_the_engagement_period()
        {
            var v = Version(new DateTime(2026, 10, 1), null);
            var overlap = RegulatoryRules.OverlapWithPeriod(v, Doc, new DateTime(2026, 7, 1), new DateTime(2026, 12, 31));
            Assert.Equal((new DateTime(2026, 10, 1), new DateTime(2026, 12, 31)), overlap.Value);
            Assert.Null(RegulatoryRules.OverlapWithPeriod(v, Doc, new DateTime(2026, 7, 1), new DateTime(2026, 9, 30)));
        }

        [Fact]
        public void Scope_is_explicit_and_an_empty_scope_applies_to_nobody()
        {
            Assert.True(RegulatoryRules.AppliesToCategory(new[] { EntityCategory.CommercialBank }, EntityCategory.CommercialBank));
            Assert.False(RegulatoryRules.AppliesToCategory(new[] { EntityCategory.CommercialBank }, EntityCategory.SmallFinanceBank));
            Assert.False(RegulatoryRules.AppliesToCategory(new[] { EntityCategory.CommercialBank }, EntityCategory.UrbanCooperativeBank));
            foreach (EntityCategory category in Enum.GetValues(typeof(EntityCategory)))
            {
                Assert.False(RegulatoryRules.AppliesToCategory(new EntityCategory[0], category));
            }
        }

        [Theory]
        [InlineData(Issuer.ReserveBankOfIndia, "https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=1", true)]
        [InlineData(Issuer.ReserveBankOfIndia, "https://rbidocs.rbi.org.in/rdocs/x.pdf", true)]
        [InlineData(Issuer.ReserveBankOfIndia, "http://www.rbi.org.in/x", false)]
        [InlineData(Issuer.ReserveBankOfIndia, "https://rbi.org.in.example.com/x", false)]
        [InlineData(Issuer.ReserveBankOfIndia, "https://taxguru.in/rbi/x", false)]
        [InlineData(Issuer.Icai, "https://www.icai.org/post/1", true)]
        [InlineData(Issuer.Icai, "https://rbi.org.in/x", false)]
        public void Sources_must_be_official_https_addresses(Issuer issuer, string url, bool expected)
        {
            Assert.Equal(expected, RegulatoryRules.IsOfficialSource(issuer, url));
        }

        [Fact]
        public void Segmenter_follows_paragraph_sequence_and_keeps_page_numbers()
        {
            var pages = new[]
            {
                new PageText(1, "SYNTHETIC TEST TEXT\nCHAPTER I\nPRELIMINARY\n1. First paragraph text.\n2. Second paragraph starts here\n5. this number is out of sequence and stays in para 2\n1"),
                new PageText(2, "continues on page two.\n3. Third paragraph.\nPage 2 of 2")
            };
            var clauses = ClauseSegmenter.Segment(pages);

            Assert.Equal(new[] { "Preamble", "1", "2", "3" }, clauses.Select(c => c.Reference).ToArray());
            Assert.Equal(new[] { 1, 2, 3, 4 }, clauses.Select(c => c.Sequence).ToArray());
            Assert.Equal("CHAPTER I - PRELIMINARY", clauses[1].Heading);
            Assert.Contains("5. this number is out of sequence", clauses[2].Text);
            Assert.Contains("continues on page two.", clauses[2].Text);
            Assert.Equal(1, clauses[2].PageNumber);
            Assert.Equal(2, clauses[3].PageNumber);
            Assert.DoesNotContain(clauses, c => c.Text.Contains("Page 2 of 2"));
        }

        [Fact]
        public void Candidate_finder_returns_verbatim_modal_sentences_only()
        {
            var text = "2. The test entity shall keep a synthetic register.\nIt should review the register periodically. The register is a list.";
            var found = ObligationCandidateFinder.Find(text);
            Assert.Equal(new[] { "The test entity shall keep a synthetic register.", "It should review the register periodically." }, found.ToArray());
        }
    }
}
