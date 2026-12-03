using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Evidence;
using Regtech.Domain.Risk;
using Regtech.Domain.Workpapers;

namespace Regtech.Application.Workpapers
{
    /// <summary>Engagement workpapers: population and sample, deterministic results, exceptions, evidence, review and sign-off.</summary>
    public sealed partial class WorkpaperService
    {
        // ================================================================ access

        private sealed class WorkpaperAccess
        {
            public Workpaper Workpaper;
            public EngagementAccess Engagement;
            public bool CanEditTeam => Engagement.CanUploadAsTeam;
            public bool CanReviewRole => Engagement.CanView && Engagement.IsActive && (Engagement.IsReviewer || Engagement.IsLead || Engagement.IsPartner);
        }

        private WorkpaperAccess Load(Guid workpaperId, string operation, bool tracking = true)
        {
            var w = tracking ? Db.Workpapers.SingleOrDefault(x => x.Id == workpaperId) : Db.Workpapers.AsNoTracking().SingleOrDefault(x => x.Id == workpaperId);
            if (w == null) throw Access.Deny(null, "Workpaper", workpaperId, operation + ": not found");
            var access = Access.EngagementAccessFor(w.EngagementId);
            if (access == null || !access.CanView) throw Access.Deny(w.OrganisationId, "Workpaper", workpaperId, operation + ": not on team");
            return new WorkpaperAccess { Workpaper = w, Engagement = access };
        }

        /// <summary>A Draft workpaper that the caller may change as a non-read-only team member.</summary>
        private WorkpaperAccess Editable(Guid workpaperId, string operation)
        {
            var a = Load(workpaperId, operation);
            if (!a.CanEditTeam) throw Access.Deny(a.Workpaper.OrganisationId, "Workpaper", workpaperId, operation + ": requires a non-read-only team member on an active engagement");
            if (a.Workpaper.Status != WorkpaperStatus.Draft) throw new ValidationFailedException("Only a draft workpaper can be changed. A reviewer can return a submitted workpaper.");
            return a;
        }

        private WorkpaperAccess Reviewable(Guid workpaperId, string operation)
        {
            var a = Load(workpaperId, operation);
            if (!a.CanReviewRole) throw Access.Deny(a.Workpaper.OrganisationId, "Workpaper", workpaperId, operation + ": requires the engagement reviewer, lead or a partner");
            return a;
        }

        private void Touch(Workpaper w)
        {
            w.UpdatedUtc = DateTime.UtcNow;
            w.UpdatedByUserId = Access.CurrentUserId;
        }

        private static bool Applicable(AuditProcedure p, AuditType type, EntityCategory category) =>
            CodeList.Parse(p.AuditTypes).Contains((int)type) && CodeList.Parse(p.EntityCategories).Contains((int)category);

        // ================================================================ list and create

        public WorkpaperList GetWorkpapers(Guid engagementId)
        {
            var access = Access.LoadEngagement(engagementId, "GetWorkpapers");
            var e = access.Engagement;
            var entity = Db.RegulatedEntities.AsNoTracking().Single(x => x.Id == e.RegulatedEntityId);
            var rows = Db.Workpapers.AsNoTracking().Where(w => w.EngagementId == engagementId).OrderBy(w => w.Number).ToList();
            var ids = rows.Select(w => w.Id).ToList();
            var procIds = rows.Select(w => w.ProcedureId).Distinct().ToList();
            var procs = Db.Procedures.AsNoTracking().Where(p => procIds.Contains(p.Id)).ToDictionary(p => p.Id);
            var items = Db.SampleItems.AsNoTracking().Where(i => ids.Contains(i.WorkpaperId)).Select(i => i.WorkpaperId).ToList();
            var exceptions = Db.WorkpaperExceptions.AsNoTracking().Where(x => ids.Contains(x.WorkpaperId)).Select(x => new { x.WorkpaperId, x.Disposition }).ToList();
            var units = Db.BusinessUnits.AsNoTracking().Where(u => u.RegulatedEntityId == e.RegulatedEntityId).ToList();
            var names = Names(rows.Select(w => w.CreatedByUserId).Concat(rows.Select(w => w.ReviewedByUserId)));

            var approved = Db.Procedures.AsNoTracking().Where(p => p.OrganisationId == e.OrganisationId && p.Status == ProcedureStatus.Approved).ToList()
                .Where(p => Applicable(p, e.AuditType, entity.Category)).OrderBy(p => p.Code).ToList();
            var steps = (from st in Db.ProgrammeSteps.AsNoTracking()
                         join pr in Db.Programmes.AsNoTracking() on st.ProgrammeId equals pr.Id
                         where pr.EngagementId == engagementId && pr.Status == ProgrammeStatus.Approved
                         orderby pr.Title, st.Sequence
                         select new { st.Id, pr.Title, st.Sequence, st.Area }).ToList();

            return new WorkpaperList
            {
                EngagementId = e.Id, EngagementReference = e.Reference, EngagementTitle = e.Title, AuditType = e.AuditType, Category = entity.Category,
                CanCreate = access.CanUploadAsTeam,
                Workpapers = rows.Select(w => new WorkpaperSummary
                {
                    Id = w.Id, Number = w.Number, Title = w.Title,
                    Procedure = procs.TryGetValue(w.ProcedureId, out var p) ? p.Code + " v" + p.Version : null,
                    Unit = w.BusinessUnitId == null ? null : units.Where(u => u.Id == w.BusinessUnitId).Select(u => u.Code + " " + u.Name).FirstOrDefault(),
                    Status = w.Status, Outcome = w.Outcome,
                    Items = items.Count(i => i == w.Id),
                    Exceptions = exceptions.Count(x => x.WorkpaperId == w.Id),
                    OpenExceptions = exceptions.Count(x => x.WorkpaperId == w.Id && x.Disposition == ExceptionDisposition.Open),
                    PreparedBy = Name(names, w.CreatedByUserId), ReviewedBy = Name(names, w.ReviewedByUserId)
                }).ToList(),
                Procedures = approved.Select(p => new WorkOption { Id = p.Id, Text = p.Code + " v" + p.Version + " · " + p.Title }).ToList(),
                ProgrammeSteps = steps.Select(s => new WorkOption { Id = s.Id, Text = s.Title + " #" + s.Sequence + " · " + s.Area }).ToList(),
                Units = units.Where(u => u.IsActive).OrderBy(u => u.Code).Select(u => new WorkOption { Id = u.Id, Text = u.Code + " " + u.Name }).ToList()
            };
        }

        public Guid CreateWorkpaper(Guid engagementId, WorkpaperCreateInput input)
        {
            var access = Access.LoadEngagement(engagementId, "CreateWorkpaper");
            var e = access.Engagement;
            if (!access.CanUploadAsTeam) throw Access.Deny(e.OrganisationId, "Engagement", engagementId, "CreateWorkpaper: requires a non-read-only team member on an active engagement");
            var entity = Db.RegulatedEntities.AsNoTracking().Single(x => x.Id == e.RegulatedEntityId);
            var procedure = Db.Procedures.AsNoTracking().SingleOrDefault(p => p.Id == input.ProcedureId && p.OrganisationId == e.OrganisationId);
            if (procedure == null) throw Access.Deny(e.OrganisationId, "Procedure", input.ProcedureId, "CreateWorkpaper: procedure not in organisation");
            var stepId = input.ProgrammeStepId;
            var unitId = input.BusinessUnitId;
            var title = Validation.Clean(input.Title) ?? (procedure != null ? procedure.Title : null);
            new Validation()
                .Check(procedure != null, "Choose a procedure from this organisation's library.")
                .Check(procedure == null || procedure.Status == ProcedureStatus.Approved, "Only an approved procedure can be used.")
                .Check(procedure == null || Applicable(procedure, e.AuditType, entity.Category),
                    "The procedure does not apply to this engagement's audit type (" + e.AuditType + ") and entity category (" + entity.Category + ").")
                .Check(stepId == null || (from st in Db.ProgrammeSteps join pr in Db.Programmes on st.ProgrammeId equals pr.Id
                                          where st.Id == stepId && pr.EngagementId == engagementId && pr.Status == ProgrammeStatus.Approved select st.Id).Any(),
                    "The programme step must belong to an approved programme of this engagement.")
                .Check(unitId == null || Db.BusinessUnits.Any(u => u.Id == unitId && u.RegulatedEntityId == e.RegulatedEntityId), "The branch or unit must belong to the engagement's entity.")
                .Required(title, "Title", Workpaper.TitleMaxLength)
                .ThrowIfInvalid();
            var w = new Workpaper
            {
                Id = Guid.NewGuid(), OrganisationId = e.OrganisationId, EngagementId = engagementId, ProcedureId = procedure.Id,
                ProgrammeStepId = stepId, BusinessUnitId = unitId, Title = title, SamplingMethod = procedure.SamplingMethod,
                PopulationDescription = procedure.Population, Status = WorkpaperStatus.Draft, Outcome = WorkpaperOutcome.Incomplete,
                CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                w.Number = (Db.Workpapers.Where(x => x.EngagementId == engagementId).Select(x => (int?)x.Number).Max() ?? 0) + 1;
                Db.Workpapers.Add(w);
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperCreated, w.OrganisationId, "Workpaper", w.Id,
                    "Engagement=" + engagementId + "; Number=" + w.Number + "; Procedure=" + procedure.Code + " v" + procedure.Version);
                return w.Id;
            }, "Another workpaper was created at the same time. Try again.");
        }

        // ================================================================ detail

        /// <summary>The linked universe item's current approved assessment, when it requires 100 % testing (Phase 7 cell flag).</summary>
        private (bool Required, string Reason) FullTesting(Workpaper w)
        {
            if (w.ProgrammeStepId == null) return (false, null);
            var stepId = w.ProgrammeStepId;
            var itemId = Db.ProgrammeSteps.AsNoTracking().Where(s => s.Id == stepId).Select(s => s.UniverseItemId).SingleOrDefault();
            if (itemId == null) return (false, null);
            var a = Db.RiskAssessments.AsNoTracking().Where(x => x.UniverseItemId == itemId && x.Status == AssessmentStatus.Approved)
                .OrderByDescending(x => x.ApprovedUtc).FirstOrDefault();
            if (a == null || !a.FullTesting) return (false, null);
            var item = Db.UniverseItems.AsNoTracking().Where(i => i.Id == itemId).Select(i => i.Code + " " + i.Name).Single();
            return (true, "The approved risk assessment of " + item + " (cell " + a.CellLabel + ") requires 100 % transaction testing.");
        }

        public WorkpaperDetail GetWorkpaper(Guid workpaperId)
        {
            var a = Load(workpaperId, "GetWorkpaper", tracking: false);
            var w = a.Workpaper;
            var e = a.Engagement.Engagement;
            var procedure = Db.Procedures.AsNoTracking().Single(p => p.Id == w.ProcedureId);
            var member = Access.Membership(w.OrganisationId);
            var items = Db.SampleItems.AsNoTracking().Where(i => i.WorkpaperId == w.Id).OrderBy(i => i.Sequence).ToList();
            var exceptions = Db.WorkpaperExceptions.AsNoTracking().Where(x => x.WorkpaperId == w.Id).OrderBy(x => x.CreatedUtc).ToList();
            var notes = Db.ReviewNotes.AsNoTracking().Where(n => n.WorkpaperId == w.Id).OrderBy(n => n.RaisedUtc).ToList();
            var linked = Db.WorkpaperEvidence.AsNoTracking().Where(l => l.WorkpaperId == w.Id).Select(l => l.EvidenceFileId).ToList();
            var files = Db.EvidenceFiles.AsNoTracking().Where(f => f.EngagementId == w.EngagementId).ToList();
            var names = Names(new[] { w.CreatedByUserId, w.SubmittedByUserId, w.ReviewedByUserId, w.SampleDrawnByUserId, w.PhysicalVerifiedByUserId }
                .Concat(items.Select(i => i.TestedByUserId)).Concat(exceptions.Select(x => x.DispositionByUserId))
                .Concat(notes.SelectMany(n => new[] { n.RaisedByUserId, n.RespondedByUserId, n.ClearedByUserId })));
            var full = FullTesting(w);
            var conclusion = WorkpaperRules.Conclude(items);
            var problems = SubmissionProblems(w, procedure, items, exceptions, full.Required);
            var me = Access.CurrentUserId;
            var clauses = ParseIds(w.ClauseIds).ToList();
            var valid = _library.ValidCitations(clauses);
            var stepText = w.ProgrammeStepId == null ? null : (from st in Db.ProgrammeSteps.AsNoTracking() join pr in Db.Programmes.AsNoTracking() on st.ProgrammeId equals pr.Id
                                                            where st.Id == w.ProgrammeStepId select pr.Title + " #" + st.Sequence + " · " + st.Area).FirstOrDefault();
            var testers = items.Where(i => i.TestedByUserId != null).Select(i => i.TestedByUserId).Distinct().ToList();

            return new WorkpaperDetail
            {
                Id = w.Id, EngagementId = w.EngagementId, EngagementReference = e.Reference, Number = w.Number, Title = w.Title, Status = w.Status,
                Unit = w.BusinessUnitId == null ? null : Db.BusinessUnits.AsNoTracking().Where(u => u.Id == w.BusinessUnitId).Select(u => u.Code + " " + u.Name).FirstOrDefault(),
                ProgrammeStep = stepText,
                Procedure = Detail(procedure, member),
                FullTestingRequired = full.Required, FullTestingReason = full.Reason,
                Population = new WorkpaperPopulationInput
                {
                    PopulationDescription = w.PopulationDescription, PopulationSource = w.PopulationSource, PopulationSize = w.PopulationSize,
                    CompletenessNote = w.CompletenessNote, SamplingMethod = w.SamplingMethod, SamplingRationale = w.SamplingRationale
                },
                SampleSize = w.SampleSize, SampleSeed = w.SampleSeed, SamplingEngineVersion = w.SamplingEngineVersion, SampleDrawnUtc = w.SampleDrawnUtc,
                SampleDrawnBy = Name(names, w.SampleDrawnByUserId),
                Items = items.Select(i => new SampleItemView
                {
                    Id = i.Id, Sequence = i.Sequence, PopulationIndex = i.PopulationIndex, ItemReference = i.ItemReference, ExpectedAmount = i.ExpectedAmount,
                    ObservedAmount = i.ObservedAmount, Result = i.Result, ResultSource = i.ResultSource, Note = i.Note,
                    EvidenceFile = i.EvidenceFileId == null ? null : files.Where(f => f.Id == i.EvidenceFileId).Select(f => f.OriginalFileName + " v" + f.Version).FirstOrDefault(),
                    TestedBy = Name(names, i.TestedByUserId), TestedUtc = i.TestedUtc
                }).ToList(),
                Exceptions = exceptions.Select(x => new ExceptionView
                {
                    Id = x.Id, SampleSequence = items.Where(i => i.Id == x.SampleItemId).Select(i => (int?)i.Sequence).FirstOrDefault(),
                    Description = x.Description, Severity = x.Severity, SuspectedIrregularity = x.SuspectedIrregularity, Disposition = x.Disposition,
                    DispositionNote = x.DispositionNote, DispositionReference = x.DispositionReference, DispositionDate = x.DispositionDate,
                    DispositionBy = Name(names, x.DispositionByUserId), Problems = WorkpaperRules.DispositionProblems(x).ToList()
                }).ToList(),
                Evidence = files.Where(f => linked.Contains(f.Id)).Select(f => new WorkOption { Id = f.Id, Text = f.OriginalFileName + " v" + f.Version + " · SHA-256 " + f.Sha256 }).ToList(),
                AvailableEvidence = files.Where(f => !linked.Contains(f.Id) && EvidenceRules.IsDownloadable(f)).OrderBy(f => f.OriginalFileName)
                    .Select(f => new WorkOption { Id = f.Id, Text = f.OriginalFileName + " v" + f.Version }).ToList(),
                Citations = clauses.Select(c => valid.TryGetValue(c, out var cite) ? cite : "Clause no longer verified/published (" + c + ")").ToList(),
                Narrative = w.Narrative, NarrativeAdoptedFromAi = w.NarrativeAdoptedFromAi, AiDraftNarrative = w.AiDraftNarrative,
                PhysicalVerificationRequired = procedure.RequiresPhysicalVerification,
                PhysicalVerifiedBy = Name(names, w.PhysicalVerifiedByUserId), PhysicalVerifiedOn = w.PhysicalVerifiedOn,
                PhysicalVerificationPlace = w.PhysicalVerificationPlace, PhysicalVerificationNote = w.PhysicalVerificationNote,
                Conclusion = conclusion, StoredResultSha256 = w.ResultSha256, SubmissionProblems = problems.ToList(), ReturnNote = w.ReturnNote,
                ReviewNotes = notes.Select(n => new ReviewNoteView
                {
                    Id = n.Id, Text = n.Text, Status = n.Status, RaisedBy = Name(names, n.RaisedByUserId), RaisedUtc = n.RaisedUtc,
                    Response = n.Response, RespondedBy = Name(names, n.RespondedByUserId), ClearedBy = Name(names, n.ClearedByUserId)
                }).ToList(),
                PreparedBy = Name(names, w.CreatedByUserId), SubmittedBy = Name(names, w.SubmittedByUserId), SubmittedUtc = w.SubmittedUtc,
                ReviewedBy = Name(names, w.ReviewedByUserId), ReviewedUtc = w.ReviewedUtc,
                CanEdit = w.Status == WorkpaperStatus.Draft && a.CanEditTeam,
                CanSubmit = w.Status == WorkpaperStatus.Draft && a.CanEditTeam && problems.Count == 0,
                CanReview = w.Status == WorkpaperStatus.Submitted && a.CanReviewRole && w.CreatedByUserId != me && w.SubmittedByUserId != me,
                CanSignOff = w.Status == WorkpaperStatus.Submitted && a.CanReviewRole && w.CreatedByUserId != me && w.SubmittedByUserId != me
                    && w.PhysicalVerifiedByUserId != me && !testers.Contains(me) && notes.All(n => n.Status == ReviewNoteStatus.Cleared),
                RowVersion = w.RowVersion
            };
        }

        /// <summary>Everything that stops submission (empty when the workpaper can be submitted).</summary>
        private static IReadOnlyList<string> SubmissionProblems(Workpaper w, AuditProcedure procedure, IReadOnlyList<WorkpaperSampleItem> items,
            IReadOnlyList<WorkpaperException> exceptions, bool fullTestingRequired)
        {
            var p = new List<string>();
            if (string.IsNullOrWhiteSpace(w.PopulationDescription)) p.Add("Describe the population.");
            if (string.IsNullOrWhiteSpace(w.PopulationSource)) p.Add("Record where the population came from (system, report, extraction).");
            if (string.IsNullOrWhiteSpace(w.CompletenessNote)) p.Add("Say how the completeness of the population was checked; it is never assumed.");
            if (fullTestingRequired && w.SamplingMethod != SamplingMethod.Full) p.Add("The linked risk assessment requires 100 % testing: use the Full method.");
            switch (w.SamplingMethod)
            {
                case SamplingMethod.Full:
                    if (w.PopulationSize == null) p.Add("Record the population size.");
                    else if (w.SampleDrawnUtc == null || items.Count != w.PopulationSize) p.Add("Select every item of the population (Full method).");
                    break;
                case SamplingMethod.Random:
                    if (w.PopulationSize == null) p.Add("Record the population size.");
                    if (w.SampleDrawnUtc == null || w.SampleSeed == null || items.Count != w.SampleSize) p.Add("Draw the seeded random sample.");
                    break;
                case SamplingMethod.Judgemental:
                case SamplingMethod.InquiryObservation:
                    if (string.IsNullOrWhiteSpace(w.SamplingRationale)) p.Add("Give the rationale for the items chosen.");
                    break;
            }
            if (items.Count == 0) p.Add("Add at least one item.");
            var untested = items.Count(i => i.Result == SampleResult.NotTested);
            if (untested > 0) p.Add(untested + " item(s) have no result yet.");
            if (items.Count > 0 && untested == 0 && items.All(i => i.Result == SampleResult.NotApplicable)) p.Add("At least one item must be tested.");
            foreach (var i in items.Where(i => i.Result == SampleResult.Exception && exceptions.All(x => x.SampleItemId != i.Id)))
                p.Add("Item " + i.Sequence + " is an exception: record the exception and its severity.");
            foreach (var x in exceptions) p.AddRange(WorkpaperRules.DispositionProblems(x));
            if (procedure.RequiresPhysicalVerification && w.PhysicalVerifiedByUserId == null)
                p.Add("The procedure requires physical verification: the auditor who performed it must record it. Documents alone are not physical verification.");
            if (string.IsNullOrWhiteSpace(w.Narrative)) p.Add("Write the narrative (an AI draft counts only once adopted).");
            return p;
        }

        // ================================================================ population and sample

        public void UpdatePopulation(Guid workpaperId, WorkpaperPopulationInput input, byte[] rowVersion)
        {
            var a = Editable(workpaperId, "UpdatePopulation");
            var w = a.Workpaper;
            var hasItems = Db.SampleItems.Any(i => i.WorkpaperId == w.Id);
            new Validation()
                .Optional(Validation.Clean(input.PopulationDescription), "Population", Workpaper.TextMaxLength)
                .Optional(Validation.Clean(input.PopulationSource), "Population source", Workpaper.ShortMaxLength)
                .Optional(Validation.Clean(input.CompletenessNote), "Completeness check", Workpaper.TextMaxLength)
                .Optional(Validation.Clean(input.SamplingRationale), "Sampling rationale", Workpaper.TextMaxLength)
                .Defined(input.SamplingMethod, "Sampling method")
                .Check(input.PopulationSize == null || (input.PopulationSize >= 1 && input.PopulationSize <= SamplingEngine.MaxPopulation), "The population size must be 1–" + SamplingEngine.MaxPopulation + ".")
                .Check(!hasItems || (input.SamplingMethod == w.SamplingMethod && input.PopulationSize == w.PopulationSize),
                    "Remove the selected items before changing the sampling method or population size.")
                .ThrowIfInvalid();
            SetRowVersion(Db, w, rowVersion);
            w.PopulationDescription = Validation.Clean(input.PopulationDescription);
            w.PopulationSource = Validation.Clean(input.PopulationSource);
            w.PopulationSize = input.PopulationSize;
            w.CompletenessNote = Validation.Clean(input.CompletenessNote);
            w.SamplingMethod = input.SamplingMethod;
            w.SamplingRationale = Validation.Clean(input.SamplingRationale);
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperUpdated, w.OrganisationId, "Workpaper", w.Id,
                    "Population; Method=" + w.SamplingMethod + "; Size=" + w.PopulationSize);
            }, "This workpaper was changed by someone else. Reload and try again.");
        }

        /// <summary>
        /// Selects the items for the Full or Random method (seeded, reproducible). A seed is generated when none is given and is
        /// always recorded. Allowed while no item has a result.
        /// </summary>
        public int DrawSample(Guid workpaperId, int? sampleSize, int? seed, byte[] rowVersion)
        {
            var a = Editable(workpaperId, "DrawSample");
            var w = a.Workpaper;
            var existing = Db.SampleItems.Where(i => i.WorkpaperId == w.Id).ToList();
            new Validation()
                .Check(w.SamplingMethod == SamplingMethod.Full || w.SamplingMethod == SamplingMethod.Random, "Drawing applies to the Full and Random methods; add items by hand for the others.")
                .Check(w.PopulationSize != null, "Record the population size first.")
                .Check(existing.All(i => i.Result == SampleResult.NotTested), "Items already have results: the sample can no longer be redrawn.")
                .ThrowIfInvalid();
            IReadOnlyList<int> picks;
            try
            {
                if (w.SamplingMethod == SamplingMethod.Full)
                {
                    picks = SamplingEngine.Full(w.PopulationSize.Value);
                    seed = null;
                }
                else
                {
                    if (sampleSize == null) throw new ValidationFailedException("Give the sample size (the bank's sampling policy decides it; none is prescribed).");
                    seed = seed ?? NewSeed();
                    picks = SamplingEngine.Select(w.PopulationSize.Value, sampleSize.Value, seed.Value);
                }
            }
            catch (ArgumentException ex)
            {
                throw new ValidationFailedException(ex.Message);
            }
            SetRowVersion(Db, w, rowVersion);
            w.SampleSize = picks.Count;
            w.SampleSeed = seed;
            w.SamplingEngineVersion = SamplingEngine.Version;
            w.SampleDrawnUtc = DateTime.UtcNow;
            w.SampleDrawnByUserId = Access.CurrentUserId;
            Touch(w);
            var rows = picks.Select((index, k) => new WorkpaperSampleItem
            {
                Id = Guid.NewGuid(), WorkpaperId = w.Id, Sequence = k + 1, PopulationIndex = index, Result = SampleResult.NotTested
            }).ToList();
            return InTransaction(() =>
            {
                var exceptionsOfOld = Db.WorkpaperExceptions.Where(x => x.WorkpaperId == w.Id && x.SampleItemId != null).ToList();
                Db.WorkpaperExceptions.RemoveRange(exceptionsOfOld);
                Db.SampleItems.RemoveRange(existing);
                Db.SaveChanges();
                Db.SampleItems.AddRange(rows);
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperSampleDrawn, w.OrganisationId, "Workpaper", w.Id,
                    "Method=" + w.SamplingMethod + "; Population=" + w.PopulationSize + "; Sample=" + rows.Count + "; Seed=" + (seed?.ToString(CultureInfo.InvariantCulture) ?? "n/a") +
                    "; Engine=" + SamplingEngine.Version + (existing.Count > 0 ? "; Redrawn=" + existing.Count : ""));
                return rows.Count;
            }, "This workpaper was changed by someone else. Reload and try again.");
        }

        private static int NewSeed()
        {
            var bytes = new byte[4];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToInt32(bytes, 0) & int.MaxValue;
        }

        /// <summary>Adds a hand-picked item (Judgemental or Inquiry/observation methods).</summary>
        public Guid AddSampleItem(Guid workpaperId, string itemReference)
        {
            var a = Editable(workpaperId, "AddSampleItem");
            var w = a.Workpaper;
            var reference = Validation.Clean(itemReference);
            var count = Db.SampleItems.Count(i => i.WorkpaperId == w.Id);
            new Validation()
                .Check(w.SamplingMethod == SamplingMethod.Judgemental || w.SamplingMethod == SamplingMethod.InquiryObservation, "Items are added by hand only for the Judgemental and Inquiry/observation methods.")
                .Required(reference, "Item reference", WorkpaperSampleItem.ReferenceMaxLength)
                .Check(count < Workpaper.MaxSampleItems, "At most " + Workpaper.MaxSampleItems + " items.")
                .ThrowIfInvalid();
            var item = new WorkpaperSampleItem { Id = Guid.NewGuid(), WorkpaperId = w.Id, ItemReference = reference, Result = SampleResult.NotTested };
            Touch(w);
            return InTransaction(() =>
            {
                item.Sequence = (Db.SampleItems.Where(i => i.WorkpaperId == w.Id).Select(i => (int?)i.Sequence).Max() ?? 0) + 1;
                Db.SampleItems.Add(item);
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperUpdated, w.OrganisationId, "Workpaper", w.Id, "AddedItem=" + item.Sequence);
                return item.Id;
            }, "Another item was added at the same time. Try again.");
        }

        public void RemoveSampleItem(Guid workpaperId, Guid itemId)
        {
            var a = Editable(workpaperId, "RemoveSampleItem");
            var w = a.Workpaper;
            var item = Db.SampleItems.SingleOrDefault(i => i.Id == itemId && i.WorkpaperId == w.Id);
            if (item == null) throw Access.Deny(w.OrganisationId, "SampleItem", itemId, "RemoveSampleItem: not in workpaper");
            new Validation()
                .Check(item.PopulationIndex == null, "Drawn items cannot be removed one by one; redraw the sample instead.")
                .Check(!Db.WorkpaperExceptions.Any(x => x.SampleItemId == itemId), "Remove the item's exceptions first.")
                .ThrowIfInvalid();
            Touch(w);
            InTransaction(() =>
            {
                Db.SampleItems.Remove(item);
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperUpdated, w.OrganisationId, "Workpaper", w.Id, "RemovedItem=" + item.Sequence);
            });
        }

        /// <summary>
        /// Records an item's result. With both amounts the comparison decides (|observed − expected| ≤ the procedure's tolerance);
        /// otherwise the auditor's explicit result is used. Agents cannot call this.
        /// </summary>
        public SampleResult RecordResult(Guid workpaperId, Guid itemId, SampleResultInput input)
        {
            var a = Editable(workpaperId, "RecordResult");
            var w = a.Workpaper;
            var item = Db.SampleItems.SingleOrDefault(i => i.Id == itemId && i.WorkpaperId == w.Id);
            if (item == null) throw Access.Deny(w.OrganisationId, "SampleItem", itemId, "RecordResult: not in workpaper");
            var procedure = Db.Procedures.AsNoTracking().Single(p => p.Id == w.ProcedureId);
            var fileId = input.EvidenceFileId;
            var compared = input.ExpectedAmount.HasValue && input.ObservedAmount.HasValue;
            new Validation()
                .Optional(Validation.Clean(input.ItemReference), "Item reference", WorkpaperSampleItem.ReferenceMaxLength)
                .Optional(Validation.Clean(input.Note), "Note", WorkpaperSampleItem.NoteMaxLength)
                .Defined(input.Result, "Result")
                .Check(compared || input.Result != SampleResult.NotTested, "Choose a result, or give both the expected and the observed amount.")
                .Check(input.ExpectedAmount.HasValue == input.ObservedAmount.HasValue, "Give both amounts for a comparison, or neither.")
                .Check(fileId == null || Db.EvidenceFiles.Any(f => f.Id == fileId && f.EngagementId == w.EngagementId), "The evidence file must belong to this engagement.")
                .ThrowIfInvalid();
            var result = compared ? WorkpaperRules.Compare(input.ExpectedAmount.Value, input.ObservedAmount.Value, procedure.ValueTolerance) : input.Result;
            if (result == SampleResult.NotApplicable && string.IsNullOrWhiteSpace(input.Note)) throw new ValidationFailedException("Say why the item is not applicable.");
            if (item.Result == SampleResult.Exception && result != SampleResult.Exception && Db.WorkpaperExceptions.Any(x => x.SampleItemId == itemId))
                throw new ValidationFailedException("Remove or dispose of the item's exception as 'Not an exception' instead of changing the result.");
            item.ItemReference = Validation.Clean(input.ItemReference) ?? item.ItemReference;
            item.ExpectedAmount = input.ExpectedAmount;
            item.ObservedAmount = input.ObservedAmount;
            item.Result = result;
            item.ResultSource = compared ? ResultSource.ValueComparison : ResultSource.Manual;
            item.Note = Validation.Clean(input.Note);
            item.EvidenceFileId = fileId;
            item.TestedUtc = DateTime.UtcNow;
            item.TestedByUserId = Access.CurrentUserId;
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperResultRecorded, w.OrganisationId, "Workpaper", w.Id,
                    "Item=" + item.Sequence + "; Result=" + result + "; Source=" + item.ResultSource +
                    (compared ? "; Expected=" + WorkpaperRules.Amount(input.ExpectedAmount.Value) + "; Observed=" + WorkpaperRules.Amount(input.ObservedAmount.Value) + "; Tolerance=" + WorkpaperRules.Amount(procedure.ValueTolerance) : ""));
            });
            return result;
        }

        // ================================================================ exceptions

        public Guid AddException(Guid workpaperId, ExceptionInput input)
        {
            var a = Editable(workpaperId, "AddException");
            var w = a.Workpaper;
            var itemId = input.SampleItemId;
            var text = Validation.Clean(input.Description);
            new Validation()
                .Required(text, "Description", WorkpaperException.TextMaxLength)
                .Defined(input.Severity, "Severity")
                .Check(itemId == null || Db.SampleItems.Any(i => i.Id == itemId && i.WorkpaperId == w.Id && i.Result == SampleResult.Exception),
                    "Link the exception to an item of this workpaper whose result is Exception.")
                .ThrowIfInvalid();
            var x = new WorkpaperException
            {
                Id = Guid.NewGuid(), WorkpaperId = w.Id, SampleItemId = itemId, Description = text, Severity = input.Severity,
                SuspectedIrregularity = input.SuspectedIrregularity, Disposition = ExceptionDisposition.Open,
                CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            Touch(w);
            return InTransaction(() =>
            {
                Db.WorkpaperExceptions.Add(x);
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperExceptionRecorded, w.OrganisationId, "Workpaper", w.Id,
                    "Exception=" + x.Id + "; Severity=" + x.Severity + "; Suspected=" + x.SuspectedIrregularity);
                return x.Id;
            });
        }

        public void DisposeException(Guid workpaperId, Guid exceptionId, DispositionInput input)
        {
            var a = Editable(workpaperId, "DisposeException");
            var w = a.Workpaper;
            var x = Db.WorkpaperExceptions.SingleOrDefault(e => e.Id == exceptionId && e.WorkpaperId == w.Id);
            if (x == null) throw Access.Deny(w.OrganisationId, "WorkpaperException", exceptionId, "DisposeException: not in workpaper");
            new Validation()
                .Defined(input.Disposition, "Disposition")
                .Check(input.Disposition != ExceptionDisposition.Open, "Choose a disposition.")
                .Optional(Validation.Clean(input.Note), "Note", WorkpaperException.TextMaxLength)
                .Optional(Validation.Clean(input.Reference), "Reference", WorkpaperException.ReferenceMaxLength)
                .Check(input.Date == null || input.Date.Value.Date <= Today, "The date cannot be in the future.")
                .ThrowIfInvalid();
            var candidate = new WorkpaperException
            {
                Description = x.Description, Severity = x.Severity, SuspectedIrregularity = x.SuspectedIrregularity, Disposition = input.Disposition,
                DispositionNote = Validation.Clean(input.Note), DispositionReference = Validation.Clean(input.Reference), DispositionDate = input.Date?.Date
            };
            var problems = WorkpaperRules.DispositionProblems(candidate);
            if (problems.Count > 0) throw new ValidationFailedException(problems);
            x.Disposition = candidate.Disposition;
            x.DispositionNote = candidate.DispositionNote;
            x.DispositionReference = candidate.DispositionReference;
            x.DispositionDate = candidate.DispositionDate;
            x.DispositionByUserId = Access.CurrentUserId;
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperExceptionDisposed, w.OrganisationId, "Workpaper", w.Id, "Exception=" + x.Id + "; Disposition=" + x.Disposition);
            });
        }

        public void RemoveException(Guid workpaperId, Guid exceptionId)
        {
            var a = Editable(workpaperId, "RemoveException");
            var w = a.Workpaper;
            var x = Db.WorkpaperExceptions.SingleOrDefault(e => e.Id == exceptionId && e.WorkpaperId == w.Id);
            if (x == null) throw Access.Deny(w.OrganisationId, "WorkpaperException", exceptionId, "RemoveException: not in workpaper");
            Touch(w);
            InTransaction(() =>
            {
                Db.WorkpaperExceptions.Remove(x);
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperUpdated, w.OrganisationId, "Workpaper", w.Id, "RemovedException=" + exceptionId);
            });
        }

        // ================================================================ evidence, citations, physical verification, narrative

        public void LinkEvidence(Guid workpaperId, Guid evidenceFileId)
        {
            var a = Editable(workpaperId, "LinkEvidence");
            var w = a.Workpaper;
            var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(f => f.Id == evidenceFileId && f.EngagementId == w.EngagementId);
            if (file == null) throw Access.Deny(w.OrganisationId, "EvidenceFile", evidenceFileId, "LinkEvidence: not in engagement");
            if (!EvidenceRules.IsDownloadable(file)) throw new ValidationFailedException("A quarantined or failed-scan file cannot be linked.");
            if (Db.WorkpaperEvidence.Any(l => l.WorkpaperId == w.Id && l.EvidenceFileId == evidenceFileId)) return;
            Touch(w);
            InTransaction(() =>
            {
                Db.WorkpaperEvidence.Add(new WorkpaperEvidenceLink { WorkpaperId = w.Id, EvidenceFileId = evidenceFileId, LinkedUtc = DateTime.UtcNow, LinkedByUserId = Access.CurrentUserId });
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperEvidenceLinked, w.OrganisationId, "Workpaper", w.Id, "File=" + evidenceFileId + "; Sha256=" + file.Sha256);
            });
        }

        public void UnlinkEvidence(Guid workpaperId, Guid evidenceFileId)
        {
            var a = Editable(workpaperId, "UnlinkEvidence");
            var w = a.Workpaper;
            var link = Db.WorkpaperEvidence.SingleOrDefault(l => l.WorkpaperId == w.Id && l.EvidenceFileId == evidenceFileId);
            if (link == null) return;
            Touch(w);
            InTransaction(() =>
            {
                Db.WorkpaperEvidence.Remove(link);
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperUpdated, w.OrganisationId, "Workpaper", w.Id, "UnlinkedFile=" + evidenceFileId);
            });
        }

        public void SetWorkpaperClauses(Guid workpaperId, IList<Guid> clauseIds)
        {
            var a = Editable(workpaperId, "SetWorkpaperClauses");
            var w = a.Workpaper;
            var ids = (clauseIds ?? new List<Guid>()).Distinct().ToList();
            var valid = _library.ValidCitations(ids);
            new Validation()
                .Check(ids.Count <= 10, "At most 10 clauses per workpaper.")
                .Check(ids.All(valid.ContainsKey), "Every cited clause must be verified in a published version of the regulatory library.")
                .ThrowIfInvalid();
            w.ClauseIds = FormatIds(ids);
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperUpdated, w.OrganisationId, "Workpaper", w.Id, "Clauses=" + ids.Count);
            });
        }

        /// <summary>
        /// The current user attests that they performed the physical verification. Only a team member records it for themselves;
        /// no agent tool can, and it is never inferred from documents.
        /// </summary>
        public void RecordPhysicalVerification(Guid workpaperId, PhysicalVerificationInput input)
        {
            var a = Editable(workpaperId, "RecordPhysicalVerification");
            var w = a.Workpaper;
            var e = a.Engagement.Engagement;
            var place = Validation.Clean(input.Place);
            new Validation()
                .Required(place, "Place", Workpaper.ShortMaxLength)
                .Optional(Validation.Clean(input.Note), "Note", Workpaper.TextMaxLength)
                .Check(input.PerformedOn.Date <= Today, "The date cannot be in the future.")
                .Check(input.PerformedOn.Date >= e.PeriodStart.Date.AddYears(-1), "The date is too long before the audit period.")
                .ThrowIfInvalid();
            w.PhysicalVerifiedByUserId = Access.CurrentUserId;
            w.PhysicalVerifiedOn = input.PerformedOn.Date;
            w.PhysicalVerificationPlace = place;
            w.PhysicalVerificationNote = Validation.Clean(input.Note);
            w.PhysicalVerificationRecordedUtc = DateTime.UtcNow;
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperPhysicalVerificationRecorded, w.OrganisationId, "Workpaper", w.Id,
                    "On=" + w.PhysicalVerifiedOn.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "; By=" + w.PhysicalVerifiedByUserId);
            });
        }

        public void SaveNarrative(Guid workpaperId, string narrative, byte[] rowVersion)
        {
            var a = Editable(workpaperId, "SaveNarrative");
            var w = a.Workpaper;
            var text = Validation.Clean(narrative);
            new Validation().Optional(text, "Narrative", Workpaper.NarrativeMaxLength).ThrowIfInvalid();
            SetRowVersion(Db, w, rowVersion);
            if (text != w.Narrative) w.NarrativeAdoptedFromAi = false;
            w.Narrative = text;
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperUpdated, w.OrganisationId, "Workpaper", w.Id, "Narrative=" + (text?.Length ?? 0) + " chars");
            }, "This workpaper was changed by someone else. Reload and try again.");
        }

        /// <summary>Copies the approved AI draft into the narrative under the current user's name. Refused if it claims physical verification.</summary>
        public void AdoptAiDraft(Guid workpaperId, byte[] rowVersion)
        {
            var a = Editable(workpaperId, "AdoptAiDraft");
            var w = a.Workpaper;
            if (string.IsNullOrWhiteSpace(w.AiDraftNarrative)) throw new ValidationFailedException("There is no AI draft to adopt.");
            if (WorkpaperRules.ClaimsPhysicalVerification(w.AiDraftNarrative))
                throw new ValidationFailedException("The AI draft describes physical verification, which an AI cannot attest. Write that part yourself.");
            SetRowVersion(Db, w, rowVersion);
            w.Narrative = w.AiDraftNarrative;
            w.NarrativeAdoptedFromAi = true;
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperAiDraftAdopted, w.OrganisationId, "Workpaper", w.Id, "Approval=" + w.AiDraftApprovalId);
            }, "This workpaper was changed by someone else. Reload and try again.");
        }

        // ================================================================ submit, review, sign-off

        public void SubmitWorkpaper(Guid workpaperId, byte[] rowVersion)
        {
            var a = Editable(workpaperId, "SubmitWorkpaper");
            var w = a.Workpaper;
            var procedure = Db.Procedures.AsNoTracking().Single(p => p.Id == w.ProcedureId);
            var items = Db.SampleItems.AsNoTracking().Where(i => i.WorkpaperId == w.Id).ToList();
            var exceptions = Db.WorkpaperExceptions.AsNoTracking().Where(x => x.WorkpaperId == w.Id).ToList();
            var problems = SubmissionProblems(w, procedure, items, exceptions, FullTesting(w).Required);
            if (problems.Count > 0) throw new ValidationFailedException(problems);
            var conclusion = WorkpaperRules.Conclude(items);
            SetRowVersion(Db, w, rowVersion);
            w.Status = WorkpaperStatus.Submitted;
            w.Outcome = conclusion.Outcome;
            w.TestedCount = conclusion.TestedCount;
            w.ExceptionCount = conclusion.ExceptionCount;
            w.ResultSha256 = conclusion.InputsSha256;
            w.SubmittedUtc = DateTime.UtcNow;
            w.SubmittedByUserId = Access.CurrentUserId;
            w.ReturnNote = null;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperSubmitted, w.OrganisationId, "Workpaper", w.Id,
                    "Outcome=" + w.Outcome + "; Tested=" + w.TestedCount + "; Exceptions=" + w.ExceptionCount + "; Sha256=" + w.ResultSha256 + "; Rules=" + WorkpaperRules.Version);
            }, "This workpaper was changed by someone else. Reload and try again.");
        }

        public Guid RaiseReviewNote(Guid workpaperId, string text)
        {
            var a = Reviewable(workpaperId, "RaiseReviewNote");
            var w = a.Workpaper;
            RequireDifferentPerson(w.OrganisationId, "Workpaper", workpaperId, "RaiseReviewNote", w.CreatedByUserId, w.SubmittedByUserId);
            if (w.Status != WorkpaperStatus.Submitted) throw new ValidationFailedException("Review notes are raised on a submitted workpaper.");
            var t = Validation.Clean(text);
            new Validation().Required(t, "Review note", WorkpaperReviewNote.TextMaxLength).ThrowIfInvalid();
            var n = new WorkpaperReviewNote { Id = Guid.NewGuid(), WorkpaperId = w.Id, Text = t, Status = ReviewNoteStatus.Open, RaisedUtc = DateTime.UtcNow, RaisedByUserId = Access.CurrentUserId };
            return InTransaction(() =>
            {
                Db.ReviewNotes.Add(n);
                Db.SaveChanges();
                Audit(AuditActions.ReviewNoteRaised, w.OrganisationId, "Workpaper", w.Id, "Note=" + n.Id);
                return n.Id;
            });
        }

        public void ReturnWorkpaper(Guid workpaperId, string note, byte[] rowVersion)
        {
            var a = Reviewable(workpaperId, "ReturnWorkpaper");
            var w = a.Workpaper;
            RequireDifferentPerson(w.OrganisationId, "Workpaper", workpaperId, "ReturnWorkpaper", w.CreatedByUserId, w.SubmittedByUserId);
            if (w.Status != WorkpaperStatus.Submitted) throw new ValidationFailedException("Only a submitted workpaper can be returned.");
            var t = Validation.Clean(note);
            new Validation().Required(t, "Return note", Workpaper.TextMaxLength).ThrowIfInvalid();
            SetRowVersion(Db, w, rowVersion);
            w.Status = WorkpaperStatus.Draft;
            w.Outcome = WorkpaperOutcome.Incomplete;
            w.ResultSha256 = null;
            w.ReturnNote = t;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperReturned, w.OrganisationId, "Workpaper", w.Id, "Returned");
            }, "This workpaper was changed by someone else. Reload and try again.");
        }

        /// <summary>The preparer responds to a review note while the workpaper is back in draft.</summary>
        public void RespondReviewNote(Guid workpaperId, Guid noteId, string response)
        {
            var a = Editable(workpaperId, "RespondReviewNote");
            var w = a.Workpaper;
            var n = Db.ReviewNotes.SingleOrDefault(x => x.Id == noteId && x.WorkpaperId == w.Id);
            if (n == null) throw Access.Deny(w.OrganisationId, "ReviewNote", noteId, "RespondReviewNote: not in workpaper");
            var t = Validation.Clean(response);
            new Validation().Required(t, "Response", WorkpaperReviewNote.TextMaxLength).Check(n.Status != ReviewNoteStatus.Cleared, "The note is already cleared.").ThrowIfInvalid();
            n.Response = t; n.Status = ReviewNoteStatus.Responded; n.RespondedUtc = DateTime.UtcNow; n.RespondedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ReviewNoteResponded, w.OrganisationId, "Workpaper", w.Id, "Note=" + n.Id);
            });
        }

        public void ClearReviewNote(Guid workpaperId, Guid noteId)
        {
            var a = Reviewable(workpaperId, "ClearReviewNote");
            var w = a.Workpaper;
            var n = Db.ReviewNotes.SingleOrDefault(x => x.Id == noteId && x.WorkpaperId == w.Id);
            if (n == null) throw Access.Deny(w.OrganisationId, "ReviewNote", noteId, "ClearReviewNote: not in workpaper");
            RequireDifferentPerson(w.OrganisationId, "ReviewNote", noteId, "ClearReviewNote", w.CreatedByUserId, w.SubmittedByUserId, n.RespondedByUserId);
            if (w.Status == WorkpaperStatus.Reviewed) throw new ValidationFailedException("The workpaper is signed off.");
            if (n.Status == ReviewNoteStatus.Cleared) return;
            n.Status = ReviewNoteStatus.Cleared; n.ClearedUtc = DateTime.UtcNow; n.ClearedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ReviewNoteCleared, w.OrganisationId, "Workpaper", w.Id, "Note=" + n.Id);
            });
        }

        /// <summary>
        /// Sign-off by the engagement reviewer, lead or a partner who neither prepared, submitted nor tested any item. The conclusion
        /// is recomputed and must match the one stored at submission; open review notes block it. Reviewed workpapers are immutable.
        /// </summary>
        public void SignOffWorkpaper(Guid workpaperId, byte[] rowVersion)
        {
            var a = Reviewable(workpaperId, "SignOffWorkpaper");
            var w = a.Workpaper;
            var items = Db.SampleItems.AsNoTracking().Where(i => i.WorkpaperId == w.Id).ToList();
            var testers = items.Where(i => i.TestedByUserId != null).Select(i => i.TestedByUserId).Distinct().ToArray();
            RequireDifferentPerson(w.OrganisationId, "Workpaper", workpaperId, "SignOffWorkpaper", new[] { w.CreatedByUserId, w.SubmittedByUserId, w.PhysicalVerifiedByUserId }.Concat(testers).ToArray());
            if (w.Status != WorkpaperStatus.Submitted) throw new ValidationFailedException("Only a submitted workpaper can be signed off.");
            if (Db.ReviewNotes.Any(n => n.WorkpaperId == w.Id && n.Status != ReviewNoteStatus.Cleared)) throw new ValidationFailedException("Clear every review note before signing off.");
            var conclusion = WorkpaperRules.Conclude(items);
            if (conclusion.InputsSha256 != w.ResultSha256 || conclusion.Outcome != w.Outcome)
                throw new ValidationFailedException("The results no longer reproduce the conclusion recorded at submission. Return the workpaper.");
            SetRowVersion(Db, w, rowVersion);
            w.Status = WorkpaperStatus.Reviewed;
            w.ReviewedUtc = DateTime.UtcNow;
            w.ReviewedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperReviewed, w.OrganisationId, "Workpaper", w.Id, "Outcome=" + w.Outcome + "; Sha256=" + w.ResultSha256);
            }, "This workpaper was changed by someone else. Reload and try again.");
        }
    }
}
