using System;
using System.Data.SqlClient;
using System.Linq;
using System.Net;
using Regtech.Application.Common;
using Regtech.Application.Findings;
using Regtech.Domain.Findings;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Regtech.Tests.Workpapers;
using Xunit;

namespace Regtech.Tests.Findings
{
    /// <summary>
    /// Phase 10 exit gate (reports): drafts are labelled, content is generated deterministically from the records and hashed, only
    /// an Engagement partner who neither created nor generated the report signs it, changed records are refused at signing,
    /// signed reports are immutable and superseded by later versions, and tampering is detected. Synthetic data only.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class FindingReportTests
    {
        private static void Denied(Action action)
        {
            var ex = Assert.Throws<AccessDeniedException>(action);
            Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
        }

        private static ValidationFailedException Invalid(Action action) => Assert.Throws<ValidationFailedException>(action);

        private const string Summary = "Synthetic executive summary: one high-rated observation on cash reconciliation.";
        private const string Limitations = "Synthetic limitations: sample-based testing; no physical verification of cash.";

        private static ReportDetail Report(string user, Guid id)
        {
            using (var app = FindingWorld.As(user)) return app.Findings.GetReport(id);
        }

        /// <summary>The manager starts, writes and generates a report.</summary>
        private static Guid Generated(FindingWorld w, ReportTemplate template = ReportTemplate.InternalAudit)
        {
            using (var app = FindingWorld.As(w.T.Manager))
            {
                var id = app.Findings.CreateReport(w.Engagement, template);
                app.Findings.UpdateReportDraft(id, Summary, Limitations, app.Findings.GetReport(id).RowVersion);
                app.Findings.GenerateReport(id, app.Findings.GetReport(id).RowVersion);
                return id;
            }
        }

        [Fact]
        public void Drafts_are_labelled_and_only_the_lead_or_a_partner_starts_one_at_a_time()
        {
            var w = FindingWorld.Create();
            using (var app = FindingWorld.As(w.T.Auditor)) Denied(() => app.Findings.CreateReport(w.Engagement, ReportTemplate.InternalAudit));
            using (var app = FindingWorld.As(w.T.ReviewerManager)) Denied(() => app.Findings.CreateReport(w.Engagement, ReportTemplate.InternalAudit));
            Guid id;
            using (var app = FindingWorld.As(w.T.Manager))
            {
                id = app.Findings.CreateReport(w.Engagement, ReportTemplate.InternalAudit);
                Invalid(() => app.Findings.CreateReport(w.Engagement, ReportTemplate.ConcurrentAudit));
                var r = app.Findings.GetReport(id);
                Assert.True(r.IsDraft);
                Assert.Equal("DRAFT – not signed. Not a final report.", r.Banner);
                Assert.Equal(1, r.Version);
                Assert.False(r.CanSign);
                Assert.Equal(3, r.SignProblems.Count);
            }
            var auditorView = Report(w.T.Auditor, id);                                                    // the team may read it
            Assert.False(auditorView.CanEdit);
            using (var app = FindingWorld.As(w.T.Auditor)) Denied(() => app.Findings.UpdateReportDraft(id, Summary, Limitations, auditorView.RowVersion));
            using (var app = FindingWorld.As(w.T.Client)) Denied(() => app.Findings.GetReport(id));
            using (var app = FindingWorld.As(w.T.OutsideAuditor)) Denied(() => app.Findings.GetReport(id));
        }

        [Fact]
        public void Generated_content_is_deterministic_hashed_and_encoded_and_includes_only_approved_findings()
        {
            var w = FindingWorld.Create();
            var approved = w.Approved(FindingWorld.Input("Synthetic <script>alert(1)</script> & cash"));
            var draft = w.Draft(null, FindingWorld.Input("Synthetic draft observation not yet reviewed"));
            var id = Generated(w);
            var r = Report(w.T.Manager, id);
            Assert.True(r.HashVerified);
            Assert.Equal(64, r.ContentSha256.Length);
            Assert.DoesNotContain("<script>", r.ContentHtml);
            Assert.Contains("Synthetic &lt;script&gt;alert(1)&lt;/script&gt; &amp; cash", r.ContentHtml);
            Assert.DoesNotContain("Synthetic draft observation not yet reviewed", r.ContentHtml);
            Assert.Contains("OBS-2 is not approved", r.ContentHtml);                                       // unresolved items list the draft
            Assert.True(r.UnresolvedCount >= 1);
            foreach (var s in ReportTemplates.Sections(ReportTemplate.InternalAudit)) Assert.Contains(WebUtility.HtmlEncode(s), r.ContentHtml);
            Assert.DoesNotContain("para 22", r.ContentHtml);
            Assert.Contains(FindingRules.Version, r.ContentHtml);
            Assert.Contains("synthetic-cash-register.csv", r.ContentHtml);                                  // evidence is cited

            using (var app = FindingWorld.As(w.T.Manager))
            {
                app.Findings.GenerateReport(id, app.Findings.GetReport(id).RowVersion);                    // same records, same day
                Assert.Equal(r.ContentSha256, app.Findings.GetReport(id).ContentSha256);
                app.Findings.UpdateReportDraft(id, Summary + " Edited.", Limitations, app.Findings.GetReport(id).RowVersion);
                var edited = app.Findings.GetReport(id);
                Assert.Null(edited.ContentHtml);                                                          // editing discards the snapshot
                Assert.Contains(edited.SignProblems, p => p.StartsWith("Generate"));
            }
            Assert.Contains(AuditFor(id), d => d.Contains("Sha256=" + r.ContentSha256));
        }

        private static string[] AuditFor(Guid reportId)
        {
            var id = reportId.ToString();
            using (var db = new Regtech.Infrastructure.Persistence.ReguAuditDbContext(TestWorld.ConnectionString))
                return db.AuditEvents.Where(e => e.EntityType == "AuditReport" && e.EntityId == id).Select(e => e.Details).ToList().Select(d => d ?? "").ToArray();
        }

        [Fact]
        public void Only_an_engagement_partner_who_did_not_generate_it_signs_and_changed_records_are_refused()
        {
            var w = FindingWorld.Create();
            w.Approved();
            var id = Generated(w);
            using (var app = FindingWorld.As(w.T.Auditor)) Denied(() => app.Findings.SignReport(id, "Synthetic sign-off", true, app.Findings.GetReport(id).RowVersion));
            using (var app = FindingWorld.As(w.T.Manager)) Denied(() => app.Findings.SignReport(id, "Synthetic sign-off", true, app.Findings.GetReport(id).RowVersion));   // lead, not partner; and the generator

            // A partner who regenerates the report cannot sign it.
            var other = FindingWorld.Create();
            other.Approved();
            Guid partnerGenerated;
            using (var app = FindingWorld.As(other.T.Partner))
            {
                partnerGenerated = app.Findings.CreateReport(other.Engagement, ReportTemplate.InternalAudit);
                app.Findings.UpdateReportDraft(partnerGenerated, Summary, Limitations, app.Findings.GetReport(partnerGenerated).RowVersion);
                app.Findings.GenerateReport(partnerGenerated, app.Findings.GetReport(partnerGenerated).RowVersion);
                Assert.False(app.Findings.GetReport(partnerGenerated).CanSign);
                Denied(() => app.Findings.SignReport(partnerGenerated, "Synthetic", true, app.Findings.GetReport(partnerGenerated).RowVersion));
            }

            using (var app = FindingWorld.As(w.T.Partner))
            {
                var r = app.Findings.GetReport(id);
                Assert.True(r.CanSign);
                Invalid(() => app.Findings.SignReport(id, " ", true, r.RowVersion));
                if (r.UnresolvedCount > 0) Assert.Contains("Acknowledge", Invalid(() => app.Findings.SignReport(id, "Synthetic sign-off", false, r.RowVersion)).Message);
            }

            // The records change after generation: a new draft finding appears. Signing is refused until regenerated.
            w.Draft(null, FindingWorld.Input("Synthetic late observation"));
            using (var app = FindingWorld.As(w.T.Partner))
                Assert.Contains("changed since the report was generated", Invalid(() => app.Findings.SignReport(id, "Synthetic sign-off", true, app.Findings.GetReport(id).RowVersion)).Message);
            using (var app = FindingWorld.As(w.T.Manager)) app.Findings.GenerateReport(id, app.Findings.GetReport(id).RowVersion);
            using (var app = FindingWorld.As(w.T.Partner))
            {
                Assert.True(app.Findings.GetReport(id).UnresolvedCount >= 1);                          // the late draft is unresolved
                Assert.Contains("Acknowledge", Invalid(() => app.Findings.SignReport(id, "Synthetic sign-off", false, app.Findings.GetReport(id).RowVersion)).Message);
                app.Findings.SignReport(id, "Synthetic sign-off after review.", true, app.Findings.GetReport(id).RowVersion);
                var r = app.Findings.GetReport(id);
                Assert.Equal(ReportStatus.Signed, r.Status);
                Assert.StartsWith("Signed by ", r.Banner);
                Assert.True(r.HashVerified);
                Assert.False(r.CanSign || r.CanEdit);
            }
            using (var app = FindingWorld.As(w.T.Manager))
            {
                var r = app.Findings.GetReport(id);
                Invalid(() => app.Findings.UpdateReportDraft(id, "Changed", Limitations, r.RowVersion));   // immutable
                Invalid(() => app.Findings.GenerateReport(id, r.RowVersion));
            }
            // The database refuses a signed report signed by its generator.
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE fnd.Reports SET GeneratedByUserId = SignedByUserId WHERE Id = @id", new SqlParameter("@id", id)));
        }

        [Fact]
        public void A_later_signed_version_supersedes_the_earlier_one_and_tampering_is_detected()
        {
            var w = FindingWorld.Create();
            w.Approved();
            var v1 = Generated(w);
            using (var app = FindingWorld.As(w.T.Partner)) app.Findings.SignReport(v1, "Synthetic v1 sign-off.", true, app.Findings.GetReport(v1).RowVersion);
            var v2 = Generated(w);
            Assert.Equal(2, Report(w.T.Manager, v2).Version);
            using (var app = FindingWorld.As(w.T.Partner)) app.Findings.SignReport(v2, "Synthetic v2 sign-off.", true, app.Findings.GetReport(v2).RowVersion);
            var old = Report(w.T.Partner, v1);
            Assert.Equal(ReportStatus.Superseded, old.Status);
            Assert.StartsWith("Superseded", old.Banner);
            Assert.Equal(ReportStatus.Signed, Report(w.T.Partner, v2).Status);
            using (var app = FindingWorld.As(w.T.Manager))
                Assert.Equal(new[] { 2, 1 }, app.Findings.GetOverview(w.Engagement).Reports.Select(r => r.Version));

            WorkWorld.Sql("UPDATE fnd.Reports SET ContentHtml = REPLACE(ContentHtml, N'High', N'Low') WHERE Id = @id", new SqlParameter("@id", v2));
            var tampered = Report(w.T.Partner, v2);
            Assert.False(tampered.HashVerified);
            Assert.Null(tampered.ContentHtml);
            Assert.Contains("INTEGRITY FAILURE", tampered.Banner);
        }

        [Fact]
        public void The_concurrent_audit_template_adds_rectified_and_referred_sections()
        {
            var w = FindingWorld.Create();
            w.Approved(FindingWorld.Input("Synthetic suspected irregularity in cash", irregularity: true));
            var id = Generated(w, ReportTemplate.ConcurrentAudit);
            var r = Report(w.T.Manager, id);
            foreach (var s in ReportTemplates.Sections(ReportTemplate.ConcurrentAudit)) Assert.Contains(WebUtility.HtmlEncode(s), r.ContentHtml);
            Assert.Contains("OBS-1: Synthetic suspected irregularity in cash", r.ContentHtml);               // listed under the referred section
            Assert.Contains("Suspected irregularity – requires investigation.", r.ContentHtml);
            Assert.Contains("has no escalation record", r.ContentHtml);
            Assert.DoesNotContain("fraud", r.ContentHtml, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void An_unconfirmed_ai_suggestion_never_reaches_a_report()
        {
            var w = FindingWorld.Create();
            var id = w.Approved();
            using (var app = FindingWorld.As(w.T.Manager)) app.Findings.CreateReport(w.Engagement, ReportTemplate.InternalAudit);
            // Simulate a corrupted record: an approved finding flagged as an unconfirmed AI suggestion. The DB refuses it outright.
            Assert.Throws<SqlException>(() => WorkWorld.Sql(
                "UPDATE fnd.Findings SET Origin = 2, AiDraftJson = N'{}', AiApprovalId = NEWID(), AiConfirmedByUserId = NULL, AiConfirmedUtc = NULL WHERE Id = @id",
                new SqlParameter("@id", id)));
        }
    }
}
