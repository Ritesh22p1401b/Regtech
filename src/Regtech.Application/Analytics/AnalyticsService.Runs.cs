using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Analytics;
using Regtech.Domain.Auditing;
using Regtech.Domain.Evidence;
using Regtech.Domain.Workpapers;

namespace Regtech.Application.Analytics
{
    public sealed partial class AnalyticsService
    {
        // ================================================================ parameters

        /// <summary>Records a rule's parameters for the engagement (lead or partner), with the policy they come from.</summary>
        public void SaveParameters(Guid engagementId, string ruleCode, IDictionary<string, string> values, string sourceReference)
        {
            var access = Access.LoadEngagement(engagementId, "SaveAnalyticsParameters");
            var e = access.Engagement;
            if (!CanRecordParameters(access)) throw Access.Deny(e.OrganisationId, "Engagement", engagementId, "SaveAnalyticsParameters: requires the engagement lead or a partner on an active engagement");
            var rule = AnalyticsRules.Get(ruleCode);
            if (rule == null) throw new ValidationFailedException("Unknown rule.");
            var source = Validation.Clean(sourceReference);
            var v = new Validation().Required(source, "Source (the bank policy or document the values come from)", AnalyticsParameterSet.ReferenceMaxLength);
            var normalised = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in rule.Parameters)
            {
                values.TryGetValue(p.Key, out var raw);
                var value = p.Normalise(raw, out var error);
                if (error != null) v.Check(false, error);
                else if (value != null) normalised[p.Key] = value;
            }
            v.ThrowIfInvalid();
            var text = RowCodec.Lines(normalised);
            if (text.Length > AnalyticsParameterSet.ValuesMaxLength) throw new ValidationFailedException("The parameter values are too long.");

            InTransaction(() =>
            {
                var set = Db.AnalyticsParameterSets.SingleOrDefault(p => p.EngagementId == engagementId && p.RuleCode == rule.Code);
                if (set == null)
                {
                    set = new AnalyticsParameterSet { Id = Guid.NewGuid(), OrganisationId = e.OrganisationId, EngagementId = engagementId, RuleCode = rule.Code };
                    Db.AnalyticsParameterSets.Add(set);
                }
                set.Values = text; set.SourceReference = source; set.UpdatedUtc = DateTime.UtcNow; set.UpdatedByUserId = Access.CurrentUserId;
                Db.SaveChanges();
                Audit(AuditActions.AnalyticsParametersRecorded, e.OrganisationId, "Engagement", engagementId,
                    "Rule=" + rule.Code + "; Values=" + text.Replace("\n", ", ") + "; Source=" + source);
            });
        }

        // ================================================================ runs

        private sealed class LoadedInputs
        {
            public RuleInput Input;
            public List<AnalyticsImport> Imports;
            public string EvidenceSha256;
        }

        private static AnalyticsRow ToRow(AnalyticsImport i, AnalyticsImportRow r) =>
            new AnalyticsRow(i.Id, i.FileName, i.Sheet, r.RowNumber, RowCodec.Decode(r.Values), r.TransactionKey);

        /// <summary>Builds the rule input from the given imports (accepted ones for a new run, the recorded ones for a reproduction).</summary>
        private LoadedInputs LoadInputs(RuleDefinition rule, List<AnalyticsImport> imports, IDictionary<string, string> parameters, Guid engagementId)
        {
            var input = new RuleInput();
            var ids = imports.Select(i => i.Id).ToList();
            var rows = Db.AnalyticsImportRows.AsNoTracking().Where(r => ids.Contains(r.ImportId) && r.Accepted).ToList().ToLookup(r => r.ImportId);
            foreach (var group in imports.GroupBy(i => i.Dataset))
            {
                var ordered = group.OrderBy(i => i.Number).ToList();
                input.Rows[group.Key] = ordered.SelectMany(i => rows[i.Id].OrderBy(r => r.RowNumber).Select(r => ToRow(i, r))).ToList();
                ISet<string> mapped = null;
                foreach (var i in ordered)
                {
                    var keys = new HashSet<string>(MappingOf(i).Keys, StringComparer.Ordinal);
                    if (mapped == null) mapped = keys; else mapped.IntersectWith(keys);
                }
                input.MappedFields[group.Key] = mapped ?? new HashSet<string>();
            }
            foreach (var kv in parameters) input.Parameters[rule.ParameterKey(kv.Key)] = kv.Value;
            string evidenceSha = null;
            if (rule.Code == "EVIDENCE-GAP" || rule.Code == "LOAN-SANCTION-EVIDENCE")
            {
                var names = Db.EvidenceFiles.AsNoTracking().Where(f => f.EngagementId == engagementId).ToList().Where(EvidenceRules.IsDownloadable)
                    .Select(f => f.OriginalFileName).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
                input.EvidenceFileNames = names;
                evidenceSha = AnalyticsRules.Sha256(string.Join("\n", names));
            }
            return new LoadedInputs { Input = input, Imports = imports, EvidenceSha256 = evidenceSha };
        }

        private static IEnumerable<DatasetType> DatasetsOf(RuleDefinition rule, IDictionary<string, string> parameters)
        {
            var list = rule.Datasets.Select(d => d.Dataset).ToList();
            if (rule.Code == "RECON-CONTROL")
            {
                var chosen = parameters.TryGetValue("dataset", out var d) ? d : rule.Parameters.First(p => p.Key == "dataset").Default;
                if (Enum.TryParse(chosen, out DatasetType t)) list.Add(t);
            }
            return list.Distinct();
        }

        /// <summary>Runs one rule over the engagement's accepted imports and records the run, its inputs and its exceptions.</summary>
        public Guid RunRule(Guid engagementId, string ruleCode)
        {
            var access = RequireWork(engagementId, "Engagement", engagementId, "RunAnalyticsRule");
            var e = access.Engagement;
            var rule = AnalyticsRules.Get(ruleCode) ?? throw new ValidationFailedException("Unknown rule.");
            var set = Db.AnalyticsParameterSets.AsNoTracking().SingleOrDefault(p => p.EngagementId == engagementId && p.RuleCode == rule.Code);
            var recorded = RowCodec.ParseLines(set?.Values);
            var datasets = DatasetsOf(rule, recorded).ToList();
            var imports = Db.AnalyticsImports.AsNoTracking().Where(i => i.EngagementId == engagementId && i.Status == ImportStatus.Accepted && datasets.Contains(i.Dataset)).ToList();
            var started = DateTime.UtcNow;
            var loaded = LoadInputs(rule, imports, recorded, engagementId);
            var result = AnalyticsRules.Run(rule.Code, loaded.Input);
            var exceptions = result.Exceptions;
            if (exceptions.Count > MaxExceptionsPerRun)
            {
                result.Status = RunStatus.Inconclusive;
                result.Message = "Inconclusive: " + exceptions.Count + " exceptions exceed the limit of " + MaxExceptionsPerRun + " per run. Check the parameters and the field mapping. " + result.Message;
                exceptions = new List<RuleException>();
            }

            return InTransaction(() =>
            {
                var run = new AnalyticsRun
                {
                    Id = Guid.NewGuid(), OrganisationId = e.OrganisationId, EngagementId = engagementId,
                    Number = NextNumber(Db.AnalyticsRuns.Where(r => r.EngagementId == engagementId).Select(r => r.Number)),
                    RuleCode = rule.Code, RuleVersion = rule.Version, EngineVersion = AnalyticsRules.EngineVersion, DatasetVersion = DatasetCatalogue.Version,
                    Status = result.Status, Message = Short(result.Message, AnalyticsRun.MessageMaxLength),
                    Parameters = RowCodec.Lines(result.EffectiveParameters), ParameterSource = set?.SourceReference, ParametersSha256 = result.ParametersSha256,
                    RowsEvaluated = result.RowsEvaluated, RowsRejected = imports.Sum(i => i.RowsRejected), ExceptionCount = exceptions.Count,
                    ResultSha256 = result.ResultSha256, EvidenceSha256 = loaded.EvidenceSha256,
                    StartedUtc = started, CompletedUtc = DateTime.UtcNow, RunByUserId = Access.CurrentUserId
                };
                Db.AnalyticsRuns.Add(run);
                foreach (var i in imports)
                    Db.AnalyticsRunInputs.Add(new AnalyticsRunInput { RunId = run.Id, ImportId = i.Id, FileSha256 = i.FileSha256, RowsSha256 = i.RowsSha256, RowsAccepted = i.RowsAccepted });
                Db.SaveChanges(); // parent rows first: no navigation properties, so EF does not order inserts across tables

                var sources = new DataTable();
                sources.Columns.Add("ExceptionId", typeof(Guid)); sources.Columns.Add("ImportId", typeof(Guid)); sources.Columns.Add("FileName", typeof(string));
                sources.Columns.Add("Sheet", typeof(string)); sources.Columns.Add("RowNumber", typeof(int)); sources.Columns.Add("TransactionKey", typeof(string));
                Db.Configuration.AutoDetectChangesEnabled = false;
                try
                {
                    var seq = 0;
                    foreach (var x in exceptions)
                    {
                        var ex = new AnalyticsException
                        {
                            Id = Guid.NewGuid(), OrganisationId = e.OrganisationId, EngagementId = engagementId, RunId = run.Id, Sequence = ++seq,
                            RuleCode = rule.Code, RuleVersion = rule.Version, Category = rule.Category, Severity = x.Severity,
                            Title = Short(x.Title, AnalyticsException.TitleMaxLength), Rationale = Short(x.Rationale, AnalyticsException.TextMaxLength),
                            Features = Short(RowCodec.Lines(x.Features), AnalyticsException.TextMaxLength), Disposition = AnalyticsDisposition.Open
                        };
                        Db.AnalyticsExceptions.Add(ex);
                        foreach (var s in x.Sources) sources.Rows.Add(ex.Id, s.ImportId, s.FileName, s.Sheet, s.RowNumber, Short(s.Key, AnalyticsImportRow.KeyMaxLength));
                    }
                    Db.ChangeTracker.DetectChanges();
                    Db.SaveChanges();
                }
                finally { Db.Configuration.AutoDetectChangesEnabled = true; }
                BulkInsert("ana.ExceptionSources", sources);

                Audit(AuditActions.AnalyticsRuleRun, e.OrganisationId, "AnalyticsRun", run.Id,
                    "Engagement=" + e.Reference + "; Run=" + run.Number + "; Rule=" + rule.Code + " (" + rule.Version + ", " + AnalyticsRules.EngineVersion + "); Status=" + run.Status +
                    "; Imports=" + string.Join(",", imports.OrderBy(i => i.Number).Select(i => i.Number + ":" + i.FileSha256.Substring(0, 12))) +
                    "; Rows=" + run.RowsEvaluated + "; Exceptions=" + run.ExceptionCount + "; ParametersSha256=" + run.ParametersSha256 + "; ResultSha256=" + run.ResultSha256);
                return run.Id;
            });
        }

        public RunDetail GetRun(Guid runId)
        {
            var run = Db.AnalyticsRuns.AsNoTracking().SingleOrDefault(r => r.Id == runId);
            if (run == null) throw Access.Deny(null, "AnalyticsRun", runId, "GetAnalyticsRun: not found");
            var access = Access.EngagementAccessFor(run.EngagementId);
            if (access == null || !access.CanView) throw Access.Deny(run.OrganisationId, "AnalyticsRun", runId, "GetAnalyticsRun: not on team");
            var rule = AnalyticsRules.Get(run.RuleCode);
            var inputs = Db.AnalyticsRunInputs.AsNoTracking().Where(i => i.RunId == runId).ToList();
            var importIds = inputs.Select(i => i.ImportId).ToList();
            var imports = Db.AnalyticsImports.AsNoTracking().Where(i => importIds.Contains(i.Id)).ToList();
            var exceptions = Db.AnalyticsExceptions.AsNoTracking().Where(x => x.RunId == runId).OrderBy(x => x.Sequence).ToList();
            var exIds = exceptions.Select(x => x.Id).ToList();
            var sources = Db.AnalyticsExceptionSources.AsNoTracking().Where(s => exIds.Contains(s.ExceptionId)).ToList().ToLookup(s => s.ExceptionId);
            var names = Names(new[] { run.RunByUserId }.Concat(exceptions.Select(x => x.DispositionByUserId)));
            var reproduced = Reproduce(run, rule, inputs, imports, out var detail);

            return new RunDetail
            {
                Id = run.Id, EngagementId = run.EngagementId, EngagementReference = access.Engagement.Reference, Number = run.Number,
                RuleCode = run.RuleCode, RuleName = rule?.Name, RuleVersion = run.RuleVersion, EngineVersion = run.EngineVersion, DatasetVersion = run.DatasetVersion,
                Test = rule?.Test, Category = rule?.Category ?? ExceptionCategory.DataInconsistency, Status = run.Status, Message = run.Message,
                Parameters = run.Parameters, ParameterSource = run.ParameterSource, ParametersSha256 = run.ParametersSha256,
                RowsEvaluated = run.RowsEvaluated, RowsRejected = run.RowsRejected, ExceptionCount = run.ExceptionCount, ResultSha256 = run.ResultSha256,
                StartedUtc = run.StartedUtc, CompletedUtc = run.CompletedUtc, RunBy = Name(names, run.RunByUserId),
                Inputs = inputs.Select(x =>
                {
                    var i = imports.Single(m => m.Id == x.ImportId);
                    return new RunInputView
                    {
                        ImportId = i.Id, ImportNumber = i.Number, DatasetName = DatasetCatalogue.Get(i.Dataset).Name, FileName = i.FileName,
                        FileSha256 = x.FileSha256, RowsSha256 = x.RowsSha256, RowsAccepted = x.RowsAccepted, Status = i.Status
                    };
                }).OrderBy(x => x.ImportNumber).ToList(),
                BasedOnWithdrawnImport = imports.Any(i => i.Status == ImportStatus.Withdrawn),
                Reproduced = reproduced, ReproductionDetail = detail,
                Exceptions = exceptions.Select(x => new ExceptionView
                {
                    Id = x.Id, Sequence = x.Sequence, Severity = x.Severity, Category = x.Category, Title = x.Title, Rationale = x.Rationale,
                    Features = x.Features?.Replace("\n", "; "),
                    Sources = sources[x.Id].OrderBy(s => s.FileName).ThenBy(s => s.RowNumber).Select(s => new SourceView
                    {
                        ImportId = s.ImportId, FileName = s.FileName, Sheet = s.Sheet, RowNumber = s.RowNumber, TransactionKey = s.TransactionKey
                    }).ToList(),
                    Disposition = x.Disposition, DispositionNote = x.DispositionNote, DispositionReference = x.DispositionReference,
                    DispositionBy = Name(names, x.DispositionByUserId), DispositionUtc = x.DispositionUtc, RowVersion = x.RowVersion
                }).ToList(),
                CanDispose = CanDispose(access) && run.RunByUserId != Access.CurrentUserId,
                IsRunner = run.RunByUserId == Access.CurrentUserId
            };
        }

        /// <summary>Re-runs the recorded rule version on the recorded inputs and parameters; the result hash must match.</summary>
        private bool Reproduce(AnalyticsRun run, RuleDefinition rule, List<AnalyticsRunInput> inputs, List<AnalyticsImport> imports, out string detail)
        {
            if (rule == null || rule.Version != run.RuleVersion || run.EngineVersion != AnalyticsRules.EngineVersion)
            {
                detail = "The rule or engine version has changed since this run; it cannot be re-run with the current code.";
                return false;
            }
            foreach (var x in inputs)
            {
                var current = RowCodec.RowsHash(imports.Single(i => i.Id == x.ImportId).Dataset,
                    Db.AnalyticsImportRows.AsNoTracking().Where(r => r.ImportId == x.ImportId && r.Accepted).ToList());
                if (current != x.RowsSha256)
                {
                    detail = "The stored rows of import " + imports.Single(i => i.Id == x.ImportId).Number + " no longer match the hash recorded on the run.";
                    return false;
                }
            }
            var loaded = LoadInputs(rule, imports, RowCodec.ParseLines(run.Parameters), run.EngagementId);
            if (loaded.EvidenceSha256 != run.EvidenceSha256)
            {
                detail = "The engagement's evidence files have changed since the run, so the evidence-gap result may differ; run the rule again for a current result.";
                return false;
            }
            var again = AnalyticsRules.Run(rule.Code, loaded.Input);
            if (again.ResultSha256 != run.ResultSha256) // the stored hash is the engine's own, also when the run was capped as Inconclusive
            {
                detail = "Re-running gives a different result hash (" + again.ResultSha256.Substring(0, 12) + "…).";
                return false;
            }
            detail = "Re-run on the recorded inputs and parameters reproduces result hash " + run.ResultSha256.Substring(0, 12) + "….";
            return true;
        }

        // ================================================================ disposition

        public void DisposeException(Guid exceptionId, AnalyticsDisposition disposition, string note, string reference, byte[] rowVersion)
        {
            var x = Db.AnalyticsExceptions.SingleOrDefault(m => m.Id == exceptionId);
            if (x == null) throw Access.Deny(null, "AnalyticsException", exceptionId, "DisposeAnalyticsException: not found");
            var access = Access.EngagementAccessFor(x.EngagementId);
            if (access == null || !access.CanView) throw Access.Deny(x.OrganisationId, "AnalyticsException", exceptionId, "DisposeAnalyticsException: not on team");
            if (!CanDispose(access)) throw Access.Deny(x.OrganisationId, "AnalyticsException", exceptionId, "DisposeAnalyticsException: requires the engagement reviewer, lead or a partner");
            var run = Db.AnalyticsRuns.AsNoTracking().Single(r => r.Id == x.RunId);
            if (run.RunByUserId == Access.CurrentUserId)
                throw Access.Deny(x.OrganisationId, "AnalyticsException", exceptionId, "DisposeAnalyticsException: the person who ran the rule may not dispose its exceptions (four-eyes)");
            var text = Validation.Clean(note);
            var refText = Validation.Clean(reference);
            new Validation()
                .Defined(disposition, "Disposition")
                .Check(disposition != AnalyticsDisposition.Open, "Choose a disposition.")
                .Check(disposition != AnalyticsDisposition.Explained || text != null, "An explanation is required.")
                .Check(disposition != AnalyticsDisposition.FalsePositive || text != null, "Give the reason the exception is a false positive.")
                .Check(disposition != AnalyticsDisposition.Referred || refText != null, "Give the reference of the referral.")
                .Optional(text, "Note", AnalyticsException.TextMaxLength)
                .Optional(refText, "Reference", AnalyticsException.ReferenceMaxLength)
                .ThrowIfInvalid();
            InTransaction(() =>
            {
                SetRowVersion(Db, x, rowVersion);
                var before = x.Disposition;
                x.Disposition = disposition; x.DispositionNote = text; x.DispositionReference = refText;
                x.DispositionByUserId = Access.CurrentUserId; x.DispositionUtc = DateTime.UtcNow;
                Db.SaveChanges();
                Audit(AuditActions.AnalyticsExceptionDisposed, x.OrganisationId, "AnalyticsException", x.Id,
                    "Run=" + run.Number + "; Exception=" + x.Sequence + "; Rule=" + x.RuleCode + "; " + before + "→" + disposition + (refText == null ? "" : "; Reference=" + refText));
            });
        }

        // ================================================================ sampling

        private List<SampleCandidate> Candidates(AnalyticsImport i)
        {
            var rows = Db.AnalyticsImportRows.AsNoTracking().Where(r => r.ImportId == i.Id && r.Accepted).ToList();
            var openRows = new HashSet<int>((from s in Db.AnalyticsExceptionSources.AsNoTracking()
                                             join x in Db.AnalyticsExceptions.AsNoTracking() on s.ExceptionId equals x.Id
                                             where s.ImportId == i.Id && x.Disposition == AnalyticsDisposition.Open
                                             select s.RowNumber).Distinct().ToList());
            return rows.Select(r => new SampleCandidate
            {
                RowNumber = r.RowNumber, Key = r.TransactionKey, Amount = PopulationSampler.AmountOf(i.Dataset, ToRow(i, r)), HasOpenException = openRows.Contains(r.RowNumber)
            }).ToList();
        }

        public Guid DrawSample(Guid importId, SampleInput input)
        {
            var a = LoadImport(importId, "DrawAnalyticsSample", tracking: false, work: true);
            var i = a.Import;
            if (i.Status != ImportStatus.Accepted) throw new ValidationFailedException("Only an accepted import can be sampled.");
            var rationale = Validation.Clean(input.Rationale);
            new Validation()
                .Defined(input.Method, "Method")
                .Required(rationale, "Sampling rationale", AnalyticsSample.TextMaxLength)
                .ThrowIfInvalid();
            var request = new PopulationSampleRequest
            {
                Method = input.Method, DeMinimis = input.DeMinimis, KeyItemThreshold = input.Method == PopulationSamplingMethod.RiskBased ? input.KeyItemThreshold : null,
                IncludeOpenExceptions = input.Method == PopulationSamplingMethod.RiskBased && input.IncludeOpenExceptions, RandomSize = input.RandomSize, Seed = input.Seed
            };
            PopulationSampleResult result;
            try { result = PopulationSampler.Draw(Candidates(i), request); }
            catch (ArgumentException ex) { throw new ValidationFailedException(ex.Message); }
            var dataset = DatasetCatalogue.Get(i.Dataset);

            return InTransaction(() =>
            {
                var s = new AnalyticsSample
                {
                    Id = Guid.NewGuid(), OrganisationId = i.OrganisationId, EngagementId = i.EngagementId,
                    Number = NextNumber(Db.AnalyticsSamples.Where(x => x.EngagementId == i.EngagementId).Select(x => x.Number)),
                    ImportId = i.Id, Method = request.Method, AmountField = i.Dataset == DatasetType.JournalLines ? "debit+credit" : dataset.AmountFields.FirstOrDefault(),
                    DeMinimis = request.DeMinimis, KeyItemThreshold = request.KeyItemThreshold, IncludeOpenExceptions = request.IncludeOpenExceptions,
                    RandomSize = request.RandomSize, Seed = request.Seed, PopulationSize = result.PopulationSize, ExcludedCount = result.ExcludedCount,
                    KeyItemCount = result.KeyItemCount, SelectedCount = result.Selected.Count, PopulationSha256 = result.PopulationSha256,
                    SamplerVersion = PopulationSampler.Version, EngineVersion = SamplingEngine.Version, Rationale = rationale,
                    DrawnUtc = DateTime.UtcNow, DrawnByUserId = Access.CurrentUserId
                };
                Db.AnalyticsSamples.Add(s);
                Db.SaveChanges();
                var table = new DataTable();
                table.Columns.Add("SampleId", typeof(Guid)); table.Columns.Add("Sequence", typeof(int)); table.Columns.Add("RowNumber", typeof(int));
                table.Columns.Add("Stratum", typeof(int)); table.Columns.Add("TransactionKey", typeof(string)); table.Columns.Add("Amount", typeof(decimal));
                var seq = 0;
                foreach (var (row, stratum) in result.Selected)
                    table.Rows.Add(s.Id, ++seq, row.RowNumber, (int)stratum, Short(row.Key, AnalyticsImportRow.KeyMaxLength), (object)row.Amount ?? DBNull.Value);
                BulkInsert("ana.SampleRows", table);
                Audit(AuditActions.AnalyticsSampleDrawn, i.OrganisationId, "AnalyticsSample", s.Id,
                    "Import=" + i.Number + "; Sample=" + s.Number + "; Method=" + s.Method + " (" + PopulationSampler.Version + ", " + SamplingEngine.Version + "); Seed=" + s.Seed +
                    "; Population=" + s.PopulationSize + "; Excluded=" + s.ExcludedCount + "; Key=" + s.KeyItemCount + "; Random=" + s.RandomSize + "; PopulationSha256=" + s.PopulationSha256);
                return s.Id;
            });
        }

        public SampleDetail GetSample(Guid sampleId)
        {
            var s = Db.AnalyticsSamples.AsNoTracking().SingleOrDefault(x => x.Id == sampleId);
            if (s == null) throw Access.Deny(null, "AnalyticsSample", sampleId, "GetAnalyticsSample: not found");
            var access = Access.EngagementAccessFor(s.EngagementId);
            if (access == null || !access.CanView) throw Access.Deny(s.OrganisationId, "AnalyticsSample", sampleId, "GetAnalyticsSample: not on team");
            var i = Db.AnalyticsImports.AsNoTracking().Single(x => x.Id == s.ImportId);
            var rows = Db.AnalyticsSampleRows.AsNoTracking().Where(r => r.SampleId == sampleId).OrderBy(r => r.Sequence).ToList();
            var names = Names(new[] { s.DrawnByUserId });

            // Reproduction: the same population (by hash) and seed must select the same rows. Open exceptions can change the key
            // stratum after the draw, so the check uses the recorded key rows as they were.
            bool reproduced;
            try
            {
                var candidates = Candidates(i);
                var keyRows = new HashSet<int>(rows.Where(r => r.Stratum == SampleStratum.Key).Select(r => r.RowNumber));
                foreach (var c in candidates) c.HasOpenException = s.IncludeOpenExceptions && keyRows.Contains(c.RowNumber);
                var again = PopulationSampler.Draw(candidates, new PopulationSampleRequest
                {
                    Method = s.Method, DeMinimis = s.DeMinimis, KeyItemThreshold = s.KeyItemThreshold, IncludeOpenExceptions = s.IncludeOpenExceptions, RandomSize = s.RandomSize, Seed = s.Seed
                });
                reproduced = again.PopulationSha256 == s.PopulationSha256 && s.SamplerVersion == PopulationSampler.Version &&
                             again.Selected.Select(x => x.Item1.RowNumber).SequenceEqual(rows.Select(r => r.RowNumber));
            }
            catch (ArgumentException) { reproduced = false; }

            return new SampleDetail
            {
                Id = s.Id, EngagementId = s.EngagementId, EngagementReference = access.Engagement.Reference, Number = s.Number, ImportId = i.Id, ImportNumber = i.Number,
                DatasetName = DatasetCatalogue.Get(i.Dataset).Name, FileName = i.FileName, FileSha256 = i.FileSha256, Method = s.Method, AmountField = s.AmountField,
                DeMinimis = s.DeMinimis, KeyItemThreshold = s.KeyItemThreshold, IncludeOpenExceptions = s.IncludeOpenExceptions, RandomSize = s.RandomSize, Seed = s.Seed,
                PopulationSize = s.PopulationSize, ExcludedCount = s.ExcludedCount, KeyItemCount = s.KeyItemCount, SelectedCount = s.SelectedCount,
                PopulationSha256 = s.PopulationSha256, SamplerVersion = s.SamplerVersion, EngineVersion = s.EngineVersion, Rationale = s.Rationale,
                DrawnUtc = s.DrawnUtc, DrawnBy = Name(names, s.DrawnByUserId), Reproduced = reproduced,
                Rows = rows.Select(r => new SampleRowView { Sequence = r.Sequence, RowNumber = r.RowNumber, Stratum = r.Stratum, TransactionKey = r.TransactionKey, Amount = r.Amount }).ToList()
            };
        }

        // ================================================================ triage

        /// <summary>Computes the triage signal for an accepted import, replacing any earlier computation. Never creates exceptions.</summary>
        public int ComputeTriage(Guid importId)
        {
            var a = LoadImport(importId, "ComputeAnalyticsTriage", tracking: false, work: true);
            var i = a.Import;
            if (i.Status != ImportStatus.Accepted) throw new ValidationFailedException("Triage runs on an accepted import.");
            if (!TriageEngine.Supported(i.Dataset)) throw new ValidationFailedException("Triage is not defined for this dataset.");
            var rows = Db.AnalyticsImportRows.AsNoTracking().Where(r => r.ImportId == i.Id && r.Accepted).OrderBy(r => r.RowNumber).ToList().Select(r => ToRow(i, r)).ToList();
            var flagged = TriageEngine.Score(i.Dataset, rows, out var skipped);
            return InTransaction(() =>
            {
                Db.Database.ExecuteSqlCommand("DELETE FROM ana.TriageSignals WHERE ImportId = @p0", i.Id);
                var table = new DataTable();
                foreach (var c in new[] { "OrganisationId", "EngagementId", "ImportId" }) table.Columns.Add(c, typeof(Guid));
                table.Columns.Add("Version", typeof(string)); table.Columns.Add("Sheet", typeof(string)); table.Columns.Add("RowNumber", typeof(int));
                table.Columns.Add("TransactionKey", typeof(string)); table.Columns.Add("GroupKey", typeof(string));
                foreach (var c in new[] { "Amount", "Median", "Mad", "Score" }) table.Columns.Add(c, typeof(decimal));
                table.Columns.Add("ComputedUtc", typeof(DateTime)); table.Columns.Add("ComputedByUserId", typeof(string));
                var now = DateTime.UtcNow;
                foreach (var f in flagged)
                    table.Rows.Add(i.OrganisationId, i.EngagementId, i.Id, TriageEngine.Version, f.Row.Sheet, f.Row.RowNumber, Short(f.Row.Key, AnalyticsImportRow.KeyMaxLength),
                        Short(f.Group, AnalyticsImportRow.KeyMaxLength), f.Amount, f.Median, f.Mad, f.Score, now, Access.CurrentUserId);
                BulkInsert("ana.TriageSignals", table);
                Audit(AuditActions.AnalyticsTriageComputed, i.OrganisationId, "AnalyticsImport", i.Id,
                    "Import=" + i.Number + "; Version=" + TriageEngine.Version + "; Threshold=" + TriageEngine.Threshold.ToString(CultureInfo.InvariantCulture) +
                    "; Rows=" + rows.Count + "; Signals=" + flagged.Count + "; GroupsSkipped=" + skipped);
                return flagged.Count;
            });
        }
    }
}
