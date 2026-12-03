using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Workpapers;

namespace Regtech.Application.Workpapers
{
    /// <summary>The agent views of workpapers (read-only) and the store for an approved AI draft narrative.</summary>
    public sealed partial class WorkpaperService
    {
        internal sealed class AgentWorkpaperLine
        {
            public Guid Id; public string Text;
        }

        /// <summary>Workpapers of the engagement: status, procedure, counts. No narratives. The caller passed engagement access.</summary>
        internal IReadOnlyList<AgentWorkpaperLine> WorkpapersForAgent(Guid engagementId, int max)
        {
            Access.LoadEngagement(engagementId, "AgentWorkpapers");
            var rows = Db.Workpapers.AsNoTracking().Where(w => w.EngagementId == engagementId).OrderBy(w => w.Number).Take(max).ToList();
            var ids = rows.Select(w => w.Id).ToList();
            var procIds = rows.Select(w => w.ProcedureId).Distinct().ToList();
            var procs = Db.Procedures.AsNoTracking().Where(p => procIds.Contains(p.Id)).ToDictionary(p => p.Id);
            var items = Db.SampleItems.AsNoTracking().Where(i => ids.Contains(i.WorkpaperId)).Select(i => new { i.WorkpaperId, i.Result }).ToList();
            var exceptions = Db.WorkpaperExceptions.AsNoTracking().Where(x => ids.Contains(x.WorkpaperId)).Select(x => new { x.WorkpaperId, x.Severity, x.Disposition }).ToList();
            return rows.Select(w =>
            {
                var p = procs[w.ProcedureId];
                var mine = items.Where(i => i.WorkpaperId == w.Id).ToList();
                var ex = exceptions.Where(x => x.WorkpaperId == w.Id).ToList();
                return new AgentWorkpaperLine
                {
                    Id = w.Id,
                    Text = "workpaperId=" + w.Id + " | WP-" + w.Number + " | " + w.Title + " | procedure " + p.Code + " v" + p.Version + " (" + p.Area + ")" +
                           " | status " + w.Status + " | method " + w.SamplingMethod + " | population " + (w.PopulationSize?.ToString() ?? "not recorded") +
                           " | items " + mine.Count + " (tested " + mine.Count(i => i.Result == SampleResult.Pass || i.Result == SampleResult.Exception) +
                           ", exceptions " + mine.Count(i => i.Result == SampleResult.Exception) + ")" +
                           " | exception records " + ex.Count + " (major " + ex.Count(x => x.Severity == ExceptionSeverity.Major) + ", open " + ex.Count(x => x.Disposition == ExceptionDisposition.Open) + ")" +
                           " | physical verification " + (p.RequiresPhysicalVerification ? (w.PhysicalVerifiedByUserId != null ? "recorded by the auditor" : "required, NOT recorded") : "not required")
                };
            }).ToList();
        }

        /// <summary>Refuses a narrative an AI may not write (physical-verification claims) or a workpaper that is no longer a draft.</summary>
        internal void CheckAiNarrative(Guid engagementId, Guid workpaperId, string narrative)
        {
            var w = Db.Workpapers.AsNoTracking().SingleOrDefault(x => x.Id == workpaperId && x.EngagementId == engagementId);
            if (w == null) throw Access.Deny(null, "Workpaper", workpaperId, "AgentNarrative: not in engagement");
            if (w.Status != WorkpaperStatus.Draft) throw new ValidationFailedException("The workpaper is not a draft.");
            if (WorkpaperRules.ClaimsPhysicalVerification(narrative))
                throw new ValidationFailedException("The narrative states or implies physical verification, counting or inspection. An AI cannot attest to that; only the auditor who performed it records it. Describe the documents and recorded results only.");
        }

        /// <summary>
        /// Called when the engagement lead or a partner approves an agent's narrative proposal: stores it as the AI draft (never
        /// the narrative) on a Draft workpaper. A team member must adopt it before it counts.
        /// </summary>
        internal void StoreAiDraft(Guid engagementId, Guid workpaperId, string narrative, Guid approvalId)
        {
            var access = Access.LoadEngagement(engagementId, "StoreAiDraft");
            if (!access.CanEdit) throw Access.Deny(access.Engagement.OrganisationId, "Workpaper", workpaperId, "StoreAiDraft: requires the engagement lead or partner");
            CheckAiNarrative(engagementId, workpaperId, narrative);
            var text = Validation.Clean(narrative);
            new Validation().Required(text, "Narrative", Workpaper.NarrativeMaxLength).ThrowIfInvalid();
            var w = Db.Workpapers.Single(x => x.Id == workpaperId);
            w.AiDraftNarrative = text;
            w.AiDraftApprovalId = approvalId;
            Touch(w);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.WorkpaperAiDraftStored, w.OrganisationId, "Workpaper", w.Id, "Approval=" + approvalId + "; Chars=" + text.Length);
            });
        }
    }
}
