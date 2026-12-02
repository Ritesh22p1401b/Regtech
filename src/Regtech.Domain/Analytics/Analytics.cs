using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Regtech.Domain.Workpapers;

namespace Regtech.Domain.Analytics
{
    public enum ImportStatus { Draft = 1, Validated = 2, Accepted = 3, Withdrawn = 4 }

    public enum ImportFileKind { Csv = 1, Xlsx = 2 }

    public enum ControlTotalStatus { NotProvided = 1, Matched = 2, Differs = 3 }

    public enum AnalyticsDisposition { Open = 1, Confirmed = 2, Explained = 3, FalsePositive = 4, Referred = 5 }

    public enum PopulationSamplingMethod { Random = 1, RiskBased = 2 }

    public enum SampleStratum { Key = 1, Random = 2 }

    // ====================================================================== entities (schema ana)

    public class AnalyticsImport
    {
        public const int NameMaxLength = 260;
        public const int ShortMaxLength = 200;
        public const int NoteMaxLength = 2000;
        public const int MappingMaxLength = 2000;
        public const int HeadersMaxLength = 30000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public int Number { get; set; }
        public DatasetType Dataset { get; set; }
        public string DatasetVersion { get; set; }
        public Guid EvidenceFileId { get; set; }
        public string FileName { get; set; }
        public string FileSha256 { get; set; }
        public ImportFileKind FileKind { get; set; }

        /// <summary>Data controls (master spec §7.1).</summary>
        public string SourceSystem { get; set; }
        public DateTime? ExtractedOn { get; set; }
        /// <summary>The local timezone the source's times are in, as text (for example "IST (UTC+05:30)").</summary>
        public string Timezone { get; set; }
        public string Currency { get; set; }

        public string Sheet { get; set; }
        public int HeaderRow { get; set; }
        public CsvDelimiter Delimiter { get; set; }
        public ImportDateFormat DateFormat { get; set; }
        /// <summary>Source headers, separated by <see cref="RowCodec.UnitSeparator"/>.</summary>
        public string Headers { get; set; }
        /// <summary>Field key → 0-based column, "key=index" lines.</summary>
        public string Mapping { get; set; }

        public ImportStatus Status { get; set; }
        public int RowsRead { get; set; }
        public int RowsAccepted { get; set; }
        public int RowsRejected { get; set; }
        /// <summary>Totals of the dataset's amount fields over accepted rows, "key=value" lines.</summary>
        public string AmountTotals { get; set; }
        /// <summary>SHA-256 over the accepted rows in canonical form; recorded on every run that uses the import.</summary>
        public string RowsSha256 { get; set; }

        public int? ExpectedRowCount { get; set; }
        public string ExpectedTotalField { get; set; }
        public decimal? ExpectedTotal { get; set; }
        public string CompletenessNote { get; set; }

        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? ValidatedUtc { get; set; }
        public string ValidatedByUserId { get; set; }
        public DateTime? AcceptedUtc { get; set; }
        public string AcceptedByUserId { get; set; }
        public DateTime? WithdrawnUtc { get; set; }
        public string WithdrawnByUserId { get; set; }
        public string WithdrawnReason { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class AnalyticsImportRow
    {
        public const int ReasonsMaxLength = 2000;
        public const int KeyMaxLength = 400;

        public long Id { get; set; }
        public Guid ImportId { get; set; }
        /// <summary>1-based row number in the source file or sheet.</summary>
        public int RowNumber { get; set; }
        public bool Accepted { get; set; }
        /// <summary>Canonical values (accepted rows), encoded with <see cref="RowCodec"/>.</summary>
        public string Values { get; set; }
        /// <summary>The raw cells as read, for rejected rows only.</summary>
        public string Raw { get; set; }
        public string Reasons { get; set; }
        public string TransactionKey { get; set; }
    }

    /// <summary>Recorded parameters of one rule for one engagement (from the bank's policy, never presented as RBI values).</summary>
    public class AnalyticsParameterSet
    {
        public const int ValuesMaxLength = 4000;
        public const int ReferenceMaxLength = 300;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public string RuleCode { get; set; }
        /// <summary>"key=value" lines.</summary>
        public string Values { get; set; }
        public string SourceReference { get; set; }
        public DateTime UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class AnalyticsRun
    {
        public const int MessageMaxLength = 2000;
        public const int ParametersMaxLength = 4000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public int Number { get; set; }
        public string RuleCode { get; set; }
        public string RuleVersion { get; set; }
        public string EngineVersion { get; set; }
        public string DatasetVersion { get; set; }
        public RunStatus Status { get; set; }
        public string Message { get; set; }
        /// <summary>Effective parameters, "key=value" lines, and their source reference.</summary>
        public string Parameters { get; set; }
        public string ParameterSource { get; set; }
        public string ParametersSha256 { get; set; }
        public int RowsEvaluated { get; set; }
        public int RowsRejected { get; set; }
        public int ExceptionCount { get; set; }
        public string ResultSha256 { get; set; }
        /// <summary>SHA-256 of the engagement evidence file names the rule saw (EVIDENCE-GAP only).</summary>
        public string EvidenceSha256 { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime CompletedUtc { get; set; }
        public string RunByUserId { get; set; }
    }

    public class AnalyticsRunInput
    {
        public Guid RunId { get; set; }
        public Guid ImportId { get; set; }
        public string FileSha256 { get; set; }
        public string RowsSha256 { get; set; }
        public int RowsAccepted { get; set; }
    }

    public class AnalyticsException
    {
        public const int TitleMaxLength = 400;
        public const int TextMaxLength = 4000;
        public const int ReferenceMaxLength = 300;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public Guid RunId { get; set; }
        public int Sequence { get; set; }
        public string RuleCode { get; set; }
        public string RuleVersion { get; set; }
        public ExceptionCategory Category { get; set; }
        public AnalyticsSeverity Severity { get; set; }
        public string Title { get; set; }
        public string Rationale { get; set; }
        /// <summary>Input features, "key=value" lines.</summary>
        public string Features { get; set; }
        public AnalyticsDisposition Disposition { get; set; }
        public string DispositionNote { get; set; }
        public string DispositionReference { get; set; }
        public string DispositionByUserId { get; set; }
        public DateTime? DispositionUtc { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class AnalyticsExceptionSource
    {
        public long Id { get; set; }
        public Guid ExceptionId { get; set; }
        public Guid ImportId { get; set; }
        public string FileName { get; set; }
        public string Sheet { get; set; }
        public int RowNumber { get; set; }
        public string TransactionKey { get; set; }
    }

    public class AnalyticsSample
    {
        public const int TextMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public int Number { get; set; }
        public Guid ImportId { get; set; }
        public PopulationSamplingMethod Method { get; set; }
        public string AmountField { get; set; }
        public decimal? DeMinimis { get; set; }
        public decimal? KeyItemThreshold { get; set; }
        public bool IncludeOpenExceptions { get; set; }
        public int RandomSize { get; set; }
        public int Seed { get; set; }
        public int PopulationSize { get; set; }
        public int ExcludedCount { get; set; }
        public int KeyItemCount { get; set; }
        public int SelectedCount { get; set; }
        public string PopulationSha256 { get; set; }
        public string SamplerVersion { get; set; }
        public string EngineVersion { get; set; }
        public string Rationale { get; set; }
        public DateTime DrawnUtc { get; set; }
        public string DrawnByUserId { get; set; }
    }

    public class AnalyticsSampleRow
    {
        public Guid SampleId { get; set; }
        public int Sequence { get; set; }
        public int RowNumber { get; set; }
        public SampleStratum Stratum { get; set; }
        public string TransactionKey { get; set; }
        public decimal? Amount { get; set; }
    }

    public class AnalyticsTriageSignal
    {
        public long Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public Guid ImportId { get; set; }
        public string Version { get; set; }
        public string Sheet { get; set; }
        public int RowNumber { get; set; }
        public string TransactionKey { get; set; }
        public string GroupKey { get; set; }
        public decimal Amount { get; set; }
        public decimal Median { get; set; }
        public decimal Mad { get; set; }
        public decimal Score { get; set; }
        public DateTime ComputedUtc { get; set; }
        public string ComputedByUserId { get; set; }
    }

    // ====================================================================== encoding

    /// <summary>Encodes canonical field values with ASCII unit/record separators (control characters are stripped from cells on read).</summary>
    public static class RowCodec
    {
        public const char UnitSeparator = '\u001F';
        public const char RecordSeparator = '\u001E';

        public static string Clean(string s) => s == null ? null : new string(s.Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || !char.IsControl(ch)).ToArray());

        public static string Encode(IEnumerable<KeyValuePair<string, string>> values) =>
            string.Join(RecordSeparator.ToString(), values.Where(kv => kv.Value != null).OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + UnitSeparator + kv.Value));

        public static IReadOnlyDictionary<string, string> Decode(string encoded)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(encoded)) return result;
            foreach (var part in encoded.Split(RecordSeparator))
            {
                var i = part.IndexOf(UnitSeparator);
                if (i > 0) result[part.Substring(0, i)] = part.Substring(i + 1);
            }
            return result;
        }

        public static string EncodeCells(IEnumerable<string> cells) => string.Join(UnitSeparator.ToString(), cells.Select(c => Clean(c) ?? ""));
        public static IReadOnlyList<string> DecodeCells(string encoded) => string.IsNullOrEmpty(encoded) ? new string[0] : encoded.Split(UnitSeparator);

        /// <summary>"key=value" lines (values are single-line).</summary>
        public static string Lines(IEnumerable<KeyValuePair<string, string>> values) =>
            string.Join("\n", values.Where(kv => kv.Value != null).OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value.Replace("\r", " ").Replace("\n", " ")));

        public static IDictionary<string, string> ParseLines(string text)
        {
            var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var line in (text ?? "").Split('\n'))
            {
                var i = line.IndexOf('=');
                if (i > 0) result[line.Substring(0, i)] = line.Substring(i + 1);
            }
            return result;
        }

        /// <summary>The canonical hash of accepted rows, in row-number order.</summary>
        public static string RowsHash(DatasetType dataset, IEnumerable<AnalyticsImportRow> accepted)
        {
            var sb = new StringBuilder(DatasetCatalogue.Version).Append('|').Append(dataset).Append('\n');
            foreach (var r in accepted.OrderBy(r => r.RowNumber)) sb.Append(r.RowNumber.ToString(CultureInfo.InvariantCulture)).Append('|').Append(r.Values).Append('\n');
            return AnalyticsRules.Sha256(sb.ToString());
        }
    }

    // ====================================================================== import rules

    public static class ImportRules
    {
        public static ControlTotalStatus ControlStatus(AnalyticsImport i, out string detail)
        {
            detail = null;
            if (i.ExpectedRowCount == null && i.ExpectedTotal == null) return ControlTotalStatus.NotProvided;
            var problems = new List<string>();
            if (i.ExpectedRowCount != null && i.ExpectedRowCount != i.RowsAccepted)
                problems.Add("accepted rows " + i.RowsAccepted + " against expected " + i.ExpectedRowCount + " (difference " + (i.RowsAccepted - i.ExpectedRowCount) + ")");
            if (i.ExpectedTotal != null)
            {
                var totals = RowCodec.ParseLines(i.AmountTotals);
                var actual = totals.TryGetValue(i.ExpectedTotalField ?? "", out var t) ? FieldParser.Decimal(t) ?? 0 : 0;
                if (actual != i.ExpectedTotal)
                    problems.Add((i.ExpectedTotalField ?? "amount") + " total " + AnalyticsRules.A(actual) + " against expected " + AnalyticsRules.A(i.ExpectedTotal.Value) +
                                 " (difference " + AnalyticsRules.A(actual - i.ExpectedTotal.Value) + ")");
            }
            if (problems.Count == 0) return ControlTotalStatus.Matched;
            detail = string.Join("; ", problems);
            return ControlTotalStatus.Differs;
        }

        /// <summary>Completeness is never assumed: acceptance needs matched control totals or a completeness note, and at least one accepted row.</summary>
        public static string CannotAccept(AnalyticsImport i)
        {
            if (i.Status != ImportStatus.Validated) return "Only a validated import can be accepted.";
            if (i.RowsAccepted == 0) return "No rows were accepted, so the import cannot be used.";
            var status = ControlStatus(i, out _);
            if (status != ControlTotalStatus.Matched && string.IsNullOrWhiteSpace(i.CompletenessNote))
                return status == ControlTotalStatus.Differs
                    ? "The control totals differ. Record a completeness note explaining the difference, or correct the source."
                    : "Record control totals from the source system, or a completeness note, before accepting.";
            return null;
        }
    }

    // ====================================================================== sampling

    public sealed class SampleCandidate
    {
        public int RowNumber { get; set; }
        public string Key { get; set; }
        public decimal? Amount { get; set; }
        public bool HasOpenException { get; set; }
    }

    public sealed class PopulationSampleRequest
    {
        public PopulationSamplingMethod Method { get; set; }
        public decimal? DeMinimis { get; set; }
        public decimal? KeyItemThreshold { get; set; }
        public bool IncludeOpenExceptions { get; set; }
        public int RandomSize { get; set; }
        public int Seed { get; set; }
    }

    public sealed class PopulationSampleResult
    {
        public int PopulationSize { get; set; }
        public int ExcludedCount { get; set; }
        public int KeyItemCount { get; set; }
        public string PopulationSha256 { get; set; }
        public IReadOnlyList<(SampleCandidate Row, SampleStratum Stratum)> Selected { get; set; }
    }

    /// <summary>
    /// Risk-based or random sampling over an accepted import (version <c>risk-strata-1</c>). Rows are ordered by row number;
    /// de-minimis exclusions are removed first; key items (amount at or above the threshold, and optionally rows with open
    /// exceptions) are taken in full; the rest are drawn with <see cref="SamplingEngine"/>. Same inputs and seed, same rows.
    /// </summary>
    public static class PopulationSampler
    {
        public const string Version = "risk-strata-1";

        public static PopulationSampleResult Draw(IEnumerable<SampleCandidate> rows, PopulationSampleRequest request)
        {
            var all = rows.OrderBy(r => r.RowNumber).ToList();
            if (all.Count == 0) throw new ArgumentException("The import has no accepted rows to sample.");
            if (request.DeMinimis < 0 || request.KeyItemThreshold < 0) throw new ArgumentException("Thresholds must not be negative.");
            var population = all.Where(r => request.DeMinimis == null || Math.Abs(r.Amount ?? 0) >= request.DeMinimis.Value).ToList();
            var excluded = all.Count - population.Count;
            if (population.Count == 0) throw new ArgumentException("The de-minimis value excludes every row.");

            var key = new List<SampleCandidate>();
            if (request.Method == PopulationSamplingMethod.RiskBased)
            {
                if (request.KeyItemThreshold == null && !request.IncludeOpenExceptions) throw new ArgumentException("Risk-based sampling needs a key-item threshold or open exceptions as the key stratum.");
                key = population.Where(r => (request.KeyItemThreshold != null && Math.Abs(r.Amount ?? 0) >= request.KeyItemThreshold.Value) || (request.IncludeOpenExceptions && r.HasOpenException)).ToList();
            }
            var rest = population.Except(key).ToList();
            if (request.RandomSize < 0) throw new ArgumentException("The sample size must not be negative.");
            if (request.RandomSize > rest.Count) throw new ArgumentException("The random sample size (" + request.RandomSize + ") exceeds the " + rest.Count + " rows outside the key stratum.");
            if (key.Count + request.RandomSize == 0) throw new ArgumentException("The sample would be empty.");
            if (key.Count + request.RandomSize > SamplingEngine.MaxSample) throw new ArgumentException("A sample is limited to " + SamplingEngine.MaxSample + " rows.");

            var selected = key.Select(r => (r, SampleStratum.Key)).ToList();
            if (request.RandomSize > 0)
                selected.AddRange(SamplingEngine.Select(rest.Count, request.RandomSize, request.Seed).Select(p => (rest[p - 1], SampleStratum.Random)));

            var sb = new StringBuilder(Version).Append('|').Append(SamplingEngine.Version).Append('\n');
            foreach (var r in population) sb.Append(r.RowNumber.ToString(CultureInfo.InvariantCulture)).Append('|').Append(r.Key).Append('|').Append(r.Amount == null ? "" : FieldParser.Canonical(r.Amount.Value)).Append('\n');
            return new PopulationSampleResult
            {
                PopulationSize = population.Count, ExcludedCount = excluded, KeyItemCount = key.Count, PopulationSha256 = AnalyticsRules.Sha256(sb.ToString()),
                Selected = selected.OrderBy(s => s.Item1.RowNumber).ToList()
            };
        }

        /// <summary>The amount a dataset's rows are sampled and triaged on (null when it has none).</summary>
        public static decimal? AmountOf(DatasetType dataset, AnalyticsRow row)
        {
            if (dataset == DatasetType.JournalLines) return row.Amount("debit") + row.Amount("credit");
            var def = DatasetCatalogue.Get(dataset);
            return def.AmountFields.Count == 0 ? (decimal?)null : row.Decimal(def.AmountFields[0]);
        }
    }

    // ====================================================================== triage

    public sealed class TriageResult
    {
        public AnalyticsRow Row { get; set; }
        public string Group { get; set; }
        public decimal Amount { get; set; }
        public decimal Median { get; set; }
        public decimal Mad { get; set; }
        public decimal Score { get; set; }
    }

    /// <summary>
    /// A statistical triage signal (version <c>mad-z-1</c>): the robust z-score 0.6745·(x − median)/MAD of amounts within each
    /// account, vendor or customer. It is an unusual pattern for an auditor to look at, never an exception and never a
    /// conclusion. Validated on synthetic fixtures only.
    /// </summary>
    public static class TriageEngine
    {
        public const string Version = "mad-z-1";
        public const decimal Threshold = 3.5m;
        public const int MinimumGroupSize = 5;
        public const string ValidationStatus = "Validated on synthetic fixtures only.";

        public static string GroupField(DatasetType dataset)
        {
            switch (dataset)
            {
                case DatasetType.JournalLines: return "account";
                case DatasetType.PurchaseInvoices: return "vendorId";
                case DatasetType.SalesInvoices: return "customer";
                case DatasetType.AccountTransactions: return "account";
                case DatasetType.LoanRepayments: return "account";
                case DatasetType.BankStatement: case DatasetType.CashBook: return null;
                default: return "";
            }
        }

        public static bool Supported(DatasetType dataset) => GroupField(dataset) != "";

        public static IReadOnlyList<TriageResult> Score(DatasetType dataset, IReadOnlyList<AnalyticsRow> rows, out int groupsSkipped)
        {
            groupsSkipped = 0;
            var field = GroupField(dataset);
            if (field == "") throw new ArgumentException("Triage is not defined for this dataset.");
            var flagged = new List<TriageResult>();
            var groups = rows.Select(r => new { Row = r, Amount = PopulationSampler.AmountOf(dataset, r) })
                .Where(x => x.Amount.HasValue)
                .GroupBy(x => field == null ? "(all)" : AnalyticsRules.Norm(x.Row.Text(field)), StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal);
            foreach (var g in groups)
            {
                var list = g.ToList();
                if (list.Count < MinimumGroupSize) { groupsSkipped++; continue; }
                var median = Median(list.Select(x => x.Amount.Value));
                var mad = Median(list.Select(x => Math.Abs(x.Amount.Value - median)));
                if (mad == 0) { groupsSkipped++; continue; }
                foreach (var x in list)
                {
                    var score = Math.Round(0.6745m * (x.Amount.Value - median) / mad, 4);
                    if (Math.Abs(score) >= Threshold)
                        flagged.Add(new TriageResult { Row = x.Row, Group = field == null ? "(all)" : x.Row.Text(field), Amount = x.Amount.Value, Median = median, Mad = mad, Score = score });
                }
            }
            return flagged.OrderBy(f => f.Row.RowNumber).ToList();
        }

        private static decimal Median(IEnumerable<decimal> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            var n = sorted.Count;
            return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2;
        }
    }
}
