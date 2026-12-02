using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Regtech.Application.Common;
using Regtech.Domain.Analytics;
using Regtech.Domain.Auditing;
using Regtech.Domain.Evidence;
using Regtech.Infrastructure.Analytics;
using Regtech.Infrastructure.Evidence;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Analytics
{
    /// <summary>
    /// Transaction imports from engagement evidence (CSV/XLSX), the deterministic analytics rules, exception disposition,
    /// population sampling and the statistical triage signal. Every method checks engagement access here; pages only display.
    /// Results are exceptions for an auditor to evaluate, never conclusions.
    /// </summary>
    public sealed partial class AnalyticsService : ServiceBase
    {
        public const int MaxExceptionsPerRun = 5000;
        public const int RejectedRowsShown = 200;
        private static readonly Regex CurrencyCode = new Regex("^[A-Z]{3}$", RegexOptions.CultureInvariant);

        private readonly IEvidenceStore _store;

        internal AnalyticsService(ReguAuditDbContext db, AccessControl access, IEvidenceStore store) : base(db, access)
        {
            _store = store;
        }

        // ================================================================ helpers

        private Dictionary<string, string> Names(IEnumerable<string> userIds)
        {
            var ids = userIds.Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList();
            return Db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionary(u => u.Id, u => u.DisplayName);
        }

        private static string Name(Dictionary<string, string> names, string userId) =>
            userId != null && names.TryGetValue(userId, out var n) ? n : null;

        private static void SetRowVersion<T>(DbContext db, T entity, byte[] rowVersion) where T : class
        {
            if (rowVersion != null) db.Entry(entity).Property("RowVersion").OriginalValue = rowVersion;
        }

        private static bool CanWork(EngagementAccess a) => a.CanUploadAsTeam;
        private static bool CanRecordParameters(EngagementAccess a) => a.CanView && a.IsActive && (a.IsLead || a.IsPartner);
        private static bool CanDispose(EngagementAccess a) => a.CanReviewEvidence;

        private EngagementAccess RequireWork(Guid engagementId, string entityType, object id, string operation)
        {
            var access = Access.EngagementAccessFor(engagementId);
            if (access == null || !access.CanView) throw Access.Deny(access?.Engagement.OrganisationId, entityType, id, operation + ": not on team");
            if (!CanWork(access)) throw Access.Deny(access.Engagement.OrganisationId, entityType, id, operation + ": requires a non-read-only team member on an active engagement");
            return access;
        }

        private sealed class ImportAccess
        {
            public AnalyticsImport Import;
            public EngagementAccess Engagement;
        }

        private ImportAccess LoadImport(Guid importId, string operation, bool tracking = true, bool work = false)
        {
            var i = tracking ? Db.AnalyticsImports.SingleOrDefault(x => x.Id == importId) : Db.AnalyticsImports.AsNoTracking().SingleOrDefault(x => x.Id == importId);
            if (i == null) throw Access.Deny(null, "AnalyticsImport", importId, operation + ": not found");
            var access = work ? RequireWork(i.EngagementId, "AnalyticsImport", importId, operation) : Access.EngagementAccessFor(i.EngagementId);
            if (access == null || !access.CanView) throw Access.Deny(i.OrganisationId, "AnalyticsImport", importId, operation + ": not on team");
            return new ImportAccess { Import = i, Engagement = access };
        }

        private static string Short(string s, int max) => s == null || s.Length <= max ? s : s.Substring(0, max);

        private int NextNumber(IQueryable<int> numbers) => (numbers.Max(n => (int?)n) ?? 0) + 1;

        /// <summary>Bulk-inserts into the current transaction (import rows, exception sources, sample rows, triage signals).</summary>
        private void BulkInsert(string table, DataTable data)
        {
            if (data.Rows.Count == 0) return;
            var connection = (SqlConnection)Db.Database.Connection;
            var tx = (SqlTransaction)Db.Database.CurrentTransaction?.UnderlyingTransaction ?? throw new InvalidOperationException("Bulk insert needs a transaction.");
            using (var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, tx) { DestinationTableName = table, BatchSize = 5000, BulkCopyTimeout = 300 })
            {
                foreach (DataColumn c in data.Columns) bulk.ColumnMappings.Add(c.ColumnName, c.ColumnName);
                bulk.WriteToServer(data);
            }
        }

        // ================================================================ overview

        public AnalyticsOverview GetOverview(Guid engagementId)
        {
            var access = Access.LoadEngagement(engagementId, "GetAnalytics");
            var e = access.Engagement;
            var imports = Db.AnalyticsImports.AsNoTracking().Where(i => i.EngagementId == engagementId).OrderBy(i => i.Number).ToList();
            var runs = Db.AnalyticsRuns.AsNoTracking().Where(r => r.EngagementId == engagementId).OrderByDescending(r => r.Number).ToList();
            var openByRun = Db.AnalyticsExceptions.AsNoTracking().Where(x => x.EngagementId == engagementId && x.Disposition == AnalyticsDisposition.Open)
                .GroupBy(x => x.RunId).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var parameters = Db.AnalyticsParameterSets.AsNoTracking().Where(p => p.EngagementId == engagementId).ToList().ToDictionary(p => p.RuleCode);
            var samples = Db.AnalyticsSamples.AsNoTracking().Where(s => s.EngagementId == engagementId).OrderBy(s => s.Number).ToList();
            var names = Names(imports.Select(i => i.CreatedByUserId).Concat(runs.Select(r => r.RunByUserId)).Concat(samples.Select(s => s.DrawnByUserId))
                .Concat(parameters.Values.Select(p => p.UpdatedByUserId)));
            var files = SourceFiles(engagementId);

            return new AnalyticsOverview
            {
                EngagementId = e.Id, EngagementReference = e.Reference, EngagementTitle = e.Title,
                CanImport = CanWork(access), CanRecordParameters = CanRecordParameters(access),
                Imports = imports.Select(i => new ImportSummary
                {
                    Id = i.Id, Number = i.Number, Dataset = i.Dataset, DatasetName = DatasetCatalogue.Get(i.Dataset).Name, FileName = i.FileName, Status = i.Status,
                    RowsRead = i.RowsRead, RowsAccepted = i.RowsAccepted, RowsRejected = i.RowsRejected, ControlStatus = ImportRules.ControlStatus(i, out _),
                    CreatedBy = Name(names, i.CreatedByUserId)
                }).ToList(),
                Rules = AnalyticsRules.All.Select(rule =>
                {
                    parameters.TryGetValue(rule.Code, out var set);
                    var recorded = RowCodec.ParseLines(set?.Values);
                    var latest = runs.FirstOrDefault(r => r.RuleCode == rule.Code);
                    return new RuleSummary
                    {
                        Code = rule.Code, Version = rule.Version, Name = rule.Name, Test = rule.Test, Description = rule.Description, Category = rule.Category,
                        Datasets = string.Join(rule.Datasets.Any(d => d.AnyOf) ? " or " : " + ", rule.Datasets.Select(d => DatasetCatalogue.Get(d.Dataset).Name)),
                        Parameters = rule.Parameters.Select(p => new ParameterView
                        {
                            Key = p.Key, Label = p.Label, Type = p.Type, Required = p.Required, Default = p.Default, Help = p.Help, Choices = p.Choices,
                            Recorded = recorded.TryGetValue(p.Key, out var v) ? v : null
                        }).ToList(),
                        ParameterSource = set?.SourceReference, ParametersUpdatedBy = set == null ? null : Name(names, set.UpdatedByUserId),
                        LatestRunId = latest?.Id, LatestRunNumber = latest?.Number, LatestStatus = latest?.Status, LatestExceptions = latest?.ExceptionCount,
                        LatestOpen = latest == null ? (int?)null : openByRun.TryGetValue(latest.Id, out var open) ? open : 0
                    };
                }).ToList(),
                Runs = runs.Select(r => new RunSummary
                {
                    Id = r.Id, Number = r.Number, RuleCode = r.RuleCode, Status = r.Status, ExceptionCount = r.ExceptionCount,
                    OpenCount = openByRun.TryGetValue(r.Id, out var o) ? o : 0, CompletedUtc = r.CompletedUtc, RunBy = Name(names, r.RunByUserId)
                }).ToList(),
                Samples = samples.Select(s => new SampleSummary
                {
                    Id = s.Id, Number = s.Number, ImportNumber = imports.Where(i => i.Id == s.ImportId).Select(i => i.Number).FirstOrDefault(), Method = s.Method,
                    PopulationSize = s.PopulationSize, SelectedCount = s.SelectedCount, DrawnUtc = s.DrawnUtc, DrawnBy = Name(names, s.DrawnByUserId)
                }).ToList(),
                SourceFiles = files.Select(f => new AnalyticsOption { Id = f.Id, Text = f.OriginalFileName + " (v" + f.Version + ", " + f.DetectedType + ")" }).ToList()
            };
        }

        private List<EvidenceFile> SourceFiles(Guid engagementId) =>
            Db.EvidenceFiles.AsNoTracking()
                .Where(f => f.EngagementId == engagementId && (f.DetectedType == EvidenceFileType.Csv || f.DetectedType == EvidenceFileType.Xlsx)).ToList()
                .Where(EvidenceRules.IsDownloadable).OrderBy(f => f.OriginalFileName).ThenBy(f => f.Version).ToList();

        // ================================================================ reading the original

        /// <summary>Reads the original into memory after re-verifying its SHA-256 (as for downloads).</summary>
        private MemoryStream ReadOriginal(AnalyticsImport import)
        {
            var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == import.EvidenceFileId);
            if (file == null || !EvidenceRules.IsDownloadable(file)) throw new ValidationFailedException("The source evidence file is no longer available (quarantined or removed).");
            var buffer = new MemoryStream();
            string actual = null;
            try
            {
                using (var s = _store.OpenRead(file.StorageKey)) s.CopyTo(buffer);
                buffer.Position = 0;
                actual = LocalFileEvidenceStore.HashOf(buffer);
                buffer.Position = 0;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            if (actual == null || actual != file.Sha256 || actual != import.FileSha256)
            {
                InTransaction(() => Audit(AuditActions.EvidenceIntegrityFailure, file.OrganisationId, "EvidenceFile", file.Id,
                    "Stage=AnalyticsImport; Import=" + import.Number + "; " + (actual == null ? "Stored file missing or unreadable" : "SHA-256 mismatch")));
                throw new ValidationFailedException("The source file failed its integrity check and cannot be imported. The event has been logged.");
            }
            return buffer;
        }

        private IReadOnlyList<TabularRow> ReadRows(AnalyticsImport import, string sheet, CsvDelimiter delimiter, int headerRow, out string resolvedSheet)
        {
            using (var content = ReadOriginal(import))
            {
                try
                {
                    if (import.FileKind == ImportFileKind.Csv) { resolvedSheet = null; return TabularReader.ReadCsv(content, delimiter, DatasetCatalogue.MaxRows + headerRow); }
                    return TabularReader.ReadXlsx(content, sheet, DatasetCatalogue.MaxRows + headerRow, out resolvedSheet);
                }
                catch (TabularFormatException ex) { throw new ValidationFailedException(ex.Message); }
            }
        }

        private IReadOnlyList<string> SheetNames(AnalyticsImport import)
        {
            if (import.FileKind != ImportFileKind.Xlsx) return new string[0];
            using (var content = ReadOriginal(import))
            {
                try { return TabularReader.SheetNames(content); }
                catch (TabularFormatException ex) { throw new ValidationFailedException(ex.Message); }
            }
        }

        private static IReadOnlyList<string> HeadersOf(IReadOnlyList<TabularRow> rows, int headerRow)
        {
            var header = rows.FirstOrDefault(r => r.RowNumber == headerRow);
            if (header == null) throw new ValidationFailedException("Row " + headerRow + " is empty or missing, so it cannot be the header row.");
            var headers = header.Cells.Select((c, i) => string.IsNullOrWhiteSpace(c) ? "(column " + (i + 1) + ")" : c.Trim()).ToList();
            if (headers.Count > DatasetCatalogue.MaxColumns) throw new ValidationFailedException("The header row has " + headers.Count + " columns; at most " + DatasetCatalogue.MaxColumns + " are supported.");
            return headers;
        }

        // ================================================================ create and configure

        public Guid CreateImport(Guid engagementId, ImportCreateInput input)
        {
            var access = RequireWork(engagementId, "Engagement", engagementId, "CreateAnalyticsImport");
            var e = access.Engagement;
            var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == input.EvidenceFileId && f.EngagementId == engagementId);
            if (file == null) throw Access.Deny(e.OrganisationId, "EvidenceFile", input.EvidenceFileId, "CreateAnalyticsImport: file not in engagement");
            var currency = Validation.Clean(input.Currency)?.ToUpperInvariant();
            new Validation()
                .Defined(input.Dataset, "Dataset")
                .Check(file.DetectedType == EvidenceFileType.Csv || file.DetectedType == EvidenceFileType.Xlsx, "Only CSV and XLSX evidence files can be imported.")
                .Check(EvidenceRules.IsDownloadable(file), "The file is quarantined or held by the malware scan.")
                .Check(currency != null && CurrencyCode.IsMatch(currency), "Declare the currency as a three-letter ISO code (for example INR).")
                .Optional(Validation.Clean(input.SourceSystem), "Source system", AnalyticsImport.ShortMaxLength)
                .Optional(Validation.Clean(input.Timezone), "Timezone", AnalyticsImport.ShortMaxLength)
                .ThrowIfInvalid();
            RefuseDuplicateFile(engagementId, input.Dataset, file.Sha256, null);

            var import = new AnalyticsImport
            {
                Id = Guid.NewGuid(), OrganisationId = e.OrganisationId, EngagementId = engagementId, Dataset = input.Dataset, DatasetVersion = DatasetCatalogue.Version,
                EvidenceFileId = file.Id, FileName = file.OriginalFileName, FileSha256 = file.Sha256,
                FileKind = file.DetectedType == EvidenceFileType.Csv ? ImportFileKind.Csv : ImportFileKind.Xlsx,
                SourceSystem = Validation.Clean(input.SourceSystem), ExtractedOn = input.ExtractedOn?.Date, Timezone = Validation.Clean(input.Timezone), Currency = currency,
                HeaderRow = 1, Delimiter = CsvDelimiter.Comma, DateFormat = ImportDateFormat.YearMonthDay, Status = ImportStatus.Draft,
                CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            var rows = ReadRows(import, null, import.Delimiter, import.HeaderRow, out var sheet);
            import.Sheet = sheet;
            var headers = HeadersOf(rows, import.HeaderRow);
            import.Headers = string.Join(RowCodec.UnitSeparator.ToString(), headers.Select(h => RowCodec.Clean(Short(h, 200))));
            import.Mapping = RowCodec.Lines(DatasetCatalogue.SuggestMapping(input.Dataset, headers).Select(kv => new KeyValuePair<string, string>(kv.Key, kv.Value.ToString(CultureInfo.InvariantCulture))));

            return InTransaction(() =>
            {
                import.Number = NextNumber(Db.AnalyticsImports.Where(x => x.EngagementId == engagementId).Select(x => x.Number));
                Db.AnalyticsImports.Add(import);
                Db.SaveChanges();
                Audit(AuditActions.AnalyticsImportCreated, e.OrganisationId, "AnalyticsImport", import.Id,
                    "Engagement=" + e.Reference + "; Import=" + import.Number + "; Dataset=" + import.Dataset + " (" + DatasetCatalogue.Version + "); File=" + file.OriginalFileName +
                    " (v" + file.Version + "); Sha256=" + file.Sha256 + "; Currency=" + currency + "; Source=" + (import.SourceSystem ?? "-"));
                return import.Id;
            });
        }

        private void RefuseDuplicateFile(Guid engagementId, DatasetType dataset, string sha, Guid? exceptImport)
        {
            var dup = Db.AnalyticsImports.AsNoTracking()
                .Where(i => i.EngagementId == engagementId && i.Dataset == dataset && i.FileSha256 == sha && i.Status == ImportStatus.Accepted && i.Id != exceptImport)
                .Select(i => (int?)i.Number).FirstOrDefault();
            if (dup != null)
                throw new ValidationFailedException("Import " + dup + " already accepted a file with the same SHA-256 for this dataset. Importing it again would duplicate every transaction.");
        }

        public void ConfigureImport(Guid importId, ImportConfigInput input, byte[] rowVersion)
        {
            var a = LoadImport(importId, "ConfigureAnalyticsImport", work: true);
            var i = a.Import;
            if (i.Status != ImportStatus.Draft && i.Status != ImportStatus.Validated) throw new ValidationFailedException("An accepted or withdrawn import cannot be changed.");
            var dataset = DatasetCatalogue.Get(i.Dataset);
            var currency = Validation.Clean(input.Currency)?.ToUpperInvariant();
            new Validation()
                .Check(input.HeaderRow >= 1 && input.HeaderRow <= 100, "The header row must be between 1 and 100.")
                .Defined(input.Delimiter, "Delimiter").Defined(input.DateFormat, "Date format")
                .Check(currency != null && CurrencyCode.IsMatch(currency), "Declare the currency as a three-letter ISO code (for example INR).")
                .Optional(Validation.Clean(input.SourceSystem), "Source system", AnalyticsImport.ShortMaxLength)
                .Optional(Validation.Clean(input.Timezone), "Timezone", AnalyticsImport.ShortMaxLength)
                .ThrowIfInvalid();

            var rows = ReadRows(i, Validation.Clean(input.Sheet) ?? i.Sheet, input.Delimiter, input.HeaderRow, out var sheet);
            var headers = HeadersOf(rows, input.HeaderRow);
            var storedHeaders = (i.Headers ?? "").Split(RowCodec.UnitSeparator);
            var stored = headers.Select(h => RowCodec.Clean(Short(h, 200)));
            // A mapping chosen against other columns means nothing: when the sheet or header row changes the columns, suggest afresh.
            var mapping = (stored.SequenceEqual(storedHeaders) ? input.Mapping ?? new Dictionary<string, int>() : DatasetCatalogue.SuggestMapping(i.Dataset, headers))
                .Where(kv => dataset.Field(kv.Key) != null).ToList();
            var v = new Validation();
            foreach (var kv in mapping) v.Check(kv.Value >= 0 && kv.Value < headers.Count, dataset.Field(kv.Key).Label + " is mapped to a column that does not exist.");
            foreach (var dup in mapping.GroupBy(kv => kv.Value).Where(g => g.Count() > 1))
                v.Check(false, "Column '" + (dup.Key >= 0 && dup.Key < headers.Count ? headers[dup.Key] : "?") + "' is mapped to more than one field.");
            v.ThrowIfInvalid();

            InTransaction(() =>
            {
                SetRowVersion(Db, i, rowVersion);
                i.Sheet = sheet; i.HeaderRow = input.HeaderRow; i.Delimiter = input.Delimiter; i.DateFormat = input.DateFormat; i.Currency = currency;
                i.SourceSystem = Validation.Clean(input.SourceSystem); i.ExtractedOn = input.ExtractedOn?.Date; i.Timezone = Validation.Clean(input.Timezone);
                i.Headers = string.Join(RowCodec.UnitSeparator.ToString(), headers.Select(h => RowCodec.Clean(Short(h, 200))));
                i.Mapping = RowCodec.Lines(mapping.Select(kv => new KeyValuePair<string, string>(kv.Key, kv.Value.ToString(CultureInfo.InvariantCulture))));
                ResetValidation(i);
                Db.SaveChanges();
                Audit(AuditActions.AnalyticsImportConfigured, i.OrganisationId, "AnalyticsImport", i.Id,
                    "Import=" + i.Number + "; Sheet=" + (sheet ?? "-") + "; HeaderRow=" + i.HeaderRow + "; Delimiter=" + i.Delimiter + "; DateFormat=" + FieldParser.Pattern(i.DateFormat) +
                    "; Currency=" + currency + "; Mapping=" + MappingText(i, headers));
            });
        }

        private void ResetValidation(AnalyticsImport i)
        {
            Db.Database.ExecuteSqlCommand("DELETE FROM ana.ImportRows WHERE ImportId = @p0", i.Id);
            Db.Database.ExecuteSqlCommand("DELETE FROM ana.TriageSignals WHERE ImportId = @p0", i.Id);
            i.Status = ImportStatus.Draft;
            i.RowsRead = i.RowsAccepted = i.RowsRejected = 0;
            i.AmountTotals = null; i.RowsSha256 = null; i.ValidatedUtc = null; i.ValidatedByUserId = null;
        }

        private static IDictionary<string, int> MappingOf(AnalyticsImport i) =>
            RowCodec.ParseLines(i.Mapping).Where(kv => int.TryParse(kv.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                .ToDictionary(kv => kv.Key, kv => int.Parse(kv.Value, CultureInfo.InvariantCulture));

        private static IReadOnlyList<string> HeaderList(AnalyticsImport i) => RowCodec.DecodeCells(i.Headers);

        private static string MappingText(AnalyticsImport i, IReadOnlyList<string> headers) =>
            string.Join(", ", MappingOf(i).OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "←" + (kv.Value < headers.Count ? headers[kv.Value] : "?")));

        // ================================================================ validate

        public void ValidateImport(Guid importId, byte[] rowVersion)
        {
            var a = LoadImport(importId, "ValidateAnalyticsImport", work: true);
            var i = a.Import;
            if (i.Status != ImportStatus.Draft && i.Status != ImportStatus.Validated) throw new ValidationFailedException("An accepted or withdrawn import cannot be validated again.");
            var dataset = DatasetCatalogue.Get(i.Dataset);
            var mapping = MappingOf(i);
            var missing = dataset.Fields.Where(f => f.Required && !mapping.ContainsKey(f.Key)).Select(f => f.Label).ToList();
            if (missing.Count > 0) throw new ValidationFailedException("Map every required field first: " + string.Join(", ", missing) + ".");

            var source = ReadRows(i, i.Sheet, i.Delimiter, i.HeaderRow, out _);
            HeadersOf(source, i.HeaderRow);
            var data = source.Where(r => r.RowNumber > i.HeaderRow).ToList();
            if (data.Count > DatasetCatalogue.MaxRows) throw new ValidationFailedException("The file has more than " + DatasetCatalogue.MaxRows + " data rows; split the extract.");

            var table = new DataTable();
            table.Columns.Add("ImportId", typeof(Guid)); table.Columns.Add("RowNumber", typeof(int)); table.Columns.Add("Accepted", typeof(bool));
            table.Columns.Add("Values", typeof(string)); table.Columns.Add("Raw", typeof(string)); table.Columns.Add("Reasons", typeof(string)); table.Columns.Add("TransactionKey", typeof(string));
            var accepted = new List<AnalyticsImportRow>();
            var totals = dataset.AmountFields.ToDictionary(f => f, f => 0m);
            var rejected = 0;
            foreach (var row in data)
            {
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                var reasons = new List<string>();
                foreach (var field in dataset.Fields)
                {
                    if (!mapping.TryGetValue(field.Key, out var col)) continue;
                    var raw = row.Cell(col);
                    if (raw != null && raw.Length > DatasetCatalogue.MaxCellLength) { reasons.Add(field.Label + ": the value is longer than " + DatasetCatalogue.MaxCellLength + " characters"); continue; }
                    var value = FieldParser.Parse(field.Type, raw, i.DateFormat, out var error);
                    if (error != null) reasons.Add(field.Label + ": " + error);
                    else if (value == null && field.Required) reasons.Add(field.Label + " is missing");
                    else if (value != null) values[field.Key] = value;
                }
                if (values.TryGetValue("currency", out var ccy) && !string.Equals(ccy.Trim(), i.Currency, StringComparison.OrdinalIgnoreCase))
                    reasons.Add("Currency " + ccy + " differs from the declared " + i.Currency);
                if (reasons.Count == 0)
                {
                    var rule = RowRules.Check(i.Dataset, values);
                    if (rule != null) reasons.Add(rule);
                }
                var key = Short(AnalyticsRow.KeyOf(dataset, values), AnalyticsImportRow.KeyMaxLength);
                if (reasons.Count == 0)
                {
                    var encoded = RowCodec.Encode(values);
                    accepted.Add(new AnalyticsImportRow { RowNumber = row.RowNumber, Values = encoded });
                    foreach (var f in dataset.AmountFields) totals[f] += FieldParser.Decimal(values.TryGetValue(f, out var t) ? t : null) ?? 0m;
                    table.Rows.Add(i.Id, row.RowNumber, true, encoded, null, null, key);
                }
                else
                {
                    rejected++;
                    table.Rows.Add(i.Id, row.RowNumber, false, null, Short(RowCodec.EncodeCells(row.Cells), 4000), Short(string.Join("; ", reasons), AnalyticsImportRow.ReasonsMaxLength), key);
                }
            }

            InTransaction(() =>
            {
                SetRowVersion(Db, i, rowVersion);
                ResetValidation(i);
                BulkInsert("ana.ImportRows", table);
                i.Status = ImportStatus.Validated;
                i.RowsRead = data.Count; i.RowsAccepted = accepted.Count; i.RowsRejected = rejected;
                i.AmountTotals = RowCodec.Lines(totals.Select(kv => new KeyValuePair<string, string>(kv.Key, FieldParser.Canonical(kv.Value))));
                i.RowsSha256 = RowCodec.RowsHash(i.Dataset, accepted);
                i.ValidatedUtc = DateTime.UtcNow; i.ValidatedByUserId = Access.CurrentUserId;
                Db.SaveChanges();
                Audit(AuditActions.AnalyticsImportValidated, i.OrganisationId, "AnalyticsImport", i.Id,
                    "Import=" + i.Number + "; Read=" + i.RowsRead + "; Accepted=" + i.RowsAccepted + "; Rejected=" + i.RowsRejected + "; Totals=" + i.AmountTotals?.Replace("\n", ", ") +
                    "; RowsSha256=" + i.RowsSha256);
            });
        }

        public void SetControlTotals(Guid importId, ControlTotalsInput input, byte[] rowVersion)
        {
            var a = LoadImport(importId, "SetAnalyticsControlTotals", work: true);
            var i = a.Import;
            if (i.Status != ImportStatus.Draft && i.Status != ImportStatus.Validated) throw new ValidationFailedException("Control totals are fixed once the import is accepted.");
            var dataset = DatasetCatalogue.Get(i.Dataset);
            var field = Validation.Clean(input.ExpectedTotalField);
            new Validation()
                .Check(input.ExpectedRowCount == null || input.ExpectedRowCount >= 0, "The expected row count must not be negative.")
                .Check(input.ExpectedTotal == null || (field != null && dataset.AmountFields.Contains(field)), "Choose which amount field the expected total is for.")
                .Optional(Validation.Clean(input.CompletenessNote), "Completeness note", AnalyticsImport.NoteMaxLength)
                .ThrowIfInvalid();
            InTransaction(() =>
            {
                SetRowVersion(Db, i, rowVersion);
                i.ExpectedRowCount = input.ExpectedRowCount;
                i.ExpectedTotalField = input.ExpectedTotal == null ? null : field;
                i.ExpectedTotal = input.ExpectedTotal;
                i.CompletenessNote = Validation.Clean(input.CompletenessNote);
                Db.SaveChanges();
                Audit(AuditActions.AnalyticsControlTotalsRecorded, i.OrganisationId, "AnalyticsImport", i.Id,
                    "Import=" + i.Number + "; ExpectedRows=" + (i.ExpectedRowCount?.ToString(CultureInfo.InvariantCulture) ?? "-") + "; ExpectedTotal=" +
                    (i.ExpectedTotal == null ? "-" : i.ExpectedTotalField + " " + FieldParser.Canonical(i.ExpectedTotal.Value)) + "; CompletenessNote=" + (i.CompletenessNote == null ? "no" : "yes"));
            });
        }

        public void AcceptImport(Guid importId, byte[] rowVersion)
        {
            var a = LoadImport(importId, "AcceptAnalyticsImport", work: true);
            var i = a.Import;
            var reason = ImportRules.CannotAccept(i);
            if (reason != null) throw new ValidationFailedException(reason);
            RefuseDuplicateFile(i.EngagementId, i.Dataset, i.FileSha256, i.Id);
            ReadOriginal(i).Dispose(); // the original must still verify at acceptance
            InTransaction(() =>
            {
                SetRowVersion(Db, i, rowVersion);
                i.Status = ImportStatus.Accepted;
                i.AcceptedUtc = DateTime.UtcNow; i.AcceptedByUserId = Access.CurrentUserId;
                Db.SaveChanges();
                var status = ImportRules.ControlStatus(i, out var detail);
                Audit(AuditActions.AnalyticsImportAccepted, i.OrganisationId, "AnalyticsImport", i.Id,
                    "Import=" + i.Number + "; Dataset=" + i.Dataset + "; Accepted=" + i.RowsAccepted + "; Rejected=" + i.RowsRejected + "; ControlTotals=" + status +
                    (detail == null ? "" : " (" + detail + ")") + "; RowsSha256=" + i.RowsSha256);
            });
        }

        public void WithdrawImport(Guid importId, string reason, byte[] rowVersion)
        {
            var a = LoadImport(importId, "WithdrawAnalyticsImport", work: true);
            var i = a.Import;
            var text = Validation.Clean(reason);
            new Validation()
                .Check(i.Status != ImportStatus.Withdrawn, "The import is already withdrawn.")
                .Required(text, "A reason", AnalyticsImport.NoteMaxLength)
                .ThrowIfInvalid();
            InTransaction(() =>
            {
                SetRowVersion(Db, i, rowVersion);
                i.Status = ImportStatus.Withdrawn;
                i.WithdrawnUtc = DateTime.UtcNow; i.WithdrawnByUserId = Access.CurrentUserId; i.WithdrawnReason = text;
                Db.SaveChanges();
                var runs = Db.AnalyticsRunInputs.Count(r => r.ImportId == i.Id);
                Audit(AuditActions.AnalyticsImportWithdrawn, i.OrganisationId, "AnalyticsImport", i.Id, "Import=" + i.Number + "; RunsAffected=" + runs + "; Reason=" + Short(text, 500));
            });
        }

        // ================================================================ import detail

        public ImportDetail GetImport(Guid importId)
        {
            var a = LoadImport(importId, "GetAnalyticsImport", tracking: false);
            var i = a.Import;
            var dataset = DatasetCatalogue.Get(i.Dataset);
            var headers = HeaderList(i);
            var mapping = MappingOf(i);
            var names = Names(new[] { i.CreatedByUserId, i.ValidatedByUserId, i.AcceptedByUserId, i.WithdrawnByUserId });
            var rejected = Db.AnalyticsImportRows.AsNoTracking().Where(r => r.ImportId == importId && !r.Accepted).OrderBy(r => r.RowNumber).Take(RejectedRowsShown).ToList();
            var preview = Db.AnalyticsImportRows.AsNoTracking().Where(r => r.ImportId == importId && r.Accepted).OrderBy(r => r.RowNumber).Take(20).ToList();
            var triage = Db.AnalyticsTriageSignals.AsNoTracking().Where(t => t.ImportId == importId).OrderBy(t => t.RowNumber).ToList();
            var canEdit = CanWork(a.Engagement) && (i.Status == ImportStatus.Draft || i.Status == ImportStatus.Validated);
            IReadOnlyList<string> sheets = new string[0];
            if (canEdit && i.FileKind == ImportFileKind.Xlsx)
            {
                try { sheets = SheetNames(i); } catch (ValidationFailedException) { sheets = new[] { i.Sheet }; }
            }
            var control = ImportRules.ControlStatus(i, out var controlDetail);
            return new ImportDetail
            {
                Id = i.Id, EngagementId = i.EngagementId, EngagementReference = a.Engagement.Engagement.Reference, Number = i.Number, Dataset = i.Dataset, DatasetName = dataset.Name,
                DatasetVersion = i.DatasetVersion, EvidenceFileId = i.EvidenceFileId, FileName = i.FileName, FileSha256 = i.FileSha256, FileKind = i.FileKind,
                SourceSystem = i.SourceSystem, ExtractedOn = i.ExtractedOn, Timezone = i.Timezone, Currency = i.Currency, Sheet = i.Sheet, Sheets = sheets,
                HeaderRow = i.HeaderRow, Delimiter = i.Delimiter, DateFormat = i.DateFormat, Headers = headers,
                Mapping = dataset.Fields.Select(f => new MappingRow { Key = f.Key, Label = f.Label, Type = f.Type, Required = f.Required, Column = mapping.TryGetValue(f.Key, out var c) ? c : (int?)null }).ToList(),
                Status = i.Status, RowsRead = i.RowsRead, RowsAccepted = i.RowsAccepted, RowsRejected = i.RowsRejected,
                Totals = RowCodec.ParseLines(i.AmountTotals).ToList(), RowsSha256 = i.RowsSha256,
                ExpectedRowCount = i.ExpectedRowCount, ExpectedTotalField = i.ExpectedTotalField, ExpectedTotal = i.ExpectedTotal, CompletenessNote = i.CompletenessNote,
                ControlStatus = control, ControlDetail = controlDetail,
                CannotAcceptReason = i.Status == ImportStatus.Validated ? ImportRules.CannotAccept(i) : null,
                CreatedBy = Name(names, i.CreatedByUserId), CreatedUtc = i.CreatedUtc, ValidatedBy = Name(names, i.ValidatedByUserId), ValidatedUtc = i.ValidatedUtc,
                AcceptedBy = Name(names, i.AcceptedByUserId), AcceptedUtc = i.AcceptedUtc, WithdrawnBy = Name(names, i.WithdrawnByUserId), WithdrawnUtc = i.WithdrawnUtc,
                WithdrawnReason = i.WithdrawnReason,
                Rejected = rejected.Select(r => new RowView { RowNumber = r.RowNumber, Key = r.TransactionKey, Values = string.Join(" | ", RowCodec.DecodeCells(r.Raw)), Reasons = r.Reasons }).ToList(),
                Preview = preview.Select(r => new RowView
                {
                    RowNumber = r.RowNumber, Key = r.TransactionKey,
                    Values = string.Join("; ", RowCodec.Decode(r.Values).Select(kv => kv.Key + "=" + kv.Value))
                }).ToList(),
                Triage = triage.Select(t => new TriageView
                {
                    RowNumber = t.RowNumber, Sheet = t.Sheet, TransactionKey = t.TransactionKey, Group = t.GroupKey, Amount = t.Amount, Median = t.Median, Mad = t.Mad,
                    Score = t.Score, Version = t.Version, ComputedUtc = t.ComputedUtc
                }).ToList(),
                TriageSupported = TriageEngine.Supported(i.Dataset),
                AmountFields = dataset.AmountFields,
                CanEdit = canEdit,
                CanTriage = CanWork(a.Engagement) && i.Status == ImportStatus.Accepted && TriageEngine.Supported(i.Dataset),
                CanSample = CanWork(a.Engagement) && i.Status == ImportStatus.Accepted,
                RowVersion = i.RowVersion
            };
        }
    }
}
