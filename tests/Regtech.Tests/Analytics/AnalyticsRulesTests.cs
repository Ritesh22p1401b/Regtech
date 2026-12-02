using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Regtech.Domain.Analytics;
using Regtech.Infrastructure.Analytics;
using Regtech.Tests.Evidence;
using Xunit;

namespace Regtech.Tests.Analytics
{
    /// <summary>Pure tests of parsing, reading, the rules, sampling and triage. Synthetic values only.</summary>
    public class AnalyticsRulesTests
    {
        // ------------------------------------------------------------ field parsing

        [Theory]
        [InlineData("1,00,000.00", "100000")]
        [InlineData("100,000.00", "100000")]
        [InlineData("(1,250.00)", "-1250")]
        [InlineData("-5", "-5")]
        [InlineData(" 7500.50 ", "7500.5")]
        [InlineData("0.25", "0.25")]
        public void Amounts_accept_indian_and_western_grouping_and_parentheses(string raw, string canonical)
        {
            Assert.Equal(canonical, FieldParser.Parse(FieldType.Decimal, raw, ImportDateFormat.YearMonthDay, out var error));
            Assert.Null(error);
        }

        [Theory]
        [InlineData("12abc")]
        [InlineData("1,2,3")]
        [InlineData("1.2.3")]
        [InlineData("₹100")]
        [InlineData("--5")]
        public void Malformed_amounts_are_rejected_with_a_reason(string raw)
        {
            Assert.Null(FieldParser.Parse(FieldType.Decimal, raw, ImportDateFormat.YearMonthDay, out var error));
            Assert.Contains("is not an amount", error);
        }

        [Theory]
        [InlineData(ImportDateFormat.YearMonthDay, "2026-07-31", "2026-07-31")]
        [InlineData(ImportDateFormat.DayMonthYearSlash, "31/07/2026", "2026-07-31")]
        [InlineData(ImportDateFormat.DayMonthYearDash, "31-07-2026", "2026-07-31")]
        [InlineData(ImportDateFormat.MonthDayYearSlash, "07/31/2026", "2026-07-31")]
        [InlineData(ImportDateFormat.DayMonthNameYear, "31-Jul-2026", "2026-07-31")]
        public void Dates_follow_the_declared_format(ImportDateFormat format, string raw, string canonical)
        {
            Assert.Equal(canonical, FieldParser.Parse(FieldType.Date, raw, format, out var error));
            Assert.Null(error);
        }

        [Fact]
        public void A_date_in_another_format_or_with_a_time_is_rejected_not_guessed()
        {
            Assert.Null(FieldParser.Parse(FieldType.Date, "31/07/2026", ImportDateFormat.YearMonthDay, out var e1));
            Assert.NotNull(e1);
            Assert.Null(FieldParser.Parse(FieldType.Date, "07/31/2026", ImportDateFormat.DayMonthYearSlash, out var e2)); // month 31 does not exist
            Assert.NotNull(e2);
            Assert.Equal("2026-07-31T22:15:00", FieldParser.Parse(FieldType.DateTime, "31/07/2026 22:15", ImportDateFormat.DayMonthYearSlash, out _));
            Assert.Null(FieldParser.Parse(FieldType.Integer, "4.5", ImportDateFormat.YearMonthDay, out var e3));
            Assert.Contains("whole number", e3);
        }

        // ------------------------------------------------------------ CSV and XLSX reading

        private static IReadOnlyList<TabularRow> Csv(string text, CsvDelimiter d = CsvDelimiter.Comma) =>
            TabularReader.ReadCsv(new MemoryStream(Encoding.UTF8.GetBytes(text)), d, 1000);

        [Fact]
        public void Csv_reader_follows_rfc_4180_and_keeps_source_row_numbers()
        {
            var rows = Csv("﻿a,b,c\r\n\"x, y\",\"say \"\"hi\"\"\",\"two\nlines\"\r\n\r\n1,,3\n");
            Assert.Equal(new[] { 1, 2, 4 }, rows.Select(r => r.RowNumber)); // the blank row 3 is skipped but still counted
            Assert.Equal(new[] { "a", "b", "c" }, rows[0].Cells);
            Assert.Equal(new[] { "x, y", "say \"hi\"", "two\nlines" }, rows[1].Cells);
            Assert.Equal(new[] { "1", "", "3" }, rows[2].Cells);
            Assert.Equal(new[] { "p", "q" }, Csv("p;q\n", CsvDelimiter.Semicolon)[0].Cells);
        }

        [Theory]
        [InlineData("a,\"unclosed\n", "never closed")]
        [InlineData("a,b\"c\n", "inside an unquoted value")]
        [InlineData("a,\"b\"c\n", "follows a closing quote")]
        public void Malformed_csv_is_refused_with_the_row(string text, string message)
        {
            var ex = Assert.Throws<TabularFormatException>(() => Csv(text));
            Assert.Contains(message, ex.Message);
        }

        [Fact]
        public void Non_utf8_csv_and_too_many_rows_are_refused()
        {
            Assert.Contains("UTF-8", Assert.Throws<TabularFormatException>(() => TabularReader.ReadCsv(new MemoryStream(SampleFiles.Latin1Csv()), CsvDelimiter.Comma, 100)).Message);
            var big = "h\n" + string.Join("\n", Enumerable.Range(1, 11).Select(i => i.ToString())) + "\n";
            Assert.Contains("more than 10 data rows", Assert.Throws<TabularFormatException>(() => TabularReader.ReadCsv(new MemoryStream(Encoding.UTF8.GetBytes(big)), CsvDelimiter.Comma, 11)).Message);
        }

        [Fact]
        public void Xlsx_reader_reads_shared_and_inline_strings_date_cells_and_cached_formula_values()
        {
            var bytes = AnalyticsWorld.Fixture("sales_invoices_planted.xlsx");
            Assert.Equal(new[] { "Cover", "Register" }, TabularReader.SheetNames(new MemoryStream(bytes)));
            var rows = TabularReader.ReadXlsx(new MemoryStream(bytes), "Register", 1000, out var sheet);
            Assert.Equal("Register", sheet);
            Assert.Equal(new[] { 1, 3, 4, 5, 6, 7, 8, 9, 10 }, rows.Select(r => r.RowNumber));
            Assert.Equal(new[] { "invoiceRef", "invoiceDate", "customer", "amount", "currency" }, rows[1].Cells);
            Assert.Equal(new[] { "SI-0001", "2026-07-01", "Synthetic Customer 1", "1000", "INR" }, rows[2].Cells);
            Assert.Equal("2500", rows.Single(r => r.RowNumber == 8).Cell(3)); // the formula's cached value, never evaluated
            Assert.Equal("Cover", TabularReader.SheetNames(new MemoryStream(bytes))[0]);
            ReadXlsxDefault(bytes, out var first);
            Assert.Equal("Cover", first);
        }

        private static void ReadXlsxDefault(byte[] bytes, out string sheet) => TabularReader.ReadXlsx(new MemoryStream(bytes), null, 10, out sheet);

        [Fact]
        public void Xlsx_with_a_dtd_or_a_bad_package_is_refused_as_a_format_error()
        {
            Assert.Contains("DTD", Assert.Throws<TabularFormatException>(() => TabularReader.SheetNames(new MemoryStream(SampleFiles.XlsxWithDtd()))).Message);
            Assert.Throws<TabularFormatException>(() => TabularReader.SheetNames(new MemoryStream(Encoding.ASCII.GetBytes("not a zip"))));
            Assert.Contains("no sheet named", Assert.Throws<TabularFormatException>(() => TabularReader.ReadXlsx(new MemoryStream(AnalyticsWorld.Fixture("sales_invoices_planted.xlsx")), "Nope", 10, out _)).Message);
        }

        [Fact]
        public void Excel_serial_dates_convert_for_both_date_systems()
        {
            Assert.Equal("2026-07-01", TabularReader.SerialToIso(46204, false));
            Assert.Equal("2026-07-01T12:00:00", TabularReader.SerialToIso(46204.5, false));
            Assert.Equal("1904-01-02", TabularReader.SerialToIso(1, true));
            Assert.True(TabularReader.IsDateFormat("dd/mm/yyyy"));
            Assert.True(TabularReader.IsDateFormat("[$-409]d-mmm-yy;@"));
            Assert.False(TabularReader.IsDateFormat("#,##0.00"));
            Assert.False(TabularReader.IsDateFormat("0.00%"));
        }

        // ------------------------------------------------------------ rules

        private static AnalyticsRow Row(DatasetType dataset, int row, params (string Key, string Value)[] values)
        {
            var dict = values.ToDictionary(v => v.Key, v => v.Value);
            return new AnalyticsRow(Guid.Empty, "synthetic.csv", null, row, dict, AnalyticsRow.KeyOf(DatasetCatalogue.Get(dataset), dict));
        }

        private static RuleInput Input(DatasetType dataset, IEnumerable<AnalyticsRow> rows, IDictionary<string, string> parameters = null)
        {
            var list = rows.ToList();
            return new RuleInput
            {
                Rows = { [dataset] = list },
                MappedFields = { [dataset] = new HashSet<string>(DatasetCatalogue.Get(dataset).Fields.Select(f => f.Key)) },
                Parameters = parameters ?? new Dictionary<string, string>()
            };
        }

        private static AnalyticsRow Je(int row, string id, string debit, string credit) =>
            Row(DatasetType.JournalLines, row, ("journalId", id), ("postedAt", "2026-07-06T10:00:00"), ("account", "1001"), ("debit", debit), ("credit", credit));

        [Fact]
        public void No_data_is_blocked_and_missing_policy_is_not_run_never_a_clean_result()
        {
            var blocked = AnalyticsRules.Run("JE-BALANCE", new RuleInput());
            Assert.Equal(RunStatus.BlockedMissingData, blocked.Status);
            Assert.Empty(blocked.Exceptions);
            var notRun = AnalyticsRules.Run("JE-HOURS", Input(DatasetType.JournalLines, new[] { Je(2, "J1", "1", null) }));
            Assert.Equal(RunStatus.NotRun, notRun.Status);
            Assert.Contains("Working hours start", notRun.Message);
            var unmapped = Input(DatasetType.JournalLines, new[] { Je(2, "J1", "1", null) }, new Dictionary<string, string> { ["JE-SOD.prohibitSelfApproval"] = "true" });
            unmapped.MappedFields[DatasetType.JournalLines].Remove("approvedBy");
            var sod = AnalyticsRules.Run("JE-SOD", unmapped);
            Assert.Equal(RunStatus.BlockedMissingData, sod.Status);
            Assert.Contains("Approved by", sod.Message);
        }

        [Fact]
        public void Tolerance_and_parameters_change_the_result_and_its_hashes_deterministically()
        {
            var rows = new[] { Je(2, "J1", "100.40", null), Je(3, "J1", null, "100") };
            var strict = AnalyticsRules.Run("JE-BALANCE", Input(DatasetType.JournalLines, rows));
            var again = AnalyticsRules.Run("JE-BALANCE", Input(DatasetType.JournalLines, rows));
            var loose = AnalyticsRules.Run("JE-BALANCE", Input(DatasetType.JournalLines, rows, new Dictionary<string, string> { ["JE-BALANCE.tolerance"] = "0.5" }));
            Assert.Single(strict.Exceptions);
            Assert.Contains("100.40 − credits 100.00 = 0.40", strict.Exceptions[0].Rationale);
            Assert.Equal(strict.ResultSha256, again.ResultSha256);
            Assert.Empty(loose.Exceptions);
            Assert.NotEqual(strict.ParametersSha256, loose.ParametersSha256);
            Assert.NotEqual(strict.ResultSha256, loose.ResultSha256);
        }

        [Fact]
        public void Severity_override_and_duplicate_comparison_are_reported()
        {
            var rows = new[]
            {
                Row(DatasetType.PurchaseInvoices, 2, ("vendorId", "V1"), ("invoiceRef", "A-1"), ("invoiceDate", "2026-07-01"), ("amount", "10")),
                Row(DatasetType.PurchaseInvoices, 3, ("vendorId", "v1"), ("invoiceRef", "a1"), ("invoiceDate", "2026-07-02"), ("amount", "10")),
            };
            var r = AnalyticsRules.Run("INV-DUPLICATE", Input(DatasetType.PurchaseInvoices, rows));
            Assert.Equal(AnalyticsSeverity.Medium, r.Exceptions.Single().Severity);
            Assert.Contains("Dates differ", r.Exceptions[0].Rationale);
            Assert.Contains("amounts match", r.Exceptions[0].Rationale);
            var high = AnalyticsRules.Run("INV-DUPLICATE", Input(DatasetType.PurchaseInvoices, rows, new Dictionary<string, string> { ["INV-DUPLICATE.severity"] = "High" }));
            Assert.Equal(AnalyticsSeverity.High, high.Exceptions.Single().Severity);
        }

        [Fact]
        public void Rule_catalogue_never_uses_the_words_fraud_or_fraudulent_and_cites_no_rbi_values()
        {
            foreach (var rule in AnalyticsRules.All)
            {
                var text = rule.Name + " " + rule.Description + " " + string.Join(" ", rule.Parameters.Select(p => p.Label + " " + p.Help + " " + p.Default));
                Assert.DoesNotContain("fraud", text, StringComparison.OrdinalIgnoreCase);
                Assert.True(rule.Parameters.Where(p => p.Required).All(p => p.Default == null), rule.Code + ": a policy parameter must not have a product default");
            }
            Assert.Equal(AnalyticsRules.All.Count, AnalyticsRules.All.Select(r => r.Code).Distinct().Count());
        }

        // ------------------------------------------------------------ sampling and triage

        private static List<SampleCandidate> Population(int n) =>
            Enumerable.Range(2, n).Select(i => new SampleCandidate { RowNumber = i, Key = "T" + i, Amount = i * 1000m, HasOpenException = i == 5 }).ToList();

        [Fact]
        public void Risk_based_sample_takes_the_key_stratum_in_full_and_a_reproducible_random_rest()
        {
            var request = new PopulationSampleRequest { Method = PopulationSamplingMethod.RiskBased, DeMinimis = 3000, KeyItemThreshold = 40000, IncludeOpenExceptions = true, RandomSize = 5, Seed = 42 };
            var a = PopulationSampler.Draw(Population(50), request);
            var b = PopulationSampler.Draw(Population(50).AsEnumerable().Reverse(), request);
            Assert.Equal(1, a.ExcludedCount);   // rows 2..51 carry 2,000..51,000: only row 2 is below the de-minimis 3,000
            Assert.Equal(49, a.PopulationSize);
            var key = a.Selected.Where(s => s.Stratum == SampleStratum.Key).Select(s => s.Row.RowNumber).ToList();
            Assert.Equal(new[] { 5 }.Concat(Enumerable.Range(40, 12)), key);   // open exception row 5, and every amount ≥ 40,000
            Assert.Equal(5, a.Selected.Count(s => s.Stratum == SampleStratum.Random));
            Assert.Equal(a.PopulationSha256, b.PopulationSha256);
            Assert.Equal(a.Selected.Select(s => s.Row.RowNumber), b.Selected.Select(s => s.Row.RowNumber));
            var other = PopulationSampler.Draw(Population(50), new PopulationSampleRequest { Method = request.Method, DeMinimis = 3000, KeyItemThreshold = 40000, IncludeOpenExceptions = true, RandomSize = 5, Seed = 43 });
            Assert.NotEqual(a.Selected.Select(s => s.Row.RowNumber), other.Selected.Select(s => s.Row.RowNumber));
        }

        [Fact]
        public void Sampler_refuses_impossible_requests()
        {
            Assert.Throws<ArgumentException>(() => PopulationSampler.Draw(Population(5), new PopulationSampleRequest { Method = PopulationSamplingMethod.Random, RandomSize = 6, Seed = 1 }));
            Assert.Throws<ArgumentException>(() => PopulationSampler.Draw(Population(5), new PopulationSampleRequest { Method = PopulationSamplingMethod.RiskBased, RandomSize = 1, Seed = 1 }));
            Assert.Throws<ArgumentException>(() => PopulationSampler.Draw(Population(5), new PopulationSampleRequest { Method = PopulationSamplingMethod.Random, DeMinimis = 1000000, RandomSize = 1, Seed = 1 }));
            Assert.Throws<ArgumentException>(() => PopulationSampler.Draw(new SampleCandidate[0], new PopulationSampleRequest { Method = PopulationSamplingMethod.Random, RandomSize = 1, Seed = 1 }));
        }

        [Fact]
        public void Triage_flags_robust_outliers_per_group_and_skips_small_or_flat_groups()
        {
            var amounts = new[] { "100", "110", "95", "105", "100", "5000" };
            var rows = amounts.Select((a, i) => Row(DatasetType.AccountTransactions, i + 2, ("transactionId", "T" + i), ("account", "SB-1"), ("postedAt", "2026-07-01T10:00:00"), ("amount", a)))
                .Concat(new[] { Row(DatasetType.AccountTransactions, 9, ("transactionId", "X"), ("account", "SB-2"), ("postedAt", "2026-07-01T10:00:00"), ("amount", "1000000")) })
                .ToList();
            var flagged = TriageEngine.Score(DatasetType.AccountTransactions, rows, out var skipped);
            Assert.Equal(7, flagged.Single().Row.RowNumber);
            Assert.True(flagged[0].Score >= TriageEngine.Threshold);
            Assert.Equal(1, skipped); // SB-2 has one row
            Assert.False(TriageEngine.Supported(DatasetType.TrialBalance));
        }
    }
}
