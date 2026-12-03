using System;
using System.Collections.Generic;
using Regtech.Domain.Analytics;

namespace Regtech.Application.Analytics
{
    public sealed class AnalyticsOption
    {
        public Guid Id { get; set; }
        public string Text { get; set; }
    }

    public sealed class AnalyticsOverview
    {
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public string EngagementTitle { get; set; }
        public bool CanImport { get; set; }
        public bool CanRecordParameters { get; set; }
        public IReadOnlyList<ImportSummary> Imports { get; set; }
        public IReadOnlyList<RuleSummary> Rules { get; set; }
        public IReadOnlyList<SampleSummary> Samples { get; set; }
        public IReadOnlyList<RunSummary> Runs { get; set; }
        /// <summary>Downloadable CSV/XLSX evidence files of the engagement.</summary>
        public IReadOnlyList<AnalyticsOption> SourceFiles { get; set; }
    }

    public sealed class ImportSummary
    {
        public Guid Id { get; set; }
        public int Number { get; set; }
        public DatasetType Dataset { get; set; }
        public string DatasetName { get; set; }
        public string FileName { get; set; }
        public ImportStatus Status { get; set; }
        public int RowsRead { get; set; }
        public int RowsAccepted { get; set; }
        public int RowsRejected { get; set; }
        public ControlTotalStatus ControlStatus { get; set; }
        public string CreatedBy { get; set; }
    }

    public sealed class RuleSummary
    {
        public string Code { get; set; }
        public string Version { get; set; }
        public string Name { get; set; }
        public string Test { get; set; }
        public string Description { get; set; }
        public ExceptionCategory Category { get; set; }
        public string Datasets { get; set; }
        public IReadOnlyList<ParameterView> Parameters { get; set; }
        public string ParameterSource { get; set; }
        public string ParametersUpdatedBy { get; set; }
        public Guid? LatestRunId { get; set; }
        public int? LatestRunNumber { get; set; }
        public RunStatus? LatestStatus { get; set; }
        public int? LatestExceptions { get; set; }
        public int? LatestOpen { get; set; }
    }

    public sealed class ParameterView
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public ParameterType Type { get; set; }
        public bool Required { get; set; }
        public string Default { get; set; }
        public string Recorded { get; set; }
        public string Help { get; set; }
        public IReadOnlyList<string> Choices { get; set; }
    }

    public sealed class RunSummary
    {
        public Guid Id { get; set; }
        public int Number { get; set; }
        public string RuleCode { get; set; }
        public RunStatus Status { get; set; }
        public int ExceptionCount { get; set; }
        public int OpenCount { get; set; }
        public DateTime CompletedUtc { get; set; }
        public string RunBy { get; set; }
    }

    public sealed class SampleSummary
    {
        public Guid Id { get; set; }
        public int Number { get; set; }
        public int ImportNumber { get; set; }
        public PopulationSamplingMethod Method { get; set; }
        public int PopulationSize { get; set; }
        public int SelectedCount { get; set; }
        public DateTime DrawnUtc { get; set; }
        public string DrawnBy { get; set; }
    }

    public sealed class ImportCreateInput
    {
        public Guid EvidenceFileId { get; set; }
        public DatasetType Dataset { get; set; }
        public string SourceSystem { get; set; }
        public DateTime? ExtractedOn { get; set; }
        public string Timezone { get; set; }
        public string Currency { get; set; }
    }

    public sealed class ImportConfigInput
    {
        public string Sheet { get; set; }
        public int HeaderRow { get; set; } = 1;
        public CsvDelimiter Delimiter { get; set; } = CsvDelimiter.Comma;
        public ImportDateFormat DateFormat { get; set; } = ImportDateFormat.YearMonthDay;
        public string SourceSystem { get; set; }
        public DateTime? ExtractedOn { get; set; }
        public string Timezone { get; set; }
        public string Currency { get; set; }
        /// <summary>Field key → 0-based source column (absent: not mapped).</summary>
        public IDictionary<string, int> Mapping { get; set; } = new Dictionary<string, int>();
    }

    public sealed class ImportDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public int Number { get; set; }
        public DatasetType Dataset { get; set; }
        public string DatasetName { get; set; }
        public string DatasetVersion { get; set; }
        public Guid EvidenceFileId { get; set; }
        public string FileName { get; set; }
        public string FileSha256 { get; set; }
        public ImportFileKind FileKind { get; set; }
        public string SourceSystem { get; set; }
        public DateTime? ExtractedOn { get; set; }
        public string Timezone { get; set; }
        public string Currency { get; set; }
        public string Sheet { get; set; }
        public IReadOnlyList<string> Sheets { get; set; }
        public int HeaderRow { get; set; }
        public CsvDelimiter Delimiter { get; set; }
        public ImportDateFormat DateFormat { get; set; }
        public IReadOnlyList<string> Headers { get; set; }
        public IReadOnlyList<MappingRow> Mapping { get; set; }
        public ImportStatus Status { get; set; }
        public int RowsRead { get; set; }
        public int RowsAccepted { get; set; }
        public int RowsRejected { get; set; }
        public IReadOnlyList<KeyValuePair<string, string>> Totals { get; set; }
        public string RowsSha256 { get; set; }
        public int? ExpectedRowCount { get; set; }
        public string ExpectedTotalField { get; set; }
        public decimal? ExpectedTotal { get; set; }
        public string CompletenessNote { get; set; }
        public ControlTotalStatus ControlStatus { get; set; }
        public string ControlDetail { get; set; }
        public string CannotAcceptReason { get; set; }
        public string CreatedBy { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string ValidatedBy { get; set; }
        public DateTime? ValidatedUtc { get; set; }
        public string AcceptedBy { get; set; }
        public DateTime? AcceptedUtc { get; set; }
        public string WithdrawnBy { get; set; }
        public DateTime? WithdrawnUtc { get; set; }
        public string WithdrawnReason { get; set; }
        public IReadOnlyList<RowView> Rejected { get; set; }
        public IReadOnlyList<RowView> Preview { get; set; }
        public IReadOnlyList<TriageView> Triage { get; set; }
        public bool TriageSupported { get; set; }
        public IReadOnlyList<string> AmountFields { get; set; }
        public bool CanEdit { get; set; }
        public bool CanTriage { get; set; }
        public bool CanSample { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class MappingRow
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public FieldType Type { get; set; }
        public bool Required { get; set; }
        public int? Column { get; set; }
    }

    public sealed class RowView
    {
        public int RowNumber { get; set; }
        public string Key { get; set; }
        public string Values { get; set; }
        public string Reasons { get; set; }
    }

    public sealed class TriageView
    {
        public int RowNumber { get; set; }
        public string Sheet { get; set; }
        public string TransactionKey { get; set; }
        public string Group { get; set; }
        public decimal Amount { get; set; }
        public decimal Median { get; set; }
        public decimal Mad { get; set; }
        public decimal Score { get; set; }
        public string Version { get; set; }
        public DateTime ComputedUtc { get; set; }
    }

    public sealed class ControlTotalsInput
    {
        public int? ExpectedRowCount { get; set; }
        public string ExpectedTotalField { get; set; }
        public decimal? ExpectedTotal { get; set; }
        public string CompletenessNote { get; set; }
    }

    public sealed class RunDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public int Number { get; set; }
        public string RuleCode { get; set; }
        public string RuleName { get; set; }
        public string RuleVersion { get; set; }
        public string EngineVersion { get; set; }
        public string DatasetVersion { get; set; }
        public string Test { get; set; }
        public ExceptionCategory Category { get; set; }
        public RunStatus Status { get; set; }
        public string Message { get; set; }
        public string Parameters { get; set; }
        public string ParameterSource { get; set; }
        public string ParametersSha256 { get; set; }
        public int RowsEvaluated { get; set; }
        public int RowsRejected { get; set; }
        public int ExceptionCount { get; set; }
        public string ResultSha256 { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime CompletedUtc { get; set; }
        public string RunBy { get; set; }
        public IReadOnlyList<RunInputView> Inputs { get; set; }
        public bool BasedOnWithdrawnImport { get; set; }
        public bool Reproduced { get; set; }
        public string ReproductionDetail { get; set; }
        public IReadOnlyList<ExceptionView> Exceptions { get; set; }
        public bool CanDispose { get; set; }
        public bool IsRunner { get; set; }
    }

    public sealed class RunInputView
    {
        public Guid ImportId { get; set; }
        public int ImportNumber { get; set; }
        public string DatasetName { get; set; }
        public string FileName { get; set; }
        public string FileSha256 { get; set; }
        public string RowsSha256 { get; set; }
        public int RowsAccepted { get; set; }
        public ImportStatus Status { get; set; }
    }

    public sealed class ExceptionView
    {
        public Guid Id { get; set; }
        public int Sequence { get; set; }
        public AnalyticsSeverity Severity { get; set; }
        public ExceptionCategory Category { get; set; }
        public string Title { get; set; }
        public string Rationale { get; set; }
        public string Features { get; set; }
        public IReadOnlyList<SourceView> Sources { get; set; }
        public AnalyticsDisposition Disposition { get; set; }
        public string DispositionNote { get; set; }
        public string DispositionReference { get; set; }
        public string DispositionBy { get; set; }
        public DateTime? DispositionUtc { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public sealed class SourceView
    {
        public Guid ImportId { get; set; }
        public string FileName { get; set; }
        public string Sheet { get; set; }
        public int RowNumber { get; set; }
        public string TransactionKey { get; set; }
        public string Text => FileName + (string.IsNullOrEmpty(Sheet) ? "" : " [" + Sheet + "]") + " row " + RowNumber + (string.IsNullOrEmpty(TransactionKey) ? "" : " · " + TransactionKey);
    }

    public sealed class SampleInput
    {
        public PopulationSamplingMethod Method { get; set; }
        public decimal? DeMinimis { get; set; }
        public decimal? KeyItemThreshold { get; set; }
        public bool IncludeOpenExceptions { get; set; }
        public int RandomSize { get; set; }
        public int Seed { get; set; }
        public string Rationale { get; set; }
    }

    public sealed class SampleDetail
    {
        public Guid Id { get; set; }
        public Guid EngagementId { get; set; }
        public string EngagementReference { get; set; }
        public int Number { get; set; }
        public Guid ImportId { get; set; }
        public int ImportNumber { get; set; }
        public string DatasetName { get; set; }
        public string FileName { get; set; }
        public string FileSha256 { get; set; }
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
        public string DrawnBy { get; set; }
        public bool Reproduced { get; set; }
        public IReadOnlyList<SampleRowView> Rows { get; set; }
    }

    public sealed class SampleRowView
    {
        public int Sequence { get; set; }
        public int RowNumber { get; set; }
        public SampleStratum Stratum { get; set; }
        public string TransactionKey { get; set; }
        public decimal? Amount { get; set; }
    }
}
