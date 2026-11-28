using System;
using System.Collections.Generic;
using System.Linq;
using Regtech.Domain.Entities;

namespace Regtech.Domain.Regulatory
{
    /// <summary>Legal status of a version on a date, derived only from the dates the source states.</summary>
    public enum LegalStatus
    {
        EffectiveDateUnknown = 0,
        NotYetEffective = 1,
        InForce = 2,
        Superseded = 3,
        Repealed = 4
    }

    /// <summary>
    /// Pure date and scope rules. They apply the source's own stated dates and entity scope;
    /// they never infer applicability.
    /// </summary>
    public static class RegulatoryRules
    {
        /// <summary>Last day the version applies: the earlier of its end date and the day before repeal.</summary>
        public static DateTime? LastEffectiveDay(DocumentVersion version, RegulatoryDocument document)
        {
            var end = version.EffectiveTo?.Date;
            if (document.RepealedOn.HasValue)
            {
                var beforeRepeal = document.RepealedOn.Value.Date.AddDays(-1);
                if (end == null || beforeRepeal < end) end = beforeRepeal;
            }
            return end;
        }

        public static LegalStatus StatusOn(DocumentVersion version, RegulatoryDocument document, DateTime date)
        {
            var day = date.Date;
            if (document.RepealedOn.HasValue && day >= document.RepealedOn.Value.Date) return LegalStatus.Repealed;
            if (!version.EffectiveFrom.HasValue) return LegalStatus.EffectiveDateUnknown;
            if (day < version.EffectiveFrom.Value.Date) return LegalStatus.NotYetEffective;
            if (version.EffectiveTo.HasValue && day > version.EffectiveTo.Value.Date) return LegalStatus.Superseded;
            return LegalStatus.InForce;
        }

        public static bool IsInForce(DocumentVersion version, RegulatoryDocument document, DateTime date) =>
            version.Status == VersionStatus.Published && StatusOn(version, document, date) == LegalStatus.InForce;

        /// <summary>
        /// The part of [periodStart, periodEnd] during which the version applies, or null if none.
        /// Unpublished versions and versions without an effective-from date never apply.
        /// </summary>
        public static (DateTime From, DateTime To)? OverlapWithPeriod(
            DocumentVersion version, RegulatoryDocument document, DateTime periodStart, DateTime periodEnd)
        {
            if (version.Status != VersionStatus.Published || !version.EffectiveFrom.HasValue) return null;
            var from = Max(version.EffectiveFrom.Value.Date, periodStart.Date);
            var last = LastEffectiveDay(version, document);
            var to = last.HasValue ? Min(last.Value, periodEnd.Date) : periodEnd.Date;
            return from <= to ? (from, to) : ((DateTime, DateTime)?)null;
        }

        /// <summary>Explicit scope only: a version with no categories applies to no entity.</summary>
        public static bool AppliesToCategory(IEnumerable<EntityCategory> scope, EntityCategory category) =>
            scope != null && scope.Contains(category);

        public static bool RangesOverlap(DateTime aFrom, DateTime? aTo, DateTime bFrom, DateTime? bTo) =>
            aFrom.Date <= (bTo ?? DateTime.MaxValue).Date && bFrom.Date <= (aTo ?? DateTime.MaxValue).Date;

        /// <summary>Official domains for each issuer (https only). "Other" accepts any https host.</summary>
        public static bool IsOfficialSource(Issuer issuer, string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
            var host = uri.Host.ToLowerInvariant();
            switch (issuer)
            {
                case Issuer.ReserveBankOfIndia: return host == "rbi.org.in" || host.EndsWith(".rbi.org.in", StringComparison.Ordinal);
                case Issuer.Icai: return host == "icai.org" || host.EndsWith(".icai.org", StringComparison.Ordinal);
                default: return true;
            }
        }

        private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
        private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    }
}
