using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Regtech.Application;
using Regtech.Application.Analytics;
using Regtech.Application.Evidence;
using Regtech.Domain.Analytics;
using Regtech.Domain.Evidence;
using Regtech.Tests.Evidence;
using Regtech.Tests.Scenarios;
using Regtech.Tests.Workpapers;

namespace Regtech.Tests.Analytics
{
    /// <summary>
    /// A synthetic engagement (from <see cref="WorkWorld"/>: manager leads, auditor, reviewer manager reviews, a read-only member)
    /// with one sent evidence request that the team uploads populations into. All data is synthetic test data.
    /// </summary>
    internal sealed class AnalyticsWorld
    {
        public WorkWorld W;
        public Tenant T => W.T;
        public Guid Engagement => W.Engagement;
        public string ReadOnly => W.ReadOnly;
        public Guid Request;

        public const string Note = "Synthetic test fixture: no source-system control report exists.";

        public static AnalyticsWorld Create(Tenant tenant = null)
        {
            var a = new AnalyticsWorld { W = WorkWorld.Create(tenant) };
            using (var app = TestWorld.As(a.T.Manager))
            {
                a.Request = app.Evidence.CreateRequest(a.Engagement, new EvidenceRequestInput
                {
                    Category = "Data", Title = "Synthetic transaction extracts", BusinessUnitId = a.T.BranchA, AssignedClientUserId = a.T.Client,
                    Confidentiality = ConfidentialityClass.Confidential
                });
                app.Evidence.SendRequest(a.Request);
            }
            return a;
        }

        public static string FixturePath(string name) => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Analytics", "Fixtures", name);
        public static byte[] Fixture(string name) => File.ReadAllBytes(FixturePath(name));

        public Guid Upload(string name, byte[] bytes, string user = null)
        {
            using (var app = TestWorld.As(user ?? T.Auditor, new FakeScanner()))
            {
                var result = app.Evidence.Upload(new EvidenceUpload { RequestId = Request, FileName = name, DeclaredContentType = "application/octet-stream", Content = new MemoryStream(bytes) });
                if (result.ScanStatus != MalwareScanStatus.Clean) throw new InvalidOperationException("Upload of " + name + " was not clean: " + result.Message);
                return result.FileId;
            }
        }

        public Guid UploadFixture(string name) => Upload(name, Fixture(name));

        /// <summary>Creates, maps (suggested mapping), validates and optionally accepts an import of an uploaded file.</summary>
        public Guid Import(Guid fileId, DatasetType dataset, string sheet = null, int headerRow = 1, bool accept = true, string note = Note,
            ImportDateFormat format = ImportDateFormat.YearMonthDay, CsvDelimiter delimiter = CsvDelimiter.Comma)
        {
            using (var app = TestWorld.As(T.Auditor))
            {
                var id = app.Analytics.CreateImport(Engagement, new ImportCreateInput
                {
                    EvidenceFileId = fileId, Dataset = dataset, Currency = "INR", SourceSystem = "Synthetic CBS", Timezone = "IST (UTC+05:30)", ExtractedOn = new DateTime(2026, 10, 1)
                });
                if (sheet != null || headerRow != 1 || format != ImportDateFormat.YearMonthDay || delimiter != CsvDelimiter.Comma)
                {
                    Configure(app, id, sheet, headerRow, format, delimiter, new Dictionary<string, int>());
                    var headers = app.Analytics.GetImport(id).Headers;
                    Configure(app, id, sheet, headerRow, format, delimiter, DatasetCatalogue.SuggestMapping(dataset, headers));
                }
                app.Analytics.ValidateImport(id, app.Analytics.GetImport(id).RowVersion);
                if (accept)
                {
                    app.Analytics.SetControlTotals(id, new ControlTotalsInput { CompletenessNote = note }, app.Analytics.GetImport(id).RowVersion);
                    app.Analytics.AcceptImport(id, app.Analytics.GetImport(id).RowVersion);
                }
                return id;
            }
        }

        public Guid ImportFixture(string name, DatasetType dataset, string sheet = null, int headerRow = 1, bool accept = true) =>
            Import(UploadFixture(name), dataset, sheet, headerRow, accept);

        public static void Configure(ReguAuditApplication app, Guid id, string sheet, int headerRow, ImportDateFormat format, CsvDelimiter delimiter, IDictionary<string, int> mapping)
        {
            app.Analytics.ConfigureImport(id, new ImportConfigInput
            {
                Sheet = sheet, HeaderRow = headerRow, DateFormat = format, Delimiter = delimiter, Currency = "INR", SourceSystem = "Synthetic CBS",
                Timezone = "IST (UTC+05:30)", ExtractedOn = new DateTime(2026, 10, 1), Mapping = mapping
            }, app.Analytics.GetImport(id).RowVersion);
        }

        public void Parameters(string rule, IDictionary<string, string> values, string user = null)
        {
            using (var app = TestWorld.As(user ?? T.Manager))
                app.Analytics.SaveParameters(Engagement, rule, values, "Synthetic test policy SYN-POL-1 (test values)");
        }

        public Guid Run(string rule, string user = null)
        {
            using (var app = TestWorld.As(user ?? T.Auditor)) return app.Analytics.RunRule(Engagement, rule);
        }

        public RunDetail GetRun(Guid run, string user = null)
        {
            using (var app = TestWorld.As(user ?? T.Auditor)) return app.Analytics.GetRun(run);
        }

        public static byte[] Csv(string text) => new UTF8Encoding(false).GetBytes(text);

        public static string SourceKey(SourceView s) => s.FileName + (string.IsNullOrEmpty(s.Sheet) ? "" : "[" + s.Sheet + "]") + ":" + s.RowNumber;

        /// <summary>One string per exception (its sorted sources), sorted: comparable with the manifest.</summary>
        public static IReadOnlyList<string> Shape(RunDetail run) =>
            run.Exceptions.Select(e => string.Join(" + ", e.Sources.Select(SourceKey).OrderBy(x => x, StringComparer.Ordinal))).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    /// <summary>The hand-written fixture manifest.</summary>
    internal static class FixtureManifest
    {
        public sealed class ImportSpec
        {
            public string File; public DatasetType Dataset; public string Sheet; public int HeaderRow = 1;
        }

        public sealed class Scenario
        {
            public string Id; public string Variant; public string Rule; public ExceptionCategory Category; public RunStatus ExpectedStatus;
            public List<ImportSpec> Imports = new List<ImportSpec>();
            public Dictionary<string, string> Parameters = new Dictionary<string, string>();
            public List<string> Evidence = new List<string>();
            public List<string> Expected = new List<string>();
            public string Name => Id + " " + Variant;
        }

        private static readonly Lazy<(Dictionary<string, string> Files, List<Scenario> Scenarios)> Loaded = new Lazy<(Dictionary<string, string>, List<Scenario>)>(Load);

        public static IReadOnlyDictionary<string, string> Files => Loaded.Value.Files;
        public static IReadOnlyList<Scenario> Scenarios => Loaded.Value.Scenarios;

        private static (Dictionary<string, string>, List<Scenario>) Load()
        {
            using (var doc = JsonDocument.Parse(File.ReadAllText(AnalyticsWorld.FixturePath("manifest.json"))))
            {
                var root = doc.RootElement;
                var files = root.GetProperty("files").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString());
                var scenarios = new List<Scenario>();
                foreach (var s in root.GetProperty("scenarios").EnumerateArray())
                {
                    var sc = new Scenario
                    {
                        Id = s.GetProperty("id").GetString(), Variant = s.GetProperty("variant").GetString(), Rule = s.GetProperty("rule").GetString(),
                        Category = (ExceptionCategory)Enum.Parse(typeof(ExceptionCategory), s.GetProperty("category").GetString()),
                        ExpectedStatus = (RunStatus)Enum.Parse(typeof(RunStatus), s.GetProperty("expectedStatus").GetString())
                    };
                    foreach (var i in s.GetProperty("imports").EnumerateArray())
                        sc.Imports.Add(new ImportSpec
                        {
                            File = i.GetProperty("file").GetString(), Dataset = (DatasetType)Enum.Parse(typeof(DatasetType), i.GetProperty("dataset").GetString()),
                            Sheet = i.TryGetProperty("sheet", out var sh) ? sh.GetString() : null, HeaderRow = i.TryGetProperty("headerRow", out var h) ? h.GetInt32() : 1
                        });
                    foreach (var p in s.GetProperty("parameters").EnumerateObject()) sc.Parameters[p.Name] = p.Value.GetString();
                    if (s.TryGetProperty("evidence", out var ev)) sc.Evidence.AddRange(ev.EnumerateArray().Select(x => x.GetString()));
                    foreach (var e in s.GetProperty("exceptions").EnumerateArray())
                        sc.Expected.Add(string.Join(" + ", e.GetProperty("sources").EnumerateArray().Select(x => x.GetString()).OrderBy(x => x, StringComparer.Ordinal)));
                    sc.Expected.Sort(StringComparer.Ordinal);
                    scenarios.Add(sc);
                }
                return (files, scenarios);
            }
        }
    }
}
