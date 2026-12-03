using System;
using System.Linq;
using System.Text;
using Regtech.Application;
using Regtech.Application.Common;
using Regtech.Application.Library;
using Regtech.Domain.Auditing;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;
using Regtech.Infrastructure.Identity;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace Regtech.Tests.Library
{
    /// <summary>
    /// Phase 3 exit gate: version selection, effective dates, entity scope, superseded/repealed provisions,
    /// source traceability, segregation of duties and permissions. All library content here is synthetic.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class RegulatoryLibraryTests
    {
        /// <summary>Synthetic text in the shape of an RBI direction. Not a real regulatory text.</summary>
        private const string SampleText =
            "SYNTHETIC TEST DIRECTION (not a real regulatory text)\n" +
            "CHAPTER I\nPRELIMINARY\n" +
            "1. Short title. These are synthetic directions used only by automated tests.\n" +
            "2. The test entity shall maintain a synthetic register of test items. It should review the register at intervals it decides.\n" +
            "3. Applicability. These synthetic directions apply to the categories recorded in the library.\n";

        private sealed class People
        {
            public string Librarian = TestWorld.NewUser("Librarian", false, PlatformRoles.RegulatoryLibrarian);
            public string Reviewer = TestWorld.NewUser("Reg Reviewer", false, PlatformRoles.RegulatoryReviewer);
        }

        private static readonly Lazy<People> Lib = new Lazy<People>(() => new People());
        private static readonly Lazy<Tenant> World = new Lazy<Tenant>(TestWorld.CreateTenant);

        private static ReguAuditApplication As(string userId) => TestWorld.As(userId);

        private static Guid NewDocument(Issuer issuer = Issuer.Other)
        {
            using (var app = As(Lib.Value.Librarian))
            {
                return app.Library.CreateDocument(new DocumentRequest
                {
                    Issuer = issuer,
                    DocumentType = RegulatoryDocumentType.Direction,
                    Title = TestWorld.Unique("SYNTHETIC Test Direction"),
                    ReferenceNumber = TestWorld.Unique("SYN/REF"),
                    JurisdictionCode = "IN"
                });
            }
        }

        private static Guid DraftVersion(Guid docId, string label, DateTime? from, DateTime? to, params EntityCategory[] categories)
        {
            using (var app = As(Lib.Value.Librarian))
            {
                var v = app.Library.CreateVersion(docId, new VersionRequest
                {
                    VersionLabel = label,
                    EffectiveFrom = from,
                    EffectiveTo = to,
                    SourceUrl = "https://example.test/synthetic/" + Guid.NewGuid().ToString("N")
                });
                app.Library.SetVersionScope(v, categories);
                app.Library.UploadSourceFile(v, "synthetic.txt", Encoding.UTF8.GetBytes(SampleText));
                app.Library.SegmentClauses(v);
                return v;
            }
        }

        private static void VerifyAll(Guid versionId, string reviewer = null)
        {
            using (var app = As(reviewer ?? Lib.Value.Reviewer))
            {
                foreach (var c in app.Library.GetVersion(versionId).Clauses)
                {
                    app.Library.VerifyClause(c.Id, app.Library.GetClause(c.Id).RowVersion);
                }
            }
        }

        private static void Publish(Guid versionId)
        {
            using (var app = As(Lib.Value.Reviewer))
            {
                app.Library.PublishVersion(versionId, app.Library.GetVersion(versionId).RowVersion);
            }
        }

        private static Guid PublishedVersion(Guid docId, string label, DateTime from, DateTime? to, params EntityCategory[] categories)
        {
            var v = DraftVersion(docId, label, from, to, categories);
            VerifyAll(v);
            Publish(v);
            return v;
        }

        private static Guid NewEntity(Tenant t, EntityCategory category)
        {
            using (var app = As(t.OrgAdmin))
            {
                return app.Organisations.CreateEntity(t.OrganisationId, TestWorld.Unique("Synthetic Entity"), null, category, "IN", null);
            }
        }

        private static string Sha256(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
            }
        }

        // ------------------------------------------------------------ source traceability

        [Fact]
        public void Every_clause_traces_to_document_version_page_and_hash()
        {
            var doc = NewDocument();
            var v = DraftVersion(doc, "As issued", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);

            using (var app = As(Lib.Value.Librarian))
            {
                var version = app.Library.GetVersion(v);
                Assert.Equal(Sha256(Encoding.UTF8.GetBytes(SampleText)), version.FileSha256);
                Assert.Equal(ExtractionStatus.Extracted, version.ExtractionStatus);
                Assert.Equal(new[] { "Preamble", "1", "2", "3" }, version.Clauses.Select(c => c.Reference).ToArray());
                Assert.All(version.Clauses, c => Assert.Equal(1, c.PageNumber));
                Assert.All(version.Clauses, c => Assert.Equal(ClauseStatus.Draft, c.Status));
                Assert.All(version.Clauses, c => Assert.Equal(ClauseTextSource.ExtractedFromFile, c.TextSource));

                var para2 = app.Library.GetClause(version.Clauses.Single(c => c.Reference == "2").Id);
                Assert.Equal(doc, para2.DocumentId);
                Assert.Equal(v, para2.VersionId);
                Assert.StartsWith("2. The test entity shall maintain", para2.VerbatimText);
                Assert.Equal(Sha256(Encoding.UTF8.GetBytes(para2.VerbatimText)), para2.TextSha256);
                Assert.Contains("version 'As issued', para 2, page 1", para2.Citation);
                Assert.Equal("CHAPTER I - PRELIMINARY", para2.Heading);

                var file = app.Library.GetSourceFile(v);
                Assert.Equal(SampleText, Encoding.UTF8.GetString(file.Content));
            }
        }

        [Fact]
        public void Pdf_text_layer_is_extracted_by_page()
        {
            var builder = new PdfDocumentBuilder();
            var font = builder.AddStandard14Font(Standard14Font.Helvetica);
            var page1 = builder.AddPage(PageSize.A4);
            page1.AddText("SYNTHETIC TEST PDF (not a real regulatory text)", 11, new PdfPoint(40, 780), font);
            page1.AddText("1. The first synthetic paragraph is on page one.", 11, new PdfPoint(40, 760), font);
            var page2 = builder.AddPage(PageSize.A4);
            page2.AddText("2. The second synthetic paragraph shall be found on page two.", 11, new PdfPoint(40, 780), font);
            var pdf = builder.Build();

            var doc = NewDocument();
            using (var app = As(Lib.Value.Librarian))
            {
                var v = app.Library.CreateVersion(doc, new VersionRequest { VersionLabel = "PDF", EffectiveFrom = new DateTime(2026, 1, 1), SourceUrl = "https://example.test/pdf" });
                var result = app.Library.UploadSourceFile(v, "synthetic.pdf", pdf);
                Assert.Equal(ExtractionStatus.Extracted, result.ExtractionStatus);
                Assert.Equal(2, result.PageCount);
                Assert.Equal(Sha256(pdf), result.FileSha256);

                app.Library.SegmentClauses(v);
                var clauses = app.Library.GetVersion(v).Clauses;
                Assert.Equal(1, clauses.Single(c => c.Reference == "1").PageNumber);
                Assert.Equal(2, clauses.Single(c => c.Reference == "2").PageNumber);
            }
        }

        [Fact]
        public void Uploads_must_match_their_declared_type()
        {
            var doc = NewDocument();
            using (var app = As(Lib.Value.Librarian))
            {
                var v = app.Library.CreateVersion(doc, new VersionRequest { VersionLabel = "Bad file" });
                Assert.Throws<ValidationFailedException>(() => app.Library.UploadSourceFile(v, "fake.pdf", Encoding.UTF8.GetBytes("not a pdf")));
                Assert.Throws<ValidationFailedException>(() => app.Library.UploadSourceFile(v, "script.exe", Encoding.UTF8.GetBytes("MZ")));
                Assert.Throws<ValidationFailedException>(() => app.Library.UploadSourceFile(v, "binary.txt", new byte[] { 1, 0, 2 }));
            }
        }

        // ------------------------------------------------------------ versions and effective dates

        [Fact]
        public void The_version_in_force_is_selected_by_date()
        {
            var doc = NewDocument();
            var v1 = PublishedVersion(doc, "As issued", new DateTime(2026, 7, 31), new DateTime(2026, 9, 30), EntityCategory.CommercialBank);
            var v2 = PublishedVersion(doc, "Amended", new DateTime(2026, 10, 1), null, EntityCategory.CommercialBank);
            string title;
            using (var app = As(Lib.Value.Librarian)) title = app.Library.GetDocument(doc).Title;

            using (var app = As(World.Value.Auditor))
            {
                DocumentSummary On(DateTime d) => app.Library.Search(new LibrarySearch { Text = title, AsOf = d }).Single();
                Assert.Equal("As issued", On(new DateTime(2026, 8, 15)).InForceVersionLabel);
                Assert.Equal("Amended", On(new DateTime(2026, 10, 1)).InForceVersionLabel);
                Assert.Null(On(new DateTime(2026, 7, 1)).InForceVersionLabel);
                Assert.Empty(app.Library.Search(new LibrarySearch { Text = title, AsOf = new DateTime(2026, 7, 1), InForceOnly = true }));

                var versions = app.Library.GetDocument(doc).Versions;
                Assert.Equal(LegalStatus.Superseded, versions.Single(v => v.Id == v1).StatusToday);
                Assert.Equal(LegalStatus.InForce, versions.Single(v => v.Id == v2).StatusToday);
            }

            // An engagement spanning the amendment gets each version for its own part of the period.
            var t = World.Value;
            var engagement = TestWorld.CreateEngagement(t, periodStart: new DateTime(2026, 7, 1), periodEnd: new DateTime(2026, 12, 31));
            using (var app = As(t.Manager))
            {
                var sources = app.Library.GetEngagementApplicability(engagement).Applicable.Where(a => a.DocumentId == doc).OrderBy(a => a.AppliesFrom).ToList();
                Assert.Equal(2, sources.Count);
                Assert.Equal((v1, new DateTime(2026, 7, 31), new DateTime(2026, 9, 30)), (sources[0].VersionId, sources[0].AppliesFrom, sources[0].AppliesTo));
                Assert.Equal((v2, new DateTime(2026, 10, 1), new DateTime(2026, 12, 31)), (sources[1].VersionId, sources[1].AppliesFrom, sources[1].AppliesTo));
                Assert.All(sources, s => Assert.False(s.CoversWholePeriod));
            }
        }

        [Fact]
        public void Published_versions_of_one_document_may_not_overlap()
        {
            var doc = NewDocument();
            PublishedVersion(doc, "Open ended", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            var v2 = DraftVersion(doc, "Later", new DateTime(2026, 10, 1), null, EntityCategory.CommercialBank);
            VerifyAll(v2);
            var ex = Assert.Throws<ValidationFailedException>(() => Publish(v2));
            Assert.Contains(ex.Errors, e => e.Contains("overlap"));
        }

        [Fact]
        public void Publishing_requires_dates_source_scope_and_verified_clauses()
        {
            var doc = NewDocument();
            using (var app = As(Lib.Value.Librarian))
            {
                var bare = app.Library.CreateVersion(doc, new VersionRequest { VersionLabel = "Bare" });
                var gaps = app.Library.GetVersion(bare).PublishGaps;
                Assert.Contains(gaps, g => g.Contains("effective-from"));
                Assert.Contains(gaps, g => g.Contains("source link"));
                Assert.Contains(gaps, g => g.Contains("entity category"));
                Assert.Contains(gaps, g => g.Contains("clause"));
            }

            var unverified = DraftVersion(doc, "Unverified", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            var ex = Assert.Throws<ValidationFailedException>(() => Publish(unverified));
            Assert.Contains(ex.Errors, e => e.Contains("not yet verified"));
        }

        [Fact]
        public void Published_versions_and_verified_clauses_are_immutable()
        {
            var doc = NewDocument();
            var v = PublishedVersion(doc, "Fixed", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            using (var app = As(Lib.Value.Librarian))
            {
                var version = app.Library.GetVersion(v);
                Assert.Throws<ValidationFailedException>(() => app.Library.UpdateVersion(v, version.RowVersion, new VersionRequest { VersionLabel = "Changed", EffectiveFrom = new DateTime(2025, 1, 1) }));
                Assert.Throws<ValidationFailedException>(() => app.Library.SetVersionScope(v, new[] { EntityCategory.SmallFinanceBank }));
                Assert.Throws<ValidationFailedException>(() => app.Library.AddClause(v, "99", null, 1, "Inserted text"));
                var clause = app.Library.GetClause(version.Clauses[0].Id);
                Assert.Throws<ValidationFailedException>(() => app.Library.UpdateClause(clause.Id, clause.RowVersion, clause.Reference, null, 1, "Edited text"));
            }
        }

        [Fact]
        public void A_repeal_ends_application_and_is_flagged()
        {
            var doc = NewDocument();
            PublishedVersion(doc, "Current", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            using (var app = As(Lib.Value.Librarian))
            {
                // Only a reviewer may record a repeal.
                var row = app.Library.GetDocument(doc).RowVersion;
                Assert.Throws<AccessDeniedException>(() => app.Library.RecordRepeal(doc, row, new DateTime(2026, 9, 1), "SYN/REPEAL/1", "https://example.test/repeal"));
            }
            using (var app = As(Lib.Value.Reviewer))
            {
                app.Library.RecordRepeal(doc, app.Library.GetDocument(doc).RowVersion, new DateTime(2026, 9, 1), "SYN/REPEAL/1", "https://example.test/repeal");
                var title = app.Library.GetDocument(doc).Title;
                Assert.Equal(LegalStatus.Repealed, app.Library.Search(new LibrarySearch { Text = title, AsOf = new DateTime(2026, 9, 15) }).Single().StatusOnDate);
                Assert.Equal(LegalStatus.InForce, app.Library.Search(new LibrarySearch { Text = title, AsOf = new DateTime(2026, 8, 31) }).Single().StatusOnDate);
            }

            var t = World.Value;
            var engagement = TestWorld.CreateEngagement(t);
            using (var app = As(t.Manager))
            {
                var source = app.Library.GetEngagementApplicability(engagement).Applicable.Single(a => a.DocumentId == doc);
                Assert.Equal(new DateTime(2026, 7, 1), source.AppliesFrom);
                Assert.Equal(new DateTime(2026, 8, 31), source.AppliesTo);
            }
        }

        // ------------------------------------------------------------ entity scope

        [Fact]
        public void Commercial_bank_sources_are_never_applied_to_other_categories()
        {
            var doc = NewDocument();
            PublishedVersion(doc, "CB only", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            var t = World.Value;

            var commercial = TestWorld.CreateEngagement(t);
            var sfb = TestWorld.CreateEngagement(t, entityId: NewEntity(t, EntityCategory.SmallFinanceBank));
            var ucb = TestWorld.CreateEngagement(t, entityId: NewEntity(t, EntityCategory.UrbanCooperativeBank));
            using (var app = As(t.Manager))
            {
                Assert.Contains(app.Library.GetEngagementApplicability(commercial).Applicable, a => a.DocumentId == doc);

                foreach (var other in new[] { sfb, ucb })
                {
                    var result = app.Library.GetEngagementApplicability(other);
                    Assert.DoesNotContain(result.Applicable, a => a.DocumentId == doc);
                    Assert.Contains(result.NotForThisCategory, e => e.DocumentId == doc && e.Categories.SequenceEqual(new[] { EntityCategory.CommercialBank }));
                }
            }
        }

        [Fact]
        public void An_engagement_without_covering_sources_gets_a_warning()
        {
            var t = World.Value;
            // No test publishes anything for NBFCs.
            var engagement = TestWorld.CreateEngagement(t, entityId: NewEntity(t, EntityCategory.Nbfc));
            using (var app = As(t.Manager))
            {
                var result = app.Library.GetEngagementApplicability(engagement);
                Assert.Empty(result.Applicable);
                Assert.Equal(EntityCategory.Nbfc, result.EntityCategory);
                Assert.Contains("does not mean no requirements apply", result.Warning);
            }
        }

        [Fact]
        public void Search_filters_by_category_and_issuer()
        {
            var doc = NewDocument();
            PublishedVersion(doc, "SFB", new DateTime(2026, 1, 1), null, EntityCategory.SmallFinanceBank);
            using (var app = As(World.Value.Auditor))
            {
                var title = app.Library.GetDocument(doc).Title;
                Assert.Single(app.Library.Search(new LibrarySearch { Text = title, Category = EntityCategory.SmallFinanceBank }));
                Assert.Empty(app.Library.Search(new LibrarySearch { Text = title, Category = EntityCategory.CommercialBank }));
                Assert.Empty(app.Library.Search(new LibrarySearch { Text = title, Issuer = Issuer.ReserveBankOfIndia }));
                // Clause-text search finds verified text.
                Assert.Contains(app.Library.Search(new LibrarySearch { Text = "synthetic register of test items", Category = EntityCategory.SmallFinanceBank }), d => d.Id == doc);
            }
        }

        [Fact]
        public void Official_issuers_require_official_source_links()
        {
            var doc = NewDocument(Issuer.ReserveBankOfIndia);
            using (var app = As(Lib.Value.Librarian))
            {
                Assert.Throws<ValidationFailedException>(() => app.Library.CreateVersion(doc, new VersionRequest { VersionLabel = "x", SourceUrl = "https://taxguru.in/rbi/x" }));
                Assert.Throws<ValidationFailedException>(() => app.Library.CreateVersion(doc, new VersionRequest { VersionLabel = "x", SourceUrl = "http://www.rbi.org.in/x" }));
                app.Library.CreateVersion(doc, new VersionRequest { VersionLabel = "ok", SourceUrl = "https://www.rbi.org.in/Scripts/x.aspx" });
            }
        }

        // ------------------------------------------------------------ obligations and citations

        [Fact]
        public void Suggestions_need_citations_to_verified_clauses_of_the_same_version()
        {
            var doc = NewDocument();
            var v = DraftVersion(doc, "Draft", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            var other = DraftVersion(NewDocument(), "Other", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            using (var app = As(Lib.Value.Librarian))
            {
                var para2 = app.Library.GetVersion(v).Clauses.Single(c => c.Reference == "2").Id;
                var foreign = app.Library.GetVersion(other).Clauses[0].Id;
                ObligationRequest Ai(params Guid[] clauses) => new ObligationRequest
                {
                    VersionId = v, ClauseIds = clauses, Statement = "Maintain a synthetic register.",
                    Provenance = ObligationProvenance.AiSuggestion, SuggestedBy = "fake-model/1"
                };

                Assert.Throws<ValidationFailedException>(() => app.Library.ProposeObligation(Ai()));              // no citation
                Assert.Throws<ValidationFailedException>(() => app.Library.ProposeObligation(Ai(para2)));         // clause not verified
                VerifyAll(v);
                VerifyAll(other);
                Assert.Throws<ValidationFailedException>(() => app.Library.ProposeObligation(Ai(foreign)));       // other version
                Assert.Throws<ValidationFailedException>(() => app.Library.ProposeObligation(Ai(Guid.NewGuid()))); // unknown clause
                var noModel = Ai(para2);
                noModel.SuggestedBy = null;
                Assert.Throws<ValidationFailedException>(() => app.Library.ProposeObligation(noModel));           // provenance not recorded

                var id = app.Library.ProposeObligation(Ai(para2));
                var view = app.Library.GetVersion(v).Obligations.Single(o => o.Id == id);
                Assert.Equal(ObligationStatus.Proposed, view.Status);
                Assert.Equal(ObligationProvenance.AiSuggestion, view.Provenance);
                Assert.Equal("2", view.Citations.Single().Reference);
                Assert.Equal(1, view.Citations.Single().PageNumber);
            }
        }

        [Fact]
        public void Rule_suggestions_are_verbatim_and_need_a_second_person_to_approve()
        {
            var doc = NewDocument();
            var v = DraftVersion(doc, "Draft", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            VerifyAll(v);
            Guid para2;
            using (var app = As(Lib.Value.Librarian))
            {
                para2 = app.Library.GetVersion(v).Clauses.Single(c => c.Reference == "2").Id;
                Assert.Equal(2, app.Library.SuggestObligations(para2));
                Assert.Equal(0, app.Library.SuggestObligations(para2)); // idempotent

                var suggestions = app.Library.GetClause(para2).Obligations;
                Assert.Equal(new[] { "The test entity shall maintain a synthetic register of test items.", "It should review the register at intervals it decides." },
                    suggestions.Select(o => o.Statement).ToArray());
                Assert.All(suggestions, o => Assert.Equal(ObligationProvenance.RuleBasedSuggestion, o.Provenance));
                Assert.All(suggestions, o => Assert.Equal(ObligationCandidateFinder.RuleName, o.SuggestedBy));

                // Source text cannot be reworded; supporting fields can be added.
                var first = suggestions[0];
                Assert.Throws<ValidationFailedException>(() => app.Library.UpdateObligation(first.Id, first.RowVersion, "Reworded statement", null, null, null, null));
                app.Library.UpdateObligation(first.Id, first.RowVersion, first.Statement, "Synthetic condition", "Synthetic risk", "Synthetic control", "Synthetic evidence");
            }

            var people = Lib.Value;
            var both = TestWorld.NewUser("Librarian Reviewer", false, PlatformRoles.RegulatoryLibrarian, PlatformRoles.RegulatoryReviewer);
            Guid own;
            using (var app = As(both))
            {
                own = app.Library.ProposeObligation(new ObligationRequest { VersionId = v, ClauseIds = new[] { para2 }, Statement = "Human-authored synthetic obligation.", Provenance = ObligationProvenance.HumanAuthored });
                var mine = app.Library.GetClause(para2).Obligations.Single(o => o.Id == own);
                Assert.Throws<AccessDeniedException>(() => app.Library.ReviewObligation(own, mine.RowVersion, true, null));
            }

            using (var app = As(people.Reviewer))
            {
                var list = app.Library.GetClause(para2).Obligations;
                var approve = list.Single(o => o.Statement.StartsWith("The test entity"));
                var reject = list.Single(o => o.Statement.StartsWith("It should"));
                app.Library.ReviewObligation(approve.Id, approve.RowVersion, true, null);
                Assert.Throws<ValidationFailedException>(() => app.Library.ReviewObligation(reject.Id, reject.RowVersion, false, null));
                app.Library.ReviewObligation(reject.Id, reject.RowVersion, false, "Synthetic rejection reason.");
                Assert.Throws<ValidationFailedException>(() => app.Library.ReviewObligation(approve.Id, app.Library.GetClause(para2).Obligations.Single(o => o.Id == approve.Id).RowVersion, false, "Again"));
            }

            Publish(v);
            using (var app = As(World.Value.Auditor))
            {
                // Tenant users see approved obligations only.
                var visible = app.Library.GetClause(para2).Obligations;
                Assert.Equal(ObligationStatus.Approved, visible.Single().Status);
                Assert.Equal("Synthetic evidence", visible.Single().ExpectedEvidence);
            }
            Assert.True(TestWorld.CountEventsFor("Obligation", own) >= 1);
        }

        // ------------------------------------------------------------ permissions and segregation

        [Fact]
        public void Reviewers_never_verify_or_publish_their_own_work()
        {
            var both = TestWorld.NewUser("Dual Role", false, PlatformRoles.RegulatoryLibrarian, PlatformRoles.RegulatoryReviewer);
            Guid v;
            using (var app = As(both))
            {
                var doc = app.Library.CreateDocument(new DocumentRequest { Issuer = Issuer.Other, DocumentType = RegulatoryDocumentType.Other, Title = TestWorld.Unique("SYNTHETIC Dual"), JurisdictionCode = "IN" });
                v = app.Library.CreateVersion(doc, new VersionRequest { VersionLabel = "Own", EffectiveFrom = new DateTime(2026, 1, 1), SourceUrl = "https://example.test/own" });
                app.Library.SetVersionScope(v, new[] { EntityCategory.CommercialBank });
                var clause = app.Library.AddClause(v, "1", null, 1, "1. Synthetic transcribed clause.");
                Assert.Throws<AccessDeniedException>(() => app.Library.VerifyClause(clause, app.Library.GetClause(clause).RowVersion));
            }
            VerifyAll(v);
            using (var app = As(both))
            {
                Assert.Throws<AccessDeniedException>(() => app.Library.PublishVersion(v, app.Library.GetVersion(v).RowVersion));
            }
            Publish(v);
        }

        [Fact]
        public void Roles_are_enforced_on_the_server()
        {
            var t = World.Value;
            var people = Lib.Value;
            var outsider = TestWorld.NewUser("No Organisation");
            var draftDoc = NewDocument();
            var draft = DraftVersion(draftDoc, "Draft", new DateTime(2026, 1, 1), null, EntityCategory.CommercialBank);
            var denialsBefore = TestWorld.CountEvents(AuditActions.AccessDenied);

            using (var app = As(outsider))
            {
                Assert.Throws<AccessDeniedException>(() => app.Library.Search(new LibrarySearch()));
            }
            using (var app = As(t.Auditor))
            {
                Assert.DoesNotContain(app.Library.Search(new LibrarySearch()), d => d.Id == draftDoc); // drafts are hidden
                Assert.Throws<AccessDeniedException>(() => app.Library.GetDocument(draftDoc));
                Assert.Throws<AccessDeniedException>(() => app.Library.GetVersion(draft));
                Assert.Throws<AccessDeniedException>(() => app.Library.GetReviewQueue());
                Assert.Throws<AccessDeniedException>(() => app.Library.CreateDocument(new DocumentRequest { Issuer = Issuer.Other, DocumentType = RegulatoryDocumentType.Other, Title = "x", JurisdictionCode = "IN" }));
                Assert.Throws<AccessDeniedException>(() => app.Library.ImportStarterCatalogue());
            }
            using (var app = As(t.PlatformAdmin))
            {
                // Platform administration does not include library authority.
                Assert.Throws<AccessDeniedException>(() => app.Library.CreateDocument(new DocumentRequest { Issuer = Issuer.Other, DocumentType = RegulatoryDocumentType.Other, Title = "x", JurisdictionCode = "IN" }));
            }
            using (var app = As(people.Reviewer))
            {
                Assert.Throws<AccessDeniedException>(() => app.Library.CreateVersion(draftDoc, new VersionRequest { VersionLabel = "x" }));
                Assert.Throws<AccessDeniedException>(() => app.Library.SegmentClauses(draft));
            }
            using (var app = As(people.Librarian))
            {
                var clause = app.Library.GetVersion(draft).Clauses[0].Id;
                Assert.Throws<AccessDeniedException>(() => app.Library.VerifyClause(clause, app.Library.GetClause(clause).RowVersion));
                Assert.Throws<AccessDeniedException>(() => app.Library.PublishVersion(draft, app.Library.GetVersion(draft).RowVersion));
                Assert.Throws<AccessDeniedException>(() => app.Library.GrantLibraryRole(TestWorld.EmailOf(outsider), PlatformRoles.RegulatoryReviewer));
                Assert.Throws<AccessDeniedException>(() => app.Library.GetVersion(Guid.NewGuid()));
            }

            Assert.Equal(13, TestWorld.CountEvents(AuditActions.AccessDenied) - denialsBefore); // one per denied call above
        }

        [Fact]
        public void Platform_administrators_grant_and_revoke_library_roles()
        {
            var admin = World.Value.PlatformAdmin;
            var user = TestWorld.NewUser("Future Librarian");
            using (var app = As(admin))
            {
                app.Library.GrantLibraryRole(TestWorld.EmailOf(user), PlatformRoles.RegulatoryLibrarian);
                app.Library.GrantLibraryRole(TestWorld.EmailOf(user), PlatformRoles.RegulatoryLibrarian); // no duplicate
                Assert.Single(app.Library.ListLibraryRoleHolders(), h => h.UserId == user);
                Assert.Throws<ValidationFailedException>(() => app.Library.GrantLibraryRole(TestWorld.EmailOf(user), PlatformRoles.PlatformAdministrator));
            }
            using (var app = As(user)) Assert.True(app.Library.GetPermissions().CanEdit);
            using (var app = As(admin)) app.Library.RevokeLibraryRole(user, PlatformRoles.RegulatoryLibrarian);
            using (var app = As(user)) Assert.False(app.Library.GetPermissions().CanEdit);
            Assert.Equal(1, TestWorld.CountEvents(AuditActions.LibraryRoleGranted, admin));
        }

        // ------------------------------------------------------------ starter catalogue

        [Fact]
        public void Starter_catalogue_is_draft_only_idempotent_and_never_applied()
        {
            using (var app = As(Lib.Value.Librarian))
            {
                app.Library.ImportStarterCatalogue();
                Assert.Equal(0, app.Library.ImportStarterCatalogue());

                var iaf = app.Library.Search(new LibrarySearch { Text = "Commercial Banks – Internal Audit Function" }).Single();
                var detail = app.Library.GetDocument(iaf.Id);
                Assert.Equal("RBI/DoS/2026-27/413; DoS.CO.PPG.7/11.01.005/2026-27", detail.ReferenceNumber);
                Assert.Equal(2, detail.Versions.Count);
                Assert.All(detail.Versions, v => Assert.Equal(VersionStatus.Draft, v.Status));
                Assert.All(detail.Versions, v => Assert.Equal(new[] { EntityCategory.CommercialBank }, v.Categories));
                Assert.All(detail.Versions, v => Assert.Equal(0, v.ClauseCount));
                var asIssued = detail.Versions.Single(v => v.VersionLabel == "As issued, 31 July 2026");
                var updated = app.Library.GetVersion(detail.Versions.Single(v => v.VersionLabel == "Updated as on 1 October 2026").Id);
                Assert.Equal(asIssued.Id, updated.SupersedesVersionId);

                var t = World.Value;
                var engagement = TestWorld.CreateEngagement(t);
                using (var manager = As(t.Manager))
                {
                    Assert.DoesNotContain(manager.Library.GetEngagementApplicability(engagement).Applicable, a => a.DocumentId == iaf.Id);
                }
            }
        }
    }
}
