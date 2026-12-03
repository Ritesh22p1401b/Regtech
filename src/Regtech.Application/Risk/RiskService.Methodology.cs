using System;
using System.Collections.Generic;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;

namespace Regtech.Application.Risk
{
    public sealed partial class RiskService
    {
        private (RiskMethodology Methodology, EntityScope Scope) LoadMethodology(Guid id, string operation, OrganisationRole requires, bool tracking = false)
        {
            var m = (tracking ? Db.RiskMethodologies : Db.RiskMethodologies.AsNoTracking()).SingleOrDefault(x => x.Id == id);
            if (m == null) throw Access.Deny(null, "Methodology", id, operation + ": not found");
            return (m, Scope(m.RegulatedEntityId, operation, requires, "Methodology", id));
        }

        internal EngineMethodology EngineOf(Guid methodologyId)
        {
            var m = Db.RiskMethodologies.AsNoTracking().Single(x => x.Id == methodologyId);
            return EngineOf(m, Db.MethodologyFactors.AsNoTracking().Where(f => f.MethodologyId == methodologyId).OrderBy(f => f.Sequence).ToList(),
                Db.MatrixCells.AsNoTracking().Where(c => c.MethodologyId == methodologyId).ToList());
        }

        private static EngineMethodology EngineOf(RiskMethodology m, IEnumerable<MethodologyFactor> factors, IEnumerable<MatrixCell> cells) => new EngineMethodology
        {
            Factors = factors.Select(f => new EngineFactor(f.Id, f.Name, f.Weight)).ToList(),
            Cells = cells.Select(c => new EngineCell(c.Inherent, c.Control, c.Label, c.Rating, c.FullTesting, c.EscalateOnIncreasingTrend, c.SurpriseTesting)).ToList(),
            InherentLowMax = m.InherentLowMax ?? 0, InherentMediumMax = m.InherentMediumMax ?? 0,
            ControlLowMax = m.ControlLowMax ?? 0, ControlMediumMax = m.ControlMediumMax ?? 0,
            DesignWeight = m.DesignWeight, OperatingWeight = m.OperatingWeight, UntestedOperatingScore = m.UntestedOperatingScore
        };

        /// <summary>Everything that stops submission: engine problems plus the numbers the bank must set (para 10, 23).</summary>
        private List<string> MethodologyProblems(RiskMethodology m, EngineMethodology engine)
        {
            var p = new List<string>();
            if (m.InherentLowMax == null || m.InherentMediumMax == null) p.Add("Set both inherent-risk thresholds.");
            if (m.ControlLowMax == null || m.ControlMediumMax == null) p.Add("Set both control-risk thresholds.");
            p.AddRange(RbiaEngine.Problems(engine).Where(x => !(x.StartsWith("Inherent thresholds") && (m.InherentLowMax == null || m.InherentMediumMax == null))
                                                         && !(x.StartsWith("Control-risk thresholds") && (m.ControlLowMax == null || m.ControlMediumMax == null))));
            if (m.MaxIntervalMonths == null) p.Add("Set the maximum interval beyond which no activity or location may remain unaudited (para 10).");
            foreach (OverallRating r in Enum.GetValues(typeof(OverallRating)))
                if (m.FrequencyFor(r) == null) p.Add("Set the audit frequency in months for " + r + " rated areas (para 23).");
            var freqs = Enum.GetValues(typeof(OverallRating)).Cast<OverallRating>().Select(r => m.FrequencyFor(r)).ToList();
            if (freqs.All(f => f != null) && freqs.Zip(freqs.Skip(1), (a, b) => a < b).Any(x => x))
                p.Add("Higher-risk ratings must not be audited less often than lower-risk ratings (consistency rule).");
            if (m.MaxIntervalMonths != null && freqs.Any(f => f > m.MaxIntervalMonths)) p.Add("No frequency may exceed the maximum interval.");
            var labels = engine.Cells.Select(c => c.Label).ToList();
            if (labels.Distinct(StringComparer.OrdinalIgnoreCase).Count() != labels.Count) p.Add("Matrix cell labels must be unique.");
            return p;
        }

        /// <summary>
        /// Starts a new draft methodology version. The RBI basis seeds the para 21 factors and para 17 cells and is allowed only
        /// for commercial banks; the bank-policy basis seeds a neutral grid. <paramref name="copyFrom"/> copies an existing version.
        /// </summary>
        public Guid CreateMethodology(Guid entityId, MethodologyBasis basis, string name, Guid? copyFrom = null)
        {
            var s = Scope(entityId, "CreateMethodology", MethodologyDrafters);
            var text = Validation.Clean(name);
            new Validation().Required(text, "Name", RiskMethodology.NameMaxLength).Defined(basis, "Basis")
                .Check(basis != MethodologyBasis.RbiIafDirections2026 || RbiaTemplates.RbiBasisApplies(s.Entity.Category), RbiaTemplates.ApplicabilityNote(s.Entity.Category))
                .ThrowIfInvalid();
            if (Db.RiskMethodologies.Any(m => m.RegulatedEntityId == entityId && (m.Status == MethodologyStatus.Draft || m.Status == MethodologyStatus.Submitted)))
                throw new ValidationFailedException("A draft or submitted methodology already exists for this entity. Finish or approve it first.");

            RiskMethodology source = null;
            if (copyFrom != null)
            {
                source = Db.RiskMethodologies.AsNoTracking().SingleOrDefault(m => m.Id == copyFrom && m.RegulatedEntityId == entityId);
                if (source == null) throw Access.Deny(s.Entity.OrganisationId, "Methodology", copyFrom, "CreateMethodology: source not found for this entity");
                basis = source.Basis;
            }

            var id = Guid.NewGuid();
            var version = (Db.RiskMethodologies.Where(m => m.RegulatedEntityId == entityId).Select(m => (int?)m.VersionNumber).Max() ?? 0) + 1;
            var rbi = basis == MethodologyBasis.RbiIafDirections2026;
            var m0 = new RiskMethodology
            {
                Id = id, OrganisationId = s.Entity.OrganisationId, RegulatedEntityId = entityId, VersionNumber = version, Name = text, Basis = basis,
                SourceReference = source?.SourceReference ?? (rbi ? RbiaTemplates.RbiSource : null),
                SourceEffectiveFrom = source?.SourceEffectiveFrom ?? (rbi ? RbiaTemplates.RbiEffectiveFrom : (DateTime?)null),
                InherentLowMax = source?.InherentLowMax ?? RbiaTemplates.DefaultLowMax, InherentMediumMax = source?.InherentMediumMax ?? RbiaTemplates.DefaultMediumMax,
                ControlLowMax = source?.ControlLowMax ?? RbiaTemplates.DefaultLowMax, ControlMediumMax = source?.ControlMediumMax ?? RbiaTemplates.DefaultMediumMax,
                DesignWeight = source?.DesignWeight ?? 1, OperatingWeight = source?.OperatingWeight ?? 1, UntestedOperatingScore = source?.UntestedOperatingScore ?? 1,
                MaxIntervalMonths = source?.MaxIntervalMonths,
                FrequencyLowMonths = source?.FrequencyLowMonths, FrequencyMediumMonths = source?.FrequencyMediumMonths, FrequencyHighMonths = source?.FrequencyHighMonths,
                FrequencyVeryHighMonths = source?.FrequencyVeryHighMonths, FrequencyExtremelyHighMonths = source?.FrequencyExtremelyHighMonths,
                Status = MethodologyStatus.Draft, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };

            List<MethodologyFactor> factors;
            List<MatrixCell> cells;
            if (source != null)
            {
                factors = Db.MethodologyFactors.AsNoTracking().Where(f => f.MethodologyId == source.Id).OrderBy(f => f.Sequence).ToList()
                    .Select(f => new MethodologyFactor { Id = Guid.NewGuid(), MethodologyId = id, Sequence = f.Sequence, Name = f.Name, Guidance = f.Guidance, Weight = f.Weight, SourceReference = f.SourceReference }).ToList();
                cells = Db.MatrixCells.AsNoTracking().Where(c => c.MethodologyId == source.Id).ToList()
                    .Select(c => new MatrixCell { MethodologyId = id, Inherent = c.Inherent, Control = c.Control, Label = c.Label, Rating = c.Rating, Explanation = c.Explanation, FullTesting = c.FullTesting, EscalateOnIncreasingTrend = c.EscalateOnIncreasingTrend, SurpriseTesting = c.SurpriseTesting }).ToList();
            }
            else
            {
                factors = rbi
                    ? RbiaTemplates.Para21Factors.Select((f, i) => new MethodologyFactor { Id = Guid.NewGuid(), MethodologyId = id, Sequence = i + 1, Name = f.Name, Guidance = f.Guidance, Weight = 1, SourceReference = f.Source }).ToList()
                    : new List<MethodologyFactor>();
                cells = (rbi ? RbiaTemplates.Para17Cells : RbiaTemplates.NeutralCells()).Select(c => new MatrixCell
                {
                    MethodologyId = id, Inherent = c.Inherent, Control = c.Control, Label = c.Label, Rating = c.Rating,
                    Explanation = rbi ? RbiaTemplates.CellExplanation(c) : "Placeholder rating (not from a regulation): set from the bank's approved policy.",
                    FullTesting = c.FullTesting, EscalateOnIncreasingTrend = c.EscalateOnIncreasingTrend, SurpriseTesting = c.SurpriseTesting
                }).ToList();
            }

            return InTransaction(() =>
            {
                Db.RiskMethodologies.Add(m0);
                Db.SaveChanges();
                Db.MethodologyFactors.AddRange(factors);
                Db.MatrixCells.AddRange(cells);
                Db.SaveChanges();
                Audit(AuditActions.MethodologyCreated, m0.OrganisationId, "Methodology", id,
                    "Entity=" + entityId + "; Version=" + version + "; Basis=" + basis + (source != null ? "; CopiedFrom=" + source.Id : ""));
                return id;
            });
        }

        public MethodologyDetail GetMethodology(Guid id)
        {
            var (m, s) = LoadMethodology(id, "GetMethodology", OrganisationRole.None);
            var factors = Db.MethodologyFactors.AsNoTracking().Where(f => f.MethodologyId == id).OrderBy(f => f.Sequence).ToList();
            var cells = Db.MatrixCells.AsNoTracking().Where(c => c.MethodologyId == id).ToList();
            var names = Names(new[] { m.CreatedByUserId, m.SubmittedByUserId, m.ApprovedByUserId });
            var draft = m.Status == MethodologyStatus.Draft;
            return new MethodologyDetail
            {
                Header = HeaderOf(s),
                Id = m.Id, VersionNumber = m.VersionNumber, Name = m.Name, Basis = m.Basis, Status = m.Status,
                SourceReference = m.SourceReference, SourceEffectiveFrom = m.SourceEffectiveFrom,
                Settings = new MethodologySettingsInput
                {
                    Name = m.Name, SourceReference = m.SourceReference, SourceEffectiveFrom = m.SourceEffectiveFrom,
                    InherentLowMax = m.InherentLowMax, InherentMediumMax = m.InherentMediumMax, ControlLowMax = m.ControlLowMax, ControlMediumMax = m.ControlMediumMax,
                    DesignWeight = m.DesignWeight, OperatingWeight = m.OperatingWeight, UntestedOperatingScore = m.UntestedOperatingScore, MaxIntervalMonths = m.MaxIntervalMonths,
                    FrequencyLowMonths = m.FrequencyLowMonths, FrequencyMediumMonths = m.FrequencyMediumMonths, FrequencyHighMonths = m.FrequencyHighMonths,
                    FrequencyVeryHighMonths = m.FrequencyVeryHighMonths, FrequencyExtremelyHighMonths = m.FrequencyExtremelyHighMonths
                },
                Factors = factors.Select(f => new FactorView { Id = f.Id, Sequence = f.Sequence, Name = f.Name, Guidance = f.Guidance, Weight = f.Weight, SourceReference = f.SourceReference }).ToList(),
                Cells = cells.OrderByDescending(c => c.Inherent).ThenBy(c => c.Control).Select(c => new CellView
                {
                    Inherent = c.Inherent, Control = c.Control, Label = c.Label, Rating = c.Rating, Explanation = c.Explanation,
                    FullTesting = c.FullTesting, EscalateOnIncreasingTrend = c.EscalateOnIncreasingTrend, SurpriseTesting = c.SurpriseTesting
                }).ToList(),
                Problems = draft ? MethodologyProblems(m, EngineOf(m, factors, cells)) : new List<string>(),
                MethodologySha256 = m.MethodologySha256,
                BoardApprovalReference = m.BoardApprovalReference, BoardApprovalDate = m.BoardApprovalDate, DecisionNote = m.DecisionNote,
                CreatedBy = Name(names, m.CreatedByUserId), SubmittedBy = Name(names, m.SubmittedByUserId), ApprovedBy = Name(names, m.ApprovedByUserId), ApprovedUtc = m.ApprovedUtc,
                CanEdit = draft && s.Has(MethodologyDrafters),
                CanSubmit = draft && s.Has(MethodologyDrafters),
                CanDecide = m.Status == MethodologyStatus.Submitted && s.Has(Publishers) && m.SubmittedByUserId != Access.CurrentUserId,
                CanCopy = (m.Status == MethodologyStatus.Approved || m.Status == MethodologyStatus.Superseded) && s.Has(MethodologyDrafters)
                          && !Db.RiskMethodologies.Any(x => x.RegulatedEntityId == m.RegulatedEntityId && (x.Status == MethodologyStatus.Draft || x.Status == MethodologyStatus.Submitted)),
                RowVersion = m.RowVersion
            };
        }

        private RiskMethodology EditableMethodology(Guid id, string operation, byte[] rowVersion)
        {
            var (m, _) = LoadMethodology(id, operation, MethodologyDrafters, tracking: true);
            if (m.Status != MethodologyStatus.Draft) throw new ValidationFailedException("Only a draft methodology can be changed. Create a new version from it instead.");
            SetRowVersion(Db, m, rowVersion);
            return m;
        }

        public void UpdateMethodology(Guid id, MethodologySettingsInput input, byte[] rowVersion)
        {
            var m = EditableMethodology(id, "UpdateMethodology", rowVersion);
            var name = Validation.Clean(input.Name);
            var source = Validation.Clean(input.SourceReference);
            bool Months(int? v) => v == null || (v >= 1 && v <= 120);
            bool Threshold(decimal? v) => v == null || (v >= RbiaEngine.MinScore && v <= RbiaEngine.MaxScore && decimal.Round(v.Value, 2) == v);
            new Validation()
                .Required(name, "Name", RiskMethodology.NameMaxLength)
                .Optional(source, "Source reference", RiskMethodology.SourceMaxLength)
                .Check(Threshold(input.InherentLowMax) && Threshold(input.InherentMediumMax) && Threshold(input.ControlLowMax) && Threshold(input.ControlMediumMax),
                    "Thresholds must be between 1 and 5 with at most two decimals.")
                .Check(input.DesignWeight >= 0 && input.DesignWeight <= 10 && input.OperatingWeight >= 0 && input.OperatingWeight <= 10 && input.DesignWeight + input.OperatingWeight > 0,
                    "Design and operating weights must be 0–10 and not both 0.")
                .Check(input.UntestedOperatingScore >= 1 && input.UntestedOperatingScore <= 5, "The untested operating score must be 1–5.")
                .Check(Months(input.MaxIntervalMonths) && Months(input.FrequencyLowMonths) && Months(input.FrequencyMediumMonths) && Months(input.FrequencyHighMonths)
                       && Months(input.FrequencyVeryHighMonths) && Months(input.FrequencyExtremelyHighMonths), "Frequencies and the maximum interval must be 1–120 months.")
                .ThrowIfInvalid();
            m.Name = name; m.SourceReference = source; m.SourceEffectiveFrom = input.SourceEffectiveFrom?.Date;
            m.InherentLowMax = input.InherentLowMax; m.InherentMediumMax = input.InherentMediumMax; m.ControlLowMax = input.ControlLowMax; m.ControlMediumMax = input.ControlMediumMax;
            m.DesignWeight = input.DesignWeight; m.OperatingWeight = input.OperatingWeight; m.UntestedOperatingScore = input.UntestedOperatingScore;
            m.MaxIntervalMonths = input.MaxIntervalMonths;
            m.FrequencyLowMonths = input.FrequencyLowMonths; m.FrequencyMediumMonths = input.FrequencyMediumMonths; m.FrequencyHighMonths = input.FrequencyHighMonths;
            m.FrequencyVeryHighMonths = input.FrequencyVeryHighMonths; m.FrequencyExtremelyHighMonths = input.FrequencyExtremelyHighMonths;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.MethodologyUpdated, m.OrganisationId, "Methodology", m.Id, "Settings");
            }, "This methodology was changed by someone else. Reload and try again.");
        }

        private static void ValidateFactor(FactorInput input) => new Validation()
            .Required(Validation.Clean(input.Name), "Factor name", MethodologyFactor.NameMaxLength)
            .Optional(Validation.Clean(input.Guidance), "Guidance", MethodologyFactor.GuidanceMaxLength)
            .Optional(Validation.Clean(input.SourceReference), "Source", MethodologyFactor.SourceMaxLength)
            .Check(input.Weight >= RbiaEngine.MinWeight && input.Weight <= RbiaEngine.MaxWeight, "Weights must be whole numbers from 1 to 10.")
            .ThrowIfInvalid();

        public Guid AddFactor(Guid methodologyId, FactorInput input)
        {
            var m = EditableMethodology(methodologyId, "AddFactor", null);
            ValidateFactor(input);
            var factor = new MethodologyFactor
            {
                Id = Guid.NewGuid(), MethodologyId = m.Id, Name = Validation.Clean(input.Name), Guidance = Validation.Clean(input.Guidance),
                Weight = input.Weight, SourceReference = Validation.Clean(input.SourceReference),
                Sequence = (Db.MethodologyFactors.Where(f => f.MethodologyId == methodologyId).Select(f => (int?)f.Sequence).Max() ?? 0) + 1
            };
            return InTransaction(() =>
            {
                Db.MethodologyFactors.Add(factor);
                Db.SaveChanges();
                Audit(AuditActions.MethodologyUpdated, m.OrganisationId, "Methodology", m.Id, "AddedFactor=" + factor.Id + "; Weight=" + factor.Weight);
                return factor.Id;
            });
        }

        public void UpdateFactor(Guid methodologyId, Guid factorId, FactorInput input)
        {
            var m = EditableMethodology(methodologyId, "UpdateFactor", null);
            var factor = Db.MethodologyFactors.SingleOrDefault(f => f.Id == factorId && f.MethodologyId == methodologyId);
            if (factor == null) throw Access.Deny(m.OrganisationId, "MethodologyFactor", factorId, "UpdateFactor: not found in methodology");
            ValidateFactor(input);
            factor.Name = Validation.Clean(input.Name); factor.Guidance = Validation.Clean(input.Guidance);
            factor.Weight = input.Weight; factor.SourceReference = Validation.Clean(input.SourceReference);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.MethodologyUpdated, m.OrganisationId, "Methodology", m.Id, "UpdatedFactor=" + factorId + "; Weight=" + factor.Weight);
            });
        }

        public void RemoveFactor(Guid methodologyId, Guid factorId)
        {
            var m = EditableMethodology(methodologyId, "RemoveFactor", null);
            var factor = Db.MethodologyFactors.SingleOrDefault(f => f.Id == factorId && f.MethodologyId == methodologyId);
            if (factor == null) throw Access.Deny(m.OrganisationId, "MethodologyFactor", factorId, "RemoveFactor: not found in methodology");
            InTransaction(() =>
            {
                Db.MethodologyFactors.Remove(factor);
                Db.SaveChanges();
                Audit(AuditActions.MethodologyUpdated, m.OrganisationId, "Methodology", m.Id, "RemovedFactor=" + factorId);
            });
        }

        public void UpdateCell(Guid methodologyId, CellInput input)
        {
            var m = EditableMethodology(methodologyId, "UpdateCell", null);
            var inherent = input.Inherent;
            var control = input.Control;
            var cell = Db.MatrixCells.SingleOrDefault(c => c.MethodologyId == methodologyId && c.Inherent == inherent && c.Control == control);
            if (cell == null) throw new ValidationFailedException("No such matrix cell.");
            var label = Validation.Clean(input.Label);
            new Validation().Required(label, "Label", MatrixCell.LabelMaxLength).Defined(input.Rating, "Rating").ThrowIfInvalid();
            var changed = cell.Label != label || cell.Rating != input.Rating || cell.FullTesting != input.FullTesting
                          || cell.EscalateOnIncreasingTrend != input.EscalateOnIncreasingTrend || cell.SurpriseTesting != input.SurpriseTesting;
            if (!changed) return;
            cell.Label = label; cell.Rating = input.Rating; cell.FullTesting = input.FullTesting;
            cell.EscalateOnIncreasingTrend = input.EscalateOnIncreasingTrend; cell.SurpriseTesting = input.SurpriseTesting;
            cell.Explanation = "Set by the bank: inherent " + inherent + ", control risk " + control + " → " + input.Rating + ".";
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.MethodologyUpdated, m.OrganisationId, "Methodology", m.Id, "Cell=" + inherent + "/" + control + "; Label=" + label + "; Rating=" + input.Rating);
            });
        }

        public void SubmitMethodology(Guid id, byte[] rowVersion)
        {
            var m = EditableMethodology(id, "SubmitMethodology", rowVersion);
            var problems = MethodologyProblems(m, EngineOf(id));
            if (problems.Count > 0) throw new ValidationFailedException(problems);
            m.Status = MethodologyStatus.Submitted; m.SubmittedUtc = DateTime.UtcNow; m.SubmittedByUserId = Access.CurrentUserId; m.DecisionNote = null;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.MethodologySubmitted, m.OrganisationId, "Methodology", m.Id, "Version=" + m.VersionNumber);
            }, "This methodology was changed by someone else. Reload and try again.");
        }

        /// <summary>
        /// Records the Board / ACB approval (para 4) and makes this version current; the previous approved version is superseded.
        /// Requires an engagement partner other than the submitter.
        /// </summary>
        public void DecideMethodology(Guid id, bool approve, string boardReference, DateTime? boardDate, string note, byte[] rowVersion)
        {
            var (m, _) = LoadMethodology(id, "DecideMethodology", Publishers, tracking: true);
            RequireDifferentPerson(m.OrganisationId, "Methodology", id, "DecideMethodology", m.SubmittedByUserId);
            if (m.Status != MethodologyStatus.Submitted) throw new ValidationFailedException("Only a submitted methodology can be approved or returned.");
            var reference = Validation.Clean(boardReference);
            var text = Validation.Clean(note);
            new Validation()
                .Optional(text, "Note", RiskMethodology.NoteMaxLength)
                .Check(!approve || reference != null, "Record the Board / ACB approval reference (para 4).")
                .Check(!approve || boardDate != null, "Record the Board / ACB approval date.")
                .Check(boardDate == null || boardDate.Value.Date <= Today, "The approval date cannot be in the future.")
                .Check(approve || text != null, "Give a reason for returning the methodology.")
                .Optional(reference, "Approval reference", RiskMethodology.ReferenceMaxLength)
                .ThrowIfInvalid();
            SetRowVersion(Db, m, rowVersion);
            var engine = EngineOf(id);
            InTransaction(() =>
            {
                if (approve)
                {
                    foreach (var old in Db.RiskMethodologies.Where(x => x.RegulatedEntityId == m.RegulatedEntityId && x.Status == MethodologyStatus.Approved).ToList())
                        old.Status = MethodologyStatus.Superseded;
                    m.Status = MethodologyStatus.Approved;
                    m.MethodologySha256 = engine.Sha256();
                    m.ApprovedUtc = DateTime.UtcNow; m.ApprovedByUserId = Access.CurrentUserId;
                    m.BoardApprovalReference = reference; m.BoardApprovalDate = boardDate?.Date;
                }
                else
                {
                    m.Status = MethodologyStatus.Draft;
                }
                m.DecisionNote = text;
                Db.SaveChanges();
                Audit(approve ? AuditActions.MethodologyApproved : AuditActions.MethodologyReturned, m.OrganisationId, "Methodology", m.Id,
                    "Version=" + m.VersionNumber + (approve ? "; Sha256=" + m.MethodologySha256 + "; Board=" + reference : ""));
            }, "This methodology was changed by someone else. Reload and try again.");
        }
    }
}
