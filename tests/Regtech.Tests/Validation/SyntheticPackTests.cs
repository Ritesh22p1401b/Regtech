using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Regtech.Domain.Regulatory;
using Regtech.Infrastructure.Documents;
using Regtech.Tests.Evidence;
using Xunit;

namespace Regtech.Tests.Validation
{
    /// <summary>The hand-written ground truth for the synthetic pack (<c>Validation/Pack/manifest.json</c>).</summary>
    internal sealed class ValidationManifest
    {
        public sealed class ImportSpec { public string File; public string Dataset; public int HeaderRow; public int Rows; public string TotalField; public decimal? Total; }
        public sealed class Case { public string Id; public string Type; public string Rule; public string Identity; public List<string> Locations = new List<string>(); public string Expected; public string Why; }

        public string Watermark;
        public DateTime PeriodStart, PeriodEnd, AsOf;
        public Dictionary<string, string> Parameters = new Dictionary<string, string>();
        public List<ImportSpec> Imports = new List<ImportSpec>();
        public List<string> Rules = new List<string>();
        public List<Case> Planted = new List<Case>();
        public List<Case> Clean = new List<Case>();
        public List<string> MissingLetters = new List<string>();
        public int SanctionLetters;
        public List<string> LetterFields = new List<string>();
        public List<string> Applicable = new List<string>();
        public List<string> NotApplicable = new List<string>();
        public Dictionary<string, string> Files = new Dictionary<string, string>();

        public static string Path => System.IO.Path.Combine(SyntheticPack.PackDirectory, "manifest.json");

        private static readonly Lazy<ValidationManifest> Loaded = new Lazy<ValidationManifest>(() => Parse(File.ReadAllText(Path)));
        public static ValidationManifest Current => Loaded.Value;

        private static DateTime Date(string s) => DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static List<string> Strings(JsonElement e) => e.EnumerateArray().Select(x => x.GetString()).ToList();

        public static ValidationManifest Parse(string json)
        {
            using (var doc = JsonDocument.Parse(json))
            {
                var r = doc.RootElement;
                var m = new ValidationManifest { Watermark = r.GetProperty("watermark").GetString() };
                var e = r.GetProperty("engagement");
                m.PeriodStart = Date(e.GetProperty("periodStart").GetString());
                m.PeriodEnd = Date(e.GetProperty("periodEnd").GetString());
                m.AsOf = Date(e.GetProperty("asOf").GetString());
                foreach (var p in r.GetProperty("parameters").EnumerateObject()) m.Parameters[p.Name] = p.Value.GetString();
                foreach (var i in r.GetProperty("imports").EnumerateArray())
                    m.Imports.Add(new ImportSpec
                    {
                        File = i.GetProperty("file").GetString(), Dataset = i.GetProperty("dataset").GetString(), HeaderRow = i.GetProperty("headerRow").GetInt32(),
                        Rows = i.GetProperty("rows").GetInt32(),
                        TotalField = i.TryGetProperty("totalField", out var tf) ? tf.GetString() : null,
                        Total = i.TryGetProperty("total", out var t) ? decimal.Parse(t.GetString(), CultureInfo.InvariantCulture) : (decimal?)null
                    });
                m.Rules = Strings(r.GetProperty("rules"));
                foreach (var c in r.GetProperty("planted").EnumerateArray())
                    m.Planted.Add(new Case
                    {
                        Id = c.GetProperty("id").GetString(), Type = c.GetProperty("type").GetString(), Rule = c.GetProperty("rule").GetString(),
                        Identity = c.GetProperty("identity").GetString(), Locations = Strings(c.GetProperty("locations")), Expected = c.GetProperty("expected").GetString()
                    });
                foreach (var c in r.GetProperty("clean").EnumerateArray())
                    m.Clean.Add(new Case
                    {
                        Id = c.GetProperty("id").GetString(), Rule = c.GetProperty("rule").GetString(), Identity = c.GetProperty("identity").GetString(),
                        Locations = new List<string> { c.GetProperty("location").GetString() }, Why = c.GetProperty("why").GetString()
                    });
                var ev = r.GetProperty("evidence");
                m.SanctionLetters = ev.GetProperty("sanctionLetters").GetInt32();
                m.MissingLetters = Strings(ev.GetProperty("missingSanctionLetters"));
                m.LetterFields = Strings(ev.GetProperty("letterFields"));
                var reg = r.GetProperty("regulation");
                m.Applicable = Strings(reg.GetProperty("applicable"));
                m.NotApplicable = Strings(reg.GetProperty("notApplicable"));
                foreach (var f in r.GetProperty("files").EnumerateObject()) m.Files[f.Name] = f.Value.GetString();
                return m;
            }
        }

        public static byte[] PackFile(string name) => File.ReadAllBytes(System.IO.Path.Combine(SyntheticPack.PackDirectory, name));
    }

    /// <summary>
    /// Phase 11: the synthetic pack is fictional, watermarked, reproducible, and its hand-written manifest really points at the
    /// planted values. These checks run before any rule, so a wrong manifest cannot make a wrong rule look right.
    /// </summary>
    public class SyntheticPackTests
    {
        private static readonly ValidationManifest Manifest = ValidationManifest.Current;

        private static string Norm(string s) => Regex.Replace((s ?? "").ToUpperInvariant(), "[^A-Z0-9]", "");

        private static string[] Lines(string file) => Encoding.UTF8.GetString(ValidationManifest.PackFile(file)).Split('\n');

        /// <summary>The text at "file:row" (CSV row) or "file:paragraph n" (text paragraph).</summary>
        internal static string At(string location)
        {
            var colon = location.LastIndexOf(':');
            var file = location.Substring(0, colon);
            var where = location.Substring(colon + 1);
            var lines = Lines(file);
            if (where.StartsWith("paragraph ", StringComparison.Ordinal))
                return lines.Single(l => l.StartsWith(where.Substring(10) + ". ", StringComparison.Ordinal));
            return lines[int.Parse(where, CultureInfo.InvariantCulture) - 1];
        }

        [Fact]
        public void The_pack_on_disk_is_exactly_what_the_generator_writes_and_matches_the_manifest_hashes()
        {
            if (Environment.GetEnvironmentVariable("REGUAUDIT_WRITE_PACK") == "1") SyntheticPack.WriteToSource();
            var generated = SyntheticPack.Files();
            var onDisk = Directory.GetFiles(SyntheticPack.PackDirectory).Select(System.IO.Path.GetFileName).Where(n => n != "manifest.json").OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.Equal(generated.Keys.OrderBy(n => n, StringComparer.Ordinal), onDisk);
            foreach (var kv in generated.Where(kv => !kv.Key.EndsWith(".pdf", StringComparison.Ordinal)))
            {
                Assert.True(kv.Value.SequenceEqual(ValidationManifest.PackFile(kv.Key)), kv.Key + " differs from the generator");
                Assert.True(Manifest.Files.TryGetValue(kv.Key, out var sha), kv.Key + " has no hash in the manifest");
                Assert.Equal(sha, SampleFiles.Sha256(kv.Value));
            }
            // PDF bytes carry a generated document id, so letters are compared by their extracted text.
            foreach (var loan in SyntheticPack.Loans.Where(l => l.Letter))
            {
                var text = PdfTextExtractor.Extract(ValidationManifest.PackFile(loan.LetterName));
                Assert.Equal(ExtractionStatus.Extracted, text.Status);
                Assert.Equal(SyntheticPack.LetterLines(loan), text.Pages.Single().Text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray());
            }
        }

        [Fact]
        public void Every_file_is_watermarked_and_nothing_looks_like_a_real_identifier()
        {
            Assert.Equal(SyntheticPack.Watermark, Manifest.Watermark);
            var pan = new Regex(@"\b[A-Z]{5}[0-9]{4}[A-Z]\b");
            var aadhaar = new Regex(@"\b[0-9]{4}\s?[0-9]{4}\s?[0-9]{4}\b");
            var ifsc = new Regex(@"\b[A-Z]{4}0[A-Z0-9]{6}\b");
            foreach (var name in Directory.GetFiles(SyntheticPack.PackDirectory).Select(System.IO.Path.GetFileName).Where(n => n != "manifest.json"))
            {
                var bytes = ValidationManifest.PackFile(name);
                var text = name.EndsWith(".pdf", StringComparison.Ordinal) ? PdfTextExtractor.Extract(bytes).Pages.Single().Text : Encoding.UTF8.GetString(bytes);
                Assert.True(text.StartsWith(SyntheticPack.Watermark, StringComparison.Ordinal), name + " does not start with the watermark");
                Assert.False(pan.IsMatch(text), name + " contains a PAN-shaped value");
                Assert.False(aadhaar.IsMatch(text), name + " contains an Aadhaar-shaped value");
                Assert.False(ifsc.IsMatch(text), name + " contains an IFSC-shaped value");
            }
        }

        [Fact]
        public void Every_manifest_location_holds_the_planted_or_clean_value()
        {
            foreach (var c in Manifest.Planted.Concat(Manifest.Clean))
                foreach (var location in c.Locations)
                {
                    var row = At(location);
                    var id = c.Identity;
                    Assert.True(Norm(row).Contains(Norm(id)), c.Id + ": " + location + " does not hold " + id + " (" + row + ")");
                }
            // Specific planted values, so the manifest cannot drift from the files.
            Assert.Contains(",SYN-DOC,,", At("customer_kyc.csv:9"));
            Assert.Contains(",,SYN-DOC,SYN-ID-0015,", At("customer_kyc.csv:17"));
            Assert.Contains(",1500000.00,", At("loan_sanctions.csv:8"));
            Assert.EndsWith(",BM,SYN-BR02", At("loan_sanctions.csv:8"));
            Assert.StartsWith("SYNLN0005,15000.00,2026-07-05,60,0,", At("loan_accounts.csv:7"));
            Assert.Equal(At("account_transactions_1.csv:16"), At("account_transactions_2.csv:18"));
            Assert.StartsWith("CB0007,2026-08-14,18250.00,", At("cash_book.csv:9"));
            Assert.Equal("SYN-BR03,1250000.00,1248500.00,2026-09-30", At("branch_cash_verification.csv:5"));
            Assert.Contains(",25000.00,,", At("journal_lines.csv:11"));
            Assert.Contains(",,24500.00,", At("journal_lines.csv:12"));
            foreach (var loan in Manifest.MissingLetters)
                Assert.DoesNotContain(Directory.GetFiles(SyntheticPack.PackDirectory), f => Norm(System.IO.Path.GetFileName(f)).Contains(loan));
            Assert.Equal(Manifest.SanctionLetters, Directory.GetFiles(SyntheticPack.PackDirectory, "*.pdf").Length);
        }

        [Fact]
        public void Manifest_row_counts_and_control_totals_agree_with_the_files()
        {
            foreach (var spec in Manifest.Imports)
            {
                var lines = Lines(spec.File).Where(l => l.Length > 0).ToList();
                Assert.Equal(SyntheticPack.Watermark, lines[0]);
                var header = lines[spec.HeaderRow - 1].Split(',');
                var data = lines.Skip(spec.HeaderRow).Select(l => l.Split(',')).ToList();
                Assert.Equal(spec.Rows, data.Count);
                if (spec.TotalField == null) continue;
                var column = Array.FindIndex(header, h => Norm(h) == Norm(spec.TotalField) || Norm(h) == Norm(spec.TotalField == "sanctionedAmount" ? "sanctioned_amount" : spec.TotalField));
                Assert.True(column >= 0, spec.File + ": no column for " + spec.TotalField);
                var total = data.Sum(cells => cells[column].Length == 0 ? 0m : decimal.Parse(cells[column], CultureInfo.InvariantCulture));
                Assert.Equal(spec.Total, total);
            }
        }
    }
}
