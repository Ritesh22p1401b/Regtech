using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using Regtech.Application.Analytics;
using Regtech.Application.Common;
using Regtech.Domain.Analytics;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Infrastructure.Evidence;
using Regtech.Infrastructure.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Analytics
{
    /// <summary>Import controls, acceptance, runs, dispositions, sampling, triage and permissions. Synthetic data only.</summary>
    public class AnalyticsWorkflowTests
    {
        private static readonly Lazy<Tenant> SharedTenant = new Lazy<Tenant>(() => TestWorld.CreateTenant());

        private static AnalyticsWorld World() => AnalyticsWorld.Create(SharedTenant.Value);

        private static ImportDetail Get(Guid id, string user)
        {
            using (var app = TestWorld.As(user)) return app.Analytics.GetImport(id);
        }

        // ------------------------------------------------------------ import controls

        [Fact]
        public void Validation_keeps_rejected_rows_with_reasons_and_totals_only_accepted_rows()
        {
            var w = World();
            var id = w.ImportFixture("account_txn_rejects.csv", DatasetType.AccountTransactions, accept: false);
            var d = Get(id, w.T.Auditor);
            Assert.Equal(ImportStatus.Validated, d.Status);
            Assert.Equal(6, d.RowsRead);
            Assert.Equal(2, d.RowsAccepted);
            Assert.Equal(4, d.RowsRejected);
            Assert.Equal(new[] { 3, 4, 5, 6 }, d.Rejected.Select(r => r.RowNumber));
            Assert.Contains("not a date/time in the declared format", d.Rejected[0].Reasons);
            Assert.Contains("Amount is missing", d.Rejected[1].Reasons);
            Assert.Contains("Currency USD differs from the declared INR", d.Rejected[2].Reasons);
            Assert.Contains("'12abc' is not an amount", d.Rejected[3].Reasons);
            Assert.Equal("-1150", d.Totals.Single(t => t.Key == "amount").Value);   // 100.00 + (1,250.00)
            Assert.Equal(64, d.RowsSha256.Length);
        }

        [Fact]
        public void Completeness_is_never_assumed_accepting_needs_matching_control_totals_or_a_note()
        {
            var w = World();
            var id = w.ImportFixture("account_txn_a.csv", DatasetType.AccountTransactions, accept: false);
            using (var app = TestWorld.As(w.T.Auditor))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => app.Analytics.AcceptImport(id, app.Analytics.GetImport(id).RowVersion));
                Assert.Contains("control totals", ex.Message);

                app.Analytics.SetControlTotals(id, new ControlTotalsInput { ExpectedRowCount = 6, ExpectedTotalField = "amount", ExpectedTotal = 172200m }, app.Analytics.GetImport(id).RowVersion);
                var d = app.Analytics.GetImport(id);
                Assert.Equal(ControlTotalStatus.Differs, d.ControlStatus);
                Assert.Contains("accepted rows 5 against expected 6", d.ControlDetail);
                Assert.Throws<ValidationFailedException>(() => app.Analytics.AcceptImport(id, d.RowVersion));

                // 15,000 − 4,000 + 2,50,000 − 90,000 + 1,200 = 1,72,200
                app.Analytics.SetControlTotals(id, new ControlTotalsInput { ExpectedRowCount = 5, ExpectedTotalField = "amount", ExpectedTotal = 172200m }, d.RowVersion);
                Assert.Equal(ControlTotalStatus.Matched, app.Analytics.GetImport(id).ControlStatus);
                app.Analytics.AcceptImport(id, app.Analytics.GetImport(id).RowVersion);
                Assert.Equal(ImportStatus.Accepted, app.Analytics.GetImport(id).Status);

                // Locked once accepted.
                Assert.Throws<ValidationFailedException>(() => app.Analytics.ValidateImport(id, app.Analytics.GetImport(id).RowVersion));
                Assert.Throws<ValidationFailedException>(() => app.Analytics.SetControlTotals(id, new ControlTotalsInput { CompletenessNote = "x" }, app.Analytics.GetImport(id).RowVersion));
            }
        }

        [Fact]
        public void The_same_file_cannot_be_accepted_twice_for_a_dataset_test_005_file_level()
        {
            var w = World();
            var file = w.UploadFixture("account_txn_a.csv");
            w.Import(file, DatasetType.AccountTransactions);
            using (var app = TestWorld.As(w.T.Auditor))
            {
                var ex = Assert.Throws<ValidationFailedException>(() => app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = file, Dataset = DatasetType.AccountTransactions, Currency = "INR" }));
                Assert.Contains("same SHA-256", ex.Message);
                // A different dataset is a different question and is allowed.
                app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = file, Dataset = DatasetType.BankStatement, Currency = "INR" });
            }
        }

        [Fact]
        public void Required_fields_must_be_mapped_and_only_csv_or_xlsx_evidence_can_be_imported()
        {
            var w = World();
            var pdf = w.Upload("statement.pdf", Regtech.Tests.Evidence.SampleFiles.Pdf("SYNTHETIC statement"));
            var csv = w.Upload("odd_headers.csv", AnalyticsWorld.Csv("Ref,When,Value\nX1,2026-07-01,10\n"));
            using (var app = TestWorld.As(w.T.Auditor))
            {
                Assert.Contains("Only CSV and XLSX", Assert.Throws<ValidationFailedException>(() =>
                    app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = pdf, Dataset = DatasetType.BankStatement, Currency = "INR" })).Message);
                Assert.Contains("three-letter ISO code", Assert.Throws<ValidationFailedException>(() =>
                    app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = csv, Dataset = DatasetType.BankStatement, Currency = "Rupees" })).Message);
                var id = app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = csv, Dataset = DatasetType.BankStatement, Currency = "INR" });
                Assert.Contains("Map every required field", Assert.Throws<ValidationFailedException>(() => app.Analytics.ValidateImport(id, app.Analytics.GetImport(id).RowVersion)).Message);
                Assert.Contains("more than one field", Assert.Throws<ValidationFailedException>(() =>
                    AnalyticsWorld.Configure(app, id, null, 1, ImportDateFormat.YearMonthDay, CsvDelimiter.Comma, new Dictionary<string, int> { ["transactionId"] = 0, ["reference"] = 0 })).Message);
                AnalyticsWorld.Configure(app, id, null, 1, ImportDateFormat.YearMonthDay, CsvDelimiter.Comma, new Dictionary<string, int> { ["transactionId"] = 0, ["valueDate"] = 1, ["amount"] = 2 });
                app.Analytics.ValidateImport(id, app.Analytics.GetImport(id).RowVersion);
                Assert.Equal(1, app.Analytics.GetImport(id).RowsAccepted);
            }
        }

        [Fact]
        public void Changing_the_sheet_or_header_row_suggests_a_fresh_mapping_for_the_new_columns()
        {
            var w = World();
            var file = w.UploadFixture("sales_invoices_planted.xlsx");
            using (var app = TestWorld.As(w.T.Auditor))
            {
                var id = app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = file, Dataset = DatasetType.SalesInvoices, Currency = "INR" });
                Assert.Equal("Cover", app.Analytics.GetImport(id).Sheet);
                // The posted mapping was chosen against the Cover sheet's columns; it is replaced, not applied to Register.
                AnalyticsWorld.Configure(app, id, "Register", 3, ImportDateFormat.YearMonthDay, CsvDelimiter.Comma, new Dictionary<string, int> { ["invoiceRef"] = 4 });
                var d = app.Analytics.GetImport(id);
                Assert.Equal(new[] { "invoiceRef", "invoiceDate", "customer", "amount", "currency" }, d.Headers);
                Assert.Equal(0, d.Mapping.Single(m => m.Key == "invoiceRef").Column);
                Assert.Equal(3, d.Mapping.Single(m => m.Key == "amount").Column);
                // Same columns: the person's choice stands.
                AnalyticsWorld.Configure(app, id, "Register", 3, ImportDateFormat.YearMonthDay, CsvDelimiter.Comma, new Dictionary<string, int> { ["invoiceRef"] = 0, ["invoiceDate"] = 1, ["amount"] = 3 });
                Assert.Null(app.Analytics.GetImport(id).Mapping.Single(m => m.Key == "customer").Column);
            }
        }

        [Fact]
        public void A_tampered_original_fails_its_integrity_check_and_is_logged()
        {
            var w = World();
            var file = w.UploadFixture("bank_clean.csv");
            string key;
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString)) key = db.EvidenceFiles.AsNoTracking().Single(f => f.Id == file).StorageKey;
            var path = new LocalFileEvidenceStore(TestWorld.EvidenceStorePath).GetLocalPath(key);
            var original = File.ReadAllBytes(path);
            File.SetAttributes(path, FileAttributes.Normal);   // the store keeps originals read-only
            File.WriteAllBytes(path, AnalyticsWorld.Csv("transactionId,valueDate,amount\nB1,2026-07-01,1\n"));
            try
            {
                var before = TestWorld.CountEvents(AuditActions.EvidenceIntegrityFailure);
                using (var app = TestWorld.As(w.T.Auditor))
                {
                    var ex = Assert.Throws<ValidationFailedException>(() => app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = file, Dataset = DatasetType.BankStatement, Currency = "INR" }));
                    Assert.Contains("integrity check", ex.Message);
                }
                Assert.True(TestWorld.CountEvents(AuditActions.EvidenceIntegrityFailure) > before);
            }
            finally { File.WriteAllBytes(path, original); File.SetAttributes(path, FileAttributes.ReadOnly); }
        }

        // ------------------------------------------------------------ runs

        [Fact]
        public void A_withdrawn_import_marks_its_runs_and_drops_out_of_new_runs()
        {
            var w = World();
            var import = w.ImportFixture("journal_planted.csv", DatasetType.JournalLines);
            var run = w.Run("JE-BALANCE");
            using (var app = TestWorld.As(w.T.Auditor))
            {
                Assert.Contains("reason", Assert.Throws<ValidationFailedException>(() => app.Analytics.WithdrawImport(import, " ", app.Analytics.GetImport(import).RowVersion)).Message);
                app.Analytics.WithdrawImport(import, "Synthetic: the extract covered the wrong period.", app.Analytics.GetImport(import).RowVersion);
            }
            var detail = w.GetRun(run);
            Assert.True(detail.BasedOnWithdrawnImport);
            Assert.Equal(ImportStatus.Withdrawn, detail.Inputs.Single().Status);
            Assert.True(detail.Reproduced, detail.ReproductionDetail);   // the record stays reproducible
            Assert.Equal(RunStatus.BlockedMissingData, w.GetRun(w.Run("JE-BALANCE")).Status);
        }

        [Fact]
        public void Rules_without_recorded_policy_are_not_run_and_runs_are_audited_with_hashes()
        {
            var w = World();
            w.ImportFixture("journal_planted.csv", DatasetType.JournalLines);
            var before = TestWorld.CountEvents(AuditActions.AnalyticsRuleRun, w.T.Auditor);
            var hours = w.GetRun(w.Run("JE-HOURS"));
            Assert.Equal(RunStatus.NotRun, hours.Status);
            Assert.Empty(hours.Exceptions);
            Assert.Contains("from the bank's policy", hours.Message);
            var sod = w.GetRun(w.Run("JE-SOD"));
            Assert.Equal(RunStatus.NotRun, sod.Status);
            Assert.Equal(RunStatus.BlockedMissingData, w.GetRun(w.Run("THREE-WAY")).Status);
            Assert.Equal(before + 3, TestWorld.CountEvents(AuditActions.AnalyticsRuleRun, w.T.Auditor));

            w.Parameters("JE-SOD", new Dictionary<string, string> { ["prohibitSelfApproval"] = "no" });
            var permitted = w.GetRun(w.Run("JE-SOD"));
            Assert.Equal(RunStatus.Completed, permitted.Status);
            Assert.Empty(permitted.Exceptions);
            Assert.Contains("permits self-approval", permitted.Message);
            Assert.Equal("Synthetic test policy SYN-POL-1 (test values)", permitted.ParameterSource);
        }

        [Fact]
        public void A_run_whose_stored_rows_change_no_longer_reproduces()
        {
            var w = World();
            var import = w.ImportFixture("sales_invoices_planted.csv", DatasetType.SalesInvoices);
            var run = w.Run("INV-SEQUENCE");
            Assert.True(w.GetRun(run).Reproduced);
            Regtech.Tests.Workpapers.WorkWorld.Sql("UPDATE ana.ImportRows SET [Values] = REPLACE([Values], N'SI-0005', N'SI-0004') WHERE ImportId = @id",
                new System.Data.SqlClient.SqlParameter("@id", import));
            var detail = w.GetRun(run);
            Assert.False(detail.Reproduced);
            Assert.Contains("no longer match the hash", detail.ReproductionDetail);
        }

        // ------------------------------------------------------------ permissions and four-eyes

        [Fact]
        public void Parameters_are_recorded_only_by_the_lead_or_a_partner_with_a_source()
        {
            var w = World();
            var values = new Dictionary<string, string> { ["start"] = "09:30", ["end"] = "18:00", ["days"] = "Mon,Tue,Wed,Thu,Fri" };
            using (var app = TestWorld.As(w.T.Auditor))
                Assert.Throws<AccessDeniedException>(() => app.Analytics.SaveParameters(w.Engagement, "JE-HOURS", values, "SYN"));
            using (var app = TestWorld.As(w.T.ReviewerManager))
                Assert.Throws<AccessDeniedException>(() => app.Analytics.SaveParameters(w.Engagement, "JE-HOURS", values, "SYN"));
            using (var app = TestWorld.As(w.T.Manager))
            {
                Assert.Contains("Source", Assert.Throws<ValidationFailedException>(() => app.Analytics.SaveParameters(w.Engagement, "JE-HOURS", values, " ")).Message);
                Assert.Contains("not a weekday", Assert.Throws<ValidationFailedException>(() =>
                    app.Analytics.SaveParameters(w.Engagement, "JE-HOURS", new Dictionary<string, string>(values) { ["days"] = "Mon,Funday" }, "SYN")).Message);
                app.Analytics.SaveParameters(w.Engagement, "JE-HOURS", values, "Synthetic policy SYN-HRS");
                var rule = app.Analytics.GetOverview(w.Engagement).Rules.Single(r => r.Code == "JE-HOURS");
                Assert.Equal("Mon,Tue,Wed,Thu,Fri", rule.Parameters.Single(p => p.Key == "days").Recorded);
                Assert.Equal("Synthetic policy SYN-HRS", rule.ParameterSource);
            }
            using (var app = TestWorld.As(w.T.Partner))
                app.Analytics.SaveParameters(w.Engagement, "JE-HOURS", values, "Synthetic policy SYN-HRS v2");
        }

        [Fact]
        public void Exceptions_are_disposed_by_a_reviewer_lead_or_partner_who_did_not_run_the_rule()
        {
            var w = World();
            w.ImportFixture("purchase_invoices_planted.csv", DatasetType.PurchaseInvoices);
            var run = w.Run("INV-DUPLICATE");
            var exceptions = w.GetRun(run).Exceptions;
            Assert.Equal(2, exceptions.Count);
            var first = exceptions[0];

            using (var app = TestWorld.As(w.T.Auditor))
            {
                Assert.False(app.Analytics.GetRun(run).CanDispose);
                Assert.Throws<AccessDeniedException>(() => app.Analytics.DisposeException(first.Id, AnalyticsDisposition.FalsePositive, "mine", null, first.RowVersion));
            }
            using (var app = TestWorld.As(w.ReadOnly))
                Assert.Throws<AccessDeniedException>(() => app.Analytics.DisposeException(first.Id, AnalyticsDisposition.Confirmed, null, null, first.RowVersion));
            using (var app = TestWorld.As(w.T.ReviewerManager))
            {
                Assert.True(app.Analytics.GetRun(run).CanDispose);
                Assert.Contains("explanation", Assert.Throws<ValidationFailedException>(() => app.Analytics.DisposeException(first.Id, AnalyticsDisposition.Explained, " ", null, first.RowVersion)).Message);
                Assert.Contains("reference", Assert.Throws<ValidationFailedException>(() => app.Analytics.DisposeException(first.Id, AnalyticsDisposition.Referred, "x", null, first.RowVersion)).Message);
                Assert.Throws<ValidationFailedException>(() => app.Analytics.DisposeException(first.Id, AnalyticsDisposition.Open, null, null, first.RowVersion));
                app.Analytics.DisposeException(first.Id, AnalyticsDisposition.Explained, "Synthetic: the vendor re-sent the same invoice; one copy was never paid.", null, first.RowVersion);
            }
            using (var app = TestWorld.As(w.T.Manager))
            {
                var second = app.Analytics.GetRun(run).Exceptions[1];
                app.Analytics.DisposeException(second.Id, AnalyticsDisposition.Referred, null, "SYN-REF-7", second.RowVersion);
                Assert.Throws<ConcurrencyConflictException>(() => app.Analytics.DisposeException(first.Id, AnalyticsDisposition.Confirmed, null, null, first.RowVersion));
            }
            var after = w.GetRun(run);
            Assert.Equal(new[] { AnalyticsDisposition.Explained, AnalyticsDisposition.Referred }, after.Exceptions.Select(e => e.Disposition));
            Assert.NotNull(after.Exceptions[0].DispositionBy);

            // Four-eyes holds even for someone who may otherwise dispose: the lead cannot clear a run the lead started.
            var ownRun = w.Run("INV-DUPLICATE", w.T.Manager);
            using (var app = TestWorld.As(w.T.Manager))
            {
                var own = app.Analytics.GetRun(ownRun);
                Assert.False(own.CanDispose);
                Assert.True(own.IsRunner);
                Assert.Throws<AccessDeniedException>(() => app.Analytics.DisposeException(own.Exceptions[0].Id, AnalyticsDisposition.Confirmed, null, null, own.Exceptions[0].RowVersion));
            }
            using (var app = TestWorld.As(w.T.Partner))
            {
                var own = app.Analytics.GetRun(ownRun);
                app.Analytics.DisposeException(own.Exceptions[0].Id, AnalyticsDisposition.Confirmed, null, null, own.Exceptions[0].RowVersion);
            }
        }

        [Fact]
        public void Read_only_members_view_but_cannot_change_and_client_contributors_see_nothing()
        {
            var w = World();
            var file = w.UploadFixture("bank_clean.csv");
            var import = w.Import(file, DatasetType.BankStatement);
            var run = w.Run("TXN-DUPLICATE");
            using (var app = TestWorld.As(w.ReadOnly))
            {
                var overview = app.Analytics.GetOverview(w.Engagement);
                Assert.False(overview.CanImport);
                Assert.False(app.Analytics.GetImport(import).CanEdit);
                app.Analytics.GetRun(run);
                Assert.Throws<AccessDeniedException>(() => app.Analytics.CreateImport(w.Engagement, new ImportCreateInput { EvidenceFileId = file, Dataset = DatasetType.CashBook, Currency = "INR" }));
                Assert.Throws<AccessDeniedException>(() => app.Analytics.RunRule(w.Engagement, "TXN-DUPLICATE"));
                Assert.Throws<AccessDeniedException>(() => app.Analytics.WithdrawImport(import, "x", null));
                Assert.Throws<AccessDeniedException>(() => app.Analytics.DrawSample(import, new SampleInput { Method = PopulationSamplingMethod.Random, RandomSize = 1, Seed = 1, Rationale = "x" }));
                Assert.Throws<AccessDeniedException>(() => app.Analytics.ComputeTriage(import));
            }
            using (var app = TestWorld.As(w.T.Client))
            {
                Assert.Throws<AccessDeniedException>(() => app.Analytics.GetOverview(w.Engagement));
                Assert.Throws<AccessDeniedException>(() => app.Analytics.GetImport(import));
                Assert.Throws<AccessDeniedException>(() => app.Analytics.GetRun(run));
            }
            using (var app = TestWorld.As(w.T.OutsideAuditor))
                Assert.Throws<AccessDeniedException>(() => app.Analytics.GetImport(import));
        }

        [Fact]
        public void Closed_engagements_are_read_only_for_analytics()
        {
            var w = World();
            var import = w.ImportFixture("bank_clean.csv", DatasetType.BankStatement);
            Regtech.Tests.Workpapers.WorkWorld.Sql("UPDATE audit.Engagements SET Status = @s WHERE Id = @id",
                new System.Data.SqlClient.SqlParameter("@s", (int)EngagementStatus.Closed), new System.Data.SqlClient.SqlParameter("@id", w.Engagement));
            using (var app = TestWorld.As(w.T.Manager))
            {
                app.Analytics.GetImport(import);
                Assert.Throws<AccessDeniedException>(() => app.Analytics.RunRule(w.Engagement, "TXN-DUPLICATE"));
                Assert.Throws<AccessDeniedException>(() => app.Analytics.SaveParameters(w.Engagement, "TXN-DUPLICATE", new Dictionary<string, string>(), "SYN"));
            }
        }

        // ------------------------------------------------------------ sampling and triage

        [Fact]
        public void Samples_are_recorded_reproducible_and_drawn_only_from_accepted_imports()
        {
            var w = World();
            var draft = w.ImportFixture("account_txn_b_clean.csv", DatasetType.AccountTransactions, accept: false);
            var import = w.ImportFixture("account_txn_a.csv", DatasetType.AccountTransactions);
            using (var app = TestWorld.As(w.T.Auditor))
            {
                Assert.Contains("accepted import", Assert.Throws<ValidationFailedException>(() =>
                    app.Analytics.DrawSample(draft, new SampleInput { Method = PopulationSamplingMethod.Random, RandomSize = 1, Seed = 1, Rationale = "x" })).Message);
                Assert.Contains("rationale", Assert.Throws<ValidationFailedException>(() =>
                    app.Analytics.DrawSample(import, new SampleInput { Method = PopulationSamplingMethod.Random, RandomSize = 1, Seed = 1 })).Message);
                var input = new SampleInput { Method = PopulationSamplingMethod.RiskBased, DeMinimis = 1500, KeyItemThreshold = 100000, RandomSize = 2, Seed = 2026, Rationale = "Synthetic: all large items plus a random selection." };
                var first = app.Analytics.GetSample(app.Analytics.DrawSample(import, input));
                var second = app.Analytics.GetSample(app.Analytics.DrawSample(import, input));
                Assert.Equal(1, first.ExcludedCount);          // T005, 1,200.00
                Assert.Equal(4, first.PopulationSize);
                Assert.Equal(new[] { 4 }, first.Rows.Where(r => r.Stratum == SampleStratum.Key).Select(r => r.RowNumber));   // T003, 2,50,000.00
                Assert.Equal(3, first.SelectedCount);
                Assert.True(first.Reproduced);
                Assert.Equal(first.PopulationSha256, second.PopulationSha256);
                Assert.Equal(first.Rows.Select(r => r.RowNumber), second.Rows.Select(r => r.RowNumber));
                Assert.Equal(PopulationSampler.Version, first.SamplerVersion);
                Assert.Equal(2, app.Analytics.GetOverview(w.Engagement).Samples.Count);
            }
        }

        [Fact]
        public void Triage_signals_are_listed_apart_and_never_become_exceptions()
        {
            var w = World();
            var csv = "transactionId,account,postedAt,amount\n" + string.Join("\n", new[] { "100", "110", "95", "105", "100", "5000" }.Select((a, i) => "Q" + i + ",SB-9,2026-07-01 10:00," + a)) + "\n";
            var import = w.Import(w.Upload("triage.csv", AnalyticsWorld.Csv(csv)), DatasetType.AccountTransactions);
            int signals;
            using (var app = TestWorld.As(w.T.Auditor)) signals = app.Analytics.ComputeTriage(import);
            Assert.Equal(1, signals);
            var d = Get(import, w.T.Auditor);
            Assert.Equal(7, d.Triage.Single().RowNumber);
            Assert.Equal(TriageEngine.Version, d.Triage.Single().Version);
            using (var db = new ReguAuditDbContext(TestWorld.ConnectionString))
                Assert.Equal(0, db.AnalyticsExceptions.Count(x => x.EngagementId == w.Engagement));
            using (var app = TestWorld.As(w.T.Auditor)) Assert.Equal(1, app.Analytics.ComputeTriage(import));   // recomputing replaces, never duplicates
            Assert.Single(Get(import, w.T.Auditor).Triage);
        }
    }
}
