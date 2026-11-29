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
        private (RiskAssessment Assessment, EntityScope Scope) LoadAssessment(Guid id, string operation, OrganisationRole requires, bool tracking = false)
        {
            var a = (tracking ? Db.RiskAssessments : Db.RiskAssessments.AsNoTracking()).SingleOrDefault(x => x.Id == id);
            if (a == null) throw Access.Deny(null, "Assessment", id, operation + ": not found");
            return (a, Scope(a.RegulatedEntityId, operation, requires, "Assessment", id));
        }

        /// <summary>
        /// Starts an internal-audit assessment of one universe item against the current approved methodology. Scores from the
        /// item's previous approved assessment are copied as a starting point when the factors are the same.
        /// </summary>
        public Guid StartAssessment(Guid itemId)
        {
            var (item, s) = LoadItem(itemId, "StartAssessment", Preparers);
            if (!item.IsActive) throw new ValidationFailedException("The item is inactive.");
            var m = CurrentMethodology(item.RegulatedEntityId) ?? throw new ValidationFailedException("No approved methodology yet. Approve one before assessing.");
            if (Db.RiskAssessments.Any(a => a.UniverseItemId == itemId && (a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Submitted)))
                throw new ValidationFailedException("An assessment is already open for this item.");

            var previous = Db.RiskAssessments.AsNoTracking().Where(a => a.UniverseItemId == itemId && a.Status == AssessmentStatus.Approved && a.MethodologyId == m.Id).FirstOrDefault();
            var assessment = new RiskAssessment
            {
                Id = Guid.NewGuid(), OrganisationId = item.OrganisationId, RegulatedEntityId = item.RegulatedEntityId, UniverseItemId = itemId,
                MethodologyId = m.Id, Status = AssessmentStatus.Draft, AsOfDate = Today, Trend = previous?.Trend ?? RiskTrend.Stable,
                DesignScore = previous?.DesignScore, OperatingScore = previous?.OperatingScore,
                CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            var scores = previous == null ? new List<AssessmentScore>()
                : Db.AssessmentScores.AsNoTracking().Where(x => x.AssessmentId == previous.Id).ToList()
                    .Select(x => new AssessmentScore { AssessmentId = assessment.Id, FactorId = x.FactorId, Score = x.Score, Note = x.Note }).ToList();
            return InTransaction(() =>
            {
                Db.RiskAssessments.Add(assessment);
                Db.SaveChanges();
                Db.AssessmentScores.AddRange(scores);
                Recalculate(assessment, scores);
                Db.SaveChanges();
                Audit(AuditActions.AssessmentCreated, item.OrganisationId, "Assessment", assessment.Id, "Item=" + itemId + "; Methodology=" + m.Id + (previous != null ? "; From=" + previous.Id : ""));
                return assessment.Id;
            });
        }

        /// <summary>Recomputes the stored result from the stored inputs (clears it while incomplete). Deterministic.</summary>
        private void Recalculate(RiskAssessment a, IReadOnlyCollection<AssessmentScore> scores)
        {
            var engine = EngineOf(a.MethodologyId);
            var complete = a.DesignScore != null && engine.Factors.All(f => scores.Any(x => x.FactorId == f.Id));
            if (!complete)
            {
                a.EngineVersion = null; a.MethodologySha256 = null; a.InputsSha256 = null; a.InherentScore = null; a.InherentLevel = null;
                a.ControlScore = null; a.ControlLevel = null; a.CellLabel = null; a.CalculatedRating = null; a.Escalated = false; a.FullTesting = false;
                a.Explanation = null;
                return;
            }
            var r = RbiaEngine.Calculate(engine, new EngineInput
            {
                Scores = scores.Where(x => engine.Factors.Any(f => f.Id == x.FactorId)).ToDictionary(x => x.FactorId, x => x.Score),
                DesignScore = a.DesignScore.Value, OperatingScore = a.OperatingScore, Trend = a.Trend
            });
            a.EngineVersion = r.EngineVersion; a.MethodologySha256 = r.MethodologySha256; a.InputsSha256 = r.InputsSha256;
            a.InherentScore = r.InherentScore; a.InherentLevel = r.InherentLevel; a.ControlScore = r.ControlScore; a.ControlLevel = r.ControlLevel;
            a.CellLabel = r.CellLabel; a.CalculatedRating = r.Rating; a.Escalated = r.Escalated; a.FullTesting = r.FullTesting;
            a.Explanation = AgentSafeJoin(r.Explanation, RiskAssessment.ExplanationMaxLength);
        }

        private static string AgentSafeJoin(IEnumerable<string> lines, int max)
        {
            var text = string.Join("\n", lines);
            return text.Length <= max ? text : text.Substring(0, max);
        }

        public void SaveAssessment(Guid id, AssessmentInput input, byte[] rowVersion)
        {
            var (a, _) = LoadAssessment(id, "SaveAssessment", Preparers, tracking: true);
            if (a.Status != AssessmentStatus.Draft) throw new ValidationFailedException("Only a draft assessment can be changed.");
            var factors = Db.MethodologyFactors.AsNoTracking().Where(f => f.MethodologyId == a.MethodologyId).ToList();
            var rationale = Validation.Clean(input.Rationale);
            bool InRange(int? v) => v == null || (v >= RbiaEngine.MinScore && v <= RbiaEngine.MaxScore);
            var v0 = new Validation()
                .Check(input.AsOfDate != null, "The assessment date is required.")
                .Check(input.AsOfDate == null || input.AsOfDate.Value.Date <= Today, "The assessment date cannot be in the future.")
                .Defined(input.Trend, "Trend")
                .Check(InRange(input.DesignScore) && InRange(input.OperatingScore), "Control scores must be 1–5.")
                .Optional(rationale, "Rationale", RiskAssessment.TextMaxLength)
                .Check(input.Scores.Keys.All(k => factors.Any(f => f.Id == k)), "A score refers to a factor that is not in this methodology.")
                .Check(input.Scores.Values.All(x => InRange(x.Score)), "Factor scores must be 1–5.");
            foreach (var x in input.Scores.Values) v0.Optional(Validation.Clean(x.Note), "Factor note", AssessmentScore.NoteMaxLength);
            v0.ThrowIfInvalid();

            SetRowVersion(Db, a, rowVersion);
            a.AsOfDate = input.AsOfDate.Value.Date; a.Trend = input.Trend; a.DesignScore = input.DesignScore; a.OperatingScore = input.OperatingScore; a.Rationale = rationale;
            InTransaction(() =>
            {
                var existing = Db.AssessmentScores.Where(x => x.AssessmentId == id).ToList();
                Db.AssessmentScores.RemoveRange(existing);
                var scores = input.Scores.Where(kv => kv.Value.Score != null)
                    .Select(kv => new AssessmentScore { AssessmentId = id, FactorId = kv.Key, Score = kv.Value.Score.Value, Note = Validation.Clean(kv.Value.Note) }).ToList();
                Db.AssessmentScores.AddRange(scores);
                Recalculate(a, scores);
                Db.SaveChanges();
                Audit(AuditActions.AssessmentUpdated, a.OrganisationId, "Assessment", a.Id,
                    "Inputs=" + (a.InputsSha256 ?? "incomplete") + "; Rating=" + (a.CalculatedRating?.ToString() ?? "none"));
            }, "This assessment was changed by someone else. Reload and try again.");
        }

        public AssessmentDetail GetAssessment(Guid id)
        {
            var (a, s) = LoadAssessment(id, "GetAssessment", OrganisationRole.None);
            var item = Db.UniverseItems.AsNoTracking().Single(i => i.Id == a.UniverseItemId);
            var m = Db.RiskMethodologies.AsNoTracking().Single(x => x.Id == a.MethodologyId);
            var factors = Db.MethodologyFactors.AsNoTracking().Where(f => f.MethodologyId == a.MethodologyId).OrderBy(f => f.Sequence).ToList();
            var scores = Db.AssessmentScores.AsNoTracking().Where(x => x.AssessmentId == id).ToList();
            var names = Names(new[] { a.CreatedByUserId, a.SubmittedByUserId, a.ApprovedByUserId, a.OverrideProposedByUserId, a.OverrideDecidedByUserId });
            var me = Access.CurrentUserId;
            var ia = s.Has(Preparers);
            var approver = s.Has(Approvers);
            return new AssessmentDetail
            {
                Header = HeaderOf(s),
                Id = a.Id, UniverseItemId = item.Id, ItemCode = item.Code, ItemName = item.Name,
                MethodologyId = m.Id, MethodologyVersion = m.VersionNumber, MethodologyName = m.Name,
                Status = a.Status, AsOfDate = a.AsOfDate, Trend = a.Trend, DesignScore = a.DesignScore, OperatingScore = a.OperatingScore, Rationale = a.Rationale,
                Scores = factors.Select(f =>
                {
                    var sc = scores.SingleOrDefault(x => x.FactorId == f.Id);
                    return new FactorScoreView { FactorId = f.Id, Name = f.Name, Guidance = f.Guidance, Weight = f.Weight, SourceReference = f.SourceReference, Score = sc?.Score, Note = sc?.Note };
                }).ToList(),
                EngineVersion = a.EngineVersion, MethodologySha256 = a.MethodologySha256, InputsSha256 = a.InputsSha256,
                InherentScore = a.InherentScore, InherentLevel = a.InherentLevel, ControlScore = a.ControlScore, ControlLevel = a.ControlLevel,
                CellLabel = a.CellLabel, CalculatedRating = a.CalculatedRating, EffectiveRating = a.EffectiveRating, Escalated = a.Escalated, FullTesting = a.FullTesting,
                Explanation = string.IsNullOrEmpty(a.Explanation) ? new string[0] : a.Explanation.Split('\n'),
                OverrideRating = a.OverrideRating, OverrideReason = a.OverrideReason, OverrideStatus = a.OverrideStatus,
                OverrideProposedBy = Name(names, a.OverrideProposedByUserId), OverrideDecidedBy = Name(names, a.OverrideDecidedByUserId), OverrideDecisionNote = a.OverrideDecisionNote,
                ReturnNote = a.ReturnNote,
                PreparedBy = Name(names, a.CreatedByUserId), SubmittedBy = Name(names, a.SubmittedByUserId), ApprovedBy = Name(names, a.ApprovedByUserId), ApprovedUtc = a.ApprovedUtc,
                IsComplete = a.CalculatedRating != null,
                CanEdit = a.Status == AssessmentStatus.Draft && ia,
                CanSubmit = a.Status == AssessmentStatus.Draft && ia && a.CalculatedRating != null,
                CanDecide = a.Status == AssessmentStatus.Submitted && approver && a.CreatedByUserId != me && a.SubmittedByUserId != me && a.OverrideStatus != OverrideStatus.Pending,
                CanProposeOverride = (a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.Approved) && ia && (a.OverrideStatus == OverrideStatus.None || a.OverrideStatus == OverrideStatus.Rejected) && a.CalculatedRating != null,
                CanDecideOverride = a.OverrideStatus == OverrideStatus.Pending && approver && a.OverrideProposedByUserId != me,
                RowVersion = a.RowVersion
            };
        }

        public void SubmitAssessment(Guid id, byte[] rowVersion)
        {
            var (a, _) = LoadAssessment(id, "SubmitAssessment", Preparers, tracking: true);
            if (a.Status != AssessmentStatus.Draft) throw new ValidationFailedException("Only a draft assessment can be submitted.");
            if (a.CalculatedRating == null) throw new ValidationFailedException("Score every factor and the control design before submitting.");
            SetRowVersion(Db, a, rowVersion);
            a.Status = AssessmentStatus.Submitted; a.SubmittedUtc = DateTime.UtcNow; a.SubmittedByUserId = Access.CurrentUserId; a.ReturnNote = null;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.AssessmentSubmitted, a.OrganisationId, "Assessment", a.Id, "Rating=" + a.CalculatedRating + "; Cell=" + a.CellLabel + "; Inputs=" + a.InputsSha256);
            }, "This assessment was changed by someone else. Reload and try again.");
        }

        /// <summary>
        /// Approves or returns a submitted assessment. The approver must hold an approving role and be neither the preparer nor the
        /// submitter; approval re-runs the engine and refuses if the stored result does not reproduce.
        /// </summary>
        public void DecideAssessment(Guid id, bool approve, string note, byte[] rowVersion)
        {
            var (a, _) = LoadAssessment(id, "DecideAssessment", Approvers, tracking: true);
            RequireDifferentPerson(a.OrganisationId, "Assessment", id, "DecideAssessment", a.CreatedByUserId, a.SubmittedByUserId);
            if (a.Status != AssessmentStatus.Submitted) throw new ValidationFailedException("Only a submitted assessment can be approved or returned.");
            if (approve && a.OverrideStatus == OverrideStatus.Pending) throw new ValidationFailedException("Decide the pending override first.");
            var text = Validation.Clean(note);
            new Validation().Optional(text, "Note", RiskAssessment.ReasonMaxLength).Check(approve || text != null, "Give a reason for returning the assessment.").ThrowIfInvalid();

            if (approve)
            {
                var methodology = Db.RiskMethodologies.AsNoTracking().Single(m => m.Id == a.MethodologyId);
                if (methodology.Status != MethodologyStatus.Approved)
                    throw new ValidationFailedException("The methodology this assessment used is no longer current. Return it and reassess against the approved version.");
                var scores = Db.AssessmentScores.AsNoTracking().Where(x => x.AssessmentId == id).ToList();
                var probe = new RiskAssessment { MethodologyId = a.MethodologyId, DesignScore = a.DesignScore, OperatingScore = a.OperatingScore, Trend = a.Trend };
                Recalculate(probe, scores);
                if (probe.InputsSha256 != a.InputsSha256 || probe.CalculatedRating != a.CalculatedRating || probe.MethodologySha256 != methodology.MethodologySha256)
                    throw new ValidationFailedException("The stored result does not reproduce from its inputs and the approved methodology. Return the assessment.");
            }

            SetRowVersion(Db, a, rowVersion);
            InTransaction(() =>
            {
                if (approve)
                {
                    var itemId = a.UniverseItemId;
                    foreach (var old in Db.RiskAssessments.Where(x => x.UniverseItemId == itemId && x.Status == AssessmentStatus.Approved && x.Id != id).ToList())
                    {
                        old.Status = AssessmentStatus.Superseded;
                        old.SupersededByAssessmentId = id;
                    }
                    a.Status = AssessmentStatus.Approved; a.ApprovedUtc = DateTime.UtcNow; a.ApprovedByUserId = Access.CurrentUserId;
                }
                else
                {
                    a.Status = AssessmentStatus.Draft; a.ReturnNote = text;
                }
                Db.SaveChanges();
                Audit(approve ? AuditActions.AssessmentApproved : AuditActions.AssessmentReturned, a.OrganisationId, "Assessment", a.Id,
                    "Rating=" + a.CalculatedRating + "; Effective=" + a.EffectiveRating + "; Cell=" + a.CellLabel);
            }, "This assessment was changed by someone else. Reload and try again.");
        }

        /// <summary>Proposes a different overall rating. The calculated rating is kept; nothing changes until another person approves.</summary>
        public void ProposeOverride(Guid id, OverallRating rating, string reason, byte[] rowVersion)
        {
            var (a, _) = LoadAssessment(id, "ProposeOverride", Preparers, tracking: true);
            if (a.Status != AssessmentStatus.Submitted && a.Status != AssessmentStatus.Approved) throw new ValidationFailedException("Overrides apply to submitted or approved assessments.");
            if (a.OverrideStatus == OverrideStatus.Pending) throw new ValidationFailedException("An override is already pending.");
            // A second override would drop the approved one while it waits; a further change needs a new assessment.
            if (a.OverrideStatus == OverrideStatus.Approved) throw new ValidationFailedException("An override is already approved. Start a new assessment to change the rating again.");
            var text = Validation.Clean(reason);
            new Validation().Defined(rating, "Rating").Required(text, "Reason", RiskAssessment.ReasonMaxLength)
                .Check(rating != a.EffectiveRating, "The override must change the current rating.").ThrowIfInvalid();
            SetRowVersion(Db, a, rowVersion);
            a.OverrideRating = rating; a.OverrideReason = text; a.OverrideStatus = OverrideStatus.Pending; a.OverrideProposedByUserId = Access.CurrentUserId;
            a.OverrideDecidedByUserId = null; a.OverrideDecidedUtc = null; a.OverrideDecisionNote = null;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.RiskOverrideProposed, a.OrganisationId, "Assessment", a.Id, "Calculated=" + a.CalculatedRating + "; Proposed=" + rating);
            }, "This assessment was changed by someone else. Reload and try again.");
        }

        public void DecideOverride(Guid id, bool approve, string note, byte[] rowVersion)
        {
            var (a, _) = LoadAssessment(id, "DecideOverride", Approvers, tracking: true);
            RequireDifferentPerson(a.OrganisationId, "Assessment", id, "DecideOverride", a.OverrideProposedByUserId);
            if (a.OverrideStatus != OverrideStatus.Pending) throw new ValidationFailedException("No override is pending.");
            var text = Validation.Clean(note);
            new Validation().Optional(text, "Note", RiskAssessment.ReasonMaxLength).Check(approve || text != null, "Give a reason for rejecting the override.").ThrowIfInvalid();
            SetRowVersion(Db, a, rowVersion);
            a.OverrideStatus = approve ? OverrideStatus.Approved : OverrideStatus.Rejected;
            a.OverrideDecidedByUserId = Access.CurrentUserId; a.OverrideDecidedUtc = DateTime.UtcNow; a.OverrideDecisionNote = text;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(approve ? AuditActions.RiskOverrideApproved : AuditActions.RiskOverrideRejected, a.OrganisationId, "Assessment", a.Id,
                    "Calculated=" + a.CalculatedRating + "; Override=" + a.OverrideRating + "; Effective=" + a.EffectiveRating);
            }, "This assessment was changed by someone else. Reload and try again.");
        }
    }
}
