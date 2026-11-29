using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Regtech.Domain.Entities;

namespace Regtech.Domain.Risk
{
    public enum RiskLevel { Low = 1, Medium = 2, High = 3 }

    /// <summary>The five overall ratings named in the RBI IAF Directions 2026 (paras 17 and 26).</summary>
    public enum OverallRating { Low = 1, Medium = 2, High = 3, VeryHigh = 4, ExtremelyHigh = 5 }

    public enum RiskTrend { Stable = 1, Increasing = 2, Decreasing = 3 }

    public enum MethodologyBasis
    {
        /// <summary>Seeded from the RBI (Commercial Banks – Internal Audit Function) Directions, 2026. Commercial banks only.</summary>
        RbiIafDirections2026 = 1,
        /// <summary>The bank's own approved policy; nothing is seeded from a regulation.</summary>
        BankPolicy = 2
    }

    public enum MethodologyStatus { Draft = 1, Submitted = 2, Approved = 3, Superseded = 4 }

    public enum UniverseItemKind { Branch = 1, BusinessUnit = 2, Product = 3, Process = 4, Function = 5, Activity = 6 }

    public enum ControlType { Preventive = 1, Detective = 2, Corrective = 3 }

    public enum ControlNature { Manual = 1, Automated = 2, ItDependentManual = 3 }

    public enum ControlStatus { Draft = 1, Approved = 2, Retired = 3 }

    public enum FindingRating { Low = 1, Medium = 2, High = 3 }

    public enum PriorFindingStatus { Open = 1, Closed = 2 }

    public enum AssessmentStatus { Draft = 1, Submitted = 2, Approved = 3, Superseded = 4 }

    public enum OverrideStatus { None = 0, Pending = 1, Approved = 2, Rejected = 3 }

    public enum PlanStatus { Draft = 1, Submitted = 2, Published = 3 }

    public enum ProgrammeStatus { Draft = 1, Approved = 2 }

    // ====================================================================== entities

    public class RiskMethodology
    {
        public const int NameMaxLength = 200;
        public const int SourceMaxLength = 1000;
        public const int ReferenceMaxLength = 300;
        public const int NoteMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public int VersionNumber { get; set; }
        public string Name { get; set; }
        public MethodologyBasis Basis { get; set; }
        /// <summary>Regulatory and policy sources with paragraph references, as text.</summary>
        public string SourceReference { get; set; }
        public DateTime? SourceEffectiveFrom { get; set; }
        public decimal? InherentLowMax { get; set; }
        public decimal? InherentMediumMax { get; set; }
        public decimal? ControlLowMax { get; set; }
        public decimal? ControlMediumMax { get; set; }
        public int DesignWeight { get; set; }
        public int OperatingWeight { get; set; }
        public int UntestedOperatingScore { get; set; }
        public int? MaxIntervalMonths { get; set; }
        public int? FrequencyLowMonths { get; set; }
        public int? FrequencyMediumMonths { get; set; }
        public int? FrequencyHighMonths { get; set; }
        public int? FrequencyVeryHighMonths { get; set; }
        public int? FrequencyExtremelyHighMonths { get; set; }
        public MethodologyStatus Status { get; set; }
        /// <summary>SHA-256 of the canonical methodology, fixed on approval.</summary>
        public string MethodologySha256 { get; set; }
        public string BoardApprovalReference { get; set; }
        public DateTime? BoardApprovalDate { get; set; }
        public string DecisionNote { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? SubmittedUtc { get; set; }
        public string SubmittedByUserId { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string ApprovedByUserId { get; set; }
        public byte[] RowVersion { get; set; }

        public int? FrequencyFor(OverallRating rating)
        {
            switch (rating)
            {
                case OverallRating.Low: return FrequencyLowMonths;
                case OverallRating.Medium: return FrequencyMediumMonths;
                case OverallRating.High: return FrequencyHighMonths;
                case OverallRating.VeryHigh: return FrequencyVeryHighMonths;
                default: return FrequencyExtremelyHighMonths;
            }
        }
    }

    public class MethodologyFactor
    {
        public const int NameMaxLength = 200;
        public const int GuidanceMaxLength = 1000;
        public const int SourceMaxLength = 300;

        public Guid Id { get; set; }
        public Guid MethodologyId { get; set; }
        public int Sequence { get; set; }
        public string Name { get; set; }
        public string Guidance { get; set; }
        public int Weight { get; set; }
        public string SourceReference { get; set; }
    }

    public class MatrixCell
    {
        public const int LabelMaxLength = 4;
        public const int ExplanationMaxLength = 500;

        public Guid MethodologyId { get; set; }
        public RiskLevel Inherent { get; set; }
        public RiskLevel Control { get; set; }
        public string Label { get; set; }
        public OverallRating Rating { get; set; }
        public string Explanation { get; set; }
        /// <summary>100 per cent transaction testing is required in this cell.</summary>
        public bool FullTesting { get; set; }
        /// <summary>An increasing trend escalates this cell (immediate attention; consider 100 per cent testing).</summary>
        public bool EscalateOnIncreasingTrend { get; set; }
        /// <summary>Consider transaction testing with an element of surprise.</summary>
        public bool SurpriseTesting { get; set; }
    }

    public class AuditUniverseItem
    {
        public const int CodeMaxLength = 50;
        public const int NameMaxLength = 200;
        public const int DescriptionMaxLength = 2000;
        public const int OwnerMaxLength = 200;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public Guid? BusinessUnitId { get; set; }
        public UniverseItemKind Kind { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string RiskOwner { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    /// <summary>A risk register entry. The RM rating belongs to the Risk Management function, not to internal audit (para 13).</summary>
    public class RiskRegisterEntry
    {
        public const int TitleMaxLength = 200;
        public const int TextMaxLength = 2000;
        public const int CategoryMaxLength = 100;
        public const int OwnerMaxLength = 200;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public Guid UniverseItemId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string RiskOwner { get; set; }
        public RiskLevel? RmRating { get; set; }
        public string RmNote { get; set; }
        public DateTime? RmRatedUtc { get; set; }
        public string RmRatedByUserId { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class ControlDefinition
    {
        public const int CodeMaxLength = 50;
        public const int TitleMaxLength = 200;
        public const int TextMaxLength = 2000;
        public const int ShortMaxLength = 200;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public ControlType ControlType { get; set; }
        public ControlNature Nature { get; set; }
        public string Frequency { get; set; }
        public string Owner { get; set; }
        public string SourceReference { get; set; }
        public ControlStatus Status { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string ApprovedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class RiskControlLink
    {
        public Guid RiskEntryId { get; set; }
        public Guid ControlId { get; set; }
    }

    public class PriorFinding
    {
        public const int ReferenceMaxLength = 100;
        public const int TitleMaxLength = 300;
        public const int SourceMaxLength = 300;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid UniverseItemId { get; set; }
        public string Reference { get; set; }
        public string Title { get; set; }
        public FindingRating Rating { get; set; }
        public DateTime ReportedOn { get; set; }
        public PriorFindingStatus Status { get; set; }
        public DateTime? ClosedOn { get; set; }
        public string Source { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
    }

    public class AuditCoverage
    {
        public const int NoteMaxLength = 500;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid UniverseItemId { get; set; }
        public Guid? EngagementId { get; set; }
        public DateTime PeriodFrom { get; set; }
        public DateTime PeriodTo { get; set; }
        public DateTime CompletedOn { get; set; }
        public string Note { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
    }

    public class RiskAssessment
    {
        public const int TextMaxLength = 4000;
        public const int ReasonMaxLength = 2000;
        public const int ExplanationMaxLength = 8000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public Guid UniverseItemId { get; set; }
        public Guid MethodologyId { get; set; }
        public AssessmentStatus Status { get; set; }
        public DateTime AsOfDate { get; set; }
        public RiskTrend Trend { get; set; }
        public int? DesignScore { get; set; }
        /// <summary>Null when operating effectiveness has not been tested.</summary>
        public int? OperatingScore { get; set; }
        public string Rationale { get; set; }

        // Calculated (RbiaEngine); recomputed on every save while a draft, fixed once submitted.
        public string EngineVersion { get; set; }
        public string MethodologySha256 { get; set; }
        public string InputsSha256 { get; set; }
        public decimal? InherentScore { get; set; }
        public RiskLevel? InherentLevel { get; set; }
        public decimal? ControlScore { get; set; }
        public RiskLevel? ControlLevel { get; set; }
        public string CellLabel { get; set; }
        public OverallRating? CalculatedRating { get; set; }
        public bool Escalated { get; set; }
        public bool FullTesting { get; set; }
        public string Explanation { get; set; }

        public OverallRating? OverrideRating { get; set; }
        public string OverrideReason { get; set; }
        public OverrideStatus OverrideStatus { get; set; }
        public string OverrideProposedByUserId { get; set; }
        public string OverrideDecidedByUserId { get; set; }
        public DateTime? OverrideDecidedUtc { get; set; }
        public string OverrideDecisionNote { get; set; }

        public string ReturnNote { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? SubmittedUtc { get; set; }
        public string SubmittedByUserId { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string ApprovedByUserId { get; set; }
        public Guid? SupersededByAssessmentId { get; set; }
        public byte[] RowVersion { get; set; }

        /// <summary>The rating the plan uses: an approved override, otherwise the calculated rating.</summary>
        public OverallRating? EffectiveRating =>
            OverrideStatus == OverrideStatus.Approved && OverrideRating != null ? OverrideRating : CalculatedRating;
    }

    public class AssessmentScore
    {
        public const int NoteMaxLength = 1000;

        public Guid AssessmentId { get; set; }
        public Guid FactorId { get; set; }
        public int Score { get; set; }
        public string Note { get; set; }
    }

    public class AuditPlan
    {
        public const int TitleMaxLength = 200;
        public const int ReferenceMaxLength = 300;
        public const int NoteMaxLength = 2000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid RegulatedEntityId { get; set; }
        public string Title { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public PlanStatus Status { get; set; }
        public Guid? MethodologyId { get; set; }
        public DateTime? GeneratedUtc { get; set; }
        public string BoardApprovalReference { get; set; }
        public DateTime? BoardApprovalDate { get; set; }
        public string DecisionNote { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? SubmittedUtc { get; set; }
        public string SubmittedByUserId { get; set; }
        public DateTime? PublishedUtc { get; set; }
        public string PublishedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class AuditPlanItem
    {
        public const int RationaleMaxLength = 1000;
        public const int NoteMaxLength = 500;

        public Guid Id { get; set; }
        public Guid PlanId { get; set; }
        public Guid UniverseItemId { get; set; }
        public Guid? AssessmentId { get; set; }
        public int Sequence { get; set; }
        public OverallRating? Rating { get; set; }
        public string CellLabel { get; set; }
        public DateTime? DueDate { get; set; }
        public int Quarter { get; set; }
        public bool Included { get; set; }
        public string Rationale { get; set; }
        public string ChangeNote { get; set; }
    }

    public class AuditProgramme
    {
        public const int TitleMaxLength = 200;
        public const int TextMaxLength = 4000;

        public Guid Id { get; set; }
        public Guid OrganisationId { get; set; }
        public Guid EngagementId { get; set; }
        public string Title { get; set; }
        public string Objectives { get; set; }
        public ProgrammeStatus Status { get; set; }
        public Guid? SourceAgentApprovalId { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? ApprovedUtc { get; set; }
        public string ApprovedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class AuditProgrammeStep
    {
        public const int AreaMaxLength = 200;
        public const int ProcedureMaxLength = 2000;
        public const int EvidenceMaxLength = 1000;
        public const int ClauseIdsMaxLength = 400;

        public Guid Id { get; set; }
        public Guid ProgrammeId { get; set; }
        public int Sequence { get; set; }
        public string Area { get; set; }
        public string Procedure { get; set; }
        public string ExpectedEvidence { get; set; }
        public Guid? UniverseItemId { get; set; }
        public Guid? RiskEntryId { get; set; }
        public Guid? ControlId { get; set; }
        /// <summary>Verified clause ids, comma separated (validated on save).</summary>
        public string ClauseIds { get; set; }
    }

    // ====================================================================== deterministic engine

    public sealed class EngineFactor
    {
        public EngineFactor(Guid id, string name, int weight) { Id = id; Name = name; Weight = weight; }
        public Guid Id { get; }
        public string Name { get; }
        public int Weight { get; }
    }

    public sealed class EngineCell
    {
        public EngineCell(RiskLevel inherent, RiskLevel control, string label, OverallRating rating, bool fullTesting, bool escalateOnIncreasing, bool surprise)
        {
            Inherent = inherent; Control = control; Label = label; Rating = rating;
            FullTesting = fullTesting; EscalateOnIncreasingTrend = escalateOnIncreasing; SurpriseTesting = surprise;
        }
        public RiskLevel Inherent { get; }
        public RiskLevel Control { get; }
        public string Label { get; }
        public OverallRating Rating { get; }
        public bool FullTesting { get; }
        public bool EscalateOnIncreasingTrend { get; }
        public bool SurpriseTesting { get; }
    }

    /// <summary>Everything the formula depends on. Its canonical text is hashed into the formula version.</summary>
    public sealed class EngineMethodology
    {
        public IReadOnlyList<EngineFactor> Factors { get; set; } = new EngineFactor[0];
        public IReadOnlyList<EngineCell> Cells { get; set; } = new EngineCell[0];
        public decimal InherentLowMax { get; set; }
        public decimal InherentMediumMax { get; set; }
        public decimal ControlLowMax { get; set; }
        public decimal ControlMediumMax { get; set; }
        public int DesignWeight { get; set; }
        public int OperatingWeight { get; set; }
        public int UntestedOperatingScore { get; set; }

        public string Canonical()
        {
            var sb = new StringBuilder().Append("engine=").Append(RbiaEngine.Version).Append('\n');
            foreach (var f in Factors.OrderBy(f => f.Id)) sb.Append("factor=").Append(f.Id.ToString("D")).Append('|').Append(f.Weight.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("inherent=").Append(Num(InherentLowMax)).Append('|').Append(Num(InherentMediumMax)).Append('\n');
            sb.Append("control=").Append(Num(ControlLowMax)).Append('|').Append(Num(ControlMediumMax)).Append('\n');
            sb.Append("weights=").Append(DesignWeight).Append('|').Append(OperatingWeight).Append('|').Append(UntestedOperatingScore).Append('\n');
            foreach (var c in Cells.OrderBy(c => (int)c.Inherent).ThenBy(c => (int)c.Control))
                sb.Append("cell=").Append((int)c.Inherent).Append('|').Append((int)c.Control).Append('|').Append(c.Label).Append('|').Append((int)c.Rating)
                  .Append('|').Append(c.FullTesting ? 1 : 0).Append(c.EscalateOnIncreasingTrend ? 1 : 0).Append(c.SurpriseTesting ? 1 : 0).Append('\n');
            return sb.ToString();
        }

        public string Sha256() => RbiaEngine.Sha256(Canonical());

        internal static string Num(decimal d) => d.ToString("0.00", CultureInfo.InvariantCulture);
    }

    public sealed class EngineInput
    {
        public IReadOnlyDictionary<Guid, int> Scores { get; set; } = new Dictionary<Guid, int>();
        public int DesignScore { get; set; }
        public int? OperatingScore { get; set; }
        public RiskTrend Trend { get; set; }
    }

    public sealed class EngineResult
    {
        public string EngineVersion { get; set; }
        public string MethodologySha256 { get; set; }
        public string InputsSha256 { get; set; }
        public decimal InherentScore { get; set; }
        public RiskLevel InherentLevel { get; set; }
        public decimal ControlScore { get; set; }
        public RiskLevel ControlLevel { get; set; }
        public string CellLabel { get; set; }
        public OverallRating Rating { get; set; }
        public bool Escalated { get; set; }
        public bool FullTesting { get; set; }
        public bool SurpriseTesting { get; set; }
        public IReadOnlyList<string> Explanation { get; set; }
    }

    /// <summary>
    /// The RBIA risk-matrix calculation. Pure and deterministic: integer inputs, decimal arithmetic, one rounding rule,
    /// no clock, no randomness and no culture dependence. AI never calls this with its own numbers.
    /// </summary>
    public static class RbiaEngine
    {
        public const string Version = "rbia-matrix-1";
        public const int MinScore = 1, MaxScore = 5, MinWeight = 1, MaxWeight = 10;

        public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        public static RiskLevel Level(decimal score, decimal lowMax, decimal mediumMax) =>
            score <= lowMax ? RiskLevel.Low : score <= mediumMax ? RiskLevel.Medium : RiskLevel.High;

        /// <summary>Problems that stop a methodology being used (empty when it is complete and consistent).</summary>
        public static IReadOnlyList<string> Problems(EngineMethodology m)
        {
            var p = new List<string>();
            if (m.Factors.Count == 0) p.Add("At least one inherent-risk factor is required.");
            if (m.Factors.Any(f => f.Weight < MinWeight || f.Weight > MaxWeight)) p.Add("Factor weights must be whole numbers from 1 to 10.");
            if (!(MinScore <= m.InherentLowMax && m.InherentLowMax < m.InherentMediumMax && m.InherentMediumMax < MaxScore))
                p.Add("Inherent thresholds must satisfy 1 ≤ low max < medium max < 5.");
            if (!(MinScore <= m.ControlLowMax && m.ControlLowMax < m.ControlMediumMax && m.ControlMediumMax < MaxScore))
                p.Add("Control-risk thresholds must satisfy 1 ≤ low max < medium max < 5.");
            if (m.DesignWeight < 0 || m.OperatingWeight < 0 || m.DesignWeight + m.OperatingWeight == 0 || m.DesignWeight > MaxWeight || m.OperatingWeight > MaxWeight)
                p.Add("Design and operating weights must be 0–10 and not both 0.");
            if (m.UntestedOperatingScore < MinScore || m.UntestedOperatingScore > MaxScore) p.Add("The untested operating score must be 1–5.");
            foreach (RiskLevel i in Enum.GetValues(typeof(RiskLevel)))
                foreach (RiskLevel c in Enum.GetValues(typeof(RiskLevel)))
                    if (m.Cells.Count(x => x.Inherent == i && x.Control == c) != 1) p.Add("The matrix needs exactly one cell for inherent " + i + " × control " + c + ".");
            return p;
        }

        public static EngineResult Calculate(EngineMethodology m, EngineInput input)
        {
            var problems = Problems(m);
            if (problems.Count > 0) throw new ArgumentException(string.Join(" ", problems));
            foreach (var f in m.Factors)
            {
                if (!input.Scores.TryGetValue(f.Id, out var s)) throw new ArgumentException("No score for factor '" + f.Name + "'.");
                if (s < MinScore || s > MaxScore) throw new ArgumentException("Scores must be 1–5 ('" + f.Name + "').");
            }
            if (input.Scores.Keys.Any(k => m.Factors.All(f => f.Id != k))) throw new ArgumentException("A score refers to a factor that is not in the methodology.");
            if (input.DesignScore < MinScore || input.DesignScore > MaxScore) throw new ArgumentException("The design-effectiveness score must be 1–5.");
            if (input.OperatingScore != null && (input.OperatingScore < MinScore || input.OperatingScore > MaxScore)) throw new ArgumentException("The operating-effectiveness score must be 1–5.");

            var lines = new List<string>();
            long weighted = 0, weights = 0;
            foreach (var f in m.Factors)
            {
                var s = input.Scores[f.Id];
                weighted += (long)f.Weight * s;
                weights += f.Weight;
                lines.Add("Inherent factor '" + f.Name + "': score " + s + " × weight " + f.Weight + " = " + (f.Weight * s) + ".");
            }
            var inherent = Round((decimal)weighted / weights);
            var inherentLevel = Level(inherent, m.InherentLowMax, m.InherentMediumMax);
            lines.Add("Inherent score = " + weighted + " / " + weights + " = " + EngineMethodology.Num(inherent) + " → " + inherentLevel
                + " (low ≤ " + EngineMethodology.Num(m.InherentLowMax) + ", medium ≤ " + EngineMethodology.Num(m.InherentMediumMax) + ").");

            var operating = input.OperatingScore ?? m.UntestedOperatingScore;
            if (input.OperatingScore == null) lines.Add("Operating effectiveness not tested: the methodology's untested score " + m.UntestedOperatingScore + " applies.");
            var effectiveness = (decimal)(m.DesignWeight * input.DesignScore + m.OperatingWeight * operating) / (m.DesignWeight + m.OperatingWeight);
            var control = Round(6m - effectiveness);
            var controlLevel = Level(control, m.ControlLowMax, m.ControlMediumMax);
            lines.Add("Control effectiveness = (" + m.DesignWeight + " × design " + input.DesignScore + " + " + m.OperatingWeight + " × operating " + operating + ") / "
                + (m.DesignWeight + m.OperatingWeight) + "; control-risk score = 6 − effectiveness = " + EngineMethodology.Num(control) + " → " + controlLevel
                + " (low ≤ " + EngineMethodology.Num(m.ControlLowMax) + ", medium ≤ " + EngineMethodology.Num(m.ControlMediumMax) + ").");

            var cell = m.Cells.Single(c => c.Inherent == inherentLevel && c.Control == controlLevel);
            var escalated = cell.EscalateOnIncreasingTrend && input.Trend == RiskTrend.Increasing;
            lines.Add("Matrix cell " + cell.Label + " (inherent " + inherentLevel + " × control " + controlLevel + ") → " + cell.Rating + ".");
            if (cell.FullTesting) lines.Add("Cell " + cell.Label + " requires 100 per cent transaction testing.");
            if (escalated) lines.Add("Trend is increasing in cell " + cell.Label + ": immediate audit attention; consider 100 per cent transaction testing.");
            if (cell.SurpriseTesting) lines.Add("Consider transaction testing with an element of surprise.");
            lines.Add("Trend: " + input.Trend + ".");

            var inputs = new StringBuilder();
            foreach (var kv in input.Scores.OrderBy(k => k.Key)) inputs.Append(kv.Key.ToString("D")).Append('=').Append(kv.Value).Append('\n');
            inputs.Append("design=").Append(input.DesignScore).Append("\noperating=").Append(input.OperatingScore?.ToString(CultureInfo.InvariantCulture) ?? "untested")
                  .Append("\ntrend=").Append((int)input.Trend).Append('\n');

            return new EngineResult
            {
                EngineVersion = Version,
                MethodologySha256 = m.Sha256(),
                InputsSha256 = Sha256(inputs.ToString()),
                InherentScore = inherent, InherentLevel = inherentLevel,
                ControlScore = control, ControlLevel = controlLevel,
                CellLabel = cell.Label, Rating = cell.Rating,
                Escalated = escalated, FullTesting = cell.FullTesting, SurpriseTesting = cell.SurpriseTesting,
                Explanation = lines
            };
        }

        /// <summary>Months between audits: the rating's frequency, capped by the maximum interval (para 10).</summary>
        public static int? FrequencyMonths(int? ratingMonths, int? maxIntervalMonths)
        {
            if (ratingMonths == null) return maxIntervalMonths;
            return maxIntervalMonths == null ? ratingMonths : Math.Min(ratingMonths.Value, maxIntervalMonths.Value);
        }

        /// <summary>Next audit due: last audited plus the frequency; never audited means due at <paramref name="ifNeverAudited"/>.</summary>
        public static DateTime DueDate(DateTime? lastAudited, int? frequencyMonths, DateTime ifNeverAudited) =>
            lastAudited == null || frequencyMonths == null ? ifNeverAudited : lastAudited.Value.Date.AddMonths(frequencyMonths.Value);

        public static int QuarterOf(DateTime date, DateTime periodStart)
        {
            if (date <= periodStart) return 1;
            var months = (date.Year - periodStart.Year) * 12 + date.Month - periodStart.Month;
            return Math.Min(4, months / 3 + 1);
        }

        public static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }
    }

    // ====================================================================== seed templates

    public sealed class FactorTemplate
    {
        public FactorTemplate(string name, string guidance, string source) { Name = name; Guidance = guidance; Source = source; }
        public string Name { get; }
        public string Guidance { get; }
        public string Source { get; }
    }

    /// <summary>
    /// The structure stated in the RBI (Commercial Banks – Internal Audit Function) Directions, 2026, read from the
    /// official RBI page on 2026-11-29. Only what the text states is seeded; numbers the text leaves to the bank
    /// (thresholds are seeded as neutral thirds of the 1–5 scale and labelled as such; frequencies and the maximum
    /// interval are left empty) must be set from the Board-approved policy.
    /// </summary>
    public static class RbiaTemplates
    {
        public const string RbiSource =
            "Reserve Bank of India (Commercial Banks - Internal Audit Function) Directions, 2026; RBI/DoS/2026-27/413; " +
            "DoS.CO.PPG.7/11.01.005/2026-27; 31 July 2026 (updated as on 1 October 2026). Paras 4, 10, 13, 17, 18, 21, 22, 23. " +
            "https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=13640";

        public static readonly DateTime RbiEffectiveFrom = new DateTime(2026, 7, 31);

        /// <summary>Neutral defaults (equal thirds of the 1–5 scale). Not from RBI: the bank must confirm or change them.</summary>
        public const decimal DefaultLowMax = 2.33m, DefaultMediumMax = 3.67m;

        public static bool RbiBasisApplies(EntityCategory category) => category == EntityCategory.CommercialBank;

        public static string ApplicabilityNote(EntityCategory category) =>
            RbiBasisApplies(category)
                ? "The RBI (Commercial Banks - Internal Audit Function) Directions, 2026 apply to this entity (para 3)."
                : "The RBI (Commercial Banks - Internal Audit Function) Directions, 2026 do not apply to this entity's category (para 3 covers commercial banks only; " +
                  "SFBs, payments banks and local area banks are excluded). Configure the methodology from the bank's Board-approved policy and the directions that apply to its category.";

        public static readonly IReadOnlyList<FactorTemplate> Para21Factors = new[]
        {
            new FactorTemplate("Previous internal audit reports and compliance", "Findings, ratings and compliance status of earlier internal audits (see prior findings).", "Para 21(1)"),
            new FactorTemplate("Proposed changes in business lines or change in focus", "New products, business lines or changes of focus.", "Para 21(2)"),
            new FactorTemplate("Significant change in management / key personnel", "Turnover or change in key personnel.", "Para 21(3)"),
            new FactorTemplate("Results of latest regulatory examination report", "Observations in the latest RBI inspection / supervisory report.", "Para 21(4)"),
            new FactorTemplate("Reports of external auditors", "Statutory, concurrent or other external audit observations.", "Para 21(5)"),
            new FactorTemplate("Industry trends and other environmental factors", "Sector, economic and environmental conditions.", "Para 21(6)"),
            new FactorTemplate("Time elapsed since last audit", "Longer elapsed time scores higher.", "Para 21(7)"),
            new FactorTemplate("Volume of business and complexity of activities", "Size and complexity of the activity or location.", "Para 21(8)"),
            new FactorTemplate("Substantial performance variations from the budget", "Material variance from budget.", "Para 21(9)")
        };

        /// <summary>Para 17 cells exactly as the text states them (letter, inherent, control, overall rating).</summary>
        public static readonly IReadOnlyList<EngineCell> Para17Cells = new[]
        {
            new EngineCell(RiskLevel.High, RiskLevel.Low, "A", OverallRating.High, false, false, false),
            new EngineCell(RiskLevel.High, RiskLevel.Medium, "B", OverallRating.VeryHigh, false, true, false),
            new EngineCell(RiskLevel.High, RiskLevel.High, "C", OverallRating.ExtremelyHigh, true, false, false),
            new EngineCell(RiskLevel.Medium, RiskLevel.Low, "D", OverallRating.Medium, false, false, false),
            new EngineCell(RiskLevel.Medium, RiskLevel.Medium, "E", OverallRating.High, false, false, false),
            new EngineCell(RiskLevel.Medium, RiskLevel.High, "F", OverallRating.VeryHigh, false, true, false),
            new EngineCell(RiskLevel.Low, RiskLevel.Low, "G", OverallRating.Low, false, false, true),
            new EngineCell(RiskLevel.Low, RiskLevel.Medium, "H", OverallRating.Medium, false, false, false),
            new EngineCell(RiskLevel.Low, RiskLevel.High, "I", OverallRating.High, false, false, false)
        };

        public static string CellExplanation(EngineCell c) =>
            "Para 17: inherent " + c.Inherent + ", control risk " + c.Control + " → " + c.Rating + (c.FullTesting ? "; 100 per cent transaction testing." : "")
            + (c.EscalateOnIncreasingTrend ? "; with an increasing trend, immediate attention and consider 100 per cent testing." : "")
            + (c.SurpriseTesting ? "; consider surprise transaction testing." : "");

        /// <summary>A neutral 3×3 matrix for the bank-policy basis; labels A–I as positions only, ratings to be set by the bank.</summary>
        public static IReadOnlyList<EngineCell> NeutralCells() => Para17Cells
            .Select(c => new EngineCell(c.Inherent, c.Control, c.Label, (OverallRating)Math.Max((int)c.Inherent, (int)c.Control), false, false, false)).ToList();
    }
}
