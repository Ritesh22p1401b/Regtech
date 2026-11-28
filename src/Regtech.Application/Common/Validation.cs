using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Regtech.Application.Common
{
    /// <summary>Collects validation errors and throws them together.</summary>
    internal sealed class Validation
    {
        private static readonly Regex Jurisdiction = new Regex("^[A-Z]{2}$", RegexOptions.CultureInvariant);
        private static readonly Regex Email = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);
        private readonly List<string> _errors = new List<string>();

        public static string Clean(string value)
        {
            var trimmed = value?.Trim();
            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }

        public Validation Required(string value, string field, int maxLength)
        {
            if (value == null) _errors.Add(field + " is required.");
            else if (value.Length > maxLength) _errors.Add(field + " must be " + maxLength + " characters or fewer.");
            return this;
        }

        public Validation Optional(string value, string field, int maxLength)
        {
            if (value != null && value.Length > maxLength) _errors.Add(field + " must be " + maxLength + " characters or fewer.");
            return this;
        }

        public Validation JurisdictionCode(string value)
        {
            if (value == null || !Jurisdiction.IsMatch(value)) _errors.Add("Jurisdiction must be a two-letter ISO country code (for example IN).");
            return this;
        }

        public Validation EmailAddress(string value)
        {
            if (value == null || value.Length > 256 || !Email.IsMatch(value)) _errors.Add("A valid email address is required.");
            return this;
        }

        public Validation Defined<TEnum>(TEnum value, string field) where TEnum : struct
        {
            if (!Enum.IsDefined(typeof(TEnum), value)) _errors.Add(field + " is not valid.");
            return this;
        }

        public Validation Check(bool condition, string error)
        {
            if (!condition) _errors.Add(error);
            return this;
        }

        public void ThrowIfInvalid()
        {
            if (_errors.Count > 0) throw new ValidationFailedException(_errors);
        }
    }
}
