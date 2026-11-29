using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Risk;

namespace Regtech.Application.Risk
{
    /// <summary>Engagement audit programmes, plus the read-only views the agent tools use (Phase 6 tools now live).</summary>
    public sealed partial class RiskService
    {
        private EngagementAccess ProgrammeAccess(Guid engagementId, string operation) => Access.LoadEngagement(engagementId, operation);

        public ProgrammeWorkspace GetProgrammes(Guid engagementId)
        {
            var access = ProgrammeAccess(engagementId, "GetProgrammes");
            var e = access.Engagement;
            var entityId = e.RegulatedEntityId;
            var programmes = Db.Programmes.AsNoTracking().Where(p => p.EngagementId == engagementId).OrderBy(p => p.CreatedUtc).ToList();
            var ids = programmes.Select(p => p.Id).ToList();
            var steps = Db.ProgrammeSteps.AsNoTracking().Where(st => ids.Contains(st.ProgrammeId)).OrderBy(st => st.Sequence).ToList();
            var items = Db.UniverseItems.AsNoTracking().Where(i => i.RegulatedEntityId == entityId).ToDictionary(i => i.Id, i => i.Code + " " + i.Name);
            var risks = Db.RiskEntries.AsNoTracking().Where(r => r.RegulatedEntityId == entityId).ToDictionary(r => r.Id, r => r.Title);
            var controls = Db.Controls.AsNoTracking().Where(c => c.RegulatedEntityId == entityId).ToList();
            var citations = _library.ValidCitations(steps.SelectMany(st => ParseIds(st.ClauseIds)));
            var names = Names(programmes.Select(p => p.CreatedByUserId).Concat(programmes.Select(p => p.ApprovedByUserId)));
            var me = Access.CurrentUserId;

            return new ProgrammeWorkspace
            {
                EngagementId = e.Id, EngagementReference = e.Reference, EngagementTitle = e.Title,
                CanCreate = access.CanUploadAsTeam,
                Programmes = programmes.Select(p => new ProgrammeView
                {
                    Id = p.Id, Title = p.Title, Objectives = p.Objectives, Status = p.Status, FromAgent = p.SourceAgentApprovalId != null,
                    CreatedBy = Name(names, p.CreatedByUserId), ApprovedBy = Name(names, p.ApprovedByUserId), ApprovedUtc = p.ApprovedUtc,
                    Steps = steps.Where(st => st.ProgrammeId == p.Id).Select(st => new ProgrammeStepView
                    {
                        Id = st.Id, Sequence = st.Sequence, Area = st.Area, Procedure = st.Procedure, ExpectedEvidence = st.ExpectedEvidence,
                        UniverseItem = st.UniverseItemId != null && items.TryGetValue(st.UniverseItemId.Value, out var it) ? it : null,
                        Risk = st.RiskEntryId != null && risks.TryGetValue(st.RiskEntryId.Value, out var rk) ? rk : null,
                        Control = st.ControlId == null ? null : controls.Where(c => c.Id == st.ControlId).Select(c => c.Code + " " + c.Title).FirstOrDefault(),
                        Citations = ParseIds(st.ClauseIds).Select(id => citations.TryGetValue(id, out var cite) ? cite : "Clause no longer verified/published (" + id + ")").ToList()
                    }).ToList(),
                    CanEdit = p.Status == ProgrammeStatus.Draft && access.CanUploadAsTeam,
                    CanApprove = p.Status == ProgrammeStatus.Draft && access.CanEdit && p.CreatedByUserId != me && steps.Any(st => st.ProgrammeId == p.Id),
                    RowVersion = p.RowVersion
                }).ToList(),
                UniverseItems = items.OrderBy(i => i.Value).Select(i => new ProgrammeOption { Id = i.Key, Text = i.Value }).ToList(),
                Risks = risks.OrderBy(r => r.Value).Select(r => new ProgrammeOption { Id = r.Key, Text = r.Value }).ToList(),
                Controls = controls.Where(c => c.Status == ControlStatus.Approved).OrderBy(c => c.Code).Select(c => new ProgrammeOption { Id = c.Id, Text = c.Code + " " + c.Title }).ToList()
            };
        }

        internal static IEnumerable<Guid> ParseIds(string csv) =>
            (csv ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty);

        public Guid CreateProgramme(Guid engagementId, string title, string objectives) =>
            CreateProgrammeCore(engagementId, title, objectives, null, null, null);

        /// <summary>
        /// Called when an engagement lead or partner approves an agent's programme proposal: creates a <b>draft</b> programme,
        /// prepared by the run's initiator, which still needs its own approval by someone else.
        /// </summary>
        internal Guid CreateProgrammeFromAgent(Guid engagementId, string title, string objectives, IReadOnlyList<ProgrammeStepInput> steps, Guid approvalId, string preparedByUserId) =>
            CreateProgrammeCore(engagementId, title, objectives, steps, approvalId, preparedByUserId);

        private Guid CreateProgrammeCore(Guid engagementId, string title, string objectives, IReadOnlyList<ProgrammeStepInput> steps, Guid? approvalId, string preparedBy)
        {
            var access = ProgrammeAccess(engagementId, "CreateProgramme");
            if (approvalId == null && !access.CanUploadAsTeam)
                throw Access.Deny(access.Engagement.OrganisationId, "Engagement", engagementId, "CreateProgramme: requires a non-read-only team member on an active engagement");
            if (approvalId != null && !access.CanEdit)
                throw Access.Deny(access.Engagement.OrganisationId, "Engagement", engagementId, "CreateProgrammeFromAgent: requires the engagement lead or partner");
            var t = Validation.Clean(title);
            var o = Validation.Clean(objectives);
            new Validation().Required(t, "Title", AuditProgramme.TitleMaxLength).Optional(o, "Objectives", AuditProgramme.TextMaxLength).ThrowIfInvalid();
            var programme = new AuditProgramme
            {
                Id = Guid.NewGuid(), OrganisationId = access.Engagement.OrganisationId, EngagementId = engagementId, Title = t, Objectives = o,
                Status = ProgrammeStatus.Draft, SourceAgentApprovalId = approvalId, CreatedUtc = DateTime.UtcNow, CreatedByUserId = preparedBy ?? Access.CurrentUserId
            };
            var stepRows = (steps ?? new ProgrammeStepInput[0]).Select((st, i) => BuildStep(access, programme.Id, i + 1, st)).ToList();
            return InTransaction(() =>
            {
                Db.Programmes.Add(programme);
                Db.SaveChanges();
                Db.ProgrammeSteps.AddRange(stepRows);
                Db.SaveChanges();
                Audit(AuditActions.ProgrammeCreated, programme.OrganisationId, "Programme", programme.Id,
                    "Engagement=" + engagementId + "; Steps=" + stepRows.Count + (approvalId != null ? "; FromAgentApproval=" + approvalId : ""));
                return programme.Id;
            });
        }

        private AuditProgrammeStep BuildStep(EngagementAccess access, Guid programmeId, int sequence, ProgrammeStepInput input)
        {
            var entityId = access.Engagement.RegulatedEntityId;
            var area = Validation.Clean(input.Area);
            var procedure = Validation.Clean(input.Procedure);
            var itemId = input.UniverseItemId;
            var riskId = input.RiskEntryId;
            var controlId = input.ControlId;
            var clauses = (input.ClauseIds ?? new Guid[0]).Distinct().ToList();
            var valid = _library.ValidCitations(clauses);
            new Validation()
                .Required(area, "Area", AuditProgrammeStep.AreaMaxLength)
                .Required(procedure, "Procedure", AuditProgrammeStep.ProcedureMaxLength)
                .Optional(Validation.Clean(input.ExpectedEvidence), "Expected evidence", AuditProgrammeStep.EvidenceMaxLength)
                .Check(itemId == null || Db.UniverseItems.Any(i => i.Id == itemId && i.RegulatedEntityId == entityId), "The universe item must belong to the engagement's entity.")
                .Check(riskId == null || Db.RiskEntries.Any(r => r.Id == riskId && r.RegulatedEntityId == entityId), "The risk must belong to the engagement's entity.")
                .Check(controlId == null || Db.Controls.Any(c => c.Id == controlId && c.RegulatedEntityId == entityId && c.Status == ControlStatus.Approved), "The control must be an approved control of the engagement's entity.")
                .Check(clauses.Count <= 10, "At most 10 clauses per step.")
                .Check(clauses.All(valid.ContainsKey), "Every cited clause must be verified in a published version of the regulatory library.")
                .ThrowIfInvalid();
            return new AuditProgrammeStep
            {
                Id = Guid.NewGuid(), ProgrammeId = programmeId, Sequence = sequence, Area = area, Procedure = procedure,
                ExpectedEvidence = Validation.Clean(input.ExpectedEvidence), UniverseItemId = itemId, RiskEntryId = riskId, ControlId = controlId,
                ClauseIds = clauses.Count == 0 ? null : string.Join(",", clauses.Select(c => c.ToString("D")))
            };
        }

        private (AuditProgramme Programme, EngagementAccess Access) EditableProgramme(Guid programmeId, string operation)
        {
            var p = Db.Programmes.SingleOrDefault(x => x.Id == programmeId);
            if (p == null) throw Access.Deny(null, "Programme", programmeId, operation + ": not found");
            var access = Access.EngagementAccessFor(p.EngagementId);
            if (access == null || !access.CanView) throw Access.Deny(p.OrganisationId, "Programme", programmeId, operation + ": not on team");
            if (!access.CanUploadAsTeam) throw Access.Deny(p.OrganisationId, "Programme", programmeId, operation + ": requires a non-read-only team member on an active engagement");
            if (p.Status != ProgrammeStatus.Draft) throw new ValidationFailedException("An approved programme cannot be changed.");
            return (p, access);
        }

        public Guid AddProgrammeStep(Guid programmeId, ProgrammeStepInput input)
        {
            var (p, access) = EditableProgramme(programmeId, "AddProgrammeStep");
            var sequence = (Db.ProgrammeSteps.Where(st => st.ProgrammeId == programmeId).Select(st => (int?)st.Sequence).Max() ?? 0) + 1;
            var step = BuildStep(access, programmeId, sequence, input);
            return InTransaction(() =>
            {
                Db.ProgrammeSteps.Add(step);
                Db.Entry(p).State = System.Data.Entity.EntityState.Modified;
                Db.SaveChanges();
                Audit(AuditActions.ProgrammeUpdated, p.OrganisationId, "Programme", p.Id, "AddedStep=" + step.Id);
                return step.Id;
            });
        }

        public void RemoveProgrammeStep(Guid programmeId, Guid stepId)
        {
            var (p, _) = EditableProgramme(programmeId, "RemoveProgrammeStep");
            var step = Db.ProgrammeSteps.SingleOrDefault(st => st.Id == stepId && st.ProgrammeId == programmeId);
            if (step == null) throw Access.Deny(p.OrganisationId, "ProgrammeStep", stepId, "RemoveProgrammeStep: not found in programme");
            InTransaction(() =>
            {
                Db.ProgrammeSteps.Remove(step);
                Db.Entry(p).State = System.Data.Entity.EntityState.Modified;
                Db.SaveChanges();
                Audit(AuditActions.ProgrammeUpdated, p.OrganisationId, "Programme", p.Id, "RemovedStep=" + stepId);
            });
        }

        /// <summary>The engagement lead or a partner, other than the preparer, approves a programme that has at least one step.</summary>
        public void ApproveProgramme(Guid programmeId, byte[] rowVersion)
        {
            var p = Db.Programmes.SingleOrDefault(x => x.Id == programmeId);
            if (p == null) throw Access.Deny(null, "Programme", programmeId, "ApproveProgramme: not found");
            var access = Access.EngagementAccessFor(p.EngagementId);
            if (access == null || !access.CanView || !access.CanEdit)
                throw Access.Deny(p.OrganisationId, "Programme", programmeId, "ApproveProgramme: requires the engagement lead or partner on an open engagement");
            RequireDifferentPerson(p.OrganisationId, "Programme", programmeId, "ApproveProgramme", p.CreatedByUserId);
            if (p.Status != ProgrammeStatus.Draft) throw new ValidationFailedException("The programme is already approved.");
            if (!Db.ProgrammeSteps.Any(st => st.ProgrammeId == programmeId)) throw new ValidationFailedException("Add at least one step before approval.");
            SetRowVersion(Db, p, rowVersion);
            p.Status = ProgrammeStatus.Approved; p.ApprovedUtc = DateTime.UtcNow; p.ApprovedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ProgrammeApproved, p.OrganisationId, "Programme", p.Id, "Engagement=" + p.EngagementId);
            }, "This programme was changed by someone else. Reload and try again.");
        }

        // ================================================================ agent tool views (read-only, engagement-scoped)

        internal sealed class AgentRiskLine
        {
            public Guid ItemId; public string Text;
        }

        /// <summary>
        /// The risk register of the engagement's entity, limited to items for the engagement's scope units (or entity-wide items),
        /// with the current approved rating. Read only; the caller (an agent tool) has already passed engagement access.
        /// </summary>
        internal IReadOnlyList<AgentRiskLine> RiskRegisterForAgent(Guid engagementId, int max)
        {
            var e = Access.LoadEngagement(engagementId, "AgentRiskRegister").Engagement;
            var entityId = e.RegulatedEntityId;
            var scope = Db.EngagementScopeUnits.AsNoTracking().Where(su => su.EngagementId == engagementId).Select(su => su.BusinessUnitId).ToList();
            var rows = UniverseRows(entityId).Where(r => r.IsActive).ToList();
            var items = Db.UniverseItems.AsNoTracking().Where(i => i.RegulatedEntityId == entityId && i.IsActive).ToList()
                .Where(i => scope.Count == 0 || i.BusinessUnitId == null || scope.Contains(i.BusinessUnitId.Value)).OrderBy(i => i.Code).Take(max).ToList();
            var ids = items.Select(i => i.Id).ToList();
            var risks = Db.RiskEntries.AsNoTracking().Where(r => ids.Contains(r.UniverseItemId) && r.IsActive).ToList();
            var riskIds = risks.Select(r => r.Id).ToList();
            var links = (from l in Db.RiskControls.AsNoTracking()
                         join c in Db.Controls.AsNoTracking() on l.ControlId equals c.Id
                         where riskIds.Contains(l.RiskEntryId) && c.Status == ControlStatus.Approved
                         select new { l.RiskEntryId, c.Code }).ToList();
            return items.Select(i =>
            {
                var r = rows.Single(x => x.Id == i.Id);
                var sb = new StringBuilder();
                sb.Append("universeItemId=").Append(i.Id).Append(" | ").Append(i.Code).Append(" | ").Append(i.Name).Append(" | ").Append(i.Kind);
                sb.Append(" | IA rating: ").Append(r.Rating?.ToString() ?? "not assessed");
                if (r.CellLabel != null) sb.Append(" (cell ").Append(r.CellLabel).Append(", trend ").Append(r.Trend).Append(r.OverrideApplied ? ", approved override" : "").Append(')');
                if (r.AssessedOn != null) sb.Append(" | assessed ").Append(r.AssessedOn.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                sb.Append(" | last audited ").Append(r.LastAudited?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "never");
                if (r.DueDate != null) sb.Append(" | due ").Append(r.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                sb.Append(" | open prior findings ").Append(r.OpenPriorFindings);
                foreach (var risk in risks.Where(x => x.UniverseItemId == i.Id).OrderBy(x => x.Title))
                {
                    sb.Append("\n  - riskId=").Append(risk.Id).Append(" | ").Append(risk.Title);
                    if (risk.Category != null) sb.Append(" | ").Append(risk.Category);
                    sb.Append(" | RM rating: ").Append(risk.RmRating?.ToString() ?? "none");
                    var codes = links.Where(l => l.RiskEntryId == risk.Id).Select(l => l.Code).OrderBy(c => c).ToList();
                    if (codes.Count > 0) sb.Append(" | controls ").Append(string.Join(", ", codes));
                }
                return new AgentRiskLine { ItemId = i.Id, Text = sb.ToString() };
            }).ToList();
        }

        internal IReadOnlyList<string> ApprovedControlsForAgent(Guid engagementId, int max)
        {
            var e = Access.LoadEngagement(engagementId, "AgentApprovedControls").Engagement;
            var entityId = e.RegulatedEntityId;
            var controls = Db.Controls.AsNoTracking().Where(c => c.RegulatedEntityId == entityId && c.Status == ControlStatus.Approved).OrderBy(c => c.Code).Take(max).ToList();
            var ids = controls.Select(c => c.Id).ToList();
            var linked = (from l in Db.RiskControls.AsNoTracking()
                          join r in Db.RiskEntries.AsNoTracking() on l.RiskEntryId equals r.Id
                          where ids.Contains(l.ControlId)
                          select new { l.ControlId, r.Title }).ToList();
            return controls.Select(c =>
                "controlId=" + c.Id + " | " + c.Code + " | " + c.Title + " | " + c.ControlType + ", " + c.Nature
                + (c.Frequency != null ? " | frequency " + c.Frequency : "") + (c.Owner != null ? " | owner " + c.Owner : "")
                + (c.SourceReference != null ? " | source " + c.SourceReference : "")
                + (c.Description != null ? " | " + c.Description : "")
                + (linked.Any(l => l.ControlId == c.Id) ? " | mitigates: " + string.Join("; ", linked.Where(l => l.ControlId == c.Id).Select(l => l.Title).OrderBy(x => x)) : "")).ToList();
        }
    }
}
