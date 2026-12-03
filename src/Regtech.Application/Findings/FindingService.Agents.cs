using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text.Json;
using Regtech.Application.Common;
using Regtech.Domain.Agents;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Evidence;
using Regtech.Domain.Findings;
using Regtech.Domain.Risk;

namespace Regtech.Application.Findings
{
    /// <summary>
    /// The only paths by which agents touch findings: a read-only listing, and the storage of approved proposals (AI-suggested
    /// findings, report summary drafts, remediation action drafts). Agents never confirm, submit, approve, issue, respond,
    /// close, generate or sign.
    /// </summary>
    public sealed partial class FindingService
    {
        internal sealed class AgentFindingLine
        {
            public Guid Id; public string Text; public bool CurrentEngagement;
        }

        /// <summary>
        /// Findings of this engagement, then of earlier engagements for the same entity that the user can view. No review notes,
        /// AI drafts or response text. Only current-engagement ids may be referenced by later tool calls.
        /// </summary>
        internal IReadOnlyList<AgentFindingLine> FindingsForAgent(Guid engagementId, int max)
        {
            var e = Access.LoadEngagement(engagementId, "AgentFindings").Engagement;
            var entityId = e.RegulatedEntityId;
            var orgId = e.OrganisationId;
            var others = Db.Engagements.AsNoTracking().Where(x => x.OrganisationId == orgId && x.RegulatedEntityId == entityId && x.Id != engagementId && x.PeriodStart <= e.PeriodStart)
                .OrderByDescending(x => x.PeriodEnd).Select(x => x.Id).Take(10).ToList()
                .Where(id => Access.EngagementAccessFor(id)?.CanView == true).ToList();
            var refs = Db.Engagements.AsNoTracking().Where(x => x.Id == engagementId || others.Contains(x.Id)).ToDictionary(x => x.Id, x => x.Reference);
            var findings = Db.Findings.AsNoTracking().Where(f => (f.EngagementId == engagementId || others.Contains(f.EngagementId)) && f.Status != FindingStatus.Withdrawn).ToList()
                .OrderBy(f => f.EngagementId == engagementId ? 0 : 1).ThenBy(f => refs[f.EngagementId]).ThenBy(f => f.Number).Take(max).ToList();
            var ids = findings.Select(f => f.Id).ToList();
            var stances = Db.FindingResponses.AsNoTracking().Where(r => ids.Contains(r.FindingId)).ToList()
                .GroupBy(r => r.FindingId).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.RecordedUtc).First().Stance);
            var actions = Db.RemediationActions.AsNoTracking().Where(a => ids.Contains(a.FindingId)).ToList().ToLookup(a => a.FindingId);
            var units = UnitNames(orgId, findings.Where(f => f.BusinessUnitId.HasValue).Select(f => f.BusinessUnitId.Value));
            var today = Today;
            return findings.Select(f => new AgentFindingLine
            {
                Id = f.Id,
                CurrentEngagement = f.EngagementId == engagementId,
                Text = (f.EngagementId == engagementId ? "" : "[earlier engagement " + refs[f.EngagementId] + "] ") +
                       Ref(f.Number) + " findingId=" + f.Id.ToString("D") + " | " + f.Title + " | rating " + f.Rating + " | " + f.Status +
                       " (" + FindingRules.LabelText(FindingRules.Label(f)) + ")" +
                       (f.Area != null ? " | area " + f.Area : "") +
                       (f.BusinessUnitId.HasValue && units.TryGetValue(f.BusinessUnitId.Value, out var u) ? " | unit " + u : "") +
                       " | response " + (stances.TryGetValue(f.Id, out var s) ? s.ToString() : "none") +
                       " | actions " + actions[f.Id].Count(a => !FindingRules.IsTerminal(a.Status)) + " open, " + actions[f.Id].Count(a => FindingRules.IsOverdue(a, today)) + " overdue, " +
                       actions[f.Id].Count(a => FindingRules.IsTerminal(a.Status)) + " closed"
            }).ToList();
        }

        /// <summary>AI-drafted text never uses the words fraud / fraudulent: the wording is "irregularity" or "requires investigation".</summary>
        internal static void CheckAiWording(params string[] texts)
        {
            if (texts.Any(FindingRules.UsesForbiddenWording))
                throw new ValidationFailedException("Do not use the word \"fraud\" or \"fraudulent\". Describe the condition, or say \"suspected irregularity – requires investigation\".");
        }

        // ---------------------------------------------------------------- AI-suggested findings

        private sealed class AiFindingPayload
        {
            public string Title, Condition, Recommendation;
            public FindingRating Rating;
            public List<Guid> Clauses = new List<Guid>(), Files = new List<Guid>();
        }

        private static AiFindingPayload ParseFinding(string payload)
        {
            var p = new AiFindingPayload();
            using (var doc = JsonDocument.Parse(payload))
            {
                var root = doc.RootElement;
                p.Title = root.GetProperty("title").GetString();
                p.Condition = root.GetProperty("condition").GetString();
                p.Recommendation = root.TryGetProperty("recommendation", out var rec) ? rec.GetString() : null;
                var rating = root.TryGetProperty("rating", out var r) ? r.GetString() : "Medium";
                p.Rating = rating == "High" ? FindingRating.High : rating == "Low" ? FindingRating.Low : FindingRating.Medium;
                if (root.TryGetProperty("criteriaClauseIds", out var cs) && cs.ValueKind == JsonValueKind.Array)
                    foreach (var c in cs.EnumerateArray()) if (Guid.TryParse(c.GetString(), out var g)) p.Clauses.Add(g);
                if (root.TryGetProperty("evidenceFileIds", out var fs) && fs.ValueKind == JsonValueKind.Array)
                    foreach (var c in fs.EnumerateArray()) if (Guid.TryParse(c.GetString(), out var g)) p.Files.Add(g);
            }
            return p;
        }

        /// <summary>
        /// Creates an AI-suggested draft finding from an approved create_draft_finding proposal. The run's initiator is the
        /// preparer; it shows "AI suggestion – not confirmed" until a team member confirms it against the linked evidence.
        /// Evidence and clauses are re-checked: only downloadable engagement files and verified, published clauses are kept.
        /// No cause, effect, owner or date is filled.
        /// </summary>
        internal Guid CreateFromAiApproval(AgentApproval approval, string preparerUserId)
        {
            var e = Access.LoadEngagement(approval.EngagementId, "CreateAiFinding");
            if (!(e.IsLead || e.IsPartner) || !e.IsActive)
                throw Access.Deny(e.Engagement.OrganisationId, "Engagement", approval.EngagementId, "CreateAiFinding: requires the engagement lead or a partner on an open engagement");
            var p = ParseFinding(approval.PayloadJson);
            CheckAiWording(p.Title, p.Condition, p.Recommendation);
            var title = Validation.Clean(p.Title);
            var condition = Validation.Clean(p.Condition);
            var recommendation = Validation.Clean(p.Recommendation);
            new Validation()
                .Required(title, "Title", Finding.TitleMaxLength)
                .Required(condition, "Condition", Finding.TextMaxLength)
                .Optional(recommendation, "Recommendation", Finding.TextMaxLength)
                .ThrowIfInvalid();
            var engagementId = approval.EngagementId;
            var files = Db.EvidenceFiles.AsNoTracking().Where(x => p.Files.Contains(x.Id) && x.EngagementId == engagementId).ToList().Where(EvidenceRules.IsDownloadable).Select(x => x.Id).ToList();
            // Stale (superseded), out-of-scope and unverified clauses are dropped, never carried into the draft.
            var clauses = _library.ApplicableCitations(engagementId, p.Clauses, out _).Keys.ToList();
            var now = DateTime.UtcNow;
            var f = new Finding
            {
                Id = Guid.NewGuid(),
                OrganisationId = e.Engagement.OrganisationId,
                EngagementId = engagementId,
                Title = title,
                Condition = condition,
                Recommendation = recommendation,
                Rating = p.Rating,
                Origin = FindingOrigin.AiSuggestion,
                AiApprovalId = approval.Id,
                AiDraftJson = approval.PayloadJson.Length <= Finding.AiDraftMaxLength ? approval.PayloadJson : approval.PayloadJson.Substring(0, Finding.AiDraftMaxLength),
                Status = FindingStatus.Draft,
                PreparedByUserId = preparerUserId,
                CreatedUtc = now,
                CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                f.Number = NextNumber(engagementId);
                Db.Findings.Add(f);
                Db.SaveChanges();
                foreach (var id in files) Db.FindingLinks.Add(new FindingLink { FindingId = f.Id, Kind = FindingLinkKind.EvidenceFile, TargetId = id, LinkedUtc = now, LinkedByUserId = Access.CurrentUserId });
                foreach (var id in clauses) Db.FindingClauses.Add(new FindingClause { FindingId = f.Id, ClauseId = id });
                Db.SaveChanges();
                Audit(AuditActions.FindingCreated, f.OrganisationId, "Finding", f.Id,
                    "Engagement=" + engagementId + "; Number=" + Ref(f.Number) + "; Origin=AiSuggestion; Approval=" + approval.Id +
                    "; Files=" + files.Count + "/" + p.Files.Count + "; Clauses=" + clauses.Count + "/" + p.Clauses.Count);
                return f.Id;
            }, "Another finding was numbered at the same time. Try again.");
        }

        /// <summary>
        /// Turns a finding proposal approved before Phase 10 (retained on the approval as JSON) into an AI-suggested draft
        /// finding. Lead or partner; once per approval.
        /// </summary>
        public Guid ConvertRetainedApproval(Guid approvalId)
        {
            var approval = Db.AgentApprovals.SingleOrDefault(a => a.Id == approvalId);
            if (approval == null) throw Access.Deny(null, "AgentApproval", approvalId, "ConvertRetainedFinding: not found");
            var e = Access.EngagementAccessFor(approval.EngagementId);
            if (e == null || !e.CanView || !(e.IsLead || e.IsPartner) || !e.IsActive)
                throw Access.Deny(approval.OrganisationId, "AgentApproval", approvalId, "ConvertRetainedFinding: requires the engagement lead or a partner on an open engagement");
            new Validation()
                .Check(approval.Kind == AgentApprovalKind.Finding && approval.Status == AgentApprovalStatus.Approved, "Only an approved finding proposal can be converted.")
                .Check(approval.CreatedEntityId == null, "This proposal has already been turned into a finding.")
                .ThrowIfInvalid();
            var initiator = Db.AgentRuns.AsNoTracking().Where(r => r.Id == approval.RunId).Select(r => r.InitiatedByUserId).Single();
            return InTransaction(() =>
            {
                var id = CreateFromAiApproval(approval, initiator);
                approval.CreatedEntityId = id;
                Db.SaveChanges();
                Audit(AuditActions.FindingCreated, approval.OrganisationId, "AgentApproval", approval.Id, "ConvertedRetained; Finding=" + id);
                return id;
            }, "This proposal was converted by someone else. Reload and try again.");
        }

        /// <summary>Approved proposals that were retained before Phase 10 and can still be converted.</summary>
        public IReadOnlyList<FindingOption> ListRetainedApprovals(Guid engagementId)
        {
            var e = Access.LoadEngagement(engagementId, "ListRetainedFindings");
            if (!(e.IsLead || e.IsPartner)) return new List<FindingOption>();
            return Db.AgentApprovals.AsNoTracking()
                .Where(a => a.EngagementId == engagementId && a.Kind == AgentApprovalKind.Finding && a.Status == AgentApprovalStatus.Approved && a.CreatedEntityId == null)
                .OrderBy(a => a.CreatedUtc).Select(a => new { a.Id, a.Summary }).ToList()
                .Select(a => new FindingOption { Value = a.Id.ToString(), Text = a.Summary }).ToList();
        }

        // ---------------------------------------------------------------- report summary and remediation drafts

        /// <summary>
        /// Stores an approved draft_report_summary as the AI draft of the current draft report (creating the draft if there is
        /// none). A human must adopt it; it never becomes the executive summary on its own.
        /// </summary>
        internal Guid StoreAiReportSummary(Guid engagementId, string summary, Guid approvalId)
        {
            var e = Access.LoadEngagement(engagementId, "StoreAiReportSummary");
            if (!(e.IsLead || e.IsPartner) || e.Engagement.Status == EngagementStatus.Cancelled)
                throw Access.Deny(e.Engagement.OrganisationId, "Engagement", engagementId, "StoreAiReportSummary: requires the engagement lead or a partner");
            CheckAiWording(summary);
            var text = Validation.Clean(summary);
            new Validation().Required(text, "Summary", AuditReport.TextMaxLength).ThrowIfInvalid();
            return InTransaction(() =>
            {
                var r = Db.AuditReports.SingleOrDefault(x => x.EngagementId == engagementId && x.Status == ReportStatus.Draft);
                if (r == null)
                {
                    var id = NewReport(e.Engagement, DefaultTemplate(e.Engagement.AuditType));
                    r = Db.AuditReports.Single(x => x.Id == id);
                }
                r.AiDraftSummary = text;
                r.AiDraftApprovalId = approvalId;
                Db.SaveChanges();
                Audit(AuditActions.ReportDraftChanged, r.OrganisationId, "AuditReport", r.Id, "AiSummaryStored; Approval=" + approvalId);
                return r.Id;
            });
        }

        /// <summary>Checks a proposed remediation action: a current finding of the engagement that is issued or responded.</summary>
        internal void CheckAiRemediation(Guid engagementId, Guid findingId, string description)
        {
            var f = Db.Findings.AsNoTracking().SingleOrDefault(x => x.Id == findingId && x.EngagementId == engagementId);
            if (f == null) throw Access.Deny(null, "Finding", findingId, "AgentRemediation: not in engagement");
            if (f.Status != FindingStatus.Issued && f.Status != FindingStatus.Responded)
                throw new ValidationFailedException("Remediation actions are proposed only for findings issued to management.");
            CheckAiWording(description);
        }

        /// <summary>
        /// Adds an approved draft_remediation_action as an Open action with no owner or target date; management or the team
        /// completes it.
        /// </summary>
        internal Guid StoreAiRemediation(Guid engagementId, Guid findingId, string description, Guid approvalId)
        {
            var a = Require(findingId, "StoreAiRemediation", x => x.Manager && x.NotCancelled && x.Finding.EngagementId == engagementId, "the engagement lead or a partner");
            CheckAiRemediation(engagementId, findingId, description);
            var text = Validation.Clean(description);
            new Validation().Required(text, "Action", RemediationAction.TextMaxLength).ThrowIfInvalid();
            var x0 = new RemediationAction
            {
                Id = Guid.NewGuid(), FindingId = findingId, Description = text, Status = RemediationStatus.Open,
                FromAi = true, AiApprovalId = approvalId, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                x0.Sequence = (Db.RemediationActions.Where(r => r.FindingId == findingId).Select(r => (int?)r.Sequence).Max() ?? 0) + 1;
                Db.RemediationActions.Add(x0);
                Db.SaveChanges();
                Audit(AuditActions.RemediationActionChanged, a.Finding.OrganisationId, "Finding", findingId, "Action=" + x0.Id + "; Status=Open; FromAi; Approval=" + approvalId);
                return x0.Id;
            });
        }
    }
}
