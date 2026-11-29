using System;
using System.Linq;
using System.Text.RegularExpressions;
using Regtech.Domain.Evidence;
using Regtech.Domain.Organisations;

namespace Regtech.Code
{
    /// <summary>Human-readable labels for enum values and dates.</summary>
    public static class Display
    {
        private static readonly Regex WordBoundary = new Regex("(?<=[a-z])(?=[A-Z])", RegexOptions.CultureInvariant);

        public static string Name(object value)
        {
            if (value == null) return string.Empty;
            var text = value.ToString();
            switch (text)
            {
                case "Nbfc": return "NBFC";
                case "Icai": return "ICAI";
                case "ReserveBankOfIndia": return "Reserve Bank of India";
                case "HumanAuthored": return "Human-authored";
                case "RuleBasedSuggestion": return "Rule-based suggestion (draft)";
                case "AiSuggestion": return "AI suggestion (draft)";
                case "NoTextLayer": return "No text layer (scanned?)";
                case "RiskBasedInternalAudit": return "Risk-based internal audit (RBIA)";
                case "Pdf": return "PDF";
                case "Docx": return "Word (DOCX)";
                case "Xlsx": return "Excel (XLSX)";
                case "Xls": return "Excel 97-2003 (XLS)";
                case "Csv": return "CSV";
                case "Png": return "PNG image";
                case "Jpeg": return "JPEG image";
                case "ScanFailed": return "Scan failed";
                case "NotScanned": return "Not scanned";
                default: return WordBoundary.Replace(text, " ");
            }
        }

        public static string Roles(object value)
        {
            if (!(value is OrganisationRole)) return string.Empty;
            var roles = (OrganisationRole)value;
            return string.Join(", ", ((OrganisationRole[])Enum.GetValues(typeof(OrganisationRole)))
                .Where(r => r != OrganisationRole.None && (roles & r) != 0).Select(r => Name(r)));
        }

        /// <summary>Comma-separated display names, or the given text when empty.</summary>
        public static string List(System.Collections.IEnumerable values, string whenEmpty = "None")
        {
            var names = values == null ? new string[0] : values.Cast<object>().Select(Name).ToArray();
            return names.Length == 0 ? whenEmpty : string.Join(", ", names);
        }

        public static string Date(object value)
        {
            return value is DateTime ? ((DateTime)value).ToString("dd MMM yyyy") : string.Empty;
        }

        public static string DateTimeUtc(object value)
        {
            return value is DateTime ? ((DateTime)value).ToString("dd MMM yyyy HH:mm") + " UTC" : string.Empty;
        }

        public static string Bytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            return (bytes / 1024.0 / 1024.0).ToString("0.#") + " MB";
        }

        public static string Period(DateTime? from, DateTime? to)
        {
            if (!from.HasValue && !to.HasValue) return string.Empty;
            return (from.HasValue ? Date(from.Value) : "…") + " – " + (to.HasValue ? Date(to.Value) : "…");
        }

        /// <summary>Bootstrap badge classes for an evidence status: problems in red/amber, done in green.</summary>
        public static string EvidenceCss(EvidenceDisplayStatus status)
        {
            switch (status)
            {
                case EvidenceDisplayStatus.Overdue:
                case EvidenceDisplayStatus.Unreadable:
                case EvidenceDisplayStatus.Rejected: return "bg-danger";
                case EvidenceDisplayStatus.PartiallyReceived:
                case EvidenceDisplayStatus.Requested: return "bg-warning text-dark";
                case EvidenceDisplayStatus.NeedsReview:
                case EvidenceDisplayStatus.Received:
                case EvidenceDisplayStatus.Processing: return "bg-info text-dark";
                case EvidenceDisplayStatus.Accepted: return "bg-success";
                default: return "bg-secondary";
            }
        }

        public static string FileCss(FileProcessingStatus status)
        {
            switch (status)
            {
                case FileProcessingStatus.Readable: return "bg-success";
                case FileProcessingStatus.Unreadable:
                case FileProcessingStatus.Quarantined: return "bg-danger";
                default: return "bg-info text-dark";
            }
        }
    }
}
