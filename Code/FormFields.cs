using System;
using System.Globalization;

namespace Regtech.Code
{
    /// <summary>Parsing helpers for HTML date and number inputs (shared by pages and user controls).</summary>
    public static class FormFields
    {
        public static DateTime? OptionalDate(string value)
        {
            DateTime date;
            return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date : (DateTime?)null;
        }

        public static string DateText(DateTime? value)
        {
            return value.HasValue ? value.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty;
        }

        public static int? OptionalInt(string value)
        {
            int number;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number) ? number : (int?)null;
        }
    }
}
