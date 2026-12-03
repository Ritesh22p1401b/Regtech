using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Regtech.Domain.Analytics
{
    public enum RunStatus { Completed = 1, NotRun = 2, BlockedMissingData = 3, Inconclusive = 4 }

    /// <summary>What an exception is (master spec §20.8): a data inconsistency, a potential control exception, a reconciliation exception or an investigation lead.</summary>
    public enum ExceptionCategory { DataInconsistency = 1, PotentialControlException = 2, ReconciliationException = 3, InvestigationLead = 4 }

    public enum AnalyticsSeverity { Low = 1, Medium = 2, High = 3 }

    public enum ParameterType { Decimal = 1, Integer = 2, Time = 3, Weekdays = 4, DateList = 5, Boolean = 6, Date = 7, Text = 8, Choice = 9, LimitMatrix = 10, FieldList = 11 }

    // ====================================================================== definitions

    public sealed class ParameterDefinition
    {
        public ParameterDefinition(string key, string label, ParameterType type, bool required, string defaultValue, string help, params string[] choices)
        {
            Key = key; Label = label; Type = type; Required = required; Default = defaultValue; Help = help; Choices = choices;
        }
        public string Key { get; }
        public string Label { get; }
        public ParameterType Type { get; }
        /// <summary>Required parameters have no default: they must come from the bank's policy, or the rule is Not run.</summary>
        public bool Required { get; }
        /// <summary>A product default (never an RBI value), used when nothing is recorded.</summary>
        public string Default { get; }
        public string Help { get; }
        public IReadOnlyList<string> Choices { get; }

        /// <summary>Canonical value, or an error message.</summary>
        public string Normalise(string raw, out string error)
        {
            error = null;
            var t = (raw ?? "").Trim();
            if (t.Length == 0) return null;
            switch (Type)
            {
                case ParameterType.Decimal:
                    var d = FieldParser.ParseDecimal(t);
                    if (d == null || d < 0) { error = Label + " must be a number of 0 or more."; return null; }
                    return FieldParser.Canonical(d.Value);
                case ParameterType.Integer:
                    if (!int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) || i < 0 || i > 100000) { error = Label + " must be a whole number of 0 or more."; return null; }
                    return i.ToString(CultureInfo.InvariantCulture);
                case ParameterType.Time:
                    if (!TimeSpan.TryParseExact(t, new[] { "hh\\:mm", "h\\:mm" }, CultureInfo.InvariantCulture, out var ts) || ts >= TimeSpan.FromDays(1)) { error = Label + " must be a time such as 09:30."; return null; }
                    return ts.ToString("hh\\:mm", CultureInfo.InvariantCulture);
                case ParameterType.Weekdays:
                    var days = t.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
                    var parsed = new List<DayOfWeek>();
                    foreach (var x in days)
                    {
                        var day = Enum.GetValues(typeof(DayOfWeek)).Cast<DayOfWeek>().FirstOrDefault(w => w.ToString().StartsWith(x, StringComparison.OrdinalIgnoreCase) && x.Length >= 3);
                        if (x.Length < 3 || !Enum.GetValues(typeof(DayOfWeek)).Cast<DayOfWeek>().Any(w => w.ToString().StartsWith(x, StringComparison.OrdinalIgnoreCase))) { error = Label + ": '" + x + "' is not a weekday (use Mon, Tue, …)."; return null; }
                        parsed.Add(day);
                    }
                    return string.Join(",", parsed.Distinct().OrderBy(w => ((int)w + 6) % 7).Select(w => w.ToString().Substring(0, 3)));
                case ParameterType.DateList:
                    var dates = new List<DateTime>();
                    foreach (var x in t.Split(new[] { ',', ' ', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (!DateTime.TryParseExact(x.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) { error = Label + ": '" + x + "' is not a date (yyyy-MM-dd)."; return null; }
                        dates.Add(dt);
                    }
                    return string.Join(",", dates.Distinct().OrderBy(x => x).Select(x => x.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
                case ParameterType.Date:
                    if (!DateTime.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var one)) { error = Label + " must be a date (yyyy-MM-dd)."; return null; }
                    return one.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                case ParameterType.Boolean:
                    if (t.Equals("true", StringComparison.OrdinalIgnoreCase) || t.Equals("yes", StringComparison.OrdinalIgnoreCase)) return "true";
                    if (t.Equals("false", StringComparison.OrdinalIgnoreCase) || t.Equals("no", StringComparison.OrdinalIgnoreCase)) return "false";
                    error = Label + " must be yes or no."; return null;
                case ParameterType.Choice:
                    var c = Choices.FirstOrDefault(x => x.Equals(t, StringComparison.OrdinalIgnoreCase));
                    if (c == null) { error = Label + " must be one of: " + string.Join(", ", Choices) + "."; return null; }
                    return c;
                case ParameterType.LimitMatrix:
                    var limits = ParseLimitMatrix(t, out var matrixError);
                    if (limits == null) { error = Label + ": " + matrixError; return null; }
                    return string.Join("; ", limits.Select(kv => kv.Key + "=" + FieldParser.Canonical(kv.Value)));
                case ParameterType.FieldList:
                    var picked = new List<string>();
                    foreach (var x in t.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var key = Choices.FirstOrDefault(k => k.Equals(x.Trim(), StringComparison.OrdinalIgnoreCase));
                        if (key == null) { error = Label + ": '" + x + "' is not a field (use: " + string.Join(", ", Choices) + ")."; return null; }
                        if (!picked.Contains(key)) picked.Add(key);
                    }
                    if (picked.Count == 0) { error = Label + " needs at least one field."; return null; }
                    return string.Join(",", Choices.Where(picked.Contains));
                default:
                    if (t.Length > 200) { error = Label + " is too long."; return null; }
                    return t;
            }
        }

        /// <summary>
        /// Parses "CODE=amount; CODE=amount" (authority code, then the largest amount it may sanction). Codes are upper-cased
        /// letters, digits and hyphens; each appears once. Returns the matrix ordered by code, or null with an error.
        /// </summary>
        public static SortedDictionary<string, decimal> ParseLimitMatrix(string text, out string error)
        {
            error = null;
            var result = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var part in (text ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = part.Trim();
                if (p.Length == 0) continue;
                var eq = p.IndexOf('=');
                if (eq <= 0) { error = "'" + p + "' must be CODE=amount."; return null; }
                var code = p.Substring(0, eq).Trim().ToUpperInvariant();
                var amount = FieldParser.ParseDecimal(p.Substring(eq + 1).Trim());
                if (!Regex.IsMatch(code, "^[A-Z0-9-]{1,20}$")) { error = "'" + code + "' is not an authority code (letters, digits and hyphens)."; return null; }
                if (amount == null || amount <= 0) { error = "the limit for " + code + " must be an amount above zero."; return null; }
                if (result.ContainsKey(code)) { error = code + " appears more than once."; return null; }
                result[code] = amount.Value;
            }
            if (result.Count == 0) { error = "enter at least one CODE=amount."; return null; }
            if (result.Count > 50) { error = "at most 50 authorities."; return null; }
            return result;
        }
    }

    public sealed class RuleDefinition
    {
        internal RuleDefinition(string code, string version, string name, string test, string description, ExceptionCategory category, AnalyticsSeverity severity,
            DatasetRequirement[] datasets, ParameterDefinition[] parameters, Func<RuleContext, RuleOutcome> evaluate)
        {
            Code = code; Version = version; Name = name; Test = test; Description = description; Category = category; DefaultSeverity = severity;
            Datasets = datasets; Parameters = parameters; Evaluate = evaluate;
        }
        public string Code { get; }
        public string Version { get; }
        public string Name { get; }
        /// <summary>Master spec §20.8 scenario(s) the rule covers, for traceability.</summary>
        public string Test { get; }
        public string Description { get; }
        public ExceptionCategory Category { get; }
        public AnalyticsSeverity DefaultSeverity { get; }
        public IReadOnlyList<DatasetRequirement> Datasets { get; }
        public IReadOnlyList<ParameterDefinition> Parameters { get; }
        internal Func<RuleContext, RuleOutcome> Evaluate { get; }
        public string ParameterKey(string key) => Code + "." + key;
    }

    public sealed class DatasetRequirement
    {
        public DatasetRequirement(DatasetType dataset, bool any, params string[] fields) { Dataset = dataset; AnyOf = any; Fields = fields; }
        public DatasetType Dataset { get; }
        /// <summary>When true the rule needs at least one of the listed datasets marked AnyOf (for rules over several transaction datasets).</summary>
        public bool AnyOf { get; }
        public IReadOnlyList<string> Fields { get; }
    }

    // ====================================================================== inputs and outputs

    public sealed class RuleInput
    {
        /// <summary>Accepted rows per dataset, in import order then row number.</summary>
        public IDictionary<DatasetType, IReadOnlyList<AnalyticsRow>> Rows { get; set; } = new Dictionary<DatasetType, IReadOnlyList<AnalyticsRow>>();
        /// <summary>Fields mapped in every accepted import of the dataset (a field mapped in only some imports does not count).</summary>
        public IDictionary<DatasetType, ISet<string>> MappedFields { get; set; } = new Dictionary<DatasetType, ISet<string>>();
        /// <summary>Recorded parameter values, keyed "RULE-CODE.key".</summary>
        public IDictionary<string, string> Parameters { get; set; } = new Dictionary<string, string>();
        /// <summary>Downloadable evidence file names of the engagement (EVIDENCE-GAP).</summary>
        public IReadOnlyList<string> EvidenceFileNames { get; set; } = new List<string>();
    }

    public sealed class RuleException
    {
        public string Title { get; set; }
        public string Rationale { get; set; }
        public AnalyticsSeverity Severity { get; set; }
        public SortedDictionary<string, string> Features { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public IReadOnlyList<AnalyticsRow> Sources { get; set; } = new List<AnalyticsRow>();
    }

    public sealed class AnalyticsRuleResult
    {
        public string Code { get; set; }
        public string Version { get; set; }
        public RunStatus Status { get; set; }
        public string Message { get; set; }
        public int RowsEvaluated { get; set; }
        public IReadOnlyList<RuleException> Exceptions { get; set; } = new List<RuleException>();
        public IReadOnlyDictionary<string, string> EffectiveParameters { get; set; } = new Dictionary<string, string>();
        public string ParametersSha256 { get; set; }
        /// <summary>SHA-256 over the canonical result: re-running the same inputs must reproduce it.</summary>
        public string ResultSha256 { get; set; }
    }

    internal sealed class RuleOutcome
    {
        public RunStatus Status = RunStatus.Completed;
        public string Message;
        public int RowsEvaluated;
        public List<RuleException> Exceptions = new List<RuleException>();
    }

    internal sealed class RuleContext
    {
        public RuleDefinition Rule;
        public RuleInput Input;
        public IReadOnlyDictionary<string, string> Parameters;
        public IReadOnlyList<AnalyticsRow> Rows(DatasetType t) => Input.Rows.TryGetValue(t, out var r) ? r : new List<AnalyticsRow>();
        public bool Mapped(DatasetType t, string field) => Input.MappedFields.TryGetValue(t, out var f) && f.Contains(field);
        public string P(string key) => Parameters.TryGetValue(key, out var v) ? v : null;
        public decimal PDecimal(string key) => FieldParser.Decimal(P(key)) ?? 0m;
        public int PInt(string key) => FieldParser.Integer(P(key)) ?? 0;

        public RuleException Exception(string title, string rationale, IEnumerable<AnalyticsRow> sources, AnalyticsSeverity? severity = null)
        {
            var sev = P("severity") != null && Enum.TryParse(P("severity"), out AnalyticsSeverity s) ? s : (severity ?? Rule.DefaultSeverity);
            return new RuleException { Title = title, Rationale = rationale, Severity = sev, Sources = sources.ToList() };
        }
    }

    // ====================================================================== engine

    /// <summary>
    /// The deterministic analytics rules. Pure: the same rows and parameters always give the same result and hash. Exceptions
    /// are worded as exceptions, unusual patterns or matters requiring investigation; nothing is labelled as wrongdoing.
    /// </summary>
    public static class AnalyticsRules
    {
        public const string EngineVersion = "analytics-engine-1";

        private static readonly CultureInfo Money = CultureInfo.InvariantCulture;
        internal static string A(decimal v) => v.ToString("#,##0.00", Money);
        private static string D(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static string DT(DateTime d) => d.ToString("ddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        internal static string Norm(string s) => Regex.Replace((s ?? "").ToUpperInvariant(), "[^A-Z0-9]", "");
        private static string Person(string s) => (s ?? "").Trim().ToUpperInvariant();

        private static readonly ParameterDefinition Severity = new ParameterDefinition("severity", "Severity override", ParameterType.Choice, false, null,
            "Leave empty to use the rule's default severity.", "Low", "Medium", "High");

        public static readonly IReadOnlyList<RuleDefinition> All = new[]
        {
            new RuleDefinition("JE-BALANCE", "je-balance-1", "Journal debits equal credits", "TEST-002",
                "For each journal, the sum of debits must equal the sum of credits within the tolerance.",
                ExceptionCategory.DataInconsistency, AnalyticsSeverity.High,
                new[] { new DatasetRequirement(DatasetType.JournalLines, false, "journalId") },
                new[] { new ParameterDefinition("tolerance", "Tolerance", ParameterType.Decimal, false, "0", "Largest acceptable difference."), Severity },
                JournalBalance),
            new RuleDefinition("JE-HOURS", "je-hours-1", "Journals posted outside working hours", "TEST-009",
                "Journals posted outside the bank's working hours, on a non-working day or on a listed holiday. A rule-based exception, not proof of wrongdoing.",
                ExceptionCategory.InvestigationLead, AnalyticsSeverity.Low,
                new[] { new DatasetRequirement(DatasetType.JournalLines, false, "journalId", "postedAt") },
                new[]
                {
                    new ParameterDefinition("start", "Working hours start", ParameterType.Time, true, null, "From the bank's policy, e.g. 09:30."),
                    new ParameterDefinition("end", "Working hours end", ParameterType.Time, true, null, "From the bank's policy, e.g. 18:00."),
                    new ParameterDefinition("days", "Working days", ParameterType.Weekdays, true, null, "e.g. Mon,Tue,Wed,Thu,Fri,Sat."),
                    new ParameterDefinition("holidays", "Holidays", ParameterType.DateList, false, "", "Dates (yyyy-MM-dd), comma separated."),
                    Severity
                },
                JournalHours),
            new RuleDefinition("JE-SOD", "je-sod-1", "Journal prepared and approved by the same person", "TEST-010",
                "Segregation of duties: the preparer of a journal also approved it, where the bank's policy prohibits self-approval.",
                ExceptionCategory.PotentialControlException, AnalyticsSeverity.Medium,
                new[] { new DatasetRequirement(DatasetType.JournalLines, false, "journalId", "preparedBy", "approvedBy") },
                new[] { new ParameterDefinition("prohibitSelfApproval", "Policy prohibits self-approval", ParameterType.Boolean, true, null, "From the bank's policy (yes or no)."), Severity },
                JournalSod),
            new RuleDefinition("INV-DUPLICATE", "inv-duplicate-1", "Duplicate vendor invoice references", "TEST-001",
                "Purchase invoices with the same vendor and invoice reference (compared in upper case, letters and digits only). Dates and amounts are compared and reported.",
                ExceptionCategory.InvestigationLead, AnalyticsSeverity.Medium,
                new[] { new DatasetRequirement(DatasetType.PurchaseInvoices, false, "vendorId", "invoiceRef") },
                new[] { Severity },
                InvoiceDuplicates),
            new RuleDefinition("INV-SEQUENCE", "inv-sequence-1", "Gaps in sales invoice numbering", "TEST-003",
                "Missing numbers in each sales invoice series (prefix + number) between its lowest and highest number. Flagged for investigation; a gap may have a valid explanation (cancelled or voided numbers).",
                ExceptionCategory.InvestigationLead, AnalyticsSeverity.Low,
                new[] { new DatasetRequirement(DatasetType.SalesInvoices, false, "invoiceRef") },
                new[] { Severity },
                InvoiceSequence),
            new RuleDefinition("TXN-DUPLICATE", "txn-duplicate-1", "Duplicate transactions across imports", "TEST-005",
                "The same transaction appears more than once across the accepted imports of a bank statement, cash book or account transaction dataset, under the recorded matching policy.",
                ExceptionCategory.DataInconsistency, AnalyticsSeverity.Medium,
                new[]
                {
                    new DatasetRequirement(DatasetType.BankStatement, true), new DatasetRequirement(DatasetType.CashBook, true),
                    new DatasetRequirement(DatasetType.AccountTransactions, true)
                },
                new[] { new ParameterDefinition("policy", "Matching policy", ParameterType.Choice, false, "id", "'id': same transaction id; 'values': every mapped value equal.", "id", "values"), Severity },
                TransactionDuplicates),
            new RuleDefinition("RECON-BANK-CASH", "recon-bank-cash-1", "Bank statement to cash book reconciliation", "TEST-004",
                "One-to-one matching of bank statement lines and cash book entries: equal amount, dates within the window, and equal references where both have one. Unmatched items on either side are reconciliation exceptions.",
                ExceptionCategory.ReconciliationException, AnalyticsSeverity.Medium,
                new[] { new DatasetRequirement(DatasetType.BankStatement, false), new DatasetRequirement(DatasetType.CashBook, false) },
                new[] { new ParameterDefinition("windowDays", "Date window (days)", ParameterType.Integer, false, "3", "Product default 3."), Severity },
                BankCashReconciliation),
            new RuleDefinition("RECON-CONTROL", "recon-control-1", "Sub-ledger total against the ledger control account", "TEST-007, TEST-012",
                "The total of a sub-ledger dataset must equal the balance of the named control account in the trial balance, within the tolerance.",
                ExceptionCategory.ReconciliationException, AnalyticsSeverity.High,
                new[] { new DatasetRequirement(DatasetType.TrialBalance, false, "account", "balance") },
                new[]
                {
                    new ParameterDefinition("dataset", "Sub-ledger dataset", ParameterType.Choice, false, "SalesInvoices", "The dataset whose total is reconciled.",
                        "SalesInvoices", "PurchaseInvoices", "FixedAssetRegister", "BankStatement", "CashBook", "LoanRepayments"),
                    new ParameterDefinition("controlAccount", "Control account", ParameterType.Text, true, null, "The trial-balance account code."),
                    new ParameterDefinition("balanceSign", "Control balance sign", ParameterType.Choice, false, "as-is", "'negate' when the ledger shows the balance with the opposite sign.", "as-is", "negate"),
                    new ParameterDefinition("tolerance", "Tolerance", ParameterType.Decimal, false, "0", "Largest acceptable difference."),
                    Severity
                },
                ControlReconciliation),
            new RuleDefinition("THREE-WAY", "three-way-1", "Three-way match: purchase order, goods receipt and invoice", "TEST-008",
                "Invoiced quantity and unit price against the purchase order, and invoiced quantity against goods received, per PO and item.",
                ExceptionCategory.PotentialControlException, AnalyticsSeverity.Medium,
                new[]
                {
                    new DatasetRequirement(DatasetType.PurchaseInvoices, false, "poNumber", "itemCode", "quantity", "unitPrice"),
                    new DatasetRequirement(DatasetType.PurchaseOrders, false), new DatasetRequirement(DatasetType.GoodsReceipts, false)
                },
                new[]
                {
                    new ParameterDefinition("quantityTolerance", "Quantity tolerance", ParameterType.Decimal, false, "0", "Largest acceptable quantity difference."),
                    new ParameterDefinition("priceTolerance", "Unit price tolerance", ParameterType.Decimal, false, "0", "Largest acceptable unit price difference."),
                    Severity
                },
                ThreeWayMatch),
            new RuleDefinition("EVIDENCE-GAP", "evidence-gap-1", "Purchase invoices without invoice evidence", "TEST-006",
                "Each purchase invoice (at or above the minimum amount) needs an engagement evidence file whose name contains the invoice reference (letters and digits, upper case).",
                ExceptionCategory.PotentialControlException, AnalyticsSeverity.Medium,
                new[] { new DatasetRequirement(DatasetType.PurchaseInvoices, false, "invoiceRef") },
                new[] { new ParameterDefinition("minAmount", "Minimum amount", ParameterType.Decimal, false, "0", "Invoices below this amount are not checked."), Severity },
                EvidenceGap),
            new RuleDefinition("TXN-THRESHOLD", "txn-threshold-1", "Account transactions at or above a limit", "–",
                "Account transactions whose absolute amount is at or above the limit, optionally for one channel. The limit comes from the bank's policy; RBI prescribes no value here.",
                ExceptionCategory.InvestigationLead, AnalyticsSeverity.Low,
                new[] { new DatasetRequirement(DatasetType.AccountTransactions, false) },
                new[]
                {
                    new ParameterDefinition("limit", "Limit", ParameterType.Decimal, true, null, "From the bank's policy."),
                    new ParameterDefinition("channel", "Channel", ParameterType.Text, false, "", "Only this channel/type (empty: all)."),
                    Severity
                },
                Threshold),
            new RuleDefinition("LOAN-DPD", "loan-dpd-1", "Reported days past due against repayments", "TEST-014",
                "Days past due computed from the EMI schedule and repayments (oldest EMI first) as of a date, compared with the reported value. A data consistency exception that needs classification review; the system does not classify the account.",
                ExceptionCategory.DataInconsistency, AnalyticsSeverity.Medium,
                new[] { new DatasetRequirement(DatasetType.LoanAccounts, false), new DatasetRequirement(DatasetType.LoanRepayments, false) },
                new[]
                {
                    new ParameterDefinition("asOf", "As of", ParameterType.Date, true, null, "The date the reported DPD refers to."),
                    new ParameterDefinition("toleranceDays", "Tolerance (days)", ParameterType.Integer, false, "0", "Largest acceptable difference in days."),
                    Severity
                },
                LoanDpd),
            new RuleDefinition("LOAN-SANCTION-EVIDENCE", "loan-sanction-evidence-1", "Loan sanctions without sanction evidence", "Phase 11 P1",
                "Each loan sanction (at or above the minimum amount) needs an engagement evidence file whose name contains the loan account (letters and digits, upper case), such as the sanction letter.",
                ExceptionCategory.PotentialControlException, AnalyticsSeverity.High,
                new[] { new DatasetRequirement(DatasetType.LoanSanctions, false, "account") },
                new[] { new ParameterDefinition("minAmount", "Minimum amount", ParameterType.Decimal, false, "0", "Sanctions below this amount are not checked."), Severity },
                SanctionEvidence),
            new RuleDefinition("LOAN-SANCTION-AUTHORITY", "loan-sanction-authority-1", "Sanctioned amount above the authority's delegated limit", "Phase 11 P2",
                "The sanctioned amount must not exceed the limit of the sanctioning authority in the bank's delegation-of-powers matrix. An authority that is not in the matrix is an exception too.",
                ExceptionCategory.PotentialControlException, AnalyticsSeverity.High,
                new[] { new DatasetRequirement(DatasetType.LoanSanctions, false, "account", "sanctionedAmount", "sanctionedBy") },
                new[]
                {
                    new ParameterDefinition("limits", "Delegation-of-powers matrix", ParameterType.LimitMatrix, true, null,
                        "From the bank's Board-approved delegation of powers: CODE=limit; CODE=limit (e.g. BM=500000; RM=2500000)."),
                    Severity
                },
                SanctionAuthority),
            new RuleDefinition("KYC-FIELDS", "kyc-fields-1", "Customers with required KYC fields missing", "Phase 11 P6",
                "Each customer must have a value in every field the bank's KYC policy requires (listed in the parameter). Presence only: the values are not verified.",
                ExceptionCategory.DataInconsistency, AnalyticsSeverity.Medium,
                new[] { new DatasetRequirement(DatasetType.CustomerKyc, false, "customerId") },
                new[]
                {
                    new ParameterDefinition("requiredFields", "Required fields", ParameterType.FieldList, true, null,
                        "From the bank's KYC policy: field keys, comma separated.",
                        "name", "dateOfBirth", "address", "idDocumentType", "idDocumentRef", "riskCategory", "kycUpdatedOn", "branch"),
                    Severity
                },
                KycFields),
        };

        public static RuleDefinition Get(string code) => All.FirstOrDefault(r => r.Code == code);

        /// <summary>Runs a rule. Missing parameters give Not run; missing datasets or fields give Blocked; never a clean result from no data.</summary>
        public static AnalyticsRuleResult Run(string code, RuleInput input)
        {
            var rule = Get(code) ?? throw new ArgumentException("Unknown rule " + code);
            var effective = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var missingParams = new List<string>();
            foreach (var p in rule.Parameters)
            {
                input.Parameters.TryGetValue(rule.ParameterKey(p.Key), out var recorded);
                var value = string.IsNullOrEmpty(recorded) ? p.Default : recorded;
                if (string.IsNullOrEmpty(value) && p.Required) missingParams.Add(p.Label);
                if (value != null) effective[p.Key] = value;
            }
            var result = new AnalyticsRuleResult { Code = rule.Code, Version = rule.Version, EffectiveParameters = effective, ParametersSha256 = Sha256(string.Join("\n", effective.Select(kv => kv.Key + "=" + kv.Value))) };
            var context = new RuleContext { Rule = rule, Input = input, Parameters = effective };

            if (missingParams.Count > 0)
            {
                result.Status = RunStatus.NotRun;
                result.Message = "Not run: record " + string.Join(", ", missingParams) + " from the bank's policy first.";
            }
            else
            {
                var blocked = Blocked(rule, context);
                if (blocked != null) { result.Status = RunStatus.BlockedMissingData; result.Message = blocked; }
                else
                {
                    var outcome = rule.Evaluate(context);
                    result.Status = outcome.Status;
                    result.Message = outcome.Message;
                    result.RowsEvaluated = outcome.RowsEvaluated;
                    result.Exceptions = outcome.Exceptions;
                }
            }
            result.ResultSha256 = ResultHash(result);
            return result;
        }

        private static string Blocked(RuleDefinition rule, RuleContext c)
        {
            var anyOf = rule.Datasets.Where(d => d.AnyOf).ToList();
            if (anyOf.Count > 0 && anyOf.All(d => c.Rows(d.Dataset).Count == 0))
                return "Blocked – missing data: no accepted import of " + string.Join(" or ", anyOf.Select(d => DatasetCatalogue.Get(d.Dataset).Name)) + ".";
            foreach (var d in rule.Datasets.Where(d => !d.AnyOf))
            {
                if (c.Rows(d.Dataset).Count == 0) return "Blocked – missing data: no accepted import of " + DatasetCatalogue.Get(d.Dataset).Name + " with accepted rows.";
                var unmapped = d.Fields.Where(f => !c.Mapped(d.Dataset, f)).ToList();
                if (unmapped.Count > 0)
                    return "Blocked – missing data: " + DatasetCatalogue.Get(d.Dataset).Name + " imports do not all map " +
                           string.Join(", ", unmapped.Select(f => DatasetCatalogue.Get(d.Dataset).Field(f).Label)) + ".";
            }
            return null;
        }

        public static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? "")).Select(b => b.ToString("x2")));
        }

        public static string SourceRef(AnalyticsRow r) => r.ImportId.ToString("N") + ":" + (r.Sheet ?? "") + ":" + r.RowNumber.ToString(CultureInfo.InvariantCulture);

        private static string ResultHash(AnalyticsRuleResult r)
        {
            var sb = new StringBuilder();
            sb.Append(EngineVersion).Append('|').Append(r.Code).Append('|').Append(r.Version).Append('|').Append(r.Status).Append('|').Append(r.RowsEvaluated).Append('|').Append(r.ParametersSha256).Append('\n');
            foreach (var e in r.Exceptions)
            {
                sb.Append(e.Title).Append('|').Append(e.Severity).Append('|').Append(string.Join(",", e.Sources.Select(SourceRef))).Append('|')
                  .Append(string.Join(";", e.Features.Select(kv => kv.Key + "=" + kv.Value))).Append('\n');
            }
            return Sha256(sb.ToString());
        }

        // ================================================================== rules

        private static RuleOutcome JournalBalance(RuleContext c)
        {
            var rows = c.Rows(DatasetType.JournalLines);
            var tolerance = c.PDecimal("tolerance");
            var o = new RuleOutcome { RowsEvaluated = rows.Count };
            foreach (var g in rows.GroupBy(r => r.Text("journalId").Trim(), StringComparer.Ordinal))
            {
                var dr = g.Sum(r => r.Amount("debit"));
                var cr = g.Sum(r => r.Amount("credit"));
                var diff = dr - cr;
                if (Math.Abs(diff) <= tolerance) continue;
                var e = c.Exception("Journal " + g.Key + " does not balance",
                    "Journal " + g.Key + ": debits " + A(dr) + " − credits " + A(cr) + " = " + A(diff) + ", outside the tolerance of " + A(tolerance) + " (" + g.Count() + " lines).", g);
                e.Features["journalId"] = g.Key; e.Features["debits"] = FieldParser.Canonical(dr); e.Features["credits"] = FieldParser.Canonical(cr); e.Features["difference"] = FieldParser.Canonical(diff);
                o.Exceptions.Add(e);
            }
            o.Message = rows.Select(r => r.Text("journalId")).Distinct().Count() + " journals evaluated; " + o.Exceptions.Count + " do not balance.";
            return o;
        }

        private static RuleOutcome JournalHours(RuleContext c)
        {
            var rows = c.Rows(DatasetType.JournalLines);
            var start = TimeSpan.ParseExact(c.P("start"), "hh\\:mm", CultureInfo.InvariantCulture);
            var end = TimeSpan.ParseExact(c.P("end"), "hh\\:mm", CultureInfo.InvariantCulture);
            var days = c.P("days").Split(',').ToList();
            var holidays = new HashSet<string>((c.P("holidays") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            var o = new RuleOutcome { RowsEvaluated = rows.Count };
            if (end <= start) { o.Status = RunStatus.Inconclusive; o.Message = "Inconclusive: the working hours end before they start."; return o; }
            foreach (var g in rows.GroupBy(r => r.Text("journalId").Trim(), StringComparer.Ordinal))
            {
                var reasons = new List<string>();
                var outside = new List<AnalyticsRow>();
                foreach (var r in g)
                {
                    var at = r.Date("postedAt").Value;
                    string why = null;
                    if (holidays.Contains(D(at))) why = DT(at) + " is a listed holiday";
                    else if (!days.Contains(at.DayOfWeek.ToString().Substring(0, 3))) why = DT(at) + " is not a working day";
                    else if (at.TimeOfDay < start || at.TimeOfDay >= end) why = DT(at) + " is outside " + c.P("start") + "–" + c.P("end");
                    if (why == null) continue;
                    outside.Add(r);
                    if (!reasons.Contains(why)) reasons.Add(why);
                }
                if (outside.Count == 0) continue;
                var e = c.Exception("Journal " + g.Key + " posted outside working hours",
                    "Journal " + g.Key + ": " + string.Join("; ", reasons) + " (working days " + c.P("days") + "). A rule-based exception for review, not proof of wrongdoing.", outside);
                e.Features["journalId"] = g.Key; e.Features["postedAt"] = string.Join(",", outside.Select(r => r.Text("postedAt")).Distinct());
                o.Exceptions.Add(e);
            }
            o.Message = "Times are compared in the import's declared local time. " + o.Exceptions.Count + " journals posted outside the recorded working hours.";
            return o;
        }

        private static RuleOutcome JournalSod(RuleContext c)
        {
            var rows = c.Rows(DatasetType.JournalLines);
            var o = new RuleOutcome { RowsEvaluated = rows.Count };
            var noApprover = rows.Where(r => string.IsNullOrWhiteSpace(r.Text("approvedBy"))).Select(r => r.Text("journalId")).Distinct().Count();
            if (c.P("prohibitSelfApproval") != "true")
            {
                o.Message = "The recorded policy permits self-approval, so no segregation-of-duties exceptions are raised. Journals without an approver: " + noApprover + ".";
                return o;
            }
            foreach (var g in rows.GroupBy(r => r.Text("journalId").Trim(), StringComparer.Ordinal))
            {
                var same = g.Where(r => !string.IsNullOrWhiteSpace(r.Text("preparedBy")) && Person(r.Text("preparedBy")) == Person(r.Text("approvedBy"))).ToList();
                if (same.Count == 0) continue;
                var who = same[0].Text("preparedBy").Trim();
                var e = c.Exception("Journal " + g.Key + " prepared and approved by the same person",
                    "Journal " + g.Key + " was prepared and approved by " + who + "; the recorded policy prohibits self-approval.", same);
                e.Features["journalId"] = g.Key; e.Features["user"] = who;
                o.Exceptions.Add(e);
            }
            o.Message = o.Exceptions.Count + " journals self-approved. Journals without an approver (not evaluated): " + noApprover + ".";
            return o;
        }

        private static RuleOutcome InvoiceDuplicates(RuleContext c)
        {
            var rows = c.Rows(DatasetType.PurchaseInvoices);
            var o = new RuleOutcome { RowsEvaluated = rows.Count };
            foreach (var g in rows.GroupBy(r => Norm(r.Text("vendorId")) + "|" + Norm(r.Text("invoiceRef")), StringComparer.Ordinal).Where(g => g.Count() > 1 && g.Key != "|"))
            {
                var list = g.ToList();
                var sameDate = list.Select(r => r.Text("invoiceDate")).Distinct().Count() == 1;
                var sameAmount = list.Select(r => r.Amount("amount")).Distinct().Count() == 1;
                var e = c.Exception("Possible duplicate invoice " + list[0].Text("invoiceRef") + " from vendor " + list[0].Text("vendorId"),
                    list.Count + " invoices from vendor " + list[0].Text("vendorId") + " carry reference " + list[0].Text("invoiceRef") + ". Dates " + (sameDate ? "match" : "differ") +
                    " (" + string.Join(", ", list.Select(r => r.Text("invoiceDate")).Distinct()) + "); amounts " + (sameAmount ? "match" : "differ") +
                    " (" + string.Join(", ", list.Select(r => A(r.Amount("amount"))).Distinct()) + "). A candidate duplicate for investigation.",
                    list, sameDate && sameAmount ? AnalyticsSeverity.High : (AnalyticsSeverity?)null);
                e.Features["vendorId"] = list[0].Text("vendorId"); e.Features["invoiceRef"] = Norm(list[0].Text("invoiceRef"));
                e.Features["sameDate"] = sameDate ? "true" : "false"; e.Features["sameAmount"] = sameAmount ? "true" : "false";
                o.Exceptions.Add(e);
            }
            o.Message = rows.Count + " invoices evaluated; " + o.Exceptions.Count + " candidate duplicate groups.";
            return o;
        }

        private static RuleOutcome InvoiceSequence(RuleContext c)
        {
            var rows = c.Rows(DatasetType.SalesInvoices);
            var o = new RuleOutcome { RowsEvaluated = rows.Count };
            var parsed = rows.Select(r => new { Row = r, M = Regex.Match((r.Text("invoiceRef") ?? "").Trim(), "^(.*?)(\\d+)$") }).ToList();
            var unnumbered = parsed.Count(p => !p.M.Success);
            foreach (var series in parsed.Where(p => p.M.Success && p.M.Groups[2].Value.Length <= 15)
                         .Select(p => new { p.Row, Prefix = p.M.Groups[1].Value.ToUpperInvariant(), Width = p.M.Groups[2].Value.Length, Number = long.Parse(p.M.Groups[2].Value, CultureInfo.InvariantCulture) })
                         .GroupBy(p => p.Prefix, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var numbers = series.GroupBy(p => p.Number).OrderBy(g => g.Key).ToList();
                var width = series.Max(p => p.Width);
                string Fmt(long n) => series.Key + n.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
                for (var i = 1; i < numbers.Count; i++)
                {
                    var prev = numbers[i - 1].Key;
                    var next = numbers[i].Key;
                    if (next - prev <= 1) continue;
                    var from = prev + 1; var to = next - 1;
                    var range = from == to ? Fmt(from) : Fmt(from) + " to " + Fmt(to);
                    var e = c.Exception("Sales invoice number(s) missing: " + range,
                        (to - from + 1) + " number(s) missing in series '" + series.Key + "' between " + Fmt(prev) + " and " + Fmt(next) +
                        ". Flagged for investigation (for example cancelled or voided numbers); not an assumption of wrongdoing.",
                        numbers[i - 1].Select(p => p.Row).Concat(numbers[i].Select(p => p.Row)));
                    e.Features["series"] = series.Key; e.Features["missingFrom"] = Fmt(from); e.Features["missingTo"] = Fmt(to);
                    e.Features["count"] = (to - from + 1).ToString(CultureInfo.InvariantCulture);
                    o.Exceptions.Add(e);
                }
            }
            o.Message = rows.Count + " invoices evaluated; " + o.Exceptions.Count + " gaps. References without a trailing number (not evaluated): " + unnumbered + ".";
            return o;
        }

        private static readonly DatasetType[] TransactionDatasets = { DatasetType.BankStatement, DatasetType.CashBook, DatasetType.AccountTransactions };

        private static RuleOutcome TransactionDuplicates(RuleContext c)
        {
            var o = new RuleOutcome();
            var byValues = c.P("policy") == "values";
            var summary = new List<string>();
            foreach (var t in TransactionDatasets)
            {
                var rows = c.Rows(t);
                if (rows.Count == 0) continue;
                var def = DatasetCatalogue.Get(t);
                o.RowsEvaluated += rows.Count;
                var groups = rows.GroupBy(r => byValues
                        ? string.Join("|", r.Values.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value))
                        : Norm(r.Key), StringComparer.Ordinal)
                    .Where(g => g.Count() > 1 && g.Key.Length > 0).ToList();
                foreach (var g in groups)
                {
                    var list = g.ToList();
                    var imports = list.Select(r => r.ImportId).Distinct().Count();
                    var e = c.Exception(def.Name + " transaction " + list[0].Key + " appears " + list.Count + " times",
                        "Transaction " + list[0].Key + " appears " + list.Count + " times in " + imports + " import(s) of " + def.Name + " under the '" + c.P("policy") +
                        "' matching policy" + (imports > 1 ? "; the same transactions may have been imported twice." : "."), list);
                    e.Features["dataset"] = t.ToString(); e.Features["key"] = list[0].Key; e.Features["occurrences"] = list.Count.ToString(CultureInfo.InvariantCulture);
                    e.Features["imports"] = imports.ToString(CultureInfo.InvariantCulture);
                    o.Exceptions.Add(e);
                }
                summary.Add(def.Name + ": " + rows.Count + " rows, " + groups.Count + " duplicate groups");
            }
            o.Message = string.Join("; ", summary) + ".";
            return o;
        }

        private static RuleOutcome BankCashReconciliation(RuleContext c)
        {
            var bank = c.Rows(DatasetType.BankStatement);
            var cash = c.Rows(DatasetType.CashBook);
            var window = c.PInt("windowDays");
            var o = new RuleOutcome { RowsEvaluated = bank.Count + cash.Count };
            var used = new HashSet<int>();
            var unmatchedBank = new List<AnalyticsRow>();
            var matched = 0;
            var cashIndexed = cash.Select((r, i) => new { r, i }).ToList();
            var cashByAmount = cashIndexed.ToLookup(x => x.r.Amount("amount")); // index order kept within each amount
            foreach (var b in bank.Select((r, i) => new { r, i }).OrderBy(x => x.r.Date("valueDate")).ThenBy(x => x.i).Select(x => x.r))
            {
                var amount = b.Amount("amount");
                var date = b.Date("valueDate").Value;
                var bref = Norm(b.Text("reference"));
                var candidate = cashByAmount[amount]
                    .Where(x => !used.Contains(x.i))
                    .Select(x => new { x.i, Days = Math.Abs((x.r.Date("entryDate").Value - date).TotalDays), Ref = Norm(x.r.Text("reference")) })
                    .Where(x => x.Days <= window && (bref.Length == 0 || x.Ref.Length == 0 || x.Ref == bref))
                    .OrderBy(x => x.Days).ThenBy(x => x.i).FirstOrDefault();
                if (candidate == null) { unmatchedBank.Add(b); continue; }
                used.Add(candidate.i);
                matched++;
            }
            foreach (var b in unmatchedBank)
            {
                var e = c.Exception("Bank transaction " + b.Key + " not in the cash book",
                    "Bank statement " + b.Key + " dated " + b.Text("valueDate") + " for " + A(b.Amount("amount")) + " has no cash book entry with the same amount within ±" + window +
                    " days" + (string.IsNullOrEmpty(b.Text("reference")) ? "" : " and reference " + b.Text("reference")) + ".", new[] { b });
                e.Features["side"] = "bank"; e.Features["amount"] = b.Text("amount"); e.Features["date"] = b.Text("valueDate");
                o.Exceptions.Add(e);
            }
            foreach (var x in cashIndexed.Where(x => !used.Contains(x.i)))
            {
                var e = c.Exception("Cash book entry " + x.r.Key + " not on the bank statement",
                    "Cash book entry " + x.r.Key + " dated " + x.r.Text("entryDate") + " for " + A(x.r.Amount("amount")) + " has no bank statement line with the same amount within ±" + window + " days.", new[] { x.r });
                e.Features["side"] = "cash book"; e.Features["amount"] = x.r.Text("amount"); e.Features["date"] = x.r.Text("entryDate");
                o.Exceptions.Add(e);
            }
            var bankTotal = bank.Sum(r => r.Amount("amount"));
            var cashTotal = cash.Sum(r => r.Amount("amount"));
            o.Message = matched + " pairs matched; " + unmatchedBank.Count + " bank and " + (cash.Count - used.Count) + " cash book items unmatched. Bank total " + A(bankTotal) +
                        ", cash book total " + A(cashTotal) + ", difference " + A(bankTotal - cashTotal) + ".";
            return o;
        }

        private static RuleOutcome ControlReconciliation(RuleContext c)
        {
            var datasetType = (DatasetType)Enum.Parse(typeof(DatasetType), c.P("dataset"));
            var def = DatasetCatalogue.Get(datasetType);
            var sub = c.Rows(datasetType);
            var tb = c.Rows(DatasetType.TrialBalance);
            var o = new RuleOutcome { RowsEvaluated = sub.Count + tb.Count };
            if (sub.Count == 0) { o.Status = RunStatus.BlockedMissingData; o.Message = "Blocked – missing data: no accepted import of " + def.Name + "."; return o; }
            var account = c.P("controlAccount");
            var control = tb.Where(r => string.Equals((r.Text("account") ?? "").Trim(), account.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            if (control.Count == 0) { o.Status = RunStatus.Inconclusive; o.Message = "Inconclusive: control account " + account + " is not in the trial balance."; return o; }
            var amountField = def.AmountFields[0];
            var subTotal = sub.Sum(r => r.Amount(amountField));
            var balance = control.Sum(r => r.Amount("balance")) * (c.P("balanceSign") == "negate" ? -1 : 1);
            var diff = subTotal - balance;
            var tolerance = c.PDecimal("tolerance");
            o.Message = def.Name + " total " + A(subTotal) + " (" + sub.Count + " rows) against control account " + account + " balance " + A(balance) + ": difference " + A(diff) + ".";
            if (Math.Abs(diff) > tolerance)
            {
                var e = c.Exception(def.Name + " total differs from control account " + account,
                    def.Name + " total " + A(subTotal) + " − control account " + account + " balance " + A(balance) + " = " + A(diff) + ", outside the tolerance of " + A(tolerance) + ".", control);
                e.Features["dataset"] = datasetType.ToString(); e.Features["subledgerTotal"] = FieldParser.Canonical(subTotal);
                e.Features["controlBalance"] = FieldParser.Canonical(balance); e.Features["difference"] = FieldParser.Canonical(diff);
                o.Exceptions.Add(e);
            }
            return o;
        }

        private static RuleOutcome ThreeWayMatch(RuleContext c)
        {
            var inv = c.Rows(DatasetType.PurchaseInvoices);
            var po = c.Rows(DatasetType.PurchaseOrders);
            var grn = c.Rows(DatasetType.GoodsReceipts);
            var qTol = c.PDecimal("quantityTolerance");
            var pTol = c.PDecimal("priceTolerance");
            string K(AnalyticsRow r) => Norm(r.Text("poNumber")) + "|" + Norm(r.Text("itemCode"));
            var poBy = po.GroupBy(K).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            var grnBy = grn.GroupBy(K).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            var withPo = inv.Where(r => !string.IsNullOrWhiteSpace(r.Text("poNumber")) && !string.IsNullOrWhiteSpace(r.Text("itemCode"))).ToList();
            var o = new RuleOutcome { RowsEvaluated = withPo.Count };
            foreach (var g in withPo.GroupBy(K, StringComparer.Ordinal))
            {
                var lines = g.ToList();
                var issues = new List<string>();
                var sources = new List<AnalyticsRow>(lines);
                var invQty = lines.Sum(r => r.Amount("quantity"));
                poBy.TryGetValue(g.Key, out var poLines);
                grnBy.TryGetValue(g.Key, out var grnLines);
                if (poLines == null) issues.Add("no purchase order line");
                else
                {
                    sources.AddRange(poLines);
                    var ordered = poLines.Sum(r => r.Amount("quantity"));
                    if (invQty - ordered > qTol) issues.Add("invoiced quantity " + invQty.ToString("0.###", Money) + " exceeds ordered " + ordered.ToString("0.###", Money));
                    var poPrice = poLines[0].Amount("unitPrice");
                    foreach (var price in lines.Select(r => r.Decimal("unitPrice")).Where(p => p.HasValue).Select(p => p.Value).Distinct())
                        if (Math.Abs(price - poPrice) > pTol) issues.Add("invoiced unit price " + A(price) + " differs from PO price " + A(poPrice));
                }
                if (grnLines == null) issues.Add("no goods receipt");
                else
                {
                    sources.AddRange(grnLines);
                    var received = grnLines.Sum(r => r.Amount("quantity"));
                    if (Math.Abs(invQty - received) > qTol) issues.Add("invoiced quantity " + invQty.ToString("0.###", Money) + " differs from received " + received.ToString("0.###", Money));
                }
                if (issues.Count == 0) continue;
                var e = c.Exception("Three-way match exception: PO " + lines[0].Text("poNumber") + ", item " + lines[0].Text("itemCode"),
                    "PO " + lines[0].Text("poNumber") + ", item " + lines[0].Text("itemCode") + ": " + string.Join("; ", issues) + ".", sources);
                e.Features["poNumber"] = lines[0].Text("poNumber"); e.Features["itemCode"] = lines[0].Text("itemCode"); e.Features["issues"] = string.Join("; ", issues);
                o.Exceptions.Add(e);
            }
            o.Message = withPo.Count + " invoice lines with a PO evaluated; " + (inv.Count - withPo.Count) + " without PO and item (not evaluated); " + o.Exceptions.Count + " exceptions.";
            return o;
        }

        private static RuleOutcome EvidenceGap(RuleContext c)
        {
            var rows = c.Rows(DatasetType.PurchaseInvoices);
            var min = c.PDecimal("minAmount");
            var names = c.Input.EvidenceFileNames.Select(Norm).ToList();
            var checkedRows = rows.Where(r => Math.Abs(r.Amount("amount")) >= min).ToList();
            var o = new RuleOutcome { RowsEvaluated = checkedRows.Count };
            foreach (var r in checkedRows)
            {
                var reference = Norm(r.Text("invoiceRef"));
                if (reference.Length >= 3 && names.Any(n => n.Contains(reference))) continue;
                var e = c.Exception("No evidence file for purchase invoice " + r.Text("invoiceRef"),
                    "Purchase invoice " + r.Text("invoiceRef") + " from vendor " + r.Text("vendorId") + " for " + A(r.Amount("amount")) +
                    " has no engagement evidence file whose name contains '" + reference + "'" + (reference.Length < 3 ? " (the reference is too short to match)" : "") + ".", new[] { r });
                e.Features["invoiceRef"] = r.Text("invoiceRef"); e.Features["vendorId"] = r.Text("vendorId"); e.Features["amount"] = r.Text("amount");
                o.Exceptions.Add(e);
            }
            o.Message = checkedRows.Count + " invoices at or above " + A(min) + " checked against " + names.Count + " evidence files; " + o.Exceptions.Count + " without a matching file. Matching policy: file name contains the invoice reference.";
            return o;
        }

        private static RuleOutcome Threshold(RuleContext c)
        {
            var rows = c.Rows(DatasetType.AccountTransactions);
            var limit = c.PDecimal("limit");
            var channel = (c.P("channel") ?? "").Trim();
            var scope = channel.Length == 0 ? rows : rows.Where(r => string.Equals((r.Text("channel") ?? "").Trim(), channel, StringComparison.OrdinalIgnoreCase)).ToList();
            var o = new RuleOutcome { RowsEvaluated = scope.Count };
            foreach (var r in scope.Where(r => Math.Abs(r.Amount("amount")) >= limit))
            {
                var e = c.Exception("Transaction " + r.Key + " at or above the limit",
                    "Transaction " + r.Key + " on account " + r.Text("account") + " for " + A(r.Amount("amount")) + (channel.Length > 0 ? " (" + channel + ")" : "") +
                    " is at or above the recorded limit of " + A(limit) + ". Requires review against the bank's policy.", new[] { r });
                e.Features["account"] = r.Text("account"); e.Features["amount"] = r.Text("amount");
                o.Exceptions.Add(e);
            }
            o.Message = scope.Count + " transactions evaluated" + (channel.Length > 0 ? " for channel " + channel : "") + "; " + o.Exceptions.Count + " at or above " + A(limit) + ".";
            return o;
        }

        private static RuleOutcome SanctionEvidence(RuleContext c)
        {
            var rows = c.Rows(DatasetType.LoanSanctions);
            var min = c.PDecimal("minAmount");
            var names = c.Input.EvidenceFileNames.Select(Norm).ToList();
            var checkedRows = rows.Where(r => !c.Mapped(DatasetType.LoanSanctions, "sanctionedAmount") || Math.Abs(r.Amount("sanctionedAmount")) >= min).ToList();
            var o = new RuleOutcome { RowsEvaluated = checkedRows.Count };
            foreach (var r in checkedRows)
            {
                var account = Norm(r.Text("account"));
                if (account.Length >= 3 && names.Any(n => n.Contains(account))) continue;
                var e = c.Exception("No sanction evidence for loan " + r.Text("account"),
                    "Loan " + r.Text("account") + (r.Text("sanctionedAmount") == null ? "" : " sanctioned for " + A(r.Amount("sanctionedAmount"))) +
                    " has no engagement evidence file whose name contains '" + account + "'" + (account.Length < 3 ? " (the account is too short to match)" : "") + ".", new[] { r });
                e.Features["account"] = r.Text("account");
                o.Exceptions.Add(e);
            }
            o.Message = checkedRows.Count + " sanctions checked against " + names.Count + " evidence files; " + o.Exceptions.Count + " without a matching file. Matching policy: file name contains the loan account.";
            return o;
        }

        private static RuleOutcome SanctionAuthority(RuleContext c)
        {
            var rows = c.Rows(DatasetType.LoanSanctions);
            var matrix = ParameterDefinition.ParseLimitMatrix(c.P("limits"), out _) ?? new SortedDictionary<string, decimal>(StringComparer.Ordinal);
            var o = new RuleOutcome { RowsEvaluated = rows.Count };
            foreach (var r in rows)
            {
                var authority = (r.Text("sanctionedBy") ?? "").Trim().ToUpperInvariant();
                var amount = r.Amount("sanctionedAmount");
                RuleException e;
                if (!matrix.TryGetValue(authority, out var limit))
                    e = c.Exception("Loan " + r.Text("account") + ": authority " + authority + " is not in the delegation matrix",
                        "Loan " + r.Text("account") + " for " + A(amount) + " was sanctioned by '" + authority + "', which has no limit in the recorded delegation-of-powers matrix.", new[] { r });
                else if (amount > limit)
                    e = c.Exception("Loan " + r.Text("account") + " sanctioned above the " + authority + " limit",
                        "Loan " + r.Text("account") + " for " + A(amount) + " was sanctioned by " + authority + ", whose delegated limit is " + A(limit) + " (excess " + A(amount - limit) + ").", new[] { r });
                else continue;
                e.Features["account"] = r.Text("account"); e.Features["authority"] = authority; e.Features["amount"] = FieldParser.Canonical(amount);
                o.Exceptions.Add(e);
            }
            o.Message = rows.Count + " sanctions checked against " + matrix.Count + " authorities; " + o.Exceptions.Count + " exceptions.";
            return o;
        }

        private static RuleOutcome KycFields(RuleContext c)
        {
            var rows = c.Rows(DatasetType.CustomerKyc);
            var canonical = c.Rule.Parameters.Single(p => p.Key == "requiredFields").Normalise(c.P("requiredFields"), out _) ?? "";
            var required = canonical.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            var unmapped = required.Where(f => !c.Mapped(DatasetType.CustomerKyc, f)).ToList();
            if (unmapped.Count > 0)
                return new RuleOutcome { Status = RunStatus.BlockedMissingData, Message = "Required fields not mapped in every customer import: " + string.Join(", ", unmapped) + ". Map them; an unmapped field is not evidence that it is filled." };
            var o = new RuleOutcome { RowsEvaluated = rows.Count };
            foreach (var r in rows)
            {
                var missing = required.Where(f => string.IsNullOrWhiteSpace(r.Text(f))).ToList();
                if (missing.Count == 0) continue;
                var e = c.Exception("Customer " + r.Text("customerId") + ": KYC field(s) missing",
                    "Customer " + r.Text("customerId") + " has no value for: " + string.Join(", ", missing) + ".", new[] { r });
                e.Features["customerId"] = r.Text("customerId"); e.Features["missing"] = string.Join(",", missing);
                o.Exceptions.Add(e);
            }
            o.Message = rows.Count + " customers checked for " + required.Count + " required fields; " + o.Exceptions.Count + " with a field missing.";
            return o;
        }

        private static RuleOutcome LoanDpd(RuleContext c)
        {
            var loans = c.Rows(DatasetType.LoanAccounts);
            var pays = c.Rows(DatasetType.LoanRepayments);
            var asOf = FieldParser.Date(c.P("asOf")).Value;
            var tolerance = c.PInt("toleranceDays");
            var byAccount = pays.GroupBy(r => Norm(r.Text("account"))).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            var o = new RuleOutcome { RowsEvaluated = loans.Count + pays.Count };
            foreach (var loan in loans)
            {
                var account = loan.Text("account");
                var emi = loan.Amount("emiAmount");
                var first = loan.Date("firstEmiDate").Value;
                var tenure = loan.Integer("tenureMonths");
                byAccount.TryGetValue(Norm(account), out var mine);
                var paid = (mine ?? new List<AnalyticsRow>()).Where(r => r.Date("paymentDate") <= asOf).Sum(r => r.Amount("amount"));
                var computed = 0;
                DateTime? oldestUnpaid = null;
                for (var k = 0; ; k++)
                {
                    if (tenure.HasValue && k >= tenure.Value) break;
                    var due = first.AddMonths(k);
                    if (due > asOf) break;
                    if (paid >= emi * (k + 1)) continue;
                    oldestUnpaid = due;
                    computed = (int)(asOf - due).TotalDays;
                    break;
                }
                var reported = loan.Integer("reportedDpd") ?? 0;
                if (Math.Abs(computed - reported) <= tolerance) continue;
                var crossesBoundary = (computed > 90) != (reported > 90);
                var sources = new List<AnalyticsRow> { loan };
                if (mine != null) sources.AddRange(mine);
                var e = c.Exception("Loan " + account + ": reported DPD " + reported + ", computed " + computed,
                    "Loan " + account + " as of " + D(asOf) + ": reported days past due " + reported + "; computed " + computed +
                    (oldestUnpaid.HasValue ? " from the oldest unpaid EMI due " + D(oldestUnpaid.Value) : " (no EMI unpaid)") + " (EMI " + A(emi) + ", repayments " + A(paid) + "). " +
                    (crossesBoundary ? "The two values fall on different sides of 90 days: classification review required. " : "") + "The system does not classify the account.",
                    sources, crossesBoundary ? AnalyticsSeverity.High : (AnalyticsSeverity?)null);
                e.Features["account"] = account; e.Features["reportedDpd"] = reported.ToString(CultureInfo.InvariantCulture);
                e.Features["computedDpd"] = computed.ToString(CultureInfo.InvariantCulture); e.Features["repaid"] = FieldParser.Canonical(paid);
                o.Exceptions.Add(e);
            }
            o.Message = loans.Count + " loans evaluated as of " + D(asOf) + "; " + o.Exceptions.Count + " with a different DPD.";
            return o;
        }
    }
}
