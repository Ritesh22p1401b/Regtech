using System;
using System.Linq;
using System.Text.RegularExpressions;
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
    }
}
