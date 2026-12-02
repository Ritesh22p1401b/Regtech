using System;
using System.IO;
using System.Linq;
using System.Text;
using Regtech.Application;
using Regtech.Application.Evidence;
using Regtech.Application.Findings;
using Regtech.Application.Library;
using Regtech.Domain.Entities;
using Regtech.Domain.Evidence;
using Regtech.Domain.Findings;
using Regtech.Domain.Regulatory;
using Regtech.Domain.Risk;
using Regtech.Tests.Agents;
using Regtech.Tests.Evidence;
using Regtech.Tests.Scenarios;
using Regtech.Tests.Workpapers;

namespace Regtech.Tests.Findings
{
    /// <summary>
    /// A synthetic engagement (manager leads; auditor; reviewer manager reviews; a read-only member; Branch A in scope) with one
    /// uploaded evidence file and one verified clause of a published synthetic direction. All data is synthetic test data.
    /// </summary>
    internal sealed class FindingWorld
    {
        public Tenant T;
        public Guid Engagement;
        public string ReadOnly;
        public Guid File;
        public Guid Clause;

        public static FindingWorld Create(Tenant tenant = null)
        {
            var w = WorkWorld.Create(tenant);
            var f = new FindingWorld { T = w.T, Engagement = w.Engagement, ReadOnly = w.ReadOnly };
            f.File = f.Upload("synthetic-cash-register.csv", "date,balance\n2026-07-01,100\n");
            f.Clause = PublishedClause("2. The test entity shall reconcile the synthetic cash register daily.");
            return f;
        }

        /// <summary>Wraps an <see cref="AgentWorld"/> (created with its library) so agent tests can use the finding helpers.</summary>
        public static FindingWorld From(AgentWorld a) =>
            new FindingWorld { T = a.T, Engagement = a.Engagement, ReadOnly = a.ReadOnlyMember, File = a.PdfFile, Clause = a.ClauseId };

        public static ReguAuditApplication As(string user) => TestWorld.As(user);

        public Guid Upload(string name, string csv, Guid? engagement = null)
        {
            using (var app = TestWorld.As(T.Manager, new FakeScanner()))
            {
                var request = app.Evidence.CreateRequest(engagement ?? Engagement, new EvidenceRequestInput
                {
                    Category = "Synthetic", Title = TestWorld.Unique("Synthetic finding evidence"), AssignedClientUserId = T.Client, Confidentiality = ConfidentialityClass.Confidential
                });
                app.Evidence.SendRequest(request);
                return app.Evidence.Upload(new EvidenceUpload
                {
                    RequestId = request, FileName = name, DeclaredContentType = "text/csv", Content = new MemoryStream(new UTF8Encoding(false).GetBytes(csv))
                }).FileId;
            }
        }

        public static Guid PublishedClause(string paragraph, DateTime? effectiveFrom = null, DateTime? effectiveTo = null, EntityCategory category = EntityCategory.CommercialBank)
        {
            var librarian = TestWorld.NewUser("Finding Librarian", false, Regtech.Infrastructure.Identity.PlatformRoles.RegulatoryLibrarian);
            var reviewer = TestWorld.NewUser("Finding Reg Reviewer", false, Regtech.Infrastructure.Identity.PlatformRoles.RegulatoryReviewer);
            var text = "SYNTHETIC TEST DIRECTION (not a real regulatory text)\n1. Short title. Synthetic directions for automated finding tests.\n" + paragraph + "\n";
            Guid version;
            using (var app = TestWorld.As(librarian))
            {
                var doc = app.Library.CreateDocument(new DocumentRequest
                {
                    Issuer = Issuer.Other, DocumentType = RegulatoryDocumentType.Direction,
                    Title = TestWorld.Unique("SYNTHETIC Finding Direction"), ReferenceNumber = TestWorld.Unique("SYN/FND"), JurisdictionCode = "IN"
                });
                version = app.Library.CreateVersion(doc, new VersionRequest
                {
                    VersionLabel = "Synthetic", EffectiveFrom = effectiveFrom ?? new DateTime(2026, 1, 1), EffectiveTo = effectiveTo, SourceUrl = "https://example.test/synthetic/" + Guid.NewGuid().ToString("N")
                });
                app.Library.SetVersionScope(version, new[] { category });
                app.Library.UploadSourceFile(version, "synthetic.txt", Encoding.UTF8.GetBytes(text));
                app.Library.SegmentClauses(version);
            }
            using (var app = TestWorld.As(reviewer))
            {
                foreach (var c in app.Library.GetVersion(version).Clauses) app.Library.VerifyClause(c.Id, app.Library.GetClause(c.Id).RowVersion);
                app.Library.PublishVersion(version, app.Library.GetVersion(version).RowVersion);
                return app.Library.GetVersion(version).Clauses.Single(c => app.Library.GetClause(c.Id).VerbatimText.Contains("synthetic cash register")).Id;
            }
        }

        public static FindingInput Input(string title = "Synthetic cash register not reconciled", FindingRating rating = FindingRating.High,
            bool serious = false, bool irregularity = false) => new FindingInput
        {
            Title = title,
            Area = "Cash",
            Condition = "The synthetic cash register was not reconciled on 12 of 20 sampled days.",
            Effect = "Differences in cash may go undetected (synthetic).",
            Recommendation = "Reconcile the cash register daily and record the reviewer's sign-off.",
            Rating = rating,
            Serious = serious,
            SuspectedIrregularity = irregularity
        };

        /// <summary>A draft with evidence and a cited clause (ready to submit).</summary>
        public Guid Draft(string user = null, FindingInput input = null)
        {
            using (var app = As(user ?? T.Auditor))
            {
                var id = app.Findings.CreateFinding(Engagement, input ?? Input());
                app.Findings.AddLink(id, FindingLinkKind.EvidenceFile, File);
                app.Findings.AddClause(id, Clause);
                return id;
            }
        }

        public Guid Submitted(string user = null, FindingInput input = null)
        {
            var id = Draft(user, input);
            using (var app = As(user ?? T.Auditor)) app.Findings.SubmitFinding(id, app.Findings.GetFinding(id).RowVersion);
            return id;
        }

        public Guid Approved(FindingInput input = null)
        {
            var id = Submitted(null, input);
            using (var app = As(T.Manager)) app.Findings.ApproveFinding(id, app.Findings.GetFinding(id).RowVersion);
            return id;
        }

        public Guid Issued(FindingInput input = null, DateTime? due = null)
        {
            var id = Approved(input);
            using (var app = As(T.Manager))
            {
                var d = app.Findings.GetFinding(id);
                if (d.NeedsEscalation)
                {
                    app.Findings.RecordEscalation(id, new EscalationInput { EscalatedTo = "Synthetic Audit Committee secretary", EscalatedOn = DateTime.UtcNow.Date, Reference = "SYN-ESC-1" }, d.RowVersion);
                    d = app.Findings.GetFinding(id);
                }
                app.Findings.IssueFinding(id, new IssueInput { ResponderUserId = T.Client, ResponseDueDate = due ?? DateTime.UtcNow.Date.AddDays(14) }, d.RowVersion);
            }
            return id;
        }

        public FindingDetail Get(string user, Guid id)
        {
            using (var app = As(user)) return app.Findings.GetFinding(id);
        }
    }
}
