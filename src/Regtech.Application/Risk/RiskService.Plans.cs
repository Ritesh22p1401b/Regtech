using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;

namespace Regtech.Application.Risk
{
    public sealed partial class RiskService
    {
        private (AuditPlan Plan, EntityScope Scope) LoadPlan(Guid id, string operation, OrganisationRole requires, bool tracking = false)
        {
            var p = (tracking ? Db.AuditPlans : Db.AuditPlans.AsNoTracking()).SingleOrDefault(x => x.Id == id);
            if (p == null) throw Access.Deny(null, "AuditPlan", id, operation + ": not found");
            return (p, Scope(p.RegulatedEntityId, operation, requires, "AuditPlan", id));
        }

        public Guid CreatePlan(Guid entityId, PlanInput input)
        {
            var s = Scope(entityId, "CreatePlan", MethodologyDrafters);
            var title = Validation.Clean(input.Title);
            new Validation()
                .Required(title, "Title", AuditPlan.TitleMaxLength)
                .Check(input.PeriodStart != null && input.PeriodEnd != null, "The plan period is required.")
                .Check(input.PeriodStart == null || input.PeriodEnd == null || input.PeriodStart < input.PeriodEnd, "The plan period must end after it starts.")
                .Check(input.PeriodStart == null || input.PeriodEnd == null || input.PeriodEnd.Value <= input.PeriodStart.Value.AddMonths(12).AddDays(-1),
                    "An Annual Audit Plan covers at most twelve months.")
                .ThrowIfInvalid();
            var plan = new AuditPlan
            {
                Id = Guid.NewGuid(), OrganisationId = s.Entity.OrganisationId, RegulatedEntityId = entityId, Title = title,
                PeriodStart = input.PeriodStart.Value.Date, PeriodEnd = input.PeriodEnd.Value.Date, Status = PlanStatus.Draft,
                CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.AuditPlans.Add(plan);
                Db.SaveChanges();
                Audit(AuditActions.AuditPlanCreated, plan.OrganisationId, "AuditPlan", plan.Id, "Entity=" + entityId + "; Period=" + plan.PeriodStart.ToString("yyyy-MM-dd") + ".." + plan.PeriodEnd.ToString("yyyy-MM-dd"));
                return plan.Id;
            });
        }

        /// <summary>
        /// Builds the plan items from the current approved assessments, coverage and methodology. Deterministic: the same data
        /// gives the same items, quarters and rationale. Replaces any earlier generated items (and manual changes) on the draft.
        /// </summary>
        public void GeneratePlan(Guid planId, byte[] rowVersion)
        {
            var (plan, _) = LoadPlan(planId, "GeneratePlan", MethodologyDrafters, tracking: true);
            if (plan.Status != PlanStatus.Draft) throw new ValidationFailedException("Only a draft plan can be generated.");
            var m = CurrentMethodology(plan.RegulatedEntityId) ?? throw new ValidationFailedException("No approved methodology yet.");
            var items = BuildPlanItems(plan, m);
            SetRowVersion(Db, plan, rowVersion);
            plan.MethodologyId = m.Id; plan.GeneratedUtc = DateTime.UtcNow;
            InTransaction(() =>
            {
                Db.AuditPlanItems.RemoveRange(Db.AuditPlanItems.Where(i => i.PlanId == planId).ToList());
                Db.SaveChanges();
                Db.AuditPlanItems.AddRange(items);
                Db.SaveChanges();
                Audit(AuditActions.AuditPlanGenerated, plan.OrganisationId, "AuditPlan", plan.Id,
                    "Methodology=" + m.Id + "; Items=" + items.Count + "; Included=" + items.Count(i => i.Included));
            }, "This plan was changed by someone else. Reload and try again.");
        }

        internal List<AuditPlanItem> BuildPlanItems(AuditPlan plan, RiskMethodology m)
        {
            var rows = UniverseRows(plan.RegulatedEntityId).Where(r => r.IsActive).OrderBy(r => r.Code, StringComparer.Ordinal).ToList();
            var approved = ApprovedAssessments(plan.RegulatedEntityId).ToDictionary(a => a.UniverseItemId);
            var list = new List<AuditPlanItem>();
            var seq = 0;
            foreach (var r in rows)
            {
                approved.TryGetValue(r.Id, out var a);
                var item = new AuditPlanItem { Id = Guid.NewGuid(), PlanId = plan.Id, UniverseItemId = r.Id, AssessmentId = a?.Id, Sequence = ++seq };
                if (a == null || a.EffectiveRating == null)
                {
                    item.Included = true;
                    item.Quarter = 1;
                    item.Rationale = "Not yet risk-assessed. Every activity and location must be risk-assessed before the plan is submitted (para 13).";
                    list.Add(item);
                    continue;
                }
                var rating = a.EffectiveRating.Value;
                var frequency = RbiaEngine.FrequencyMonths(m.FrequencyFor(rating), m.MaxIntervalMonths);
                var due = RbiaEngine.DueDate(r.LastAudited, frequency, plan.PeriodStart);
                var urgent = a.FullTesting || a.Escalated;
                item.Rating = rating;
                item.CellLabel = a.CellLabel;
                item.DueDate = due;
                item.Included = urgent || due <= plan.PeriodEnd;
                item.Quarter = urgent ? 1 : RbiaEngine.QuarterOf(due, plan.PeriodStart);
                item.Rationale = PlanRationale(a, rating, r.LastAudited, frequency, due, urgent, item.Included, plan.PeriodEnd);
                list.Add(item);
            }
            return list;
        }

        private static string PlanRationale(RiskAssessment a, OverallRating rating, DateTime? last, int? frequency, DateTime due, bool urgent, bool included, DateTime periodEnd)
        {
            string D(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string R(OverallRating? x) { var s = System.Text.RegularExpressions.Regex.Replace(x.ToString(), "(?<=[a-z])(?=[A-Z])", " "); return s.Length == 0 ? s : s[0] + s.Substring(1).ToLowerInvariant(); }
            var text = "Rated " + R(rating) + " (cell " + a.CellLabel + (a.OverrideStatus == OverrideStatus.Approved ? ", approved override of " + R(a.CalculatedRating) : "")
                + ", trend " + a.Trend + ", assessed " + D(a.AsOfDate) + "). "
                + (last == null ? "Never audited. " : "Last audited " + D(last.Value) + ". ")
                + "Frequency " + frequency + " months; due " + D(due) + ". ";
            if (a.FullTesting) text += "Cell requires 100 per cent transaction testing; scheduled in Q1. ";
            else if (a.Escalated) text += "Increasing trend: immediate audit attention; scheduled in Q1. ";
            else if (!included) text += "Not due by " + D(periodEnd) + ".";
            return text.Trim();
        }

        public void UpdatePlanItem(Guid planId, Guid itemId, int quarter, bool included, string note, byte[] rowVersion)
        {
            var (plan, _) = LoadPlan(planId, "UpdatePlanItem", MethodologyDrafters, tracking: true);
            if (plan.Status != PlanStatus.Draft) throw new ValidationFailedException("Only a draft plan can be changed.");
            var item = Db.AuditPlanItems.SingleOrDefault(i => i.Id == itemId && i.PlanId == planId);
            if (item == null) throw Access.Deny(plan.OrganisationId, "AuditPlanItem", itemId, "UpdatePlanItem: not found in plan");
            var text = Validation.Clean(note);
            new Validation()
                .Check(quarter >= 1 && quarter <= 4, "The quarter must be 1–4.")
                .Required(text, "Reason for the change", AuditPlanItem.NoteMaxLength)
                .Check(included || item.AssessmentId != null, "An unassessed item cannot be excluded; assess it first.")
                .ThrowIfInvalid();
            SetRowVersion(Db, plan, rowVersion);
            var before = "Q" + item.Quarter + (item.Included ? "" : " excluded");
            item.Quarter = quarter; item.Included = included; item.ChangeNote = text;
            Db.Entry(plan).State = System.Data.Entity.EntityState.Modified;   // the plan row version guards concurrent item edits
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.AuditPlanItemChanged, plan.OrganisationId, "AuditPlan", plan.Id,
                    "Item=" + item.UniverseItemId + "; From=" + before + "; To=Q" + quarter + (included ? "" : " excluded"));
            }, "This plan was changed by someone else. Reload and try again.");
        }

        private List<string> PlanGaps(AuditPlan plan)
        {
            var gaps = new List<string>();
            if (plan.GeneratedUtc == null) gaps.Add("Generate the plan from the approved assessments.");
            var current = CurrentMethodology(plan.RegulatedEntityId);
            if (current == null) gaps.Add("No approved methodology.");
            else if (plan.GeneratedUtc != null && plan.MethodologyId != current.Id) gaps.Add("A newer methodology was approved after generation. Generate again.");
            var rows = UniverseRows(plan.RegulatedEntityId).Where(r => r.IsActive).ToList();
            var planItems = Db.AuditPlanItems.AsNoTracking().Where(i => i.PlanId == plan.Id).ToList();
            foreach (var r in rows.Where(r => r.Rating == null)) gaps.Add(r.Code + " " + r.Name + " has no approved risk assessment (para 13).");
            if (plan.GeneratedUtc != null)
            {
                foreach (var r in rows.Where(r => planItems.All(i => i.UniverseItemId != r.Id))) gaps.Add(r.Code + " " + r.Name + " was added after generation. Generate again.");
                foreach (var i in planItems.Where(i => i.AssessmentId != null && rows.Any(r => r.Id == i.UniverseItemId && r.AssessmentId != i.AssessmentId)))
                    gaps.Add("The assessment behind " + rows.First(r => r.Id == i.UniverseItemId).Code + " changed after generation. Generate again.");
            }
            return gaps;
        }

        public PlanDetail GetPlan(Guid planId)
        {
            var (plan, s) = LoadPlan(planId, "GetPlan", OrganisationRole.None);
            var items = (from i in Db.AuditPlanItems.AsNoTracking()
                         join u in Db.UniverseItems.AsNoTracking() on i.UniverseItemId equals u.Id
                         where i.PlanId == planId
                         orderby i.Sequence
                         select new { i, u.Code, u.Name }).ToList();
            var names = Names(new[] { plan.CreatedByUserId, plan.SubmittedByUserId, plan.PublishedByUserId });
            var methodologyVersion = plan.MethodologyId == null ? (int?)null
                : Db.RiskMethodologies.AsNoTracking().Where(m => m.Id == plan.MethodologyId).Select(m => (int?)m.VersionNumber).FirstOrDefault();
            var draft = plan.Status == PlanStatus.Draft;
            var gaps = draft ? PlanGaps(plan) : new List<string>();
            return new PlanDetail
            {
                Header = HeaderOf(s),
                Id = plan.Id, Title = plan.Title, PeriodStart = plan.PeriodStart, PeriodEnd = plan.PeriodEnd, Status = plan.Status,
                MethodologyVersion = methodologyVersion, GeneratedUtc = plan.GeneratedUtc,
                Items = items.Select(x => new PlanItemView
                {
                    Id = x.i.Id, UniverseItemId = x.i.UniverseItemId, ItemCode = x.Code, ItemName = x.Name, Rating = x.i.Rating, CellLabel = x.i.CellLabel,
                    DueDate = x.i.DueDate, Quarter = x.i.Quarter, Included = x.i.Included, Rationale = x.i.Rationale, ChangeNote = x.i.ChangeNote
                }).ToList(),
                Gaps = gaps,
                BoardApprovalReference = plan.BoardApprovalReference, BoardApprovalDate = plan.BoardApprovalDate, DecisionNote = plan.DecisionNote,
                CreatedBy = Name(names, plan.CreatedByUserId), SubmittedBy = Name(names, plan.SubmittedByUserId), PublishedBy = Name(names, plan.PublishedByUserId), PublishedUtc = plan.PublishedUtc,
                CanEdit = draft && s.Has(MethodologyDrafters),
                CanSubmit = draft && s.Has(MethodologyDrafters) && gaps.Count == 0,
                CanPublish = plan.Status == PlanStatus.Submitted && s.Has(Publishers) && plan.SubmittedByUserId != Access.CurrentUserId,
                RowVersion = plan.RowVersion
            };
        }

        public void SubmitPlan(Guid planId, byte[] rowVersion)
        {
            var (plan, _) = LoadPlan(planId, "SubmitPlan", MethodologyDrafters, tracking: true);
            if (plan.Status != PlanStatus.Draft) throw new ValidationFailedException("Only a draft plan can be submitted.");
            var gaps = PlanGaps(plan);
            if (gaps.Count > 0) throw new ValidationFailedException(gaps);
            SetRowVersion(Db, plan, rowVersion);
            plan.Status = PlanStatus.Submitted; plan.SubmittedUtc = DateTime.UtcNow; plan.SubmittedByUserId = Access.CurrentUserId; plan.DecisionNote = null;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.AuditPlanSubmitted, plan.OrganisationId, "AuditPlan", plan.Id, "Included=" + Db.AuditPlanItems.Count(i => i.PlanId == planId && i.Included));
            }, "This plan was changed by someone else. Reload and try again.");
        }

        /// <summary>Publication records the Board / ACB approval of the AAP (para 4). A partner other than the submitter decides.</summary>
        public void DecidePlan(Guid planId, bool publish, string boardReference, DateTime? boardDate, string note, byte[] rowVersion)
        {
            var (plan, _) = LoadPlan(planId, "DecidePlan", Publishers, tracking: true);
            RequireDifferentPerson(plan.OrganisationId, "AuditPlan", planId, "DecidePlan", plan.SubmittedByUserId);
            if (plan.Status != PlanStatus.Submitted) throw new ValidationFailedException("Only a submitted plan can be published or returned.");
            var reference = Validation.Clean(boardReference);
            var text = Validation.Clean(note);
            new Validation()
                .Optional(reference, "Approval reference", AuditPlan.ReferenceMaxLength)
                .Optional(text, "Note", AuditPlan.NoteMaxLength)
                .Check(!publish || reference != null, "Record the Board / ACB approval reference (para 4).")
                .Check(!publish || boardDate != null, "Record the Board / ACB approval date.")
                .Check(boardDate == null || boardDate.Value.Date <= Today, "The approval date cannot be in the future.")
                .Check(publish || text != null, "Give a reason for returning the plan.")
                .ThrowIfInvalid();
            if (publish)
            {
                var gaps = PlanGaps(plan).Where(g => !g.StartsWith("Generate the plan", StringComparison.Ordinal)).ToList();
                if (gaps.Count > 0) throw new ValidationFailedException(new[] { "The plan is out of date and must be returned:" }.Concat(gaps));
            }
            SetRowVersion(Db, plan, rowVersion);
            plan.Status = publish ? PlanStatus.Published : PlanStatus.Draft;
            plan.DecisionNote = text;
            if (publish)
            {
                plan.PublishedUtc = DateTime.UtcNow; plan.PublishedByUserId = Access.CurrentUserId;
                plan.BoardApprovalReference = reference; plan.BoardApprovalDate = boardDate?.Date;
            }
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(publish ? AuditActions.AuditPlanPublished : AuditActions.AuditPlanReturned, plan.OrganisationId, "AuditPlan", plan.Id,
                    publish ? "Board=" + reference : "Returned");
            }, "This plan was changed by someone else. Reload and try again.");
        }
    }
}
