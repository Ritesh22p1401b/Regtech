using System;
using System.IO;
using System.Linq;
using Regtech.Application;
using Regtech.Application.Common;
using Regtech.Application.Evidence;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Evidence;
using Regtech.Infrastructure.Persistence;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Evidence
{
    [Collection(DatabaseCollection.Name)]
    public class EvidenceWorkspaceTests
    {
        /// <summary>An engagement led by the manager, with an auditor, a reviewer and a read-only member, scoped to branch A.</summary>
        private sealed class Scenario
        {
            public Tenant T;
            public Guid Engagement;
            public string ReadOnlyMember;
            public string OtherClient;
        }

        private static Scenario NewScenario()
        {
            var s = new Scenario { T = TestWorld.CreateTenant() };
            s.Engagement = TestWorld.CreateEngagement(s.T);
            using (var app = TestWorld.As(s.T.OrgAdmin))
            {
                s.ReadOnlyMember = TestWorld.NewUser("Read Only");
                app.Organisations.AddMember(s.T.OrganisationId, TestWorld.EmailOf(s.ReadOnlyMember), "Read Only", null, Domain.Organisations.OrganisationRole.ReadOnlyReviewer);
                s.OtherClient = TestWorld.NewUser("Other Client");
                app.Organisations.AddMember(s.T.OrganisationId, TestWorld.EmailOf(s.OtherClient), "Other Client", null, Domain.Organisations.OrganisationRole.ClientContributor);
            }
            using (var app = TestWorld.As(s.T.Manager))
            {
                app.Engagements.SetScope(s.Engagement, new[] { s.T.BranchA });
                app.Engagements.AddTeamMember(s.Engagement, s.T.Auditor, EngagementRole.Auditor);
                app.Engagements.AddTeamMember(s.Engagement, s.T.ReviewerManager, EngagementRole.Reviewer);
                app.Engagements.AddTeamMember(s.Engagement, s.ReadOnlyMember, EngagementRole.ReadOnly);
            }
            return s;
        }

        private static Guid NewSentRequest(Scenario s, string client = null, DateTime? due = null, Guid? branch = null)
        {
            using (var app = TestWorld.As(s.T.Manager))
            {
                var id = app.Evidence.CreateRequest(s.Engagement, new EvidenceRequestInput
                {
                    Category = "Cash",
                    Title = "Cash balance register for the period",
                    BusinessUnitId = branch ?? s.T.BranchA,
                    PeriodFrom = new DateTime(2026, 7, 1),
                    PeriodTo = new DateTime(2026, 9, 30),
                    DueDate = due,
                    AssignedClientUserId = client ?? s.T.Client,
                    Confidentiality = ConfidentialityClass.Confidential
                });
                app.Evidence.SendRequest(id);
                return id;
            }
        }

        private static EvidenceUploadResult Upload(ReguAuditApplication app, Guid request, string name, byte[] bytes, Guid? replaces = null) =>
            app.Evidence.Upload(new EvidenceUpload
            {
                RequestId = request,
                FileName = name,
                DeclaredContentType = "application/octet-stream",
                Content = new MemoryStream(bytes),
                ReplacesFileId = replaces
            });

        private static EvidenceFile StoredRow(Guid fileId)
        {
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString)) return db.EvidenceFiles.AsNoTracking().Single(f => f.Id == fileId);
        }

        private static int StoredObjectCount(Guid organisationId)
        {
            var folder = Path.Combine(TestWorld.EvidenceStorePath, organisationId.ToString("N"));
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length : 0;
        }

        // ------------------------------------------------------------ happy path

        [Fact]
        public void Client_upload_is_hashed_scanned_checked_and_reviewed_to_acceptance()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            var scanner = new FakeScanner();
            var pdf = SampleFiles.Pdf();

            EvidenceUploadResult result;
            using (var app = TestWorld.As(s.T.Client, scanner))
            {
                Assert.Contains(app.Evidence.GetMyRequests(), r => r.Id == request);
                result = Upload(app, request, "cash-register.pdf", pdf);
            }

            Assert.Equal(SampleFiles.Sha256(pdf), result.Sha256);
            Assert.Equal(FileProcessingStatus.Readable, result.ProcessingStatus);
            Assert.Equal(MalwareScanStatus.Clean, result.ScanStatus);
            Assert.Equal(1, scanner.Calls);

            var row = StoredRow(result.FileId);
            Assert.Equal(EvidenceFileType.Pdf, row.DetectedType);
            Assert.Equal(pdf.Length, row.SizeBytes);
            Assert.Equal(1, row.PageCount);
            Assert.Equal(s.T.Client, row.UploadedByUserId);
            Assert.DoesNotContain("cash-register", row.StorageKey);          // generated storage name
            Assert.EndsWith(".bin", row.StorageKey);
            Assert.False(row.StorageKey.StartsWith(TestWorld.EvidenceStorePath, StringComparison.OrdinalIgnoreCase));

            using (var app = TestWorld.As(s.T.ReviewerManager))
            {
                var detail = app.Evidence.GetRequest(request);
                Assert.Equal(EvidenceRequestStatus.NeedsReview, detail.Status);
                Assert.True(detail.Permissions.CanReview);
                app.Evidence.ReviewFile(result.FileId, accept: true, comment: null);
                app.Evidence.DecideRequest(request, EvidenceRequestDecision.Accept, null, app.Evidence.GetRequest(request).RowVersion);
                Assert.Equal(EvidenceRequestStatus.Accepted, app.Evidence.GetRequest(request).Status);

                var history = app.Evidence.GetRequest(request).History.Select(h => h.Action).ToList();
                Assert.Contains(AuditActions.EvidenceFileUploaded, history);
                Assert.Contains(AuditActions.EvidenceFileProcessed, history);
                Assert.Contains(AuditActions.EvidenceFileReviewed, history);
                Assert.Contains(AuditActions.EvidenceRequestStatusChanged, history);
            }

            using (var app = TestWorld.As(s.T.Client, scanner))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => Upload(app, request, "late.pdf", SampleFiles.Pdf("late")));
                Assert.Contains("not accepting", ex.Message);
            }
        }

        [Fact]
        public void Every_accepted_format_can_be_uploaded_and_read()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            var files = new[]
            {
                ("a.pdf", SampleFiles.Pdf(), EvidenceFileType.Pdf),
                ("b.docx", SampleFiles.Docx(), EvidenceFileType.Docx),
                ("c.xlsx", SampleFiles.Xlsx(), EvidenceFileType.Xlsx),
                ("d.xls", SampleFiles.Xls(), EvidenceFileType.Xls),
                ("e.csv", SampleFiles.Csv(), EvidenceFileType.Csv),
                ("f.png", SampleFiles.Png(), EvidenceFileType.Png),
                ("g.JPG", SampleFiles.Jpeg(), EvidenceFileType.Jpeg)
            };
            using (var app = TestWorld.As(s.T.Auditor, new FakeScanner()))
            {
                foreach (var (name, bytes, type) in files)
                {
                    var result = Upload(app, request, name, bytes);
                    Assert.True(result.ProcessingStatus == FileProcessingStatus.Readable, name + ": " + result.Message);
                    Assert.Equal(type, StoredRow(result.FileId).DetectedType);
                }
            }
        }

        // ------------------------------------------------------------ refused uploads

        [Theory]
        [InlineData("invoice.pdf")]
        [InlineData("ledger.xlsx")]
        [InlineData("photo.png")]
        public void Disguised_executable_is_refused_audited_and_not_kept(string name)
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            var rejectedBefore = TestWorld.CountEventsFor("EvidenceRequest", request);
            using (var app = TestWorld.As(s.T.Auditor, new FakeScanner()))
            {
                Assert.Throws<ValidationFailedException>(() => Upload(app, request, name, SampleFiles.Executable()));
            }
            Assert.Equal(0, StoredObjectCount(s.T.OrganisationId));
            Assert.True(TestWorld.CountEventsFor("EvidenceRequest", request) > rejectedBefore);
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                Assert.False(db.EvidenceFiles.Any(f => f.RequestId == request));
                var id = request.ToString();
                Assert.True(db.AuditEvents.Any(e => e.Action == AuditActions.EvidenceUploadRejected && e.EntityId == id));
            }
        }

        [Theory]
        [InlineData("run.exe")]
        [InlineData("macro.xlsm")]
        [InlineData("page.html")]
        [InlineData("archive.zip")]
        [InlineData("noextension")]
        public void Unapproved_extensions_are_refused(string name)
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            using (var app = TestWorld.As(s.T.Auditor, new FakeScanner()))
            {
                Assert.Throws<ValidationFailedException>(() => Upload(app, request, name, SampleFiles.Csv()));
            }
            Assert.Equal(0, StoredObjectCount(s.T.OrganisationId));
        }

        [Fact]
        public void Oversized_and_macro_enabled_uploads_are_refused()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            var small = new EvidenceSettings { StorePath = TestWorld.EvidenceStorePath, MaxUploadBytes = 1024 };
            using (var app = TestWorld.As(s.T.Auditor, new FakeScanner(), small))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => Upload(app, request, "big.csv", SampleFiles.Csv(new string('x', 2048))));
                Assert.Contains("limit", ex.Message);
            }
            using (var app = TestWorld.As(s.T.Auditor, new FakeScanner()))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => Upload(app, request, "note.docx", SampleFiles.Docx(withMacros: true)));
                Assert.Contains("Macro", ex.Message);
            }
            Assert.Equal(0, StoredObjectCount(s.T.OrganisationId));
        }

        [Fact]
        public void Path_traversal_in_the_file_name_is_neutralised()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            using (var app = TestWorld.As(s.T.Auditor, new FakeScanner()))
            {
                var result = Upload(app, request, @"..\..\..\Windows\evil.csv", SampleFiles.Csv());
                var row = StoredRow(result.FileId);
                Assert.Equal("evil.csv", row.OriginalFileName);
                Assert.DoesNotContain("..", row.StorageKey);
                Assert.True(File.Exists(Path.Combine(TestWorld.EvidenceStorePath, row.StorageKey.Replace('/', '\\'))));
            }
        }

        [Fact]
        public void Uploads_are_refused_when_a_scan_is_required_but_no_scanner_is_configured()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            var strict = new EvidenceSettings { StorePath = TestWorld.EvidenceStorePath, RequireMalwareScan = true, MalwareScanner = "None" };
            using (var app = TestWorld.As(s.T.Auditor, null, strict))
            {
                Assert.False(app.Evidence.MalwareScannerConfigured);
                var ex = Assert.Throws<ValidationFailedException>(() => Upload(app, request, "a.csv", SampleFiles.Csv()));
                Assert.Contains("malware scanner", ex.Message);
            }
        }

        [Fact]
        public void Without_a_scanner_files_are_marked_not_scanned()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            using (var app = TestWorld.As(s.T.Auditor, null, new EvidenceSettings { StorePath = TestWorld.EvidenceStorePath, MalwareScanner = "None" }))
            {
                var result = Upload(app, request, "a.csv", SampleFiles.Csv());
                Assert.Equal(MalwareScanStatus.NotScanned, result.ScanStatus);
                Assert.Contains("Not scanned", result.Message);
            }
        }

        // ------------------------------------------------------------ unreadable, quarantine, missing

        [Fact]
        public void Unreadable_evidence_is_listed_and_the_request_counts_as_missing()
        {
            var s = NewScenario();
            var request = NewSentRequest(s, due: DateTime.Today.AddDays(-3));
            using (var app = TestWorld.As(s.T.Client, new FakeScanner()))
            {
                var result = Upload(app, request, "statement.pdf", SampleFiles.CorruptPdf());
                Assert.Equal(FileProcessingStatus.Unreadable, result.ProcessingStatus);
            }
            using (var app = TestWorld.As(s.T.Manager))
            {
                var ws = app.Evidence.GetWorkspace(s.Engagement);
                var summary = ws.Requests.Single(r => r.Id == request);
                Assert.Equal(EvidenceRequestStatus.Unreadable, summary.Status);
                Assert.Equal(EvidenceDisplayStatus.Overdue, summary.DisplayStatus);
                Assert.Equal(1, summary.UnreadableFileCount);
                Assert.Contains(ws.Missing, r => r.Id == request);
                Assert.Contains(ws.ProblemFiles, f => f.RequestId == request && f.FileName == "statement.pdf");
            }
        }

        [Fact]
        public void Infected_file_is_quarantined_and_cannot_be_downloaded()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            Guid fileId;
            using (var app = TestWorld.As(s.T.Client, new FakeScanner { Result = MalwareScanStatus.Infected }))
            {
                var result = Upload(app, request, "invoice.pdf", SampleFiles.Pdf());
                Assert.Equal(FileProcessingStatus.Quarantined, result.ProcessingStatus);
                fileId = result.FileId;
            }
            var deniedBefore = TestWorld.CountEvents(AuditActions.AccessDenied, s.T.Manager);
            using (var app = TestWorld.As(s.T.Manager))
            {
                Assert.Throws<ValidationFailedException>(() => app.Evidence.OpenDownload(fileId));
                var ws = app.Evidence.GetWorkspace(s.Engagement);
                Assert.Contains(ws.ProblemFiles, f => f.FileId == fileId && f.ScanStatus == MalwareScanStatus.Infected);
                Assert.False(app.Evidence.GetRequest(request).Files.Single().IsDownloadable);
                Assert.Throws<ValidationFailedException>(() => app.Evidence.Reprocess(fileId));
            }
            Assert.Equal(deniedBefore + 1, TestWorld.CountEvents(AuditActions.AccessDenied, s.T.Manager));
            Assert.Equal(3, TestWorld.CountEventsFor("EvidenceFile", fileId)); // uploaded, quarantined, download denied
        }

        [Fact]
        public void Failed_scan_holds_the_file_until_it_is_reprocessed()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            var scanner = new FakeScanner { Result = MalwareScanStatus.ScanFailed };
            Guid fileId;
            using (var app = TestWorld.As(s.T.Auditor, scanner))
            {
                fileId = Upload(app, request, "a.csv", SampleFiles.Csv()).FileId;
            }
            Assert.Equal(FileProcessingStatus.Quarantined, StoredRow(fileId).ProcessingStatus);

            scanner.Result = MalwareScanStatus.Clean;
            using (var app = TestWorld.As(s.T.Auditor, scanner))
            {
                Assert.Throws<AccessDeniedException>(() => app.Evidence.Reprocess(fileId)); // auditors cannot reprocess
            }
            using (var app = TestWorld.As(s.T.Manager, scanner))
            {
                var result = app.Evidence.Reprocess(fileId);
                Assert.Equal(FileProcessingStatus.Readable, result.ProcessingStatus);
                Assert.Equal(EvidenceRequestStatus.NeedsReview, app.Evidence.GetRequest(request).Status);
            }
        }

        // ------------------------------------------------------------ download

        [Fact]
        public void Authorised_download_returns_the_original_and_is_audited()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            var bytes = SampleFiles.Xlsx();
            Guid fileId;
            using (var app = TestWorld.As(s.T.Client, new FakeScanner())) fileId = Upload(app, request, "ledger.xlsx", bytes).FileId;

            foreach (var user in new[] { s.T.Client, s.T.Manager, s.T.Auditor, s.T.ReviewerManager, s.ReadOnlyMember, s.T.Partner })
            {
                using (var app = TestWorld.As(user))
                using (var download = app.Evidence.OpenDownload(fileId))
                using (var copy = new MemoryStream())
                {
                    download.Content.CopyTo(copy);
                    Assert.Equal(bytes, copy.ToArray());
                    Assert.Equal("ledger.xlsx", download.FileName);
                    Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", download.ContentType);
                }
                Assert.True(TestWorld.CountEvents(AuditActions.EvidenceFileDownloaded, user) >= 1, "download by " + user + " not audited");
            }
        }

        [Fact]
        public void Unauthorised_users_cannot_read_or_download_and_are_logged()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            Guid fileId;
            using (var app = TestWorld.As(s.T.Client, new FakeScanner())) fileId = Upload(app, request, "a.pdf", SampleFiles.Pdf()).FileId;
            var stranger = TestWorld.CreateTenant();

            foreach (var user in new[] { s.T.OutsideAuditor, s.OtherClient, stranger.Partner, stranger.Client, s.T.PlatformAdmin })
            {
                var before = TestWorld.CountEvents(AuditActions.AccessDenied, user);
                using (var app = TestWorld.As(user))
                {
                    Assert.Throws<AccessDeniedException>(() => app.Evidence.OpenDownload(fileId));
                    Assert.Throws<AccessDeniedException>(() => app.Evidence.GetRequest(request));
                    Assert.Throws<AccessDeniedException>(() => app.Evidence.GetWorkspace(s.Engagement));
                    Assert.Throws<AccessDeniedException>(() => Upload(app, request, "x.csv", SampleFiles.Csv()));
                    Assert.DoesNotContain(app.Evidence.GetMyRequests(), r => r.Id == request);
                }
                Assert.Equal(before + 4, TestWorld.CountEvents(AuditActions.AccessDenied, user));
                Assert.Equal(0, TestWorld.CountEvents(AuditActions.EvidenceFileDownloaded, user));
            }

            using (var app = TestWorld.As(s.T.Manager))
            {
                var missing = Assert.Throws<AccessDeniedException>(() => app.Evidence.OpenDownload(Guid.NewGuid()));
                Assert.Equal(AccessDeniedException.GenericMessage, missing.Message);
            }
        }

        [Fact]
        public void Tampered_original_fails_the_integrity_check_on_download()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            Guid fileId;
            using (var app = TestWorld.As(s.T.Client, new FakeScanner())) fileId = Upload(app, request, "a.csv", SampleFiles.Csv()).FileId;

            var path = Path.Combine(TestWorld.EvidenceStorePath, StoredRow(fileId).StorageKey.Replace('/', '\\'));
            File.SetAttributes(path, FileAttributes.Normal);
            File.AppendAllText(path, "tampered");

            using (var app = TestWorld.As(s.T.Manager))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => app.Evidence.OpenDownload(fileId));
                Assert.Contains("integrity", ex.Message);
            }
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                var id = fileId.ToString();
                Assert.True(db.AuditEvents.Any(e => e.Action == AuditActions.EvidenceIntegrityFailure && e.EntityId == id));
            }
            Assert.Equal(0, TestWorld.CountEvents(AuditActions.EvidenceFileDownloaded, s.T.Manager));
        }

        // ------------------------------------------------------------ roles and segregation

        [Fact]
        public void Client_sees_only_sent_requests_assigned_to_them()
        {
            var s = NewScenario();
            var mine = NewSentRequest(s);
            var theirs = NewSentRequest(s, client: s.OtherClient);
            Guid unsent;
            using (var app = TestWorld.As(s.T.Manager))
            {
                unsent = app.Evidence.CreateRequest(s.Engagement, new EvidenceRequestInput { Category = "KYC", Title = "Not yet sent", AssignedClientUserId = s.T.Client });
            }
            using (var app = TestWorld.As(s.T.Client))
            {
                var list = app.Evidence.GetMyRequests().Select(r => r.Id).ToList();
                Assert.Contains(mine, list);
                Assert.DoesNotContain(theirs, list);
                Assert.DoesNotContain(unsent, list);
                Assert.Throws<AccessDeniedException>(() => app.Evidence.GetRequest(theirs));
                Assert.Throws<AccessDeniedException>(() => app.Evidence.GetRequest(unsent));
                Assert.Throws<AccessDeniedException>(() => app.Evidence.GetWorkspace(s.Engagement));

                var detail = app.Evidence.GetRequest(mine);
                Assert.True(detail.Permissions.IsClientView);
                Assert.False(detail.Permissions.CanReview);
                Assert.Empty(detail.History);
                Assert.Throws<AccessDeniedException>(() => app.Evidence.SendRequest(mine));
                Assert.Throws<AccessDeniedException>(() => app.Evidence.DecideRequest(mine, EvidenceRequestDecision.Accept, null, null));
            }
        }

        [Fact]
        public void Read_only_members_cannot_upload_and_auditors_cannot_manage_or_review()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            using (var app = TestWorld.As(s.ReadOnlyMember))
            {
                Assert.NotNull(app.Evidence.GetRequest(request));
                Assert.False(app.Evidence.GetRequest(request).Permissions.CanUpload);
                Assert.Throws<AccessDeniedException>(() => Upload(app, request, "a.csv", SampleFiles.Csv()));
            }
            Guid fileId;
            using (var app = TestWorld.As(s.T.Client, new FakeScanner())) fileId = Upload(app, request, "a.csv", SampleFiles.Csv()).FileId;
            using (var app = TestWorld.As(s.T.Auditor))
            {
                Assert.Throws<AccessDeniedException>(() => app.Evidence.ReviewFile(fileId, true, null));
                Assert.Throws<AccessDeniedException>(() => app.Evidence.MarkNotApplicable(request, "no"));
                Assert.Throws<AccessDeniedException>(() => app.Evidence.CreateRequest(s.Engagement, new EvidenceRequestInput { Category = "X", Title = "Y" }));
            }
        }

        [Fact]
        public void Nobody_reviews_a_file_they_uploaded()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            Guid fileId;
            using (var app = TestWorld.As(s.T.ReviewerManager, new FakeScanner())) fileId = Upload(app, request, "a.csv", SampleFiles.Csv()).FileId;
            using (var app = TestWorld.As(s.T.ReviewerManager))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => app.Evidence.ReviewFile(fileId, true, null));
                Assert.Contains("uploaded yourself", ex.Message);
                Assert.Throws<ValidationFailedException>(() => app.Evidence.DecideRequest(request, EvidenceRequestDecision.Accept, null, null));
            }
            using (var app = TestWorld.As(s.T.Manager))
            {
                Assert.Throws<ValidationFailedException>(() => app.Evidence.ReviewFile(fileId, false, null)); // rejection needs a reason
                app.Evidence.ReviewFile(fileId, false, "Wrong branch");
                app.Evidence.DecideRequest(request, EvidenceRequestDecision.Reject, "Provide the BR001 register", null);
                Assert.Equal(EvidenceRequestStatus.Rejected, app.Evidence.GetRequest(request).Status);
            }
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
            {
                Assert.Equal(s.T.Manager, db.EvidenceFiles.Single(f => f.Id == fileId).ReviewedByUserId);
            }
        }

        [Fact]
        public void Uploads_stop_when_the_engagement_is_cancelled()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            using (var app = TestWorld.As(s.T.Partner))
            {
                app.Engagements.ChangeStatus(s.Engagement, EngagementStatus.Cancelled, app.Engagements.GetEngagement(s.Engagement).RowVersion, "Synthetic test");
            }
            foreach (var user in new[] { s.T.Client, s.T.Auditor, s.T.Manager })
            {
                using (var app = TestWorld.As(user, new FakeScanner()))
                {
                    Assert.Throws<AccessDeniedException>(() => Upload(app, request, "a.csv", SampleFiles.Csv()));
                }
            }
        }

        // ------------------------------------------------------------ versions, duplicates, requests

        [Fact]
        public void New_versions_keep_the_original_and_duplicates_are_flagged()
        {
            var s = NewScenario();
            var first = NewSentRequest(s);
            var second = NewSentRequest(s);
            var bytes = SampleFiles.Csv();
            EvidenceUploadResult v1, v2, dup;
            using (var app = TestWorld.As(s.T.Client, new FakeScanner()))
            {
                v1 = Upload(app, first, "register.csv", bytes);
                v2 = Upload(app, first, "register-corrected.csv", SampleFiles.Csv("date,amount\n2026-07-01,1\n"), replaces: v1.FileId);
                dup = Upload(app, second, "copy.csv", bytes);
                Assert.Throws<AccessDeniedException>(() => Upload(app, second, "x.csv", SampleFiles.Csv("a\n1\n"), replaces: v1.FileId));
            }
            Assert.Equal(2, v2.Version);
            Assert.Equal(v1.FileId, dup.DuplicateOfFileId);
            Assert.Null(v1.DuplicateOfFileId);

            using (var app = TestWorld.As(s.T.Manager))
            {
                var files = app.Evidence.GetRequest(first).Files;
                Assert.Equal(2, files.Count);
                Assert.False(files.Single(f => f.Id == v1.FileId).IsCurrentVersion);
                Assert.True(files.Single(f => f.Id == v2.FileId).IsCurrentVersion);
                Assert.Contains("register.csv", app.Evidence.GetRequest(second).Files.Single().DuplicateOfDescription);
                using (var old = app.Evidence.OpenDownload(v1.FileId)) Assert.Equal(bytes.Length, old.SizeBytes);
                Assert.Equal(1, app.Evidence.GetWorkspace(s.Engagement).Requests.Single(r => r.Id == first).FileCount);
                Assert.Throws<ValidationFailedException>(() => app.Evidence.ReviewFile(v1.FileId, true, null)); // superseded version
            }
        }

        [Fact]
        public void Requests_validate_branch_scope_client_role_and_period()
        {
            var s = NewScenario();
            using (var app = TestWorld.As(s.T.Manager))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => app.Evidence.CreateRequest(s.Engagement, new EvidenceRequestInput
                {
                    Category = "Cash",
                    Title = "X",
                    BusinessUnitId = s.T.BranchB,                     // not in scope
                    AssignedClientUserId = s.T.Auditor,               // not a client contributor
                    PeriodFrom = new DateTime(2026, 9, 1),
                    PeriodTo = new DateTime(2026, 8, 1)
                }));
                Assert.Equal(3, ex.Errors.Count);
            }
        }

        [Fact]
        public void Not_applicable_and_reopen_require_reasons_and_are_audited()
        {
            var s = NewScenario();
            var request = NewSentRequest(s);
            using (var app = TestWorld.As(s.T.Manager))
            {
                Assert.Throws<ValidationFailedException>(() => app.Evidence.MarkNotApplicable(request, " "));
                app.Evidence.MarkNotApplicable(request, "Branch has no locker facility (synthetic).");
                Assert.Equal(EvidenceRequestStatus.NotApplicable, app.Evidence.GetRequest(request).Status);
                app.Evidence.ReopenRequest(request, "Facility found");
                Assert.Equal(EvidenceRequestStatus.NotRequested, app.Evidence.GetRequest(request).Status);
            }
            Assert.True(TestWorld.CountEventsFor("EvidenceRequest", request) >= 4); // created, sent, not applicable, reopened
        }

        [Fact]
        public void Starter_checklist_creates_fourteen_categories_and_applies_once()
        {
            var s = NewScenario();
            using (var app = TestWorld.As(s.T.Manager))
            {
                var template = app.Evidence.CreateConcurrentAuditStarterTemplate(s.T.OrganisationId);
                var detail = app.Evidence.GetTemplate(template);
                Assert.Equal(14, detail.Items.Count);
                Assert.Equal(ConcurrentAuditAreas.Names, detail.Items.Select(i => i.Category).ToArray());

                Assert.Equal(14, app.Evidence.ApplyTemplate(s.Engagement, template, new DateTime(2026, 10, 15)));
                Assert.Equal(0, app.Evidence.ApplyTemplate(s.Engagement, template, null));
                var ws = app.Evidence.GetWorkspace(s.Engagement);
                Assert.Equal(14, ws.Requests.Count);
                Assert.All(ws.Requests, r => Assert.Equal(EvidenceRequestStatus.NotRequested, r.Status));
                Assert.Equal("R-001", ws.Requests.First().Reference);

                Assert.Equal(14, app.Evidence.SendAllUnsent(s.Engagement));
                Assert.All(app.Evidence.GetWorkspace(s.Engagement).Requests, r => Assert.Equal(EvidenceRequestStatus.Requested, r.Status));
            }
            using (var app = TestWorld.As(s.T.Auditor))
            {
                Assert.Throws<AccessDeniedException>(() => app.Evidence.CreateTemplate(s.T.OrganisationId, "Mine", null));
            }
        }

        [Fact]
        public void Checklist_from_another_organisation_cannot_be_applied()
        {
            var s = NewScenario();
            var other = TestWorld.CreateTenant();
            Guid foreignTemplate;
            using (var app = TestWorld.As(other.Manager)) foreignTemplate = app.Evidence.CreateTemplate(other.OrganisationId, TestWorld.Unique("Other"), null);
            using (var app = TestWorld.As(s.T.Manager))
            {
                Assert.Throws<AccessDeniedException>(() => app.Evidence.ApplyTemplate(s.Engagement, foreignTemplate, null));
                Assert.Throws<AccessDeniedException>(() => app.Evidence.GetTemplate(foreignTemplate));
            }
        }
    }
}
