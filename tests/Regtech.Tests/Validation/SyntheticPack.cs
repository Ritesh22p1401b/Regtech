using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Regtech.Tests.Validation
{
    /// <summary>
    /// Generates the Phase 11 synthetic test pack: a fictional bank ("Synthetic Test Bank Ltd (FICTIONAL)"), its branches,
    /// customers, loans, transactions, cash records, KYC fields and a fictional company ledger, plus a fictional regulatory
    /// direction in two versions. Every value is invented; identifiers are shaped so they cannot be mistaken for a PAN,
    /// Aadhaar number, IFSC or real account number. Every file carries <see cref="Watermark"/>.
    ///
    /// The planted exceptions and clean controls are listed by hand in <c>Pack/manifest.json</c>, which is written from the
    /// plant list below and never from rule output. Deterministic: the same code always gives the same bytes. To change the
    /// pack, change this class and the manifest together, then set REGUAUDIT_WRITE_PACK=1 and run SyntheticPackTests once.
    /// </summary>
    internal static class SyntheticPack
    {
        public const string Watermark = "SYNTHETIC TEST DATA — NOT FOR OFFICIAL USE";
        public const string Bank = "Synthetic Test Bank Ltd (FICTIONAL)";
        public static readonly DateTime AsOf = new DateTime(2026, 9, 30);

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string M(decimal v) => v.ToString("0.00", Inv);
        private static string D(DateTime d) => d.ToString("yyyy-MM-dd", Inv);

        public static string PackDirectory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Validation", "Pack");

        /// <summary>The source folder of the pack (for regeneration only).</summary>
        public static string SourceDirectory
        {
            get
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Regtech.Tests.csproj"))) dir = dir.Parent;
                if (dir == null) throw new InvalidOperationException("Regtech.Tests.csproj not found above the test output folder.");
                return Path.Combine(dir.FullName, "Validation", "Pack");
            }
        }

        // ============================================================== the plant list (mirrored by hand in manifest.json)
        //
        // P1  loan_sanctions.csv rows 6 and 12 (SYNLN0004, SYNLN0010): no sanction letter in the pack.
        // P2  loan_sanctions.csv row 8 (SYNLN0006): 1,500,000.00 sanctioned by BM, whose test limit is 1,000,000.00.
        // P3  loan_accounts.csv row 7 (SYNLN0005): September EMI unpaid, reported DPD 0, computed 25.
        // P4  account_transactions_2.csv row 18 repeats TXN000014 (account_transactions_1.csv row 16).
        // P5  cash_book.csv row 9 (CB0007): entry with no bank statement line.
        // P6  customer_kyc.csv rows 9 (SYNC0007, identity reference) and 17 (SYNC0015, address): required field empty.
        // P7  branch_cash_verification.csv row 5 (SYN-BR03): book 1,250,000.00, counted 1,248,500.00.
        // P8  purchase_invoices.csv rows 4 and 10: vendor SYNV003 invoice INV/2026/0042 entered twice (inv-2026-0042).
        // P9  journal_lines.csv rows 11-12 (JV0005): debits 25,000.00, credits 24,500.00.
        // P10 synthetic_direction_v1.txt paragraph 2: in force 2024-04-01..2025-12-31, superseded by v2 before the period.
        //
        // Clean controls: SYNLN0003 and SYNLN0011 exactly at the BM and RM limits; SYNLN0009 unpaid September EMI correctly
        // reported as 25 DPD; SYNLN0012's letter named "Sanction Letter synln-0012.pdf"; SYNC0011 without a KYC date (not a
        // required field); TXN000030 equal in every value except the id to TXN000029; bank line BS0004 two days after its cash
        // book entry; journal JV0007 with three balanced lines; invoice INV/2026/0050 from two different vendors; SYN-BR02
        // counted 0.50 short, within the 1.00 tolerance; and an out-of-scope (UCB-only) direction.

        public sealed class Loan
        {
            public int N; public decimal Amount; public string Authority; public decimal Emi; public int Payments; public int ReportedDpd; public bool Letter = true;
            public string Account => "SYNLN" + N.ToString("0000", Inv);
            public string Customer => "SYNC" + N.ToString("0000", Inv);
            public string Branch => "SYN-BR0" + (1 + (N - 1) % 4).ToString(Inv);
            public DateTime SanctionedOn => new DateTime(2026, 6, 1).AddDays(N);
            public string LetterName => N == 12 ? "Sanction Letter synln-0012.pdf" : "sanction-letter-" + Account + ".pdf";
        }

        public static readonly IReadOnlyList<Loan> Loans = new[]
        {
            L(1, 400000m, "BM"), L(2, 750000m, "BM"), L(3, 1000000m, "BM"), L(4, 2500000m, "RM", letter: false),
            L(5, 600000m, "BM", payments: 2, dpd: 0), L(6, 1500000m, "BM"), L(7, 4800000m, "RM"), L(8, 300000m, "BM"),
            L(9, 900000m, "BM", payments: 2, dpd: 25), L(10, 12000000m, "ZM", letter: false), L(11, 5000000m, "RM"), L(12, 350000m, "BM"),
        };

        private static Loan L(int n, decimal amount, string authority, bool letter = true, int payments = 3, int dpd = 0) =>
            new Loan { N = n, Amount = amount, Authority = authority, Emi = Math.Round(amount * 0.025m, 2), Payments = payments, ReportedDpd = dpd, Letter = letter };

        // ============================================================== files

        public static IReadOnlyDictionary<string, byte[]> Files()
        {
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["customer_kyc.csv"] = Csv(CustomerKyc()),
                ["loan_sanctions.csv"] = Csv(Sanctions()),
                ["loan_accounts.csv"] = Csv(LoanAccounts()),
                ["loan_repayments.csv"] = Csv(Repayments()),
                ["account_transactions_1.csv"] = Csv(Transactions(1)),
                ["account_transactions_2.csv"] = Csv(Transactions(2)),
                ["bank_statement.csv"] = Csv(BankStatement()),
                ["cash_book.csv"] = Csv(CashBook()),
                ["journal_lines.csv"] = Csv(Journals()),
                ["purchase_invoices.csv"] = Csv(Invoices()),
                ["branch_cash_verification.csv"] = Csv(CashVerification()),
                ["synthetic_direction_v1.txt"] = Text(DirectionV1),
                ["synthetic_direction_v2.txt"] = Text(DirectionV2),
                ["synthetic_direction_ucb.txt"] = Text(DirectionUcb),
            };
            foreach (var loan in Loans.Where(l => l.Letter)) files[loan.LetterName] = Pdf(LetterLines(loan));
            return files;
        }

        private static byte[] Csv(IEnumerable<string> lines) =>
            new UTF8Encoding(false).GetBytes(Watermark + "\n" + string.Join("\n", lines) + "\n");

        private static byte[] Text(string body) => new UTF8Encoding(false).GetBytes(Watermark + "\n" + body);

        private static IEnumerable<string> CustomerKyc()
        {
            yield return "customer_id,name,date_of_birth,address,id_document_type,id_document_ref,risk_category,kyc_updated_on,branch";
            for (var n = 1; n <= 20; n++)
            {
                var id = "SYNC" + n.ToString("0000", Inv);
                var address = n == 15 ? "" : n + " Test Lane Synthetic Town (FICTIONAL)";
                var idRef = n == 7 ? "" : "SYN-ID-" + n.ToString("0000", Inv);
                var kycDate = n == 11 ? "" : D(new DateTime(2025, 1, 15).AddDays(n * 7));
                yield return string.Join(",", id, "Synthetic Customer " + n.ToString("00", Inv), D(new DateTime(1980, 1, 1).AddMonths(n * 5)), address,
                    "SYN-DOC", idRef, n % 3 == 0 ? "Medium" : "Low", kycDate, "SYN-BR0" + (1 + (n - 1) % 4).ToString(Inv));
            }
        }

        private static IEnumerable<string> Sanctions()
        {
            yield return "account,customer_id,sanctioned_amount,sanctioned_on,sanctioned_by,branch";
            foreach (var l in Loans) yield return string.Join(",", l.Account, l.Customer, M(l.Amount), D(l.SanctionedOn), l.Authority, l.Branch);
        }

        private static IEnumerable<string> LoanAccounts()
        {
            yield return "account,emi_amount,first_emi_date,tenure_months,reported_dpd,asset_class";
            foreach (var l in Loans) yield return string.Join(",", l.Account, M(l.Emi), "2026-07-05", "60", l.ReportedDpd.ToString(Inv), "Standard");
        }

        private static IEnumerable<string> Repayments()
        {
            yield return "account,payment_date,amount,reference";
            var receipt = 0;
            foreach (var l in Loans)
                for (var k = 0; k < l.Payments; k++)
                    yield return string.Join(",", l.Account, D(new DateTime(2026, 7, 5).AddMonths(k)), M(l.Emi), "RCPT-SYN-" + (++receipt).ToString("0000", Inv));
        }

        private static string Txn(int n, string account, DateTime at, decimal amount, string channel) =>
            string.Join(",", "TXN" + n.ToString("000000", Inv), account, at.ToString("yyyy-MM-dd HH:mm", Inv), M(amount), channel, "Synthetic transaction " + n);

        private static string TxnFor(int n)
        {
            if (n == 30) return Txn(30, "SYNSB0009", new DateTime(2026, 8, 20, 11, 30, 0), 7350m, "NEFT");   // equal to TXN000029 except the id
            return Txn(n, "SYNSB" + (1 + n % 9).ToString("0000", Inv), new DateTime(2026, 7, 1, 10, 0, 0).AddDays(n * 2).AddMinutes(n * 7),
                n == 29 ? 7350m : 1000m + n * 137.5m, n % 3 == 0 ? "CASH" : "NEFT");
        }

        private static IEnumerable<string> Transactions(int part)
        {
            yield return "transaction_id,account,posted_at,amount,channel,description";
            if (part == 1) { for (var n = 1; n <= 20; n++) yield return TxnFor(n); yield break; }
            for (var n = 21; n <= 35; n++) yield return n == 29 ? Txn(29, "SYNSB0009", new DateTime(2026, 8, 20, 11, 30, 0), 7350m, "NEFT") : TxnFor(n);
            yield return TxnFor(14);   // P4: the same transaction delivered again in the second extract
        }

        private static readonly decimal[] BankAmounts = { 12500m, -4200m, 88000m, -15750m, 3300m, 46000m, -9900m, 27500m, -61000m, 5400m };

        private static DateTime BankDate(int k) => new DateTime(2026, 7, 3).AddDays(k * 6);

        private static IEnumerable<string> BankStatement()
        {
            yield return "transaction_id,value_date,amount,reference,description";
            for (var k = 1; k <= 10; k++)
                yield return string.Join(",", "BS" + k.ToString("0000", Inv), D(k == 4 ? BankDate(k).AddDays(2) : BankDate(k)), M(BankAmounts[k - 1]), "UTR-SYN-" + k.ToString("000", Inv), "Synthetic bank line " + k);
        }

        private static IEnumerable<string> CashBook()
        {
            yield return "entry_id,entry_date,amount,reference,description";
            var id = 0;
            for (var k = 1; k <= 10; k++)
            {
                if (k == 7) yield return string.Join(",", "CB" + (++id).ToString("0000", Inv), "2026-08-14", M(18250m), "CHQ-SYN-7777", "Synthetic entry with no bank line");   // P5
                yield return string.Join(",", "CB" + (++id).ToString("0000", Inv), D(BankDate(k)), M(BankAmounts[k - 1]), "UTR-SYN-" + k.ToString("000", Inv), "Synthetic cash book entry " + k);
            }
        }

        private static IEnumerable<string> Journals()
        {
            yield return "journal_id,line_no,posted_at,account,debit,credit,prepared_by,approved_by";
            for (var j = 1; j <= 8; j++)
            {
                var id = "JV" + j.ToString("0000", Inv);
                var at = new DateTime(2026, 7, 6, 11, 0, 0).AddDays(j * 9).ToString("yyyy-MM-dd HH:mm", Inv);
                if (j == 7)
                {
                    yield return string.Join(",", id, "1", at, "SYN-GL-5100", "10000.00", "", "SYN-MAKER-1", "SYN-CHECKER-1");
                    yield return string.Join(",", id, "2", at, "SYN-GL-2100", "", "6000.00", "SYN-MAKER-1", "SYN-CHECKER-1");
                    yield return string.Join(",", id, "3", at, "SYN-GL-2200", "", "4000.00", "SYN-MAKER-1", "SYN-CHECKER-1");
                    continue;
                }
                var amount = 5000m * j;
                var credit = j == 5 ? 24500m : amount;   // P9
                yield return string.Join(",", id, "1", at, "SYN-GL-5100", M(amount), "", "SYN-MAKER-1", "SYN-CHECKER-1");
                yield return string.Join(",", id, "2", at, "SYN-GL-2100", "", M(credit), "SYN-MAKER-1", "SYN-CHECKER-1");
            }
        }

        private static IEnumerable<string> Invoices()
        {
            yield return "invoice_ref,vendor_id,vendor_name,invoice_date,amount";
            yield return "INV/2026/0041,SYNV001,Synthetic Vendor One (FICTIONAL),2026-07-04,15400.00";
            yield return "INV/2026/0042,SYNV003,Synthetic Vendor Three (FICTIONAL),2026-07-09,48200.00";   // P8 first entry
            yield return "INV/2026/0043,SYNV002,Synthetic Vendor Two (FICTIONAL),2026-07-15,9100.00";
            yield return "INV/2026/0050,SYNV001,Synthetic Vendor One (FICTIONAL),2026-07-22,22000.00";      // clean: same ref, other vendor
            yield return "INV/2026/0044,SYNV004,Synthetic Vendor Four (FICTIONAL),2026-08-02,31750.00";
            yield return "INV/2026/0050,SYNV004,Synthetic Vendor Four (FICTIONAL),2026-08-05,12600.00";
            yield return "INV/2026/0045,SYNV002,Synthetic Vendor Two (FICTIONAL),2026-08-19,7800.00";
            yield return "inv-2026-0042,SYNV003,Synthetic Vendor Three (FICTIONAL),2026-08-27,48200.00";   // P8 second entry
            yield return "INV/2026/0046,SYNV003,Synthetic Vendor Three (FICTIONAL),2026-09-10,5600.00";
            yield return "INV/2026/0047,SYNV001,Synthetic Vendor One (FICTIONAL),2026-09-24,19950.00";
        }

        public sealed class CashCount { public string Branch; public decimal Book; public decimal Counted; }

        public static readonly IReadOnlyList<CashCount> CashCounts = new[]
        {
            new CashCount { Branch = "SYN-BR01", Book = 850000m, Counted = 850000m },
            new CashCount { Branch = "SYN-BR02", Book = 1100000m, Counted = 1099999.50m },
            new CashCount { Branch = "SYN-BR03", Book = 1250000m, Counted = 1248500m },   // P7
            new CashCount { Branch = "SYN-BR04", Book = 640000m, Counted = 640000m },
        };

        private static IEnumerable<string> CashVerification()
        {
            yield return "branch,book_balance,physical_count,counted_on";
            foreach (var c in CashCounts) yield return string.Join(",", c.Branch, M(c.Book), M(c.Counted), "2026-09-30");
        }

        public static IReadOnlyList<string> LetterLines(Loan l) => new[]
        {
            Watermark,
            Bank + " - sanction letter (synthetic)",
            "Loan account: " + l.Account,
            "Customer: " + l.Customer,
            "Sanctioned amount: " + M(l.Amount),
            "Sanctioning authority: " + l.Authority,
            "Sanctioned on: " + D(l.SanctionedOn),
            "Branch: " + l.Branch,
        };

        private static byte[] Pdf(IReadOnlyList<string> lines)
        {
            var builder = new PdfDocumentBuilder();
            var font = builder.AddStandard14Font(Standard14Font.Helvetica);
            var page = builder.AddPage(PageSize.A4);
            for (var i = 0; i < lines.Count; i++)
                page.AddText(lines[i], 11, new PdfPoint(40, 790 - i * 18), font);
            return builder.Build();
        }

        // ============================================================== the fictional regulatory direction

        public const string DirectionTitle = "SYNTHETIC Direction on Loan Sanction Records (FICTIONAL)";
        public const string StaleMarker = "SANCTION-RECORDS-2024";
        public const string CurrentMarker = "SANCTION-RECORDS-2026";
        public const string UcbMarker = "SANCTION-RECORDS-UCB";

        public const string DirectionV1 =
            "SYNTHETIC TEST DIRECTION (not a real regulatory text), version 2024\n" +
            "1. Short title. Synthetic directions on loan sanction records for automated validation.\n" +
            "2. A synthetic bank shall place the sanction letter on the loan file within 30 days of sanction (" + StaleMarker + ").\n";

        public const string DirectionV2 =
            "SYNTHETIC TEST DIRECTION (not a real regulatory text), version 2026\n" +
            "1. Short title. Synthetic directions on loan sanction records for automated validation.\n" +
            "2. A synthetic bank shall keep the sanction letter on the loan file before disbursement, and every sanction shall be within the delegated limit of the sanctioning authority (" + CurrentMarker + ").\n";

        public const string DirectionUcb =
            "SYNTHETIC TEST DIRECTION (not a real regulatory text), urban co-operative banks only\n" +
            "1. Short title. Synthetic directions for automated validation.\n" +
            "2. A synthetic urban co-operative bank shall keep a sanction register (" + UcbMarker + ").\n";

        /// <summary>Writes the pack to the source folder (only when REGUAUDIT_WRITE_PACK=1).</summary>
        public static void WriteToSource()
        {
            var dir = SourceDirectory;
            Directory.CreateDirectory(dir);
            foreach (var kv in Files()) File.WriteAllBytes(Path.Combine(dir, kv.Key), kv.Value);
        }
    }
}
