using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Regtech.Domain.Analytics
{
    // ====================================================================== enums

    public enum DatasetType
    {
        JournalLines = 1, TrialBalance = 2, PurchaseInvoices = 3, SalesInvoices = 4, PurchaseOrders = 5, GoodsReceipts = 6,
        BankStatement = 7, CashBook = 8, AccountTransactions = 9, LoanAccounts = 10, LoanRepayments = 11, FixedAssetRegister = 12,
        LoanSanctions = 13, CustomerKyc = 14
    }

    public enum FieldType { Text = 1, Decimal = 2, Date = 3, DateTime = 4, Integer = 5 }

    /// <summary>Date formats an import may declare. Excel date cells are read natively whatever is declared.</summary>
    public enum ImportDateFormat { YearMonthDay = 1, DayMonthYearDash = 2, DayMonthYearSlash = 3, MonthDayYearSlash = 4, DayMonthNameYear = 5 }

    public enum CsvDelimiter { Comma = 1, Semicolon = 2, Pipe = 3, Tab = 4 }

    // ====================================================================== catalogue

    public sealed class FieldDefinition
    {
        public FieldDefinition(string key, string label, FieldType type, bool required, params string[] aliases)
        {
            Key = key; Label = label; Type = type; Required = required; Aliases = aliases;
        }
        public string Key { get; }
        public string Label { get; }
        public FieldType Type { get; }
        public bool Required { get; }
        /// <summary>Header names suggested for this field (compared after normalising case, spaces and punctuation).</summary>
        public IReadOnlyList<string> Aliases { get; }
    }

    public sealed class DatasetDefinition
    {
        public DatasetDefinition(DatasetType type, string name, string description, string[] keyFields, string[] amountFields, params FieldDefinition[] fields)
        {
            Type = type; Name = name; Description = description; KeyFields = keyFields; AmountFields = amountFields; Fields = fields;
        }
        public DatasetType Type { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>Fields that together identify a source transaction or record (shown as the transaction key).</summary>
        public IReadOnlyList<string> KeyFields { get; }
        /// <summary>Decimal fields whose totals are reported and reconciled against control totals.</summary>
        public IReadOnlyList<string> AmountFields { get; }
        public IReadOnlyList<FieldDefinition> Fields { get; }
        public FieldDefinition Field(string key) => Fields.FirstOrDefault(f => f.Key == key);
    }

    /// <summary>
    /// The fixed dataset catalogue. Users map source columns onto these fields; they cannot define schemas (schema control is
    /// part of the audit trail). Changing a definition bumps <see cref="Version"/>.
    /// </summary>
    public static class DatasetCatalogue
    {
        public const string Version = "datasets-2";
        public const int MaxRows = 50000;
        public const int MaxColumns = 60;
        public const int MaxCellLength = 400;

        private static FieldDefinition T(string key, string label, bool required, params string[] aliases) => new FieldDefinition(key, label, FieldType.Text, required, aliases);
        private static FieldDefinition M(string key, string label, bool required, params string[] aliases) => new FieldDefinition(key, label, FieldType.Decimal, required, aliases);
        private static FieldDefinition D(string key, string label, bool required, params string[] aliases) => new FieldDefinition(key, label, FieldType.Date, required, aliases);
        private static FieldDefinition DT(string key, string label, bool required, params string[] aliases) => new FieldDefinition(key, label, FieldType.DateTime, required, aliases);
        private static FieldDefinition I(string key, string label, bool required, params string[] aliases) => new FieldDefinition(key, label, FieldType.Integer, required, aliases);

        public static readonly IReadOnlyList<DatasetDefinition> All = new[]
        {
            new DatasetDefinition(DatasetType.JournalLines, "Journal lines", "General-ledger journal entry lines.",
                new[] { "journalId", "lineNo" }, new[] { "debit", "credit" },
                T("journalId", "Journal id", true, "journal", "journal no", "je id", "voucher no", "voucher"),
                I("lineNo", "Line number", false, "line", "line no"),
                DT("postedAt", "Posted date and time", true, "posted", "posting date", "posted at", "entry date", "timestamp"),
                T("account", "Account", true, "gl account", "account code", "gl code"),
                M("debit", "Debit", false, "dr", "debit amount"),
                M("credit", "Credit", false, "cr", "credit amount"),
                T("preparedBy", "Prepared by", false, "maker", "entered by", "created by", "preparer"),
                T("approvedBy", "Approved by", false, "checker", "authorised by", "authorized by", "approver"),
                T("description", "Description", false, "narration", "particulars")),
            new DatasetDefinition(DatasetType.TrialBalance, "Trial balance / ledger control", "Account balances, including control accounts.",
                new[] { "account" }, new[] { "balance" },
                T("account", "Account", true, "gl account", "account code", "gl code"),
                T("accountName", "Account name", false, "name", "description"),
                M("balance", "Balance", true, "closing balance", "amount")),
            new DatasetDefinition(DatasetType.PurchaseInvoices, "Purchase invoices", "Purchase register: vendor invoices.",
                new[] { "vendorId", "invoiceRef" }, new[] { "amount" },
                T("invoiceRef", "Invoice reference", true, "invoice no", "invoice number", "bill no", "invoice"),
                T("vendorId", "Vendor id", true, "vendor", "vendor code", "supplier id", "supplier code"),
                T("vendorName", "Vendor name", false, "supplier", "supplier name"),
                D("invoiceDate", "Invoice date", true, "date", "bill date"),
                M("amount", "Amount", true, "invoice amount", "total", "value"),
                T("currency", "Currency", false, "ccy"),
                T("poNumber", "PO number", false, "po", "po no", "purchase order"),
                T("itemCode", "Item", false, "item", "item code", "sku"),
                M("quantity", "Quantity", false, "qty"),
                M("unitPrice", "Unit price", false, "rate", "price")),
            new DatasetDefinition(DatasetType.SalesInvoices, "Sales invoices", "Sales register.",
                new[] { "invoiceRef" }, new[] { "amount" },
                T("invoiceRef", "Invoice reference", true, "invoice no", "invoice number", "invoice"),
                D("invoiceDate", "Invoice date", true, "date"),
                T("customer", "Customer", false, "customer name", "party"),
                M("amount", "Amount", true, "invoice amount", "total", "value"),
                T("currency", "Currency", false, "ccy")),
            new DatasetDefinition(DatasetType.PurchaseOrders, "Purchase orders", "Purchase order lines.",
                new[] { "poNumber", "itemCode" }, new string[0],
                T("poNumber", "PO number", true, "po", "po no", "purchase order"),
                T("itemCode", "Item", true, "item", "item code", "sku"),
                M("quantity", "Quantity", true, "qty", "ordered qty"),
                M("unitPrice", "Unit price", true, "rate", "price"),
                T("vendorId", "Vendor id", false, "vendor", "vendor code", "supplier id"),
                D("poDate", "PO date", false, "date", "order date")),
            new DatasetDefinition(DatasetType.GoodsReceipts, "Goods receipts", "Goods received notes.",
                new[] { "grnNumber", "itemCode" }, new string[0],
                T("grnNumber", "GRN number", true, "grn", "grn no", "receipt no"),
                T("poNumber", "PO number", true, "po", "po no", "purchase order"),
                T("itemCode", "Item", true, "item", "item code", "sku"),
                M("quantity", "Quantity", true, "qty", "received qty"),
                D("receivedDate", "Received date", false, "date", "grn date")),
            new DatasetDefinition(DatasetType.BankStatement, "Bank statement", "Bank statement lines (receipts positive, payments negative).",
                new[] { "transactionId" }, new[] { "amount" },
                T("transactionId", "Transaction id", true, "txn id", "transaction no", "id"),
                D("valueDate", "Value date", true, "date", "txn date", "transaction date"),
                M("amount", "Amount", true, "net amount", "value"),
                T("reference", "Reference", false, "ref", "cheque no", "utr"),
                T("description", "Description", false, "narration", "particulars"),
                T("currency", "Currency", false, "ccy")),
            new DatasetDefinition(DatasetType.CashBook, "Cash book", "Bank/cash book entries (receipts positive, payments negative).",
                new[] { "entryId" }, new[] { "amount" },
                T("entryId", "Entry id", true, "id", "voucher no", "entry no"),
                D("entryDate", "Entry date", true, "date"),
                M("amount", "Amount", true, "net amount", "value"),
                T("reference", "Reference", false, "ref", "cheque no", "utr"),
                T("description", "Description", false, "narration", "particulars"),
                T("currency", "Currency", false, "ccy")),
            new DatasetDefinition(DatasetType.AccountTransactions, "Account transactions", "Customer/account transaction extract from the core banking system.",
                new[] { "transactionId" }, new[] { "amount" },
                T("transactionId", "Transaction id", true, "txn id", "transaction no", "tran id"),
                T("account", "Account", true, "account no", "account number"),
                DT("postedAt", "Posted date and time", true, "txn date", "transaction date", "posted at", "timestamp"),
                M("amount", "Amount", true, "txn amount", "value"),
                T("channel", "Channel / type", false, "type", "txn type", "mode"),
                T("currency", "Currency", false, "ccy"),
                T("description", "Description", false, "narration", "particulars")),
            new DatasetDefinition(DatasetType.LoanAccounts, "Loan accounts", "Loan accounts with EMI schedule and reported days past due.",
                new[] { "account" }, new string[0],
                T("account", "Account", true, "loan account", "account no", "loan no"),
                M("emiAmount", "EMI amount", true, "emi", "instalment", "installment"),
                D("firstEmiDate", "First EMI date", true, "first emi", "emi start date"),
                I("tenureMonths", "Tenure (months)", false, "tenure", "term"),
                I("reportedDpd", "Reported days past due", true, "dpd", "days past due", "overdue days"),
                T("assetClass", "Reported asset class", false, "asset classification", "classification")),
            new DatasetDefinition(DatasetType.LoanRepayments, "Loan repayments", "Repayments received on loan accounts.",
                new[] { "account", "paymentDate", "reference" }, new[] { "amount" },
                T("account", "Account", true, "loan account", "account no", "loan no"),
                D("paymentDate", "Payment date", true, "date", "receipt date"),
                M("amount", "Amount", true, "receipt amount", "value"),
                T("reference", "Reference", false, "ref", "receipt no")),
            new DatasetDefinition(DatasetType.FixedAssetRegister, "Fixed asset register", "Fixed assets with cost, accumulated depreciation and net book value.",
                new[] { "assetId" }, new[] { "netBookValue", "cost" },
                T("assetId", "Asset id", true, "asset", "asset no", "asset code", "tag"),
                T("description", "Description", false, "asset name", "particulars"),
                T("assetClass", "Asset class", false, "class", "category", "block"),
                D("acquiredOn", "Acquired on", false, "date of acquisition", "capitalisation date", "put to use"),
                M("cost", "Cost", true, "gross block", "original cost"),
                M("accumulatedDepreciation", "Accumulated depreciation", false, "acc dep", "depreciation"),
                M("netBookValue", "Net book value", true, "nbv", "wdv", "net block", "written down value"),
                T("location", "Location", false, "branch", "site")),
            new DatasetDefinition(DatasetType.LoanSanctions, "Loan sanctions", "Loan sanction register: amount, date and the sanctioning authority.",
                new[] { "account" }, new[] { "sanctionedAmount" },
                T("account", "Account", true, "loan account", "account no", "loan no"),
                T("customerId", "Customer id", false, "customer", "cif", "customer no"),
                M("sanctionedAmount", "Sanctioned amount", true, "sanction amount", "limit", "amount"),
                D("sanctionedOn", "Sanctioned on", false, "sanction date", "date"),
                T("sanctionedBy", "Sanctioning authority", true, "authority", "sanction authority", "sanctioned by"),
                T("branch", "Branch", false, "branch code", "sol")),
            new DatasetDefinition(DatasetType.CustomerKyc, "Customer KYC", "Customer master with KYC fields (presence is checked, values are not judged).",
                new[] { "customerId" }, new string[0],
                T("customerId", "Customer id", true, "customer", "cif", "customer no"),
                T("name", "Name", false, "customer name"),
                D("dateOfBirth", "Date of birth / incorporation", false, "dob", "date of birth"),
                T("address", "Address", false, "address line"),
                T("idDocumentType", "Identity document type", false, "id type", "ovd type", "document type"),
                T("idDocumentRef", "Identity document reference", false, "id ref", "ovd ref", "document ref", "id number"),
                T("riskCategory", "Risk category", false, "risk", "kyc risk"),
                D("kycUpdatedOn", "KYC last updated", false, "kyc date", "kyc updated", "last kyc"),
                T("branch", "Branch", false, "branch code", "sol")),
        };

        public static DatasetDefinition Get(DatasetType type) => All.First(d => d.Type == type);

        public static string NormaliseHeader(string header) => Regex.Replace((header ?? "").ToLowerInvariant(), "[^a-z0-9]+", " ").Trim();

        /// <summary>Suggested mapping: field key → header index, for headers matching the field key, label or an alias.</summary>
        public static IDictionary<string, int> SuggestMapping(DatasetType type, IReadOnlyList<string> headers)
        {
            var normalised = headers.Select(NormaliseHeader).ToList();
            var result = new Dictionary<string, int>();
            foreach (var f in Get(type).Fields)
            {
                var names = new[] { NormaliseHeader(f.Key), NormaliseHeader(Regex.Replace(f.Key, "([a-z])([A-Z])", "$1 $2")), NormaliseHeader(f.Label) }
                    .Concat(f.Aliases.Select(NormaliseHeader)).ToList();
                var index = normalised.FindIndex(h => names.Contains(h));
                if (index >= 0 && !result.ContainsValue(index)) result[f.Key] = index;
            }
            return result;
        }
    }

    // ====================================================================== value parsing (canonical form)

    /// <summary>
    /// Parses source cells into canonical strings: decimals invariant ("-1234.5"), dates "yyyy-MM-dd", date-times
    /// "yyyy-MM-ddTHH:mm:ss" (in the import's declared local timezone), integers invariant. Pure and culture-independent.
    /// </summary>
    public static class FieldParser
    {
        public const string DateFormat = "yyyy-MM-dd";
        public const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

        public static string Pattern(ImportDateFormat format)
        {
            switch (format)
            {
                case ImportDateFormat.YearMonthDay: return "yyyy-MM-dd";
                case ImportDateFormat.DayMonthYearDash: return "dd-MM-yyyy";
                case ImportDateFormat.DayMonthYearSlash: return "dd/MM/yyyy";
                case ImportDateFormat.MonthDayYearSlash: return "MM/dd/yyyy";
                case ImportDateFormat.DayMonthNameYear: return "dd-MMM-yyyy";
                default: throw new ArgumentOutOfRangeException(nameof(format));
            }
        }

        /// <summary>Returns the canonical value, null for an empty cell, or sets <paramref name="error"/>.</summary>
        public static string Parse(FieldType type, string raw, ImportDateFormat format, out string error)
        {
            error = null;
            var text = (raw ?? "").Trim();
            if (text.Length == 0) return null;
            switch (type)
            {
                case FieldType.Text:
                    return text;
                case FieldType.Decimal:
                {
                    var d = ParseDecimal(text);
                    if (d == null) { error = "'" + Short(text) + "' is not an amount"; return null; }
                    return Canonical(d.Value);
                }
                case FieldType.Integer:
                {
                    var d = ParseDecimal(text);
                    if (d == null || d.Value != decimal.Truncate(d.Value) || Math.Abs(d.Value) > int.MaxValue) { error = "'" + Short(text) + "' is not a whole number"; return null; }
                    return ((int)d.Value).ToString(CultureInfo.InvariantCulture);
                }
                case FieldType.Date:
                {
                    var dt = ParseDateTime(text, format, dateOnly: true);
                    if (dt == null) { error = "'" + Short(text) + "' is not a date in the declared format (" + Pattern(format) + ")"; return null; }
                    return dt.Value.ToString(DateFormat, CultureInfo.InvariantCulture);
                }
                case FieldType.DateTime:
                {
                    var dt = ParseDateTime(text, format, dateOnly: false);
                    if (dt == null) { error = "'" + Short(text) + "' is not a date/time in the declared format (" + Pattern(format) + " [HH:mm[:ss]])"; return null; }
                    return dt.Value.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        private static string Short(string text) => text.Length > 40 ? text.Substring(0, 40) + "…" : text;

        public static string Canonical(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

        /// <summary>Amounts: digits with optional grouping commas (Indian or Western), a decimal point, a sign or parentheses.</summary>
        public static decimal? ParseDecimal(string text)
        {
            var t = text.Trim().Replace(" ", "").Replace(" ", "");
            var negative = false;
            if (t.StartsWith("(") && t.EndsWith(")")) { negative = true; t = t.Substring(1, t.Length - 2); }
            if (!Regex.IsMatch(t, "^[-+]?(\\d{1,3}(,\\d{2,3})*|\\d+)(\\.\\d+)?$")) return null;
            if (!decimal.TryParse(t.Replace(",", ""), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d)) return null;
            return negative ? -d : d;
        }

        /// <summary>The declared date pattern, optionally followed by " HH:mm" or " HH:mm:ss"; also the canonical ISO forms (Excel cells).</summary>
        public static DateTime? ParseDateTime(string text, ImportDateFormat format, bool dateOnly)
        {
            var datePattern = Pattern(format);
            var patterns = new List<string> { datePattern, FieldParser.DateFormat, FieldParser.DateTimeFormat };
            if (!dateOnly) patterns.AddRange(new[] { datePattern + " HH:mm", datePattern + " HH:mm:ss", datePattern + " H:mm", datePattern + " H:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm" });
            if (DateTime.TryParseExact(text, patterns.ToArray(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            {
                if (value.Year < 1900 || value.Year > 2200) return null;
                if (dateOnly && value.TimeOfDay != TimeSpan.Zero) return null;
                return value;
            }
            return null;
        }

        public static decimal? Decimal(string canonical) =>
            canonical == null ? (decimal?)null : decimal.Parse(canonical, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

        public static int? Integer(string canonical) => canonical == null ? (int?)null : int.Parse(canonical, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

        public static DateTime? Date(string canonical) =>
            canonical == null ? (DateTime?)null : DateTime.ParseExact(canonical, canonical.Length == 10 ? DateFormat : DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None);
    }

    // ====================================================================== rows

    /// <summary>One accepted source row in canonical form, with its exact source location.</summary>
    public sealed class AnalyticsRow
    {
        public AnalyticsRow(Guid importId, string fileName, string sheet, int rowNumber, IReadOnlyDictionary<string, string> values, string key)
        {
            ImportId = importId; FileName = fileName; Sheet = sheet; RowNumber = rowNumber; Values = values; Key = key;
        }
        public Guid ImportId { get; }
        public string FileName { get; }
        /// <summary>XLSX sheet name; null for CSV.</summary>
        public string Sheet { get; }
        /// <summary>1-based row number in the source file or sheet (the header row counts).</summary>
        public int RowNumber { get; }
        public IReadOnlyDictionary<string, string> Values { get; }
        /// <summary>Transaction key from the dataset's key fields.</summary>
        public string Key { get; }

        public string Text(string field) => Values.TryGetValue(field, out var v) ? v : null;
        public decimal? Decimal(string field) => FieldParser.Decimal(Text(field));
        public decimal Amount(string field) => Decimal(field) ?? 0m;
        public int? Integer(string field) => FieldParser.Integer(Text(field));
        public DateTime? Date(string field) => FieldParser.Date(Text(field));

        public static string KeyOf(DatasetDefinition dataset, IReadOnlyDictionary<string, string> values) =>
            string.Join(" / ", dataset.KeyFields.Select(k => values.TryGetValue(k, out var v) ? v : null).Where(v => !string.IsNullOrEmpty(v)));
    }

    /// <summary>Row-level validation that a single field cannot express.</summary>
    public static class RowRules
    {
        public static string Check(DatasetType type, IReadOnlyDictionary<string, string> values)
        {
            switch (type)
            {
                case DatasetType.JournalLines:
                    var dr = values.TryGetValue("debit", out var d) ? FieldParser.Decimal(d) : null;
                    var cr = values.TryGetValue("credit", out var c) ? FieldParser.Decimal(c) : null;
                    if (dr == null && cr == null) return "A journal line needs a debit or a credit amount.";
                    if ((dr ?? 0) < 0 || (cr ?? 0) < 0) return "Debit and credit amounts must not be negative.";
                    return null;
                case DatasetType.PurchaseOrders:
                case DatasetType.GoodsReceipts:
                    return values.TryGetValue("quantity", out var q) && FieldParser.Decimal(q) < 0 ? "The quantity must not be negative." : null;
                case DatasetType.LoanAccounts:
                    if (values.TryGetValue("emiAmount", out var e) && FieldParser.Decimal(e) <= 0) return "The EMI amount must be more than zero.";
                    return values.TryGetValue("reportedDpd", out var p) && FieldParser.Integer(p) < 0 ? "Days past due must not be negative." : null;
                case DatasetType.LoanSanctions:
                    return values.TryGetValue("sanctionedAmount", out var s) && FieldParser.Decimal(s) <= 0 ? "The sanctioned amount must be more than zero." : null;
                default:
                    return null;
            }
        }
    }
}
