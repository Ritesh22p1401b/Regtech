using System;
using System.IO;
using System.Linq;
using Regtech.Application.Evidence;
using Regtech.Domain.Evidence;
using Regtech.Infrastructure.Evidence;
using Xunit;

namespace Regtech.Tests.Evidence
{
    /// <summary>Pure rules, file-type checks, readability checks and the storage abstraction (no database).</summary>
    public class EvidenceFileTests
    {
        private static readonly DateTime Today = new DateTime(2026, 11, 29);

        // ------------------------------------------------------------ status rules

        [Theory]
        [InlineData(EvidenceRequestStatus.Requested, -1, EvidenceDisplayStatus.Overdue)]
        [InlineData(EvidenceRequestStatus.PartiallyReceived, -1, EvidenceDisplayStatus.Overdue)]
        [InlineData(EvidenceRequestStatus.Rejected, -1, EvidenceDisplayStatus.Overdue)]
        [InlineData(EvidenceRequestStatus.Unreadable, -1, EvidenceDisplayStatus.Overdue)]
        [InlineData(EvidenceRequestStatus.Requested, 0, EvidenceDisplayStatus.Requested)]      // due today is not overdue
        [InlineData(EvidenceRequestStatus.NotRequested, -5, EvidenceDisplayStatus.NotRequested)]
        [InlineData(EvidenceRequestStatus.NeedsReview, -5, EvidenceDisplayStatus.NeedsReview)]   // ball is with the auditor
        [InlineData(EvidenceRequestStatus.Accepted, -5, EvidenceDisplayStatus.Accepted)]
        [InlineData(EvidenceRequestStatus.NotApplicable, -5, EvidenceDisplayStatus.NotApplicable)]
        public void Overdue_is_derived_from_due_date_and_waiting_states(EvidenceRequestStatus status, int dueOffsetDays, EvidenceDisplayStatus expected)
        {
            var request = new EvidenceRequest { Status = status, DueDate = Today.AddDays(dueOffsetDays) };
            Assert.Equal(expected, EvidenceRules.DisplayStatus(request, Today));
        }

        [Fact]
        public void No_due_date_is_never_overdue()
        {
            Assert.False(EvidenceRules.IsOverdue(new EvidenceRequest { Status = EvidenceRequestStatus.Requested }, Today));
        }

        [Fact]
        public void Display_status_has_all_eleven_states()
        {
            Assert.Equal(11, Enum.GetValues(typeof(EvidenceDisplayStatus)).Length);
            foreach (EvidenceRequestStatus s in Enum.GetValues(typeof(EvidenceRequestStatus)))
            {
                Assert.Equal(s.ToString(), ((EvidenceDisplayStatus)(int)s).ToString());
            }
        }

        private static EvidenceFile F(Guid doc, int version, FileProcessingStatus processing, FileReviewStatus review = FileReviewStatus.Pending) =>
            new EvidenceFile { Id = Guid.NewGuid(), DocumentKey = doc, Version = version, ProcessingStatus = processing, ReviewStatus = review };

        [Fact]
        public void After_processing_any_readable_current_file_needs_review()
        {
            var files = new[] { F(Guid.NewGuid(), 1, FileProcessingStatus.Unreadable), F(Guid.NewGuid(), 1, FileProcessingStatus.Readable) };
            Assert.Equal(EvidenceRequestStatus.NeedsReview, EvidenceRules.AfterProcessing(files));
        }

        [Fact]
        public void After_processing_only_unreadable_or_quarantined_files_is_unreadable()
        {
            var files = new[] { F(Guid.NewGuid(), 1, FileProcessingStatus.Unreadable), F(Guid.NewGuid(), 1, FileProcessingStatus.Quarantined) };
            Assert.Equal(EvidenceRequestStatus.Unreadable, EvidenceRules.AfterProcessing(files));
        }

        [Fact]
        public void Rejected_readable_files_do_not_count_as_evidence()
        {
            var files = new[] { F(Guid.NewGuid(), 1, FileProcessingStatus.Readable, FileReviewStatus.Rejected), F(Guid.NewGuid(), 1, FileProcessingStatus.Unreadable) };
            Assert.Equal(EvidenceRequestStatus.Unreadable, EvidenceRules.AfterProcessing(files));
        }

        [Fact]
        public void Current_versions_are_the_latest_of_each_document()
        {
            var doc = Guid.NewGuid();
            var v1 = F(doc, 1, FileProcessingStatus.Readable);
            var v2 = F(doc, 2, FileProcessingStatus.Unreadable);
            var other = F(Guid.NewGuid(), 1, FileProcessingStatus.Readable);
            var current = EvidenceRules.CurrentVersions(new[] { v1, v2, other }).ToList();
            Assert.Equal(2, current.Count);
            Assert.Contains(v2, current);
            Assert.DoesNotContain(v1, current);
        }

        [Theory]
        [InlineData(EvidenceRequestStatus.NotRequested, false)]
        [InlineData(EvidenceRequestStatus.Requested, true)]
        [InlineData(EvidenceRequestStatus.NeedsReview, true)]
        [InlineData(EvidenceRequestStatus.Rejected, true)]
        [InlineData(EvidenceRequestStatus.Accepted, false)]
        [InlineData(EvidenceRequestStatus.NotApplicable, false)]
        public void Uploads_are_accepted_only_while_the_request_is_open(EvidenceRequestStatus status, bool expected)
        {
            Assert.Equal(expected, EvidenceRules.AcceptsUploads(status));
        }

        [Theory]
        [InlineData(FileProcessingStatus.Readable, MalwareScanStatus.Clean, true)]
        [InlineData(FileProcessingStatus.Unreadable, MalwareScanStatus.NotScanned, true)]
        [InlineData(FileProcessingStatus.Quarantined, MalwareScanStatus.Infected, false)]
        [InlineData(FileProcessingStatus.Quarantined, MalwareScanStatus.ScanFailed, false)]
        public void Quarantined_files_are_never_downloadable(FileProcessingStatus processing, MalwareScanStatus scan, bool expected)
        {
            Assert.Equal(expected, EvidenceRules.IsDownloadable(new EvidenceFile { ProcessingStatus = processing, ScanStatus = scan }));
        }

        // ------------------------------------------------------------ type checks

        private static string Signature(EvidenceFileType type, byte[] bytes) => EvidenceFileInspector.CheckSignature(type, bytes, bytes.Length);

        [Fact]
        public void Matching_signatures_are_accepted()
        {
            Assert.Null(Signature(EvidenceFileType.Pdf, SampleFiles.Pdf()));
            Assert.Null(Signature(EvidenceFileType.Docx, SampleFiles.Docx()));
            Assert.Null(Signature(EvidenceFileType.Xlsx, SampleFiles.Xlsx()));
            Assert.Null(Signature(EvidenceFileType.Xls, SampleFiles.Xls()));
            Assert.Null(Signature(EvidenceFileType.Csv, SampleFiles.Csv()));
            Assert.Null(Signature(EvidenceFileType.Png, SampleFiles.Png()));
            Assert.Null(Signature(EvidenceFileType.Jpeg, SampleFiles.Jpeg()));
        }

        [Theory]
        [InlineData(EvidenceFileType.Pdf)]
        [InlineData(EvidenceFileType.Docx)]
        [InlineData(EvidenceFileType.Xlsx)]
        [InlineData(EvidenceFileType.Xls)]
        [InlineData(EvidenceFileType.Csv)]
        [InlineData(EvidenceFileType.Png)]
        [InlineData(EvidenceFileType.Jpeg)]
        public void An_executable_renamed_to_an_accepted_extension_is_refused(EvidenceFileType type)
        {
            Assert.NotNull(Signature(type, SampleFiles.Executable()));
        }

        [Fact]
        public void A_pdf_or_zip_renamed_to_csv_is_refused()
        {
            Assert.NotNull(Signature(EvidenceFileType.Csv, SampleFiles.Pdf()));
            Assert.NotNull(Signature(EvidenceFileType.Csv, SampleFiles.Docx()));
        }

        [Fact]
        public void Extension_allow_list_is_exactly_the_approved_formats()
        {
            Assert.Equal(new[] { ".csv", ".docx", ".jpeg", ".jpg", ".pdf", ".png", ".xls", ".xlsx" },
                EvidenceFileInspector.AllowedExtensions.Keys.Select(k => k.ToLowerInvariant()).OrderBy(k => k).ToArray());
            Assert.False(EvidenceFileInspector.AllowedExtensions.ContainsKey(".xlsm"));
            Assert.False(EvidenceFileInspector.AllowedExtensions.ContainsKey(".docm"));
            Assert.False(EvidenceFileInspector.AllowedExtensions.ContainsKey(".zip"));
            Assert.False(EvidenceFileInspector.AllowedExtensions.ContainsKey(".html"));
        }

        [Fact]
        public void Macro_enabled_or_malformed_office_packages_are_refused()
        {
            Assert.Null(EvidenceFileInspector.CheckStructure(EvidenceFileType.Docx, new MemoryStream(SampleFiles.Docx())));
            Assert.Contains("Macro", EvidenceFileInspector.CheckStructure(EvidenceFileType.Docx, new MemoryStream(SampleFiles.Docx(withMacros: true))));
            Assert.NotNull(EvidenceFileInspector.CheckStructure(EvidenceFileType.Docx, new MemoryStream(SampleFiles.Docx(withContentTypes: false))));
            Assert.NotNull(EvidenceFileInspector.CheckStructure(EvidenceFileType.Xlsx, new MemoryStream(SampleFiles.Docx())));   // a Word file named .xlsx
            var damaged = SampleFiles.Docx().Take(40).ToArray();
            Assert.NotNull(EvidenceFileInspector.CheckStructure(EvidenceFileType.Docx, new MemoryStream(damaged)));
        }

        // ------------------------------------------------------------ readability

        private static InspectionResult Inspect(EvidenceFileType type, byte[] bytes) => EvidenceFileInspector.Inspect(type, new MemoryStream(bytes));

        [Fact]
        public void Readable_files_report_their_structure()
        {
            var pdf = Inspect(EvidenceFileType.Pdf, SampleFiles.Pdf());
            Assert.True(pdf.Readable);
            Assert.Equal(1, pdf.PageCount);
            Assert.True(pdf.HasTextLayer);

            var csv = Inspect(EvidenceFileType.Csv, SampleFiles.Csv());
            Assert.True(csv.Readable);
            Assert.Equal(3, csv.RowCount);

            var xlsx = Inspect(EvidenceFileType.Xlsx, SampleFiles.Xlsx(rows: 4));
            Assert.True(xlsx.Readable);
            Assert.Equal(2, xlsx.SheetCount);
            Assert.Equal(4, xlsx.RowCount);

            var docx = Inspect(EvidenceFileType.Docx, SampleFiles.Docx());
            Assert.True(docx.Readable);
            Assert.True(docx.HasTextLayer);

            Assert.Contains("3 x 2", Inspect(EvidenceFileType.Png, SampleFiles.Png(3, 2)).Message);
            Assert.Contains("4 x 5", Inspect(EvidenceFileType.Jpeg, SampleFiles.Jpeg(4, 5)).Message);
            Assert.True(Inspect(EvidenceFileType.Xls, SampleFiles.Xls()).Readable);
        }

        [Fact]
        public void Damaged_or_wrongly_encoded_files_are_unreadable_with_a_reason()
        {
            var pdf = Inspect(EvidenceFileType.Pdf, SampleFiles.CorruptPdf());
            Assert.False(pdf.Readable);
            Assert.False(string.IsNullOrEmpty(pdf.Message));

            var csv = Inspect(EvidenceFileType.Csv, SampleFiles.Latin1Csv());
            Assert.False(csv.Readable);
            Assert.Contains("UTF-8", csv.Message);

            Assert.False(Inspect(EvidenceFileType.Csv, SampleFiles.Csv("\n \n")).Readable);
            Assert.False(Inspect(EvidenceFileType.Png, SampleFiles.Png().Take(20).ToArray()).Readable);
            Assert.False(Inspect(EvidenceFileType.Jpeg, new byte[] { 0xFF, 0xD8, 0x00 }).Readable);
        }

        [Fact]
        public void Xml_with_a_dtd_is_not_processed()
        {
            var result = Inspect(EvidenceFileType.Xlsx, SampleFiles.XlsxWithDtd());
            Assert.False(result.Readable);
        }

        // ------------------------------------------------------------ storage

        private static string NewStoreRoot() => Path.Combine(Path.GetTempPath(), "ReguAuditTests", "store-" + Guid.NewGuid().ToString("N"));

        [Fact]
        public void Store_generates_keys_hashes_and_keeps_originals_read_only()
        {
            var store = new LocalFileEvidenceStore(NewStoreRoot());
            var bytes = SampleFiles.Pdf();
            var org = Guid.NewGuid();
            var stored = store.Save(org, new MemoryStream(bytes), 1024 * 1024);

            Assert.Matches("^" + org.ToString("N") + @"/\d{4}/[0-9a-f]{32}\.bin$", stored.Key);
            Assert.Equal(bytes.Length, stored.SizeBytes);
            Assert.Equal(SampleFiles.Sha256(bytes), stored.Sha256);
            var path = store.GetLocalPath(stored.Key);
            Assert.True(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly));
            using (var read = store.OpenRead(stored.Key)) Assert.Equal(stored.Sha256, LocalFileEvidenceStore.HashOf(read));
        }

        [Theory]
        [InlineData("../../Windows/win.ini")]
        [InlineData(@"..\..\secret.bin")]
        [InlineData("C:/Windows/win.ini")]
        [InlineData("0123456789abcdef0123456789abcdef/2026/../../x.bin")]
        [InlineData("0123456789abcdef0123456789abcdef/2026/report.pdf")]
        [InlineData("")]
        public void Store_rejects_keys_it_did_not_generate(string key)
        {
            var store = new LocalFileEvidenceStore(NewStoreRoot());
            Assert.Throws<ArgumentException>(() => store.OpenRead(key));
            Assert.Throws<ArgumentException>(() => store.GetLocalPath(key));
        }

        [Fact]
        public void Store_refuses_oversized_content_and_leaves_nothing_behind()
        {
            var root = NewStoreRoot();
            var store = new LocalFileEvidenceStore(root);
            Assert.Throws<EvidenceTooLargeException>(() => store.Save(Guid.NewGuid(), new MemoryStream(new byte[5000]), 4096));
            Assert.Empty(Directory.GetFiles(root, "*", SearchOption.AllDirectories));
        }

        [Theory]
        [InlineData(@"C:\inetpub\site\App_Data\evidence", @"C:\inetpub\site", true)]
        [InlineData(@"C:\inetpub\site", @"C:\inetpub\site\", true)]
        [InlineData(@"C:\inetpub\SITE\x", @"C:\inetpub\site", true)]
        [InlineData(@"C:\ReguAuditData\evidence", @"C:\inetpub\site", false)]
        [InlineData(@"C:\inetpub\site-evidence", @"C:\inetpub\site", false)]
        public void Evidence_store_must_be_outside_the_web_root(string store, string webRoot, bool refused)
        {
            if (refused) Assert.Throws<InvalidOperationException>(() => EvidenceSettings.EnsureOutsideWebRoot(store, webRoot));
            else EvidenceSettings.EnsureOutsideWebRoot(store, webRoot);
        }

        [Theory]
        [InlineData(@"..\..\evil.pdf", "evil.pdf")]
        [InlineData("a/b/c.csv", "c.csv")]
        [InlineData("C:\\Users\\x\\report.xlsx", "report.xlsx")]
        [InlineData("bad\u0001name.pdf", "badname.pdf")]
        [InlineData("what?.pdf", "what_.pdf")]
        [InlineData("trailing.pdf. ", "trailing.pdf")]
        [InlineData("../", null)]
        public void Uploaded_file_names_are_reduced_to_a_safe_leaf_name(string input, string expected)
        {
            Assert.Equal(expected, EvidenceService.SafeFileName(input));
        }

        // ------------------------------------------------------------ malware scanning

        [Fact]
        public void No_scanner_reports_not_scanned_and_is_not_configured()
        {
            var scanner = new NoMalwareScanner();
            Assert.False(scanner.IsConfigured);
            Assert.Equal(MalwareScanStatus.NotScanned, scanner.Scan("anything").Status);
        }

        [Fact]
        public void Defender_scan_of_a_clean_file_reports_clean_when_defender_is_installed()
        {
            var scanner = new MicrosoftDefenderScanner();
            if (!scanner.IsConfigured) return; // Environment without Microsoft Defender: nothing to verify here.

            var root = NewStoreRoot();
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "clean.bin");
            File.WriteAllBytes(path, SampleFiles.Csv());
            var result = scanner.Scan(path);
            Assert.True(result.Status == MalwareScanStatus.Clean, "Defender returned " + result.Status + ": " + result.Detail);
        }

        [Fact]
        public void Defender_with_a_missing_executable_fails_closed()
        {
            var scanner = new MicrosoftDefenderScanner(@"C:\does-not-exist\MpCmdRun.exe");
            Assert.False(scanner.IsConfigured);
            Assert.Equal(MalwareScanStatus.ScanFailed, scanner.Scan(Path.GetTempFileName()).Status);
        }
    }
}
