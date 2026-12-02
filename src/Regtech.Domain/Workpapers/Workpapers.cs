using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;

namespace Regtech.Domain.Workpapers
{
    // ====================================================================== enums

    public enum ProcedureStatus { Draft = 1, Approved = 2, Retired = 3 }

    public enum SamplingMethod { Full = 1, Random = 2, Judgemental = 3, InquiryObservation = 4 }

    public enum WorkpaperStatus { Draft = 1, Submitted = 2, Reviewed = 3 }

    public enum SampleResult { NotTested = 0, Pass = 1, Exception = 2, NotApplicable = 3 }

    public enum ResultSource { Manual = 1, ValueComparison = 2 }

    public enum ExceptionSeverity { Minor = 1, Major = 2 }

    public enum ExceptionDisposition { Open = 0, RectifiedOnSpot = 1, ReportedToControllingOffice = 2, ReferredForInvestigation = 3, NotAnException = 4 }

    public enum ReviewNoteStatus { Open = 1, Responded = 2, Cleared = 3 }

    public enum WorkpaperOutcome { Incomplete = 0, NoExceptions = 1, ExceptionsNoted = 2 }

    public enum AuditorKind { ExternalFirm = 1, BankStaff = 2, RetiredBankStaff = 3 }

    // ====================================================================== entities

    /// <summary>An organisation's audit procedure. Approved versions are immutable; changes go into a new version with the same code.</summary>
    public class AuditProcedure
    {
        public const int CodeMaxLength = 30;
        public const int AreaMaxLength = 200;
        public const int TitleMaxLength = 300;
        public const int TextMaxLength = 4000;
        public const int SourceMaxLength = 1000;
        public const int ListMaxLength = 100;
        public const int ClauseIdsMaxLength = 400;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public string Code { get; set; }
        public int Version { get; set; }
        public string Area { get; set; }
        public string Title { get; set; }
        public string Objective { get; set; }
        /// <summary>The regulatory or control criterion the result is judged against.</summary>
        public string Criterion { get; set; }
        public string RequiredEvidence { get; set; }
        public string Population { get; set; }
        public SamplingMethod SamplingMethod { get; set; }
        public string TestSteps { get; set; }
        public string ExpectedResult { get; set; }
        public string ExceptionConditions { get; set; }
        public string Limitations { get; set; }
        /// <summary>Where the procedure comes from (direction and para, bank policy), as text.</summary>
        public string SourceNote { get; set; }
        /// <summary>Verified clause ids, comma separated (validated on save).</summary>
        public string ClauseIds { get; set; }
        /// <summary>Audit types (<see cref="AuditType"/> values), comma separated.</summary>
        public string AuditTypes { get; set; }
        /// <summary>Entity categories (<see cref="EntityCategory"/> values), comma separated.</summary>
        public string EntityCategories { get; set; }
        public bool RequiresPhysicalVerification { get; set; }
        /// <summary>Tolerance for expected-versus-observed amount comparisons (0 = exact).</summary>
        public decimal ValueTolerance { get; set; }
        public ProcedureStatus Status { get; set; }
        public bool FromStarter { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string ApprovedByUserId { get; set; }
        public DateTime? RetiredUtc { get; set; }
        public string RetiredByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class Workpaper
    {
        public const int TitleMaxLength = 300;
        public const int TextMaxLength = 4000;
        public const int NarrativeMaxLength = 8000;
        public const int ShortMaxLength = 500;
        public const int ClauseIdsMaxLength = 400;
        public const int MaxSampleItems = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public int Number { get; set; }
        public Guid ProcedureId { get; set; }
        public Guid? ProgrammeStepId { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public string Title { get; set; }

        public string PopulationDescription { get; set; }
        public string PopulationSource { get; set; }
        public int? PopulationSize { get; set; }
        /// <summary>How the preparer checked that the population is complete. Never assumed.</summary>
        public string CompletenessNote { get; set; }

        public SamplingMethod SamplingMethod { get; set; }
        public int? SampleSize { get; set; }
        public int? SampleSeed { get; set; }
        public string SamplingEngineVersion { get; set; }
        public string SamplingRationale { get; set; }
        public DateTime? SampleDrawnUtc { get; set; }
        public string SampleDrawnByUserId { get; set; }

        public string ClauseIds { get; set; }

        /// <summary>The narrative, written or adopted by a human.</summary>
        public string Narrative { get; set; }
        public bool NarrativeAdoptedFromAi { get; set; }
        /// <summary>An approved AI draft narrative. Never counts until a human adopts it.</summary>
        public string AiDraftNarrative { get; set; }
        public Guid? AiDraftApprovalId { get; set; }

        public string PhysicalVerifiedByUserId { get; set; }
        public DateTime? PhysicalVerifiedOn { get; set; }
        public string PhysicalVerificationPlace { get; set; }
        public string PhysicalVerificationNote { get; set; }
        public DateTime? PhysicalVerificationRecordedUtc { get; set; }

        public WorkpaperStatus Status { get; set; }
        public WorkpaperOutcome Outcome { get; set; }
        public int? TestedCount { get; set; }
        public int? ExceptionCount { get; set; }
        public string ResultSha256 { get; set; }
        public string ReturnNote { get; set; }

        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public DateTime? SubmittedUtc { get; set; }
        public string SubmittedByUserId { get; set; }
        public DateTime? ReviewedUtc { get; set; }
        public string ReviewedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class WorkpaperSampleItem
    {
        public const int ReferenceMaxLength = 100;
        public const int NoteMaxLength = 1000;

        public Guid Id { get; set; }
        public Guid WorkpaperId { get; set; }
        public int Sequence { get; set; }
        /// <summary>1-based position in the population (Full and Random); null for hand-picked items.</summary>
        public int? PopulationIndex { get; set; }
        /// <summary>Transaction, account or document reference as recorded by the auditor (synthetic in tests).</summary>
        public string ItemReference { get; set; }
        public decimal? ExpectedAmount { get; set; }
        public decimal? ObservedAmount { get; set; }
        public SampleResult Result { get; set; }
        public ResultSource? ResultSource { get; set; }
        public string Note { get; set; }
        public Guid? EvidenceFileId { get; set; }
        public DateTime? TestedUtc { get; set; }
        public string TestedByUserId { get; set; }
    }

    public class WorkpaperException
    {
        public const int TextMaxLength = 2000;
        public const int ReferenceMaxLength = 200;

        public Guid Id { get; set; }
        public Guid WorkpaperId { get; set; }
        public Guid? SampleItemId { get; set; }
        public string Description { get; set; }
        public ExceptionSeverity Severity { get; set; }
        /// <summary>A suspected irregularity: must be referred for investigation. The system never labels it fraud.</summary>
        public bool SuspectedIrregularity { get; set; }
        public ExceptionDisposition Disposition { get; set; }
        public string DispositionNote { get; set; }
        public string DispositionReference { get; set; }
        public DateTime? DispositionDate { get; set; }
        public string DispositionByUserId { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
    }

    public class WorkpaperEvidenceLink
    {
        public Guid WorkpaperId { get; set; }
        public Guid EvidenceFileId { get; set; }
        public DateTime LinkedUtc { get; set; }
        public string LinkedByUserId { get; set; }
    }

    public class WorkpaperReviewNote
    {
        public const int TextMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid WorkpaperId { get; set; }
        public string Text { get; set; }
        public ReviewNoteStatus Status { get; set; }
        public DateTime RaisedUtc { get; set; }
        public string RaisedByUserId { get; set; }
        public string Response { get; set; }
        public DateTime? RespondedUtc { get; set; }
        public string RespondedByUserId { get; set; }
        public DateTime? ClearedUtc { get; set; }
        public string ClearedByUserId { get; set; }
    }

    /// <summary>The bank's Board / ACB-approved concurrent-audit policy (para 13) as far as the rotation rules need it.</summary>
    public class ConcurrentAuditPolicy
    {
        public const int ReferenceMaxLength = 300;
        public const int NoteMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public string PolicyReference { get; set; }
        public DateTime ApprovedOn { get; set; }
        /// <summary>A gap of at least this many months between assignments ends continuous tenure (bank policy).</summary>
        public int TenureBreakMonths { get; set; }
        public string Note { get; set; }
        public DateTime UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class ConcurrentAuditor
    {
        public const int NameMaxLength = 200;
        public const int NoteMaxLength = 1000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public string Name { get; set; }
        public AuditorKind Kind { get; set; }
        /// <summary>Retired bank staff only (para 18(3) age limit).</summary>
        public DateTime? DateOfBirth { get; set; }
        /// <summary>Bank staff only: the unit they are posted to (para 15 independence).</summary>
        public Guid? HomeBusinessUnitId { get; set; }
        /// <summary>External firm only: a partner of the firm is a director of the bank (para 14).</summary>
        public bool PartnerIsBankDirector { get; set; }
        public string Note { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class AuditorAssignment
    {
        public const int NoteMaxLength = 1000;

        public Guid Id { get; set; }
        public Guid AuditorId { get; set; }
        public Guid BusinessUnitId { get; set; }
        public DateTime StartDate { get; set; }
        /// <summary>Planned or actual end date; null while open-ended.</summary>
        public DateTime? EndDate { get; set; }
        public string Note { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
    }

    // ====================================================================== lists stored as text

    public static class CodeList
    {
        public static IReadOnlyList<int> Parse(string csv) =>
            (csv ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => int.TryParse(x.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : (int?)null)
                .Where(v => v.HasValue).Select(v => v.Value).Distinct().OrderBy(v => v).ToList();

        public static string Format(IEnumerable<int> values)
        {
            var list = values.Distinct().OrderBy(v => v).ToList();
            return list.Count == 0 ? null : string.Join(",", list.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        }
    }

    // ====================================================================== deterministic sampling

    /// <summary>
    /// Seeded, reproducible sample selection. Same population size, sample size and seed give the same items on any machine:
    /// a partial Fisher–Yates shuffle whose random numbers are SHA-256(version | seed | counter), with rejection sampling to
    /// avoid modulo bias. Never uses <see cref="Random"/> (its algorithm is not a stable contract).
    /// </summary>
    public static class SamplingEngine
    {
        public const string Version = "seeded-sha256-1";
        public const int MaxPopulation = 10000000;
        public const int MaxSample = Workpaper.MaxSampleItems;

        /// <summary>Sorted 1-based population positions of the sample.</summary>
        public static IReadOnlyList<int> Select(int populationSize, int sampleSize, int seed)
        {
            if (populationSize < 1 || populationSize > MaxPopulation) throw new ArgumentException("The population size must be 1–" + MaxPopulation + ".");
            if (sampleSize < 1 || sampleSize > MaxSample) throw new ArgumentException("The sample size must be 1–" + MaxSample + ".");
            if (sampleSize > populationSize) throw new ArgumentException("The sample size cannot exceed the population size.");

            var swapped = new Dictionary<int, int>(); // virtual array: position -> value, identity where absent
            int At(int i) => swapped.TryGetValue(i, out var v) ? v : i;
            var picks = new List<int>(sampleSize);
            ulong counter = 0;
            using (var sha = SHA256.Create())
            {
                for (var i = 0; i < sampleSize; i++)
                {
                    var range = (uint)(populationSize - i);               // choose j in [i, populationSize)
                    var j = i + (int)Uniform(sha, seed, ref counter, range);
                    var vi = At(i);
                    var vj = At(j);
                    swapped[i] = vj;
                    swapped[j] = vi;
                    picks.Add(vj + 1);
                }
            }
            picks.Sort();
            return picks;
        }

        public static IReadOnlyList<int> Full(int populationSize)
        {
            if (populationSize < 1 || populationSize > MaxSample) throw new ArgumentException("Full testing supports a population of 1–" + MaxSample + " items; use analytics for larger populations.");
            return Enumerable.Range(1, populationSize).ToList();
        }

        private static uint Uniform(SHA256 sha, int seed, ref ulong counter, uint range)
        {
            var limit = uint.MaxValue - (uint.MaxValue % range); // reject values at or above this to stay unbiased
            while (true)
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(Version + "|" + seed.ToString(CultureInfo.InvariantCulture) + "|" + counter.ToString(CultureInfo.InvariantCulture)));
                counter++;
                var value = (uint)(bytes[0] | bytes[1] << 8 | bytes[2] << 16 | bytes[3] << 24);
                if (value < limit) return value % range;
            }
        }
    }

    // ====================================================================== deterministic results

    public sealed class Conclusion
    {
        public WorkpaperOutcome Outcome { get; set; }
        public int ItemCount { get; set; }
        public int TestedCount { get; set; }
        public int ExceptionCount { get; set; }
        public int NotApplicableCount { get; set; }
        public decimal ExceptionRatePercent { get; set; }
        public string InputsSha256 { get; set; }
        public IReadOnlyList<string> Lines { get; set; }
    }

    public static class WorkpaperRules
    {
        public const string Version = "workpaper-rules-1";

        /// <summary>Pass if |observed − expected| ≤ tolerance, otherwise Exception.</summary>
        public static SampleResult Compare(decimal expected, decimal observed, decimal tolerance)
        {
            if (tolerance < 0) throw new ArgumentException("The tolerance cannot be negative.");
            return Math.Abs(observed - expected) <= tolerance ? SampleResult.Pass : SampleResult.Exception;
        }

        public static string Amount(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);

        /// <summary>The conclusion from the sample results. Deterministic: same items give the same counts and hash.</summary>
        public static Conclusion Conclude(IEnumerable<WorkpaperSampleItem> sampleItems)
        {
            var items = sampleItems.OrderBy(i => i.Sequence).ToList();
            var tested = items.Count(i => i.Result == SampleResult.Pass || i.Result == SampleResult.Exception);
            var exceptions = items.Count(i => i.Result == SampleResult.Exception);
            var na = items.Count(i => i.Result == SampleResult.NotApplicable);
            var untested = items.Count(i => i.Result == SampleResult.NotTested);
            var outcome = items.Count == 0 || untested > 0 || tested == 0 ? WorkpaperOutcome.Incomplete
                : exceptions > 0 ? WorkpaperOutcome.ExceptionsNoted : WorkpaperOutcome.NoExceptions;
            var rate = tested == 0 ? 0m : Math.Round(100m * exceptions / tested, 2, MidpointRounding.AwayFromZero);

            var canonical = new StringBuilder(Version).Append('\n');
            foreach (var i in items)
            {
                canonical.Append(i.Sequence.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(i.PopulationIndex?.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(i.ItemReference).Append('|')
                    .Append(i.ExpectedAmount.HasValue ? Amount(i.ExpectedAmount.Value) : "").Append('|')
                    .Append(i.ObservedAmount.HasValue ? Amount(i.ObservedAmount.Value) : "").Append('|')
                    .Append((int)i.Result).Append('\n');
            }
            var lines = new List<string>
            {
                items.Count + " item(s): " + tested + " tested, " + exceptions + " exception(s), " + na + " not applicable, " + untested + " not yet tested.",
                tested == 0 ? "No item tested." : "Exception rate = " + exceptions + " / " + tested + " = " + rate.ToString("0.00", CultureInfo.InvariantCulture) + " %.",
                outcome == WorkpaperOutcome.Incomplete ? "Incomplete: every item needs a result." : outcome == WorkpaperOutcome.NoExceptions ? "No exceptions noted." : "Exceptions noted."
            };
            return new Conclusion
            {
                Outcome = outcome, ItemCount = items.Count, TestedCount = tested, ExceptionCount = exceptions, NotApplicableCount = na,
                ExceptionRatePercent = rate, InputsSha256 = Sha256(canonical.ToString()), Lines = lines
            };
        }

        /// <summary>Problems with an exception's disposition (empty when it is acceptable for submission).</summary>
        public static IReadOnlyList<string> DispositionProblems(WorkpaperException x)
        {
            var p = new List<string>();
            var label = "Exception '" + Short(x.Description) + "': ";
            switch (x.Disposition)
            {
                case ExceptionDisposition.Open:
                    p.Add(label + "record a disposition."); break;
                case ExceptionDisposition.RectifiedOnSpot:
                    if (x.Severity == ExceptionSeverity.Major) p.Add(label + "a major exception must be reported to the controlling office (para 22), not only rectified on the spot.");
                    if (string.IsNullOrWhiteSpace(x.DispositionNote)) p.Add(label + "say how it was rectified.");
                    break;
                case ExceptionDisposition.ReportedToControllingOffice:
                    if (string.IsNullOrWhiteSpace(x.DispositionReference) || x.DispositionDate == null) p.Add(label + "give the report reference and date.");
                    break;
                case ExceptionDisposition.ReferredForInvestigation:
                    if (string.IsNullOrWhiteSpace(x.DispositionNote) || x.DispositionDate == null) p.Add(label + "say to whom it was referred and when.");
                    break;
                case ExceptionDisposition.NotAnException:
                    if (string.IsNullOrWhiteSpace(x.DispositionNote)) p.Add(label + "give the reason it is not an exception.");
                    break;
            }
            if (x.SuspectedIrregularity && x.Disposition != ExceptionDisposition.ReferredForInvestigation && x.Disposition != ExceptionDisposition.Open)
                p.Add(label + "a suspected irregularity must be referred for investigation (para 24).");
            return p;
        }

        private static string Short(string s) => s == null ? "" : s.Length <= 60 ? s : s.Substring(0, 57) + "...";

        /// <summary>
        /// Text that claims physical verification, counting or inspection took place. AI drafts containing it are refused:
        /// physical verification is recorded only by the auditor who performed it.
        /// </summary>
        public static bool ClaimsPhysicalVerification(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return PhysicalClaim.IsMatch(text);
        }

        private static readonly Regex PhysicalClaim = new Regex(
            @"\bphysical(ly)?\s+(verif|inspect|check|count|examin|exam)|\bverified\s+physically|\b(counted|recounted)\b|\bcash\s+(was\s+|were\s+)?count|\bcount(ing)?\s+of\s+(the\s+)?cash|" +
            @"\b(inspected|examined|visited|sighted)\s+(the\s+)?(securit|collateral|premises|stock|vault|godown|site|asset|propert)|\bsite\s+visit|\bsurprise\s+(check|count|verification)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }

    // ====================================================================== concurrent-auditor rules (para 14, 15, 18)

    public enum RuleSeverity { Violation = 1, Warning = 2, Info = 3 }

    public sealed class RuleResult
    {
        public RuleResult(string code, string para, RuleSeverity severity, string message, DateTime? date = null, bool planned = false, Guid? unitId = null)
        {
            Code = code; Para = para; Severity = severity; Message = message; Date = date; Planned = planned; UnitId = unitId;
        }
        public string Code { get; }
        public string Para { get; }
        public RuleSeverity Severity { get; }
        public string Message { get; }
        /// <summary>The first day on which the limit is exceeded, where there is one.</summary>
        public DateTime? Date { get; }
        /// <summary>The breach falls after the as-of date (a planned end date).</summary>
        public bool Planned { get; }
        public Guid? UnitId { get; }
    }

    public sealed class TenureSpan
    {
        public TenureSpan(DateTime start, DateTime end, bool openEnded) { Start = start; End = end; OpenEnded = openEnded; }
        public DateTime Start { get; }
        /// <summary>Inclusive last day (the as-of date for an open-ended assignment).</summary>
        public DateTime End { get; }
        public bool OpenEnded { get; }
    }

    /// <summary>
    /// Rotation, age and independence rules of the Commercial Banks – Concurrent Audit Directions, 2026. Limits are RBI values,
    /// quoted in <see cref="Source"/>; they apply to commercial banks only (para 3).
    /// </summary>
    public static class ConcurrentAuditRules
    {
        public const string Version = "ca-rules-1";
        public const string Source = "RBI (Commercial Banks – Concurrent Audit) Directions, 2026 (RBI/DoS/2026-27/409, 31 Jul 2026, updated as on 1 Oct 2026)";
        public const int ExternalTenureYears = 5;   // para 18(1)
        public const int UnitTenureYears = 3;       // para 18(2)
        public const int RetiredStaffMaxAge = 70;   // para 18(3)

        public static bool Applies(EntityCategory category) => category == EntityCategory.CommercialBank;

        /// <summary>
        /// Merges assignment periods into continuous spans. Periods whose gap is shorter than <paramref name="breakMonths"/> are
        /// continuous; with no break rule (null) no gap ends continuity, the strictest reading.
        /// </summary>
        public static IReadOnlyList<TenureSpan> Spans(IEnumerable<AuditorAssignment> assignments, int? breakMonths, DateTime asOf)
        {
            var periods = assignments
                .Select(a => new { Start = a.StartDate.Date, End = (a.EndDate ?? asOf).Date, Open = a.EndDate == null })
                .Where(p => p.End >= p.Start)
                .OrderBy(p => p.Start).ThenBy(p => p.End).ToList();
            var spans = new List<TenureSpan>();
            foreach (var p in periods)
            {
                if (spans.Count > 0)
                {
                    var last = spans[spans.Count - 1];
                    var continuous = p.Start <= last.End.AddDays(1) || breakMonths == null || p.Start < last.End.AddDays(1).AddMonths(breakMonths.Value);
                    if (continuous)
                    {
                        spans[spans.Count - 1] = new TenureSpan(last.Start, p.End > last.End ? p.End : last.End, last.OpenEnded || p.Open);
                        continue;
                    }
                }
                spans.Add(new TenureSpan(p.Start, p.End, p.Open));
            }
            return spans;
        }

        /// <summary>The first day on which a span starting on <paramref name="start"/> exceeds <paramref name="years"/> years.</summary>
        public static DateTime FirstDayExceeding(DateTime start, int years) => start.Date.AddYears(years);

        public static IReadOnlyList<RuleResult> Evaluate(EntityCategory category, ConcurrentAuditor auditor, IReadOnlyList<AuditorAssignment> assignments,
            ConcurrentAuditPolicy policy, DateTime asOf)
        {
            var results = new List<RuleResult>();
            asOf = asOf.Date;
            if (!Applies(category))
            {
                results.Add(new RuleResult("CA-N/A", "3", RuleSeverity.Info,
                    "Not evaluated: the Commercial Banks Concurrent Audit Directions apply to commercial banks only (para 3). The directions for " + category + " are not yet in the product."));
                return results;
            }
            var breakMonths = policy?.TenureBreakMonths;
            if (policy == null)
                results.Add(new RuleResult("CA-POLICY", "13", RuleSeverity.Warning,
                    "No Board / ACB-approved concurrent-audit policy is recorded, so no gap between assignments is treated as ending continuous tenure (strictest reading)."));

            if (auditor.Kind == AuditorKind.ExternalFirm)
            {
                if (auditor.PartnerIsBankDirector)
                    results.Add(new RuleResult("CA-14", "14", RuleSeverity.Violation, "A partner of the firm is a director on the bank's board: the firm cannot be appointed concurrent auditor (para 14)."));
                foreach (var span in Spans(assignments, breakMonths, asOf))
                {
                    var first = FirstDayExceeding(span.Start, ExternalTenureYears);
                    if (span.End >= first)
                        results.Add(new RuleResult("CA-18-1", "18(1)", RuleSeverity.Violation,
                            "Continuous tenure with the bank from " + D(span.Start) + " to " + D(span.End) + (span.OpenEnded ? " (open-ended, measured to " + D(asOf) + ")" : "")
                            + " exceeds " + ExternalTenureYears + " years from " + D(first) + " (para 18(1)).", first, first > asOf));
                }
            }

            foreach (var unit in assignments.GroupBy(a => a.BusinessUnitId).OrderBy(g => g.Min(a => a.StartDate)))
            {
                foreach (var span in Spans(unit, breakMonths, asOf))
                {
                    var first = FirstDayExceeding(span.Start, UnitTenureYears);
                    if (span.End >= first)
                        results.Add(new RuleResult("CA-18-2", "18(2)", RuleSeverity.Violation,
                            "With the same branch / unit from " + D(span.Start) + " to " + D(span.End) + (span.OpenEnded ? " (open-ended, measured to " + D(asOf) + ")" : "")
                            + ": more than " + UnitTenureYears + " years from " + D(first) + " (para 18(2)).", first, first > asOf, unit.Key));
                }
            }

            if (auditor.Kind == AuditorKind.RetiredBankStaff)
            {
                if (auditor.DateOfBirth == null)
                {
                    results.Add(new RuleResult("CA-18-3", "18(3)", RuleSeverity.Violation, "Date of birth is required for retired staff to check the age limit (para 18(3))."));
                }
                else
                {
                    var limit = auditor.DateOfBirth.Value.Date.AddYears(RetiredStaffMaxAge); // the 70th birthday
                    var firstOver = limit.AddDays(1);
                    var lastDay = assignments.Count == 0 ? (DateTime?)null : assignments.Max(a => (a.EndDate ?? asOf).Date);
                    if (lastDay != null && lastDay.Value >= firstOver)
                        results.Add(new RuleResult("CA-18-3", "18(3)", RuleSeverity.Violation,
                            "Assigned until " + D(lastDay.Value) + ", after the age of " + RetiredStaffMaxAge + " was exceeded on " + D(firstOver) + " (para 18(3)).", firstOver, firstOver > asOf));
                }
            }

            if (auditor.Kind == AuditorKind.BankStaff)
            {
                if (auditor.HomeBusinessUnitId == null)
                    results.Add(new RuleResult("CA-15", "15", RuleSeverity.Warning, "Record the staff member's home unit so independence from the audited unit can be checked (para 15)."));
                else if (assignments.Any(a => a.BusinessUnitId == auditor.HomeBusinessUnitId))
                    results.Add(new RuleResult("CA-15", "15", RuleSeverity.Violation, "Assigned to their own unit: concurrent audit staff must be independent of the branch / unit audited (para 15).", null, false, auditor.HomeBusinessUnitId));
            }
            return results;
        }

        private static string D(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    // ====================================================================== para 11 starter

    public sealed class StarterProcedure
    {
        public StarterProcedure(int item, string area, string steps, bool physical) { Item = item; Area = area; Steps = steps; Physical = physical; }
        public int Item { get; }
        public string Code => "CA-11-" + Item.ToString("00", CultureInfo.InvariantCulture);
        public string Area { get; }
        /// <summary>The sub-points para 11 lists for the area, as headings for the test steps.</summary>
        public string Steps { get; }
        public bool Physical { get; }
        public string Source => ConcurrentAuditRules.Source + ", para 11(" + Item + "). Area and sub-points paraphrased from the official HTML page read on 2026-11-29; check the wording against the text before approval.";
    }

    /// <summary>
    /// The 14 minimum areas of para 11. Only the area and the sub-points RBI lists are given; objective, criterion, population,
    /// expected result, exception conditions and limitations are deliberately empty and must be written by the bank's auditors.
    /// </summary>
    public static class ConcurrentAuditStarter
    {
        public static readonly IReadOnlyList<StarterProcedure> Procedures = new[]
        {
            new StarterProcedure(1, "Cash transactions", "Cover cash transactions, including physical verification of cash.", true),
            new StarterProcedure(2, "Loans and advances", "Cover: physical verification of securities; adherence to sanction delegation; creation of security interest; verification of end use of funds; monitoring of accounts with excess drawings; monitoring of projects.", true),
            new StarterProcedure(3, "KYC / AML compliance", "Cover: transaction monitoring in accounts; FATCA and CRS compliance; monitoring of new accounts and staff accounts; reporting of CTR and STR.", false),
            new StarterProcedure(4, "Remittances and bills for collection", "Cover remittances and bills for collection, including SWIFT transactions, and monitoring of overdue bill statements.", false),
            new StarterProcedure(5, "Housekeeping", "Cover: reconciliation of accounts; monitoring of General Ledger, Subsidiary General Ledger and parking accounts; opening of internal accounts.", false),
            new StarterProcedure(6, "Treasury operations", "Cover treasury operations.", false),
            new StarterProcedure(7, "Non-fund-based business", "Cover non-fund-based business.", false),
            new StarterProcedure(8, "Foreign exchange transactions", "Cover foreign exchange transactions.", false),
            new StarterProcedure(9, "Clearing transactions", "Cover clearing transactions.", false),
            new StarterProcedure(10, "Merchant banking business", "Cover verification of merchant banking business.", false),
            new StarterProcedure(11, "Credit card and debit card business", "Cover verification of credit card and debit card business.", false),
            new StarterProcedure(12, "Conduct of employees", "Cover conduct of employees.", false),
            new StarterProcedure(13, "Mis-selling of products", "Cover mis-selling of products.", false),
            new StarterProcedure(14, "Compliance with RBI directions and internal policies", "Cover compliance with RBI directions and the bank's internal policies.", false)
        };
    }
}
