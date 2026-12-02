using System;
using System.Collections.Generic;
using System.Linq;
using Regtech.Domain.Analytics;
using Xunit;

namespace Regtech.Tests.Validation
{
    /// <summary>Pure tests of the Phase 11 rules (LOAN-SANCTION-EVIDENCE, LOAN-SANCTION-AUTHORITY, KYC-FIELDS). Synthetic values only.</summary>
    public class LoanKycRulesTests
    {
        private static AnalyticsRow Row(DatasetType dataset, int row, params (string Key, string Value)[] values)
        {
            var dict = values.ToDictionary(v => v.Key, v => v.Value);
            return new AnalyticsRow(Guid.Empty, "synthetic.csv", null, row, dict, AnalyticsRow.KeyOf(DatasetCatalogue.Get(dataset), dict));
        }

        private static RuleInput Input(DatasetType dataset, IEnumerable<AnalyticsRow> rows, IDictionary<string, string> parameters = null, IReadOnlyList<string> files = null) =>
            new RuleInput
            {
                Rows = { [dataset] = rows.ToList() },
                MappedFields = { [dataset] = new HashSet<string>(DatasetCatalogue.Get(dataset).Fields.Select(f => f.Key)) },
                Parameters = parameters ?? new Dictionary<string, string>(),
                EvidenceFileNames = files ?? new List<string>()
            };

        private static AnalyticsRow Sanction(int row, string account, string amount, string authority) =>
            Row(DatasetType.LoanSanctions, row, ("account", account), ("sanctionedAmount", amount), ("sanctionedBy", authority));

        [Fact]
        public void Sanction_evidence_matches_the_loan_account_in_a_file_name_and_honours_the_minimum()
        {
            var rows = new[] { Sanction(3, "SYNLN-0001", "400000", "BM"), Sanction(4, "SYNLN0002", "90000", "BM"), Sanction(5, "SYNLN0003", "800000", "RM") };
            var files = new[] { "Sanction letter synln0001.pdf", "other.pdf" };
            var all = AnalyticsRules.Run("LOAN-SANCTION-EVIDENCE", Input(DatasetType.LoanSanctions, rows, files: files));
            Assert.Equal(RunStatus.Completed, all.Status);
            Assert.Equal(new[] { "SYNLN0002", "SYNLN0003" }, all.Exceptions.Select(e => e.Features["account"]).ToArray());
            Assert.Equal(5, all.Exceptions[1].Sources.Single().RowNumber);

            var min = AnalyticsRules.Run("LOAN-SANCTION-EVIDENCE", Input(DatasetType.LoanSanctions, rows,
                new Dictionary<string, string> { ["LOAN-SANCTION-EVIDENCE.minAmount"] = "100000" }, files));
            Assert.Equal("SYNLN0003", min.Exceptions.Single().Features["account"]);
            Assert.Equal(2, min.RowsEvaluated);
        }

        [Fact]
        public void Sanction_authority_needs_the_banks_matrix_and_flags_excess_and_unknown_authorities()
        {
            var rows = new[] { Sanction(3, "SYNLN0001", "500000", "bm"), Sanction(4, "SYNLN0002", "500000.01", "BM"), Sanction(5, "SYNLN0003", "100", "ZM") };
            var notRun = AnalyticsRules.Run("LOAN-SANCTION-AUTHORITY", Input(DatasetType.LoanSanctions, rows));
            Assert.Equal(RunStatus.NotRun, notRun.Status);
            Assert.Empty(notRun.Exceptions);

            var r = AnalyticsRules.Run("LOAN-SANCTION-AUTHORITY", Input(DatasetType.LoanSanctions, rows,
                new Dictionary<string, string> { ["LOAN-SANCTION-AUTHORITY.limits"] = "BM=500000; RM=2500000" }));
            Assert.Equal(RunStatus.Completed, r.Status);
            Assert.Equal(new[] { "SYNLN0002", "SYNLN0003" }, r.Exceptions.Select(e => e.Features["account"]).ToArray());
            Assert.Contains("delegated limit is 500,000.00 (excess 0.01)", r.Exceptions[0].Rationale);
            Assert.Contains("not in the delegation matrix", r.Exceptions[1].Title);
            Assert.Equal("BM=500000; RM=2500000", r.EffectiveParameters["limits"]);
        }

        [Theory]
        [InlineData("BM", "must be CODE=amount")]
        [InlineData("BM=0", "above zero")]
        [InlineData("BM=10; bm=20", "more than once")]
        [InlineData("B M=10", "not an authority code")]
        public void Malformed_delegation_matrices_are_refused(string raw, string message)
        {
            var p = AnalyticsRules.Get("LOAN-SANCTION-AUTHORITY").Parameters.Single(x => x.Key == "limits");
            Assert.Null(p.Normalise(raw, out var error));
            Assert.Contains(message, error);
        }

        [Fact]
        public void Kyc_fields_checks_presence_of_the_policy_fields_only_and_blocks_on_unmapped_fields()
        {
            var rows = new[]
            {
                Row(DatasetType.CustomerKyc, 3, ("customerId", "SYNC0001"), ("name", "Test One"), ("address", "1 Example Road"), ("idDocumentRef", "SYN-ID-0001")),
                Row(DatasetType.CustomerKyc, 4, ("customerId", "SYNC0002"), ("name", "Test Two"), ("address", " "), ("idDocumentRef", "SYN-ID-0002")),
                Row(DatasetType.CustomerKyc, 5, ("customerId", "SYNC0003"), ("name", "Test Three"), ("address", "3 Example Road"), ("idDocumentRef", null)),
            };
            Assert.Equal(RunStatus.NotRun, AnalyticsRules.Run("KYC-FIELDS", Input(DatasetType.CustomerKyc, rows)).Status);
            var parameters = new Dictionary<string, string> { ["KYC-FIELDS.requiredFields"] = "idDocumentRef, ADDRESS,name" };
            var r = AnalyticsRules.Run("KYC-FIELDS", Input(DatasetType.CustomerKyc, rows, parameters));
            Assert.Equal("idDocumentRef, ADDRESS,name", r.EffectiveParameters["requiredFields"]);
            Assert.Equal(new[] { "address", "idDocumentRef" }, r.Exceptions.Select(e => e.Features["missing"]).ToArray());
            Assert.Equal(new[] { 4, 5 }, r.Exceptions.Select(e => e.Sources.Single().RowNumber).ToArray());

            var unmapped = Input(DatasetType.CustomerKyc, rows, parameters);
            unmapped.MappedFields[DatasetType.CustomerKyc].Remove("address");
            var blocked = AnalyticsRules.Run("KYC-FIELDS", unmapped);
            Assert.Equal(RunStatus.BlockedMissingData, blocked.Status);
            Assert.Contains("address", blocked.Message);
            Assert.Empty(blocked.Exceptions);
        }

        [Fact]
        public void Matrix_and_field_list_normalise_to_canonical_text()
        {
            var m = AnalyticsRules.Get("LOAN-SANCTION-AUTHORITY").Parameters.Single(x => x.Key == "limits");
            Assert.Equal("BM=500000; RM=2500000", m.Normalise(" rm = 25,00,000 ; bm=5,00,000.00 ", out var e1));
            Assert.Null(e1);
            var f = AnalyticsRules.Get("KYC-FIELDS").Parameters.Single(x => x.Key == "requiredFields");
            Assert.Equal("name,address,idDocumentRef", f.Normalise("idDocumentRef, ADDRESS,name,name", out var e2));
            Assert.Null(e2);
        }

        [Fact]
        public void Kyc_field_list_refuses_unknown_fields()
        {
            var p = AnalyticsRules.Get("KYC-FIELDS").Parameters.Single(x => x.Key == "requiredFields");
            Assert.Null(p.Normalise("name, aadhaar", out var error));
            Assert.Contains("'aadhaar' is not a field", error);
        }

        [Fact]
        public void The_new_rules_are_deterministic_and_reproduce_their_hash()
        {
            var rows = new[] { Sanction(3, "SYNLN0001", "700000", "BM") };
            var parameters = new Dictionary<string, string> { ["LOAN-SANCTION-AUTHORITY.limits"] = "BM=500000" };
            var a = AnalyticsRules.Run("LOAN-SANCTION-AUTHORITY", Input(DatasetType.LoanSanctions, rows, parameters));
            var b = AnalyticsRules.Run("LOAN-SANCTION-AUTHORITY", Input(DatasetType.LoanSanctions, rows, parameters));
            Assert.Equal(a.ResultSha256, b.ResultSha256);
            Assert.Equal(a.ParametersSha256, b.ParametersSha256);
        }
    }
}
