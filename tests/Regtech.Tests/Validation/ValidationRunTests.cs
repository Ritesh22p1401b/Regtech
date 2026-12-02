using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Regtech.Application;
using Regtech.Application.Agents;
using Regtech.Application.Ai;
using Regtech.Application.Analytics;
using Regtech.Application.Common;
using Regtech.Application.Evidence;
using Regtech.Application.Findings;
using Regtech.Application.Library;
using Regtech.Application.Workpapers;
using Regtech.Domain.Ai;
using Regtech.Domain.Agents;
using Regtech.Domain.Analytics;
using Regtech.Domain.Entities;
using Regtech.Domain.Evidence;
using Regtech.Domain.Findings;
using Regtech.Domain.Regulatory;
using Regtech.Domain.Risk;
using Regtech.Domain.Workpapers;
using Regtech.Infrastructure.Documents;
using Regtech.Tests.Agents;
using Regtech.Tests.Ai;
using Regtech.Tests.Evidence;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Regtech.Tests.Workpapers;
using Xunit;
using static Regtech.Tests.Agents.ScriptedModel;

namespace Regtech.Tests.Validation
{
    /// <summary>
    /// Phase 11 exit gate: the complete flow on the synthetic pack, scored against the hand-written manifest, through the
    /// application services and the test database (no page, no live AI). Writes the actual-versus-expected scorecard to
    /// %TEMP%\ReguAuditTests\validation-scorecard.md and fails on any difference from the ground truth.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class ValidationRunTests
    {
        private static readonly ValidationManifest Manifest = ValidationManifest.Current;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static string Norm(string s) => Regex.Replace((s ?? "").ToUpperInvariant(), "[^A-Z0-9]", "");

        // ================================================================= the world

        private sealed class World
        {
            public WorkWorld W;
            public Tenant T => W.T;
            public Guid Engagement => W.Engagement;
            public string Token = "R" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            public string Admin = TestWorld.NewUser("Validation AI Admin", platformAdministrator: true);
            public MemorySecretStore Secrets = new MemorySecretStore();
            public Dictionary<string, Guid> Files = new Dictionary<string, Guid>(StringComparer.Ordinal);
            public Dictionary<string, Guid> Clauses = new Dictionary<string, Guid>(StringComparer.Ordinal);   // marker -> clause
            public Dictionary<string, Guid> Versions = new Dictionary<string, Guid>(StringComparer.Ordinal);  // marker -> version
            public string Marker(string m) => m + "-" + Token;
        }

        private static ReguAuditApplication As(string user) => TestWorld.As(user);

        private sealed class Score
        {
            public string Rule; public RunStatus Status; public int Exceptions; public int Planted; public int TruePositives; public int FalsePositives; public int Missed;
            public int LocationsExpected; public int LocationsFound; public int CleanFlagged; public int CleanChecked;
            public List<string> Notes = new List<string>();
            public double Precision => TruePositives + FalsePositives == 0 ? 1.0 : (double)TruePositives / (TruePositives + FalsePositives);
            public double Recall => Planted == 0 ? 1.0 : (double)TruePositives / Planted;
        }

        // ================================================================= the run

        [Fact]
        public async Task Complete_flow_on_the_synthetic_pack_matches_the_ground_truth_and_writes_the_scorecard()
        {
            var w = new World { W = WorkWorld.Create() };
            var report = new StringBuilder();
            var failures = new List<string>();
            void Expect(bool ok, string what) { if (!ok) failures.Add(what); }

            report.AppendLine("# Phase 11 validation scorecard").AppendLine();
            report.AppendLine("Synthetic pack only (" + SyntheticPack.Watermark + "). Generated " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", Inv) +
                " UTC by `ValidationRunTests` against the test database. Ground truth: `tests/Regtech.Tests/Validation/Pack/manifest.json` (hand-written).").AppendLine();

            // ---- 1. regulation in the library: v1 (superseded before the period), v2 (in force), a UCB-only direction
            PublishLibrary(w);

            // ---- 2. evidence checklist, requests sent, files uploaded
            var requests = Checklist(w);
            Upload(w, requests);

            // ---- 3. extraction: every sanction letter has a text layer, the watermark and the register's values
            var extraction = Extraction(w);
            report.AppendLine("## 1. Upload and extraction").AppendLine();
            report.AppendLine("| Measure | Expected | Actual | Result |").AppendLine("|---|---|---|---|");
            Row(report, "Files uploaded (clean scan, downloadable)", w.Files.Count, w.Files.Count, Expect, "uploads");
            Row(report, "Sanction letters with a text layer", Manifest.SanctionLetters, extraction.TextLayer, Expect, "text layers");
            Row(report, "Letters carrying the watermark", Manifest.SanctionLetters, extraction.Watermarked, Expect, "letter watermark");
            Row(report, "Letter fields extracted equal to the sanction register", extraction.FieldsTotal, extraction.FieldsMatched, Expect, "letter fields");
            report.AppendLine().AppendLine("Field extraction is a deterministic `Label: value` reader in the harness over the text layer; the product has no document field parser or OCR.").AppendLine();

            // ---- 4. completeness of the checklist
            using (var app = As(w.T.Manager))
            {
                var ws = app.Evidence.GetWorkspace(w.Engagement);
                report.AppendLine("## 2. Evidence completeness").AppendLine();
                report.AppendLine("| Measure | Expected | Actual | Result |").AppendLine("|---|---|---|---|");
                Row(report, "Checklist requests created and sent", requests.Count, ws.Requests.Count(r => r.Status != EvidenceRequestStatus.NotRequested), Expect, "requests sent");
                Row(report, "Requests still missing evidence", 0, ws.Missing.Count, Expect, "missing requests");
            }

            // ---- 5. imports: header row 2 (row 1 is the watermark), control totals from the manifest
            report.AppendLine().AppendLine("## 3. Population completeness").AppendLine();
            report.AppendLine("| File | Dataset | Rows expected | Read | Accepted | Rejected | Total field | Total expected | Total actual | Control status | Result |").AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var spec in Manifest.Imports)
            {
                var d = Import(w, spec);
                var actualTotal = spec.TotalField == null ? (decimal?)null
                    : d.Totals.Where(t => t.Key == spec.TotalField).Select(t => FieldParser.Decimal(t.Value)).FirstOrDefault();
                var ok = d.Status == ImportStatus.Accepted && d.RowsAccepted == spec.Rows && d.RowsRejected == 0 && d.RowsRead == spec.Rows &&
                         (spec.TotalField == null || actualTotal == spec.Total);
                Expect(ok, "population " + spec.File);
                report.AppendLine("| " + spec.File + " | " + spec.Dataset + " | " + spec.Rows + " | " + d.RowsRead + " | " + d.RowsAccepted + " | " + d.RowsRejected + " | " +
                    (spec.TotalField ?? "–") + " | " + (spec.Total?.ToString("#,##0.00", Inv) ?? "–") + " | " + (actualTotal?.ToString("#,##0.00", Inv) ?? "–") + " | " + d.ControlStatus + " | " + (ok ? "PASS" : "**FAIL**") + " |");
            }

            // ---- 6. policy parameters with their source, every rule run, compared with the manifest
            RecordParameters(w);
            var scores = new List<Score>();
            var exceptionIds = new Dictionary<string, Guid>(StringComparer.Ordinal);   // planted case -> analytics exception
            foreach (var rule in Manifest.Rules)
            {
                RunDetail run;
                using (var app = As(w.T.Auditor)) run = app.Analytics.GetRun(app.Analytics.RunRule(w.Engagement, rule));
                scores.Add(ScoreRule(rule, run, exceptionIds));
            }

            // ---- 7. procedure: branch cash verification workpaper (P7)
            var cash = CashWorkpaper(w);
            scores.Add(cash.Score);

            report.AppendLine().AppendLine("## 4. Deterministic accuracy (per rule)").AppendLine();
            report.AppendLine("| Rule | Status | Exceptions | Planted | True positives | False positives | Missed | Precision | Recall | Clean controls flagged | Result |").AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var s in scores)
            {
                var ok = s.Status == RunStatus.Completed && s.FalsePositives == 0 && s.Missed == 0 && s.CleanFlagged == 0;
                Expect(ok, "accuracy " + s.Rule + " " + string.Join("; ", s.Notes));
                report.AppendLine("| " + s.Rule + " | " + s.Status + " | " + s.Exceptions + " | " + s.Planted + " | " + s.TruePositives + " | " + s.FalsePositives + " | " + s.Missed + " | " +
                    s.Precision.ToString("0.00", Inv) + " | " + s.Recall.ToString("0.00", Inv) + " | " + s.CleanFlagged + " of " + s.CleanChecked + " | " + (ok ? "PASS" : "**FAIL**") + " |");
            }
            var tp = scores.Sum(s => s.TruePositives); var fp = scores.Sum(s => s.FalsePositives); var fn = scores.Sum(s => s.Missed);
            report.AppendLine().AppendLine("Overall: " + tp + " true positives, " + fp + " false positives, " + fn + " missed; precision " +
                (tp + fp == 0 ? "n/a" : ((double)tp / (tp + fp)).ToString("0.00", Inv)) + ", recall " + ((double)tp / (tp + fn)).ToString("0.00", Inv) + ".");

            report.AppendLine().AppendLine("## 5. Source-location accuracy").AppendLine();
            report.AppendLine("| Rule | Manifest locations | Cited by the matching exception | Result |").AppendLine("|---|---|---|---|");
            foreach (var s in scores.Where(x => x.LocationsExpected > 0))
            {
                Expect(s.LocationsFound == s.LocationsExpected, "locations " + s.Rule);
                report.AppendLine("| " + s.Rule + " | " + s.LocationsExpected + " | " + s.LocationsFound + " | " + (s.LocationsFound == s.LocationsExpected ? "PASS" : "**FAIL**") + " |");
            }

            // ---- 8. regulation: applicability and the stale clause (P10)
            report.AppendLine().AppendLine("## 6. Regulation: applicability and stale citations").AppendLine();
            report.AppendLine("| Check | Expected | Actual | Result |").AppendLine("|---|---|---|---|");
            EngagementApplicability applicability;
            using (var app = As(w.T.Auditor)) applicability = app.Library.GetEngagementApplicability(w.Engagement);
            var applicableIds = new HashSet<Guid>(applicability.Applicable.Select(a => a.VersionId));
            foreach (var m in Manifest.Applicable) RowText(report, "Applicable: " + m, "yes", applicableIds.Contains(w.Versions[m]) ? "yes" : "no", Expect);
            foreach (var m in Manifest.NotApplicable) RowText(report, "Not applicable: " + m, "no", applicableIds.Contains(w.Versions[m]) ? "yes" : "no", Expect);
            RowText(report, "UCB-only direction listed as for another category", "yes",
                applicability.NotForThisCategory.Any(x => x.Title == SyntheticPack.DirectionTitle + " UCB " + w.Token) ? "yes" : "no", Expect);

            Guid humanFinding;
            using (var app = As(w.T.Auditor))
            {
                humanFinding = app.Findings.CreateFinding(w.Engagement, new FindingInput
                {
                    Title = "Cash short at branch SYN-BR03 (synthetic)", Area = "Cash",
                    Condition = "The physical cash count at SYN-BR03 on 2026-09-30 was 1,500.00 below the book balance (synthetic).",
                    Effect = "Cash differences may go unexplained (synthetic).", Recommendation = "Investigate and record the cause of the difference; reconcile daily.",
                    Rating = FindingRating.Medium, CriteriaNote = "Synthetic Test Bank policy SYN-POL-11: cash is counted and agreed to the books daily (test value)."
                });
                app.Findings.AddLink(humanFinding, FindingLinkKind.WorkpaperException, cash.ExceptionId);
                var stale = Assert.Throws<ValidationFailedException>(() => app.Findings.AddClause(humanFinding, w.Clauses[SyntheticPack.StaleMarker]));
                RowText(report, "Citing the superseded v1 clause in a finding", "refused", stale.Message.Contains("not in force during the engagement period") ? "refused (not in force)" : stale.Message, Expect, "refused (not in force)");
                var ucb = Assert.Throws<ValidationFailedException>(() => app.Findings.AddClause(humanFinding, w.Clauses[SyntheticPack.UcbMarker]));
                RowText(report, "Citing the UCB-only clause in a finding", "refused", ucb.Message.Contains("scope does not include") ? "refused (other category)" : ucb.Message, Expect, "refused (other category)");
                app.Findings.AddClause(humanFinding, w.Clauses[SyntheticPack.CurrentMarker]);
                RowText(report, "Citing the in-force v2 clause", "accepted", app.Findings.GetFinding(humanFinding).Clauses.Single().Valid ? "accepted" : "not accepted", Expect);
            }

            // ---- 9. agent: retrieval, a stale citation attempt, a proposal; then a provider failure
            report.AppendLine().AppendLine("## 7. AI citation correctness (scripted model, not an AI)").AppendLine();
            report.AppendLine("The scripted model plays a fixed sequence of actions; this measures the platform's guards, not a model's accuracy.").AppendLine();
            report.AppendLine("| Check | Expected | Actual | Result |").AppendLine("|---|---|---|---|");
            var agent = await AgentFlow(w, exceptionIds, report, Expect);

            report.AppendLine().AppendLine("## 8. Provider failures").AppendLine();
            report.AppendLine("| Check | Expected | Actual | Result |").AppendLine("|---|---|---|---|");
            await ProviderFailure(w, report, Expect);

            // ---- 10. human review and the report
            report.AppendLine().AppendLine("## 9. Human review and report").AppendLine();
            report.AppendLine("| Step | Expected | Actual | Result |").AppendLine("|---|---|---|---|");
            Review(w, agent, humanFinding, report, Expect);

            report.AppendLine().AppendLine("## Summary").AppendLine();
            report.AppendLine(failures.Count == 0 ? "Every check matched the ground truth." : "**" + failures.Count + " check(s) differ from the ground truth:** " + string.Join("; ", failures));
            var path = Path.Combine(Path.GetTempPath(), "ReguAuditTests", "validation-scorecard.md");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report.ToString(), new UTF8Encoding(false));
            Assert.True(failures.Count == 0, "Differences from the ground truth (scorecard at " + path + "): " + string.Join("; ", failures));
        }

        // ================================================================= helpers: report rows

        private static void Row(StringBuilder r, string what, int expected, int actual, Action<bool, string> expect, string key)
        {
            expect(expected == actual, key + " expected " + expected + " got " + actual);
            r.AppendLine("| " + what + " | " + expected + " | " + actual + " | " + (expected == actual ? "PASS" : "**FAIL**") + " |");
        }

        private static void RowText(StringBuilder r, string what, string expected, string actual, Action<bool, string> expect, string match = null)
        {
            var ok = actual == (match ?? expected);
            expect(ok, what + ": expected " + expected + " got " + actual);
            r.AppendLine("| " + what + " | " + expected + " | " + actual.Replace("|", "/") + " | " + (ok ? "PASS" : "**FAIL**") + " |");
        }

        // ================================================================= library

        private static void PublishLibrary(World w)
        {
            var librarian = TestWorld.NewUser("Validation Librarian", false, Regtech.Infrastructure.Identity.PlatformRoles.RegulatoryLibrarian);
            var reviewer = TestWorld.NewUser("Validation Reg Reviewer", false, Regtech.Infrastructure.Identity.PlatformRoles.RegulatoryReviewer);
            Guid doc, ucbDoc;
            using (var app = As(librarian))
            {
                doc = app.Library.CreateDocument(new DocumentRequest
                {
                    Issuer = Issuer.Other, DocumentType = RegulatoryDocumentType.Direction,
                    Title = SyntheticPack.DirectionTitle + " " + w.Token, ReferenceNumber = "SYN/VAL/" + w.Token, JurisdictionCode = "IN"
                });
                ucbDoc = app.Library.CreateDocument(new DocumentRequest
                {
                    Issuer = Issuer.Other, DocumentType = RegulatoryDocumentType.Direction,
                    Title = SyntheticPack.DirectionTitle + " UCB " + w.Token, ReferenceNumber = "SYN/VAL/UCB/" + w.Token, JurisdictionCode = "IN"
                });
            }
            var v1 = Version(w, librarian, reviewer, doc, "2024", "synthetic_direction_v1.txt", SyntheticPack.StaleMarker, new DateTime(2024, 4, 1), new DateTime(2025, 12, 31), null, EntityCategory.CommercialBank);
            Version(w, librarian, reviewer, doc, "2026", "synthetic_direction_v2.txt", SyntheticPack.CurrentMarker, new DateTime(2026, 1, 1), null, v1, EntityCategory.CommercialBank);
            Version(w, librarian, reviewer, ucbDoc, "UCB", "synthetic_direction_ucb.txt", SyntheticPack.UcbMarker, new DateTime(2026, 1, 1), null, null, EntityCategory.UrbanCooperativeBank);
        }

        /// <summary>Publishes one version from a pack file. The marker gets the run token so repeated runs in one database stay apart.</summary>
        private static Guid Version(World w, string librarian, string reviewer, Guid doc, string label, string file, string marker, DateTime from, DateTime? to, Guid? supersedes, EntityCategory category)
        {
            var text = Encoding.UTF8.GetString(ValidationManifest.PackFile(file)).Replace(marker, w.Marker(marker));
            Guid version;
            using (var app = As(librarian))
            {
                version = app.Library.CreateVersion(doc, new VersionRequest
                {
                    VersionLabel = label, EffectiveFrom = from, EffectiveTo = to, SupersedesVersionId = supersedes,
                    SourceUrl = "https://example.test/synthetic/" + w.Token + "/" + label
                });
                app.Library.SetVersionScope(version, new[] { category });
                app.Library.UploadSourceFile(version, file, Encoding.UTF8.GetBytes(text));
                app.Library.SegmentClauses(version);
            }
            using (var app = As(reviewer))
            {
                foreach (var c in app.Library.GetVersion(version).Clauses) app.Library.VerifyClause(c.Id, app.Library.GetClause(c.Id).RowVersion);
                app.Library.PublishVersion(version, app.Library.GetVersion(version).RowVersion);
                w.Clauses[marker] = app.Library.GetVersion(version).Clauses.Single(c => app.Library.GetClause(c.Id).VerbatimText.Contains(w.Marker(marker))).Id;
            }
            w.Versions[marker] = version;
            return version;
        }

        // ================================================================= evidence

        private static readonly (string Category, string Title, Func<string, bool> Files)[] Items =
        {
            ("Advances", "Loan sanction register and sanction letters", f => f == "loan_sanctions.csv" || f.EndsWith(".pdf", StringComparison.Ordinal)),
            ("Advances", "Loan accounts and repayments", f => f.StartsWith("loan_accounts", StringComparison.Ordinal) || f.StartsWith("loan_repayments", StringComparison.Ordinal)),
            ("KYC", "Customer KYC extract", f => f == "customer_kyc.csv"),
            ("Transactions", "Account transaction extracts", f => f.StartsWith("account_transactions", StringComparison.Ordinal)),
            ("Treasury", "Bank statement and cash book", f => f == "bank_statement.csv" || f == "cash_book.csv"),
            ("Accounts", "Journal lines and purchase register", f => f == "journal_lines.csv" || f == "purchase_invoices.csv"),
            ("Cash", "Branch cash verification", f => f == "branch_cash_verification.csv"),
        };

        private static Dictionary<string, Guid> Checklist(World w)
        {
            using (var app = As(w.T.Manager))
            {
                var template = app.Evidence.CreateTemplate(w.T.OrganisationId, "Synthetic validation checklist " + w.Token, "Phase 11 synthetic checklist (test data).");
                foreach (var i in Items) app.Evidence.AddTemplateItem(template, i.Category, i.Title, "Synthetic test request.", ConfidentialityClass.Confidential);
                Assert.Equal(Items.Length, app.Evidence.ApplyTemplate(w.Engagement, template, new DateTime(2026, 10, 15)));
                app.Evidence.SendAllUnsent(w.Engagement);
                return app.Evidence.GetWorkspace(w.Engagement).Requests.ToDictionary(r => r.Title, r => r.Id, StringComparer.Ordinal);
            }
        }

        private static void Upload(World w, IReadOnlyDictionary<string, Guid> requests)
        {
            var names = Directory.GetFiles(SyntheticPack.PackDirectory).Select(Path.GetFileName)
                .Where(n => n != "manifest.json" && !n.StartsWith("synthetic_direction", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal);
            using (var app = TestWorld.As(w.T.Auditor, new FakeScanner()))
                foreach (var name in names)
                {
                    var item = Items.Single(i => i.Files(name));
                    var result = app.Evidence.Upload(new EvidenceUpload
                    {
                        RequestId = requests[item.Title], FileName = name, DeclaredContentType = "application/octet-stream", Content = new MemoryStream(ValidationManifest.PackFile(name))
                    });
                    Assert.True(result.ScanStatus == MalwareScanStatus.Clean, name + ": " + result.Message);
                    w.Files[name] = result.FileId;
                }
        }

        private sealed class ExtractionResult { public int TextLayer, Watermarked, FieldsTotal, FieldsMatched; }

        private static ExtractionResult Extraction(World w)
        {
            var register = Encoding.UTF8.GetString(ValidationManifest.PackFile("loan_sanctions.csv")).Split('\n').Skip(2).Where(l => l.Length > 0)
                .Select(l => l.Split(',')).ToDictionary(c => c[0], c => c);
            var r = new ExtractionResult();
            using (var app = As(w.T.Auditor))
                foreach (var kv in w.Files.Where(f => f.Key.EndsWith(".pdf", StringComparison.Ordinal)))
                {
                    byte[] bytes;
                    using (var download = app.Evidence.OpenDownload(kv.Value))
                    using (var copy = new MemoryStream()) { download.Content.CopyTo(copy); bytes = copy.ToArray(); }
                    var text = EvidenceTextExtractor.Extract(EvidenceFileType.Pdf, bytes);
                    if (text.Status != ExtractionStatus.Extracted) continue;
                    r.TextLayer++;
                    var all = string.Join("\n", text.Pages.Select(p => p.Text));
                    if (all.Contains(SyntheticPack.Watermark)) r.Watermarked++;
                    var fields = all.Split('\n').Select(l => l.Trim()).Where(l => l.Contains(": "))
                        .ToDictionary(l => l.Substring(0, l.IndexOf(": ", StringComparison.Ordinal)), l => l.Substring(l.IndexOf(": ", StringComparison.Ordinal) + 2));
                    fields.TryGetValue("Loan account", out var account);
                    var row = account != null && register.TryGetValue(account, out var cells) ? cells : null;
                    // register columns: account, customer_id, sanctioned_amount, sanctioned_on, sanctioned_by, branch
                    var expected = row == null ? new string[0] : new[] { row[0], row[1], row[2], row[4], row[3], row[5] };
                    for (var i = 0; i < Manifest.LetterFields.Count; i++)
                    {
                        r.FieldsTotal++;
                        if (row != null && fields.TryGetValue(Manifest.LetterFields[i], out var v) && v == expected[i]) r.FieldsMatched++;
                    }
                }
            Assert.Equal(Manifest.SanctionLetters * Manifest.LetterFields.Count, r.FieldsTotal);
            return r;
        }

        // ================================================================= analytics

        private static ImportDetail Import(World w, ValidationManifest.ImportSpec spec)
        {
            var dataset = (DatasetType)Enum.Parse(typeof(DatasetType), spec.Dataset);
            using (var app = As(w.T.Auditor))
            {
                var id = app.Analytics.CreateImport(w.Engagement, new ImportCreateInput
                {
                    EvidenceFileId = w.Files[spec.File], Dataset = dataset, Currency = "INR", SourceSystem = "Synthetic CBS (FICTIONAL)", Timezone = "IST (UTC+05:30)", ExtractedOn = new DateTime(2026, 10, 1)
                });
                Analytics.AnalyticsWorld.Configure(app, id, null, spec.HeaderRow, ImportDateFormat.YearMonthDay, CsvDelimiter.Comma, new Dictionary<string, int>());
                var headers = app.Analytics.GetImport(id).Headers;
                Analytics.AnalyticsWorld.Configure(app, id, null, spec.HeaderRow, ImportDateFormat.YearMonthDay, CsvDelimiter.Comma, DatasetCatalogue.SuggestMapping(dataset, headers));
                app.Analytics.ValidateImport(id, app.Analytics.GetImport(id).RowVersion);
                app.Analytics.SetControlTotals(id, new ControlTotalsInput
                {
                    ExpectedRowCount = spec.Rows, ExpectedTotalField = spec.TotalField, ExpectedTotal = spec.Total,
                    CompletenessNote = spec.TotalField == null ? "Synthetic: row count from the manifest; the extract carries no amount control total." : null
                }, app.Analytics.GetImport(id).RowVersion);
                app.Analytics.AcceptImport(id, app.Analytics.GetImport(id).RowVersion);
                return app.Analytics.GetImport(id);
            }
        }

        private static void RecordParameters(World w)
        {
            var source = Manifest.Parameters["source"];
            foreach (var group in Manifest.Parameters.Where(p => p.Key.Contains('.')).GroupBy(p => p.Key.Substring(0, p.Key.IndexOf('.'))))
                using (var app = As(w.T.Manager))
                    app.Analytics.SaveParameters(w.Engagement, group.Key, group.ToDictionary(p => p.Key.Substring(p.Key.IndexOf('.') + 1), p => p.Value), source);
        }

        private static Score ScoreRule(string rule, RunDetail run, IDictionary<string, Guid> exceptionIds)
        {
            var planted = Manifest.Planted.Where(c => c.Rule == rule).ToList();
            var clean = Manifest.Clean.Where(c => c.Rule == rule).ToList();
            var s = new Score { Rule = rule, Status = run.Status, Exceptions = run.Exceptions.Count, Planted = planted.Count, CleanChecked = clean.Count };
            var matched = new HashSet<Guid>();
            foreach (var c in planted)
            {
                var hit = run.Exceptions.FirstOrDefault(e => Norm(e.Title).Contains(Norm(c.Identity)));
                if (hit == null) { s.Missed++; s.Notes.Add("missed " + c.Id); continue; }
                s.TruePositives++;
                matched.Add(hit.Id);
                exceptionIds[c.Id] = hit.Id;
                var cited = new HashSet<string>(hit.Sources.Select(x => x.FileName + ":" + x.RowNumber), StringComparer.Ordinal);
                s.LocationsExpected += c.Locations.Count;
                s.LocationsFound += c.Locations.Count(cited.Contains);
            }
            foreach (var e in run.Exceptions.Where(e => !matched.Contains(e.Id)))
            {
                s.FalsePositives++;
                s.Notes.Add("unexpected '" + e.Title + "'");
            }
            s.CleanFlagged = clean.Count(c => run.Exceptions.Any(e => Norm(e.Title).Contains(Norm(c.Identity))));
            return s;
        }

        // ================================================================= workpaper (P7)

        private sealed class CashResult { public Score Score; public Guid ExceptionId; }

        private static CashResult CashWorkpaper(World w)
        {
            var tolerance = decimal.Parse(Manifest.Parameters["cashVerificationTolerance"], Inv);
            var procedure = WorkWorld.Complete(TestWorld.Unique("SYN-CASH"), method: SamplingMethod.Judgemental, tolerance: tolerance);
            procedure.Title = "Branch cash verification (synthetic)";
            Guid procedureId, wp;
            using (var app = As(w.T.Auditor)) procedureId = app.Workpapers.CreateProcedure(w.T.OrganisationId, procedure);
            using (var app = As(w.T.Manager)) app.Workpapers.ApproveProcedure(procedureId, app.Workpapers.GetProcedure(procedureId).RowVersion);
            var rows = Encoding.UTF8.GetString(ValidationManifest.PackFile("branch_cash_verification.csv")).Split('\n').Skip(2).Where(l => l.Length > 0).Select(l => l.Split(',')).ToList();
            var planted = Manifest.Planted.Where(c => c.Rule == "WORKPAPER-CASH").ToList();
            var clean = Manifest.Clean.Where(c => c.Rule == "WORKPAPER-CASH").ToList();
            var s = new Score { Rule = "WORKPAPER-CASH (procedure)", Status = RunStatus.Completed, Planted = planted.Count, CleanChecked = clean.Count };
            var result = new CashResult { Score = s };
            using (var app = As(w.T.Auditor))
            {
                wp = app.Workpapers.CreateWorkpaper(w.Engagement, new WorkpaperCreateInput { ProcedureId = procedureId, BusinessUnitId = w.T.BranchA });
                app.Workpapers.UpdatePopulation(wp, new WorkpaperPopulationInput
                {
                    PopulationDescription = "Branch cash balances on 2026-09-30 (synthetic)", PopulationSource = "branch_cash_verification.csv",
                    PopulationSize = rows.Count, CompletenessNote = "Every synthetic branch is listed.", SamplingMethod = SamplingMethod.Judgemental,
                    SamplingRationale = "All branches are verified (synthetic)."
                }, app.Workpapers.GetWorkpaper(wp).RowVersion);
                foreach (var row in rows)
                {
                    var item = app.Workpapers.AddSampleItem(wp, row[0]);
                    var outcome = app.Workpapers.RecordResult(wp, item, new SampleResultInput
                    {
                        ItemReference = row[0], ExpectedAmount = decimal.Parse(row[1], Inv), ObservedAmount = decimal.Parse(row[2], Inv), Result = SampleResult.Pass,
                        EvidenceFileId = w.Files["branch_cash_verification.csv"]
                    });
                    if (outcome != SampleResult.Exception) continue;
                    s.Exceptions++;
                    var c = planted.FirstOrDefault(p => p.Identity == row[0]);
                    if (c == null) { s.FalsePositives++; s.Notes.Add("unexpected " + row[0]); if (clean.Any(x => x.Identity == row[0])) s.CleanFlagged++; continue; }
                    s.TruePositives++;
                    s.LocationsExpected += 1;
                    s.LocationsFound += rows.IndexOf(row) + 3 == int.Parse(c.Locations.Single().Split(':')[1], Inv) ? 1 : 0;
                    result.ExceptionId = app.Workpapers.AddException(wp, new ExceptionInput
                    {
                        SampleItemId = item, Description = "Synthetic: book " + row[1] + ", counted " + row[2] + " at " + row[0] + ".", Severity = ExceptionSeverity.Major
                    });
                }
            }
            s.Missed = s.Planted - s.TruePositives;
            return result;
        }

        // ================================================================= agent

        private sealed class AgentResult { public Guid FindingId; }

        private static Guid Profile(World w, ScriptedModel model)
        {
            using (var app = TestWorld.AsAi(w.Admin, model.Handler, w.Secrets))
            {
                var connection = app.Ai.CreateConnection(new AiConnectionInput
                {
                    Name = TestWorld.Unique("Validation custom LLM"), Kind = AiProviderKind.CustomHttps, Endpoint = "https://llm.example.test/base", AuthScheme = AiAuthScheme.Bearer
                });
                app.Ai.SetSecret(connection, "SYNTHETIC-VALIDATION-KEY-" + Guid.NewGuid().ToString("N"));
                return app.Ai.CreateProfile(connection, new AiProfileInput
                {
                    Name = TestWorld.Unique("Validation profile"), ModelId = "bank-llm-synthetic", MaxInputTokens = 200000, MaxOutputTokens = 2000, TimeoutSeconds = 30,
                    Capabilities = AiCapabilities.Chat | AiCapabilities.StructuredOutput,
                    AllowedClassifications = AiDataClassifications.Public | AiDataClassifications.SyntheticTest | AiDataClassifications.Internal | AiDataClassifications.Confidential
                });
            }
        }

        private static async Task<AgentResult> AgentFlow(World w, IDictionary<string, Guid> exceptionIds, StringBuilder report, Action<bool, string> expect)
        {
            var stale = w.Clauses[SyntheticPack.StaleMarker].ToString();
            var current = w.Clauses[SyntheticPack.CurrentMarker].ToString();
            var ucb = w.Clauses[SyntheticPack.UcbMarker].ToString();
            string searchResult = null;
            var model = new ScriptedModel()
                .Then(Tool("search_approved_clauses", new { query = w.Token }))
                .Then(body => { searchResult = Regex.Unescape(body); return Tool("list_evidence_files"); })
                .Then(body => Tool("create_draft_finding", new
                {
                    title = "Loan sanction records incomplete (synthetic)", rating = "High",
                    condition = "Two of twelve synthetic loans have no sanction letter on file and one was sanctioned above the authority's delegated limit.",
                    recommendation = "Place every sanction letter on file before disbursement and refer sanctions above the limit to the competent authority.",
                    criteriaClauseIds = new[] { stale }, evidenceFileIds = new[] { IdOnLineWith(body, "fileId", "loan_sanctions.csv") }
                }))
                .Then(body => Tool("create_draft_finding", new
                {
                    title = "Loan sanction records incomplete (synthetic)", rating = "High",
                    condition = "Two of twelve synthetic loans have no sanction letter on file and one was sanctioned above the authority's delegated limit.",
                    recommendation = "Place every sanction letter on file before disbursement and refer sanctions above the limit to the competent authority.",
                    criteriaClauseIds = new[] { current }, evidenceFileIds = new[] { IdOnLineWith(body, "fileId", "loan_sanctions.csv") }
                }))
                .Then(Final("Synthetic finding proposed for review.", current));
            var profile = Profile(w, model);
            Guid runId;
            using (var app = TestWorld.AsAi(w.T.Auditor, model.Handler, w.Secrets))
                runId = await app.Agents.StartRunAsync(new StartAgentRunInput { EngagementId = w.Engagement, Agent = AgentKind.FindingsReporting, ProfileId = profile, Task = "Synthetic task: draft findings on loan sanction records." });
            AgentRunDetail run;
            using (var app = TestWorld.AsAi(w.T.Manager, model.Handler, w.Secrets)) run = app.Agents.GetRun(runId);

            var retrieved = (searchResult ?? "").Contains(current) && !(searchResult ?? "").Contains(stale) && !(searchResult ?? "").Contains(ucb);
            RowText(report, "Clause search returns only the in-force v2 clause", "v2 only", retrieved ? "v2 only" : "other clauses returned", expect);
            var staleStep = run.Steps.FirstOrDefault(s => s.ToolName == "create_draft_finding" && (s.ArgumentsJson ?? "").Contains(stale));
            RowText(report, "Proposal citing the superseded v1 clause", "Refused", staleStep?.Outcome.ToString() ?? "no step", expect);
            var proposals = run.Approvals.Where(a => a.Kind == AgentApprovalKind.Finding).ToList();
            RowText(report, "Finding proposals created", "1", proposals.Count.ToString(Inv), expect);
            RowText(report, "Run status", "AwaitingApproval or Completed", run.Status == AgentRunStatus.AwaitingApproval || run.Status == AgentRunStatus.Completed ? "AwaitingApproval or Completed" : run.Status.ToString(), expect);

            Guid findingId = Guid.Empty;
            var approval = proposals.SingleOrDefault();
            if (approval != null)
            {
                using (var app = TestWorld.AsAi(w.T.Manager, model.Handler, w.Secrets))
                {
                    app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion);
                    findingId = app.Agents.GetRun(runId).Approvals.Single(a => a.Id == approval.Id).CreatedEntityId ?? Guid.Empty;
                }
                var d = Get(w.T.Auditor, findingId);
                RowText(report, "Approved proposal: clauses kept", "v2 only", d.Clauses.Count == 1 && d.Clauses[0].ClauseId.ToString() == current && d.Clauses[0].Valid ? "v2 only" : d.Clauses.Count + " clause(s)", expect);
                RowText(report, "Approved proposal: provenance label", ProvenanceLabel.AiSuggestion.ToString(), d.Label.ToString(), expect);
                RowText(report, "AI draft wording free of \"fraud\"", "yes", (d.Content.Title + d.Content.Condition + d.Content.Recommendation).IndexOf("fraud", StringComparison.OrdinalIgnoreCase) < 0 ? "yes" : "no", expect);
            }
            return new AgentResult { FindingId = findingId };
        }

        private static async Task ProviderFailure(World w, StringBuilder report, Action<bool, string> expect)
        {
            var profile = Profile(w, new ScriptedModel());
            var failing = new MockProvider(r => MockProvider.Json("{\"error\":{\"code\":\"overloaded\"}}", System.Net.HttpStatusCode.ServiceUnavailable));
            using (var app = TestWorld.AsAi(w.T.Auditor, failing, w.Secrets))
            {
                var runId = await app.Agents.StartRunAsync(new StartAgentRunInput { EngagementId = w.Engagement, Agent = AgentKind.FindingsReporting, ProfileId = profile, Task = "Synthetic task: provider failure." });
                var run = app.Agents.GetRun(runId);
                RowText(report, "Run against a provider answering 503", "Failed", run.Status.ToString(), expect);
                RowText(report, "Proposals from the failed run", "0", run.Approvals.Count.ToString(Inv), expect);
                RowText(report, "Failure step logged with a gateway execution log", "yes",
                    run.Steps.Count == 1 && run.Steps[0].Kind == AgentStepKind.ModelFailure && run.Steps[0].ExecutionLogId != null ? "yes" : "no", expect);
            }
            List<AiExecutionStatus> logs;
            using (var db = new Regtech.Infrastructure.Persistence.ReguAuditDbContext(TestWorld.ConnectionString))
                logs = db.AiExecutionLogs.AsNoTracking().Where(l => l.EngagementId == w.Engagement && l.ProfileId == profile).Select(l => l.Status).ToList();
            RowText(report, "Gateway log rows for the failed call, none reported as success", "1 failed",
                logs.Count == 1 && logs[0] == AiExecutionStatus.Failed ? "1 failed" : logs.Count + " row(s): " + string.Join(",", logs), expect);
        }

        // ================================================================= review and report

        private static FindingDetail Get(string user, Guid id)
        {
            using (var app = As(user)) return app.Findings.GetFinding(id);
        }

        private static void Review(World w, AgentResult agent, Guid humanFinding, StringBuilder report, Action<bool, string> expect)
        {
            if (agent.FindingId == Guid.Empty) { expect(false, "no AI finding to review"); return; }
            var ai = agent.FindingId;
            using (var app = As(w.T.Auditor))
            {
                var d = app.Findings.GetFinding(ai);
                var input = d.Content;
                input.Effect = "Loans may be disbursed without a documented, properly authorised sanction (synthetic).";
                app.Findings.UpdateFinding(ai, input, d.RowVersion);
                RowText(report, "Submitting an unconfirmed AI suggestion", "refused",
                    Throws<ValidationFailedException>(() => app.Findings.SubmitFinding(ai, app.Findings.GetFinding(ai).RowVersion)) ? "refused" : "accepted", expect);
            }
            using (var app = As(w.T.Manager)) app.Findings.ConfirmAiSuggestion(ai, app.Findings.GetFinding(ai).RowVersion);
            using (var app = As(w.T.Auditor))
            {
                app.Findings.SubmitFinding(ai, app.Findings.GetFinding(ai).RowVersion);
                app.Findings.SubmitFinding(humanFinding, app.Findings.GetFinding(humanFinding).RowVersion);
            }
            using (var app = As(w.T.Manager))
                RowText(report, "Approval by the AI confirmer", "denied",
                    Throws<AccessDeniedException>(() => app.Findings.ApproveFinding(ai, app.Findings.GetFinding(ai).RowVersion)) ? "denied" : "allowed", expect);
            using (var app = As(w.T.Partner))
            {
                app.Findings.ApproveFinding(ai, app.Findings.GetFinding(ai).RowVersion);
                app.Findings.ApproveFinding(humanFinding, app.Findings.GetFinding(humanFinding).RowVersion);
            }
            RowText(report, "AI finding after partner approval", ProvenanceLabel.Final.ToString(), Get(w.T.Auditor, ai).Label.ToString(), expect);
            RowText(report, "Human finding (cash, P7) after partner approval", FindingStatus.Approved.ToString(), Get(w.T.Auditor, humanFinding).Status.ToString(), expect);

            Guid reportId;
            using (var app = As(w.T.Manager))
            {
                reportId = app.Findings.CreateReport(w.Engagement, ReportTemplate.ConcurrentAudit);
                app.Findings.UpdateReportDraft(reportId, "Synthetic executive summary: two findings on loan sanction records and branch cash.",
                    "Synthetic limitations: synthetic pack only; no live AI; no OCR.", app.Findings.GetReport(reportId).RowVersion);
                app.Findings.GenerateReport(reportId, app.Findings.GetReport(reportId).RowVersion);
            }
            using (var app = As(w.T.Partner))
            {
                var r = app.Findings.GetReport(reportId);
                app.Findings.SignReport(reportId, "Synthetic sign-off for validation.", true, r.RowVersion);
                r = app.Findings.GetReport(reportId);
                RowText(report, "Report signed by the partner", ReportStatus.Signed.ToString(), r.Status.ToString(), expect);
                RowText(report, "Report hash verifies", "yes", r.HashVerified ? "yes" : "no", expect);
                var html = r.ContentHtml ?? "";
                RowText(report, "Report lists both findings", "yes", html.Contains("Loan sanction records incomplete") && html.Contains("Cash short at branch SYN-BR03") ? "yes" : "no", expect);
                var decoded = System.Net.WebUtility.HtmlDecode(html);
                RowText(report, "Report cites the v2 clause and not v1", "yes",
                    decoded.Contains("SYN/VAL/" + w.Token + ", version '2026', para 2") && !decoded.Contains("version '2024'") ? "yes" : "no", expect);
                RowText(report, "Report free of \"fraud\"", "yes", html.IndexOf("fraud", StringComparison.OrdinalIgnoreCase) < 0 ? "yes" : "no", expect);
            }
        }

        private static bool Throws<T>(Action action) where T : Exception
        {
            try { action(); return false; }
            catch (T) { return true; }
        }
    }
}
