using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Application.Library;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Evidence;
using Regtech.Domain.Findings;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;
using Regtech.Domain.Workpapers;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Findings
{
    /// <summary>
    /// Audit findings (criteria, condition, cause, effect, recommendation) with traceability links, AI provenance,
    /// review and four-eyes approval, issue to management, management responses, remediation tracking and audit reports.
    /// Every method checks membership and role here; pages only display.
    /// </summary>
    public sealed partial class FindingService : ServiceBase
    {
        private const string Conflict = "This finding was changed by someone else. Reload and try again.";

        private readonly RegulatoryLibraryService _library;

        internal FindingService(ReguAuditDbContext db, AccessControl access, RegulatoryLibraryService library) : base(db, access)
        {
            _library = library;
        }

        internal static DateTime Today => DateTime.UtcNow.Date;

        // ================================================================ access

        private sealed class FindingAccess
        {
            public Finding Finding;
            public EngagementAccess Engagement;
            /// <summary>The assigned client contributor of an issued finding (not a team member).</summary>
            public bool IsClient;

            public bool IsTeam => Engagement.CanView;
            public bool NotCancelled => Engagement.Engagement.Status != EngagementStatus.Cancelled;
            /// <summary>Non-read-only team member or partner on an engagement still in fieldwork (not Closed or Cancelled).</summary>
            public bool TeamWriter => Engagement.CanUploadAsTeam;
            /// <summary>Follow-up (responses, remediation) continues after the engagement closes, but not once it is cancelled.</summary>
            public bool FollowUpWriter => IsTeam && NotCancelled && (Engagement.IsPartner || Engagement.TeamRoles.Any(r => r != EngagementRole.ReadOnly));
            public bool Manager => IsTeam && (Engagement.IsLead || Engagement.IsPartner);
            public bool Reviewer => IsTeam && (Engagement.IsLead || Engagement.IsPartner || Engagement.IsReviewer);
            public bool Responder => IsClient && NotCancelled;
        }

        private FindingAccess Load(Guid findingId, string operation, bool tracking = false)
        {
            var query = tracking ? Db.Findings : Db.Findings.AsNoTracking();
            var f = query.SingleOrDefault(x => x.Id == findingId);
            if (f == null) throw Access.Deny(null, "Finding", findingId, operation + ": not found");
            var e = Access.EngagementAccessFor(f.EngagementId);
            var userId = Access.CurrentUserId;
            var isClient = e != null && !e.CanView && e.Member != null && e.Member.Roles.HasAny(OrganisationRole.ClientContributor) &&
                           userId != null && f.ResponderUserId == userId &&
                           (f.Status == FindingStatus.Issued || f.Status == FindingStatus.Responded || f.Status == FindingStatus.Closed);
            if (e == null || (!e.CanView && !isClient)) throw Access.Deny(f.OrganisationId, "Finding", findingId, operation + ": no access");
            return new FindingAccess { Finding = f, Engagement = e, IsClient = isClient };
        }

        private FindingAccess Require(Guid findingId, string operation, Func<FindingAccess, bool> allowed, string requirement, bool tracking = true)
        {
            var a = Load(findingId, operation, tracking);
            if (!allowed(a)) throw Access.Deny(a.Finding.OrganisationId, "Finding", findingId, operation + ": requires " + requirement);
            return a;
        }

        private FindingAccess Writable(Guid findingId, string operation) =>
            Require(findingId, operation, a => a.TeamWriter, "a non-read-only team member on an open engagement");

        private FindingAccess Managed(Guid findingId, string operation) =>
            Require(findingId, operation, a => a.Manager && a.NotCancelled, "the engagement lead or a partner");

        private void RequireDifferentPerson(Guid organisationId, string entityType, Guid id, string operation, params string[] earlierUserIds)
        {
            if (earlierUserIds.Any(u => u != null && u == Access.CurrentUserId))
                throw Access.Deny(organisationId, entityType, id, operation + ": the preparer may not decide (four-eyes)");
        }

        private Dictionary<string, string> Names(IEnumerable<string> userIds)
        {
            var ids = userIds.Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList();
            return Db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionary(u => u.Id, u => u.DisplayName);
        }

        private static string Name(Dictionary<string, string> names, string userId) =>
            userId != null && names.TryGetValue(userId, out var n) ? n : null;

        private static void SetRowVersion<T>(DbContext db, T entity, byte[] rowVersion) where T : class
        {
            if (rowVersion != null) db.Entry(entity).Property("RowVersion").OriginalValue = rowVersion;
        }

        internal static string Ref(int number) => "OBS-" + number;

        // ================================================================ overview

        public FindingsOverview GetOverview(Guid engagementId)
        {
            var e = Access.LoadEngagement(engagementId, "ViewFindings");
            var findings = Db.Findings.AsNoTracking().Where(f => f.EngagementId == engagementId).OrderBy(f => f.Number).ToList();
            var ids = findings.Select(f => f.Id).ToList();
            var responded = new HashSet<Guid>(Db.FindingResponses.AsNoTracking().Where(r => ids.Contains(r.FindingId)).Select(r => r.FindingId).Distinct().ToList());
            var latest = Db.FindingResponses.AsNoTracking().Where(r => ids.Contains(r.FindingId)).ToList()
                .GroupBy(r => r.FindingId).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.RecordedUtc).First().Stance);
            var actions = Db.RemediationActions.AsNoTracking().Where(a => ids.Contains(a.FindingId)).ToList().ToLookup(a => a.FindingId);
            var units = UnitNames(e.Engagement.OrganisationId, findings.Where(f => f.BusinessUnitId.HasValue).Select(f => f.BusinessUnitId.Value));
            var today = Today;
            var retained = Db.AgentApprovals.AsNoTracking().Count(a => a.EngagementId == engagementId &&
                a.Kind == Regtech.Domain.Agents.AgentApprovalKind.Finding && a.Status == Regtech.Domain.Agents.AgentApprovalStatus.Approved && a.CreatedEntityId == null);
            var manager = e.IsLead || e.IsPartner;
            return new FindingsOverview
            {
                EngagementId = engagementId,
                EngagementReference = e.Engagement.Reference,
                EngagementTitle = e.Engagement.Title,
                AuditType = e.Engagement.AuditType,
                CanCreate = e.CanUploadAsTeam,
                CanManage = manager && e.Engagement.Status != EngagementStatus.Cancelled,
                RetainedAiDrafts = manager && e.IsActive ? retained : 0,
                Findings = findings.Select(f => new FindingSummary
                {
                    Id = f.Id,
                    Number = f.Number,
                    Title = f.Title,
                    Area = f.Area,
                    Unit = f.BusinessUnitId.HasValue && units.TryGetValue(f.BusinessUnitId.Value, out var u) ? u : null,
                    Rating = f.Rating,
                    Status = f.Status,
                    Label = FindingRules.Label(f),
                    LabelText = FindingRules.LabelText(FindingRules.Label(f)),
                    Serious = f.Serious,
                    SuspectedIrregularity = f.SuspectedIrregularity,
                    NeedsEscalation = FindingRules.NeedsEscalation(f) && f.Status != FindingStatus.Withdrawn,
                    Response = latest.TryGetValue(f.Id, out var s) ? s : (ResponseStance?)null,
                    ResponseOverdue = FindingRules.IsResponseOverdue(f, responded.Contains(f.Id), today),
                    OpenActions = actions[f.Id].Count(a => !FindingRules.IsTerminal(a.Status)),
                    OverdueActions = actions[f.Id].Count(a => FindingRules.IsOverdue(a, today))
                }).ToList(),
                Reports = ReportSummaries(engagementId),
                Units = ScopeUnits(engagementId)
            };
        }

        private Dictionary<Guid, string> UnitNames(Guid organisationId, IEnumerable<Guid> unitIds)
        {
            var ids = unitIds.Distinct().ToList();
            return Db.BusinessUnits.AsNoTracking().Where(b => b.OrganisationId == organisationId && ids.Contains(b.Id)).ToList()
                .ToDictionary(b => b.Id, b => b.Code + " " + b.Name);
        }

        private List<FindingOption> ScopeUnits(Guid engagementId) =>
            (from s in Db.EngagementScopeUnits.AsNoTracking()
             join b in Db.BusinessUnits.AsNoTracking() on s.BusinessUnitId equals b.Id
             where s.EngagementId == engagementId
             orderby b.Code
             select new { b.Id, b.Code, b.Name }).ToList()
            .Select(b => new FindingOption { Value = b.Id.ToString(), Text = b.Code + " " + b.Name }).ToList();

        // ================================================================ create and edit

        public Guid CreateFinding(Guid engagementId, FindingInput input)
        {
            var e = Access.LoadEngagement(engagementId, "CreateFinding");
            if (!e.CanUploadAsTeam) throw Access.Deny(e.Engagement.OrganisationId, "Engagement", engagementId, "CreateFinding: requires a non-read-only team member on an open engagement");
            var f = new Finding
            {
                Id = Guid.NewGuid(),
                OrganisationId = e.Engagement.OrganisationId,
                EngagementId = engagementId,
                Origin = FindingOrigin.HumanAuthored,
                Status = FindingStatus.Draft,
                PreparedByUserId = Access.CurrentUserId,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
            Apply(f, e.Engagement, input);
            return InTransaction(() =>
            {
                f.Number = NextNumber(engagementId);
                Db.Findings.Add(f);
                Db.SaveChanges();
                Audit(AuditActions.FindingCreated, f.OrganisationId, "Finding", f.Id, "Engagement=" + engagementId + "; Number=" + Ref(f.Number) + "; Origin=" + f.Origin + "; Rating=" + f.Rating);
                return f.Id;
            }, "Another finding was numbered at the same time. Try again.");
        }

        private int NextNumber(Guid engagementId) =>
            (Db.Findings.Where(x => x.EngagementId == engagementId).Select(x => (int?)x.Number).Max() ?? 0) + 1;

        public void UpdateFinding(Guid findingId, FindingInput input, byte[] rowVersion)
        {
            var a = Writable(findingId, "UpdateFinding");
            var f = a.Finding;
            if (!FindingRules.IsEditable(f.Status)) throw new ValidationFailedException("Only a draft finding can be edited. Ask the reviewer to return it.");
            SetRowVersion(Db, f, rowVersion);
            Apply(f, a.Engagement.Engagement, input);
            f.UpdatedUtc = DateTime.UtcNow;
            f.UpdatedByUserId = Access.CurrentUserId;
            if (f.Origin == FindingOrigin.AiSuggestion && f.AiConfirmedUtc != null) f.EditedSinceAiDraft = true;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingUpdated, f.OrganisationId, "Finding", f.Id, "Rating=" + f.Rating + "; Serious=" + f.Serious + "; SuspectedIrregularity=" + f.SuspectedIrregularity + "; CauseRecorded=" + (f.Cause != null));
            }, Conflict);
        }

        private void Apply(Finding f, Engagement engagement, FindingInput input)
        {
            if (input == null) throw new ValidationFailedException("Enter the finding.");
            var title = Validation.Clean(input.Title);
            var area = Validation.Clean(input.Area);
            var criteria = Validation.Clean(input.CriteriaNote);
            var condition = Validation.Clean(input.Condition);
            var cause = Validation.Clean(input.Cause);
            var basis = Validation.Clean(input.CauseBasis);
            var effect = Validation.Clean(input.Effect);
            var recommendation = Validation.Clean(input.Recommendation);
            var v = new Validation()
                .Required(title, "Title", Finding.TitleMaxLength)
                .Optional(area, "Area", Finding.AreaMaxLength)
                .Optional(criteria, "Criteria source note", Finding.TextMaxLength)
                .Required(condition, "Condition", Finding.TextMaxLength)
                .Optional(cause, "Cause", Finding.TextMaxLength)
                .Optional(basis, "Basis for the cause", Finding.TextMaxLength)
                .Optional(effect, "Effect / risk", Finding.TextMaxLength)
                .Optional(recommendation, "Recommendation", Finding.TextMaxLength)
                .Defined(input.Rating, "Rating")
                .Check(cause == null || basis != null, "Record the basis for the cause (what established it), or leave the cause as not established.");
            if (input.BusinessUnitId.HasValue)
            {
                var unit = input.BusinessUnitId.Value;
                v.Check(Db.EngagementScopeUnits.Any(s => s.EngagementId == engagement.Id && s.BusinessUnitId == unit), "Choose a branch or unit in the engagement's scope.");
            }
            if (input.RepeatOfFindingId.HasValue)
            {
                var prior = input.RepeatOfFindingId.Value;
                var entityId = engagement.RegulatedEntityId;
                var self = f.Id;
                var ok = (from p in Db.Findings
                          join pe in Db.Engagements on p.EngagementId equals pe.Id
                          where p.Id == prior && p.Id != self && pe.OrganisationId == engagement.OrganisationId && pe.RegulatedEntityId == entityId && pe.Id != engagement.Id
                          select p.Id).Any();
                v.Check(ok, "A repeat must refer to a finding from an earlier engagement for the same regulated entity.");
            }
            v.ThrowIfInvalid();
            f.Title = title;
            f.Area = area;
            f.CriteriaNote = criteria;
            f.Condition = condition;
            f.Cause = cause;
            f.CauseBasis = cause == null ? null : basis;
            f.Effect = effect;
            f.Recommendation = recommendation;
            f.Rating = input.Rating;
            f.Serious = input.Serious;
            f.SuspectedIrregularity = input.SuspectedIrregularity;
            f.BusinessUnitId = input.BusinessUnitId;
            f.RepeatOfFindingId = input.RepeatOfFindingId;
        }

        // ================================================================ traceability

        public void AddLink(Guid findingId, FindingLinkKind kind, Guid targetId)
        {
            var a = Writable(findingId, "LinkFinding");
            var f = a.Finding;
            if (!FindingRules.IsEditable(f.Status)) throw new ValidationFailedException("Links are changed only while the finding is a draft.");
            if (!Enum.IsDefined(typeof(FindingLinkKind), kind)) throw new ValidationFailedException("Choose what to link.");
            if (!LinkTargetValid(a.Engagement.Engagement, kind, targetId))
                throw Access.Deny(f.OrganisationId, kind.ToString(), targetId, "LinkFinding: not in the engagement");
            if (Db.FindingLinks.Any(l => l.FindingId == f.Id && l.Kind == kind && l.TargetId == targetId)) return;
            InTransaction(() =>
            {
                Db.FindingLinks.Add(new FindingLink { FindingId = f.Id, Kind = kind, TargetId = targetId, LinkedUtc = DateTime.UtcNow, LinkedByUserId = Access.CurrentUserId });
                Db.SaveChanges();
                Audit(AuditActions.FindingUpdated, f.OrganisationId, "Finding", f.Id, "Linked=" + kind + " " + targetId);
            });
        }

        public void RemoveLink(Guid findingId, FindingLinkKind kind, Guid targetId)
        {
            var a = Writable(findingId, "UnlinkFinding");
            var f = a.Finding;
            if (!FindingRules.IsEditable(f.Status)) throw new ValidationFailedException("Links are changed only while the finding is a draft.");
            var link = Db.FindingLinks.SingleOrDefault(l => l.FindingId == f.Id && l.Kind == kind && l.TargetId == targetId);
            if (link == null) return;
            InTransaction(() =>
            {
                Db.FindingLinks.Remove(link);
                Db.SaveChanges();
                Audit(AuditActions.FindingUpdated, f.OrganisationId, "Finding", f.Id, "Unlinked=" + kind + " " + targetId);
            });
        }

        /// <summary>The target belongs to this engagement (approved controls: to its regulated entity). Evidence must be downloadable.</summary>
        private bool LinkTargetValid(Engagement e, FindingLinkKind kind, Guid id)
        {
            var engagementId = e.Id;
            switch (kind)
            {
                case FindingLinkKind.EvidenceFile:
                    var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(x => x.Id == id && x.EngagementId == engagementId);
                    return file != null && EvidenceRules.IsDownloadable(file);
                case FindingLinkKind.Workpaper:
                    return Db.Workpapers.Any(w => w.Id == id && w.EngagementId == engagementId);
                case FindingLinkKind.WorkpaperException:
                    return (from x in Db.WorkpaperExceptions join w in Db.Workpapers on x.WorkpaperId equals w.Id
                            where x.Id == id && w.EngagementId == engagementId select x.Id).Any();
                case FindingLinkKind.AnalyticsException:
                    return Db.AnalyticsExceptions.Any(x => x.Id == id && x.EngagementId == engagementId);
                case FindingLinkKind.Control:
                    var entityId = e.RegulatedEntityId;
                    var orgId = e.OrganisationId;
                    return Db.Controls.Any(c => c.Id == id && c.OrganisationId == orgId && c.RegulatedEntityId == entityId && c.Status == ControlStatus.Approved);
                default:
                    return false;
            }
        }

        public void AddClause(Guid findingId, Guid clauseId)
        {
            var a = Writable(findingId, "CiteClause");
            var f = a.Finding;
            if (!FindingRules.IsEditable(f.Status)) throw new ValidationFailedException("Criteria are changed only while the finding is a draft.");
            if (!_library.ApplicableCitations(f.EngagementId, new[] { clauseId }, out var refused).ContainsKey(clauseId))
                throw new ValidationFailedException("Cite a verified clause of a published version that applies to this engagement (" + refused[clauseId] + ").");
            if (Db.FindingClauses.Any(c => c.FindingId == f.Id && c.ClauseId == clauseId)) return;
            InTransaction(() =>
            {
                Db.FindingClauses.Add(new FindingClause { FindingId = f.Id, ClauseId = clauseId });
                Db.SaveChanges();
                Audit(AuditActions.FindingUpdated, f.OrganisationId, "Finding", f.Id, "Cited=" + clauseId);
            });
        }

        public void RemoveClause(Guid findingId, Guid clauseId)
        {
            var a = Writable(findingId, "UncitClause");
            var f = a.Finding;
            if (!FindingRules.IsEditable(f.Status)) throw new ValidationFailedException("Criteria are changed only while the finding is a draft.");
            var c = Db.FindingClauses.SingleOrDefault(x => x.FindingId == f.Id && x.ClauseId == clauseId);
            if (c == null) return;
            InTransaction(() =>
            {
                Db.FindingClauses.Remove(c);
                Db.SaveChanges();
                Audit(AuditActions.FindingUpdated, f.OrganisationId, "Finding", f.Id, "Uncited=" + clauseId);
            });
        }

        // ================================================================ provenance and workflow

        /// <summary>
        /// A team member attests that they checked the AI suggestion's condition against the linked evidence. Required before
        /// submission; the approver must be someone else.
        /// </summary>
        public void ConfirmAiSuggestion(Guid findingId, byte[] rowVersion)
        {
            var a = Writable(findingId, "ConfirmAiFinding");
            var f = a.Finding;
            new Validation()
                .Check(f.Origin == FindingOrigin.AiSuggestion, "This finding was written by an auditor; there is nothing to confirm.")
                .Check(f.AiConfirmedUtc == null, "The AI suggestion is already confirmed.")
                .Check(f.Status == FindingStatus.Draft, "Only a draft can be confirmed.")
                .Check(Db.FindingLinks.Any(l => l.FindingId == f.Id), "Link the evidence you checked the condition against before confirming.")
                .ThrowIfInvalid();
            SetRowVersion(Db, f, rowVersion);
            f.AiConfirmedByUserId = Access.CurrentUserId;
            f.AiConfirmedUtc = DateTime.UtcNow;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingAiConfirmed, f.OrganisationId, "Finding", f.Id, "Approval=" + f.AiApprovalId);
            }, Conflict);
        }

        private IReadOnlyList<string> Problems(Finding f) =>
            FindingRules.SubmissionProblems(f,
                Db.FindingLinks.Count(l => l.FindingId == f.Id),
                Db.FindingClauses.Count(c => c.FindingId == f.Id),
                Db.FindingReviewNotes.Count(n => n.FindingId == f.Id && n.Status == ReviewNoteStatus.Open));

        public void SubmitFinding(Guid findingId, byte[] rowVersion)
        {
            var a = Writable(findingId, "SubmitFinding");
            var f = a.Finding;
            if (f.Status != FindingStatus.Draft) throw new ValidationFailedException("Only a draft finding can be submitted.");
            var problems = Problems(f);
            if (problems.Count > 0) throw new ValidationFailedException("Before submitting, complete: " + string.Join("; ", problems) + ".");
            SetRowVersion(Db, f, rowVersion);
            f.Status = FindingStatus.InReview;
            f.SubmittedUtc = DateTime.UtcNow;
            f.SubmittedByUserId = Access.CurrentUserId;
            f.ReturnNote = null;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingSubmitted, f.OrganisationId, "Finding", f.Id, "Rules=" + FindingRules.Version + "; Origin=" + f.Origin);
            }, Conflict);
        }

        public void WithdrawFinding(Guid findingId, string reason, byte[] rowVersion)
        {
            var a = Writable(findingId, "WithdrawFinding");
            var f = a.Finding;
            var t = Validation.Clean(reason);
            new Validation()
                .Check(f.Status == FindingStatus.Draft || f.Status == FindingStatus.InReview, "Only a draft or a finding in review can be withdrawn.")
                .Required(t, "Reason", Finding.TextMaxLength)
                .ThrowIfInvalid();
            SetRowVersion(Db, f, rowVersion);
            f.Status = FindingStatus.Withdrawn;
            f.WithdrawnUtc = DateTime.UtcNow;
            f.WithdrawnByUserId = Access.CurrentUserId;
            f.WithdrawnReason = t;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingWithdrawn, f.OrganisationId, "Finding", f.Id, "Withdrawn");
            }, Conflict);
        }

        public Guid RaiseReviewNote(Guid findingId, string text)
        {
            var a = Require(findingId, "RaiseFindingNote", x => x.Reviewer && x.Engagement.IsActive, "the engagement reviewer, lead or a partner");
            var f = a.Finding;
            RequireDifferentPerson(f.OrganisationId, "Finding", findingId, "RaiseFindingNote", f.PreparedByUserId, f.SubmittedByUserId);
            if (f.Status != FindingStatus.InReview) throw new ValidationFailedException("Review notes are raised on a finding in review.");
            var t = Validation.Clean(text);
            new Validation().Required(t, "Review note", FindingReviewNote.TextMaxLength).ThrowIfInvalid();
            var n = new FindingReviewNote { Id = Guid.NewGuid(), FindingId = f.Id, Text = t, Status = ReviewNoteStatus.Open, RaisedUtc = DateTime.UtcNow, RaisedByUserId = Access.CurrentUserId };
            return InTransaction(() =>
            {
                Db.FindingReviewNotes.Add(n);
                Db.SaveChanges();
                Audit(AuditActions.FindingReviewNote, f.OrganisationId, "Finding", f.Id, "Raised=" + n.Id);
                return n.Id;
            });
        }

        /// <summary>The preparer (any writer) responds while the finding is back in draft.</summary>
        public void RespondReviewNote(Guid findingId, Guid noteId, string response)
        {
            var a = Writable(findingId, "RespondFindingNote");
            var f = a.Finding;
            var n = Db.FindingReviewNotes.SingleOrDefault(x => x.Id == noteId && x.FindingId == f.Id);
            if (n == null) throw Access.Deny(f.OrganisationId, "FindingReviewNote", noteId, "RespondFindingNote: not in finding");
            var t = Validation.Clean(response);
            new Validation()
                .Required(t, "Response", FindingReviewNote.TextMaxLength)
                .Check(f.Status == FindingStatus.Draft, "Respond after the finding is returned to draft.")
                .Check(n.Status != ReviewNoteStatus.Cleared, "The note is already cleared.")
                .ThrowIfInvalid();
            n.Response = t; n.Status = ReviewNoteStatus.Responded; n.RespondedUtc = DateTime.UtcNow; n.RespondedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingReviewNote, f.OrganisationId, "Finding", f.Id, "Responded=" + n.Id);
            });
        }

        /// <summary>The raiser or the lead/partner clears a note; never the person who responded to it.</summary>
        public void ClearReviewNote(Guid findingId, Guid noteId)
        {
            var a = Require(findingId, "ClearFindingNote", x => x.Reviewer && x.Engagement.IsActive, "the engagement reviewer, lead or a partner");
            var f = a.Finding;
            var n = Db.FindingReviewNotes.SingleOrDefault(x => x.Id == noteId && x.FindingId == f.Id);
            if (n == null) throw Access.Deny(f.OrganisationId, "FindingReviewNote", noteId, "ClearFindingNote: not in finding");
            if (n.RaisedByUserId != Access.CurrentUserId && !a.Manager)
                throw Access.Deny(f.OrganisationId, "FindingReviewNote", noteId, "ClearFindingNote: only the raiser, the lead or a partner");
            RequireDifferentPerson(f.OrganisationId, "FindingReviewNote", noteId, "ClearFindingNote", f.PreparedByUserId, n.RespondedByUserId);
            if (FindingRules.IsFinal(f.Status) || f.Status == FindingStatus.Withdrawn) throw new ValidationFailedException("The finding is no longer in review.");
            if (n.Status == ReviewNoteStatus.Cleared) return;
            n.Status = ReviewNoteStatus.Cleared; n.ClearedUtc = DateTime.UtcNow; n.ClearedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingReviewNote, f.OrganisationId, "Finding", f.Id, "Cleared=" + n.Id);
            });
        }

        public void ReturnFinding(Guid findingId, string note, byte[] rowVersion)
        {
            var a = Require(findingId, "ReturnFinding", x => x.Manager && x.Engagement.IsActive, "the engagement lead or a partner on an open engagement");
            var f = a.Finding;
            RequireDifferentPerson(f.OrganisationId, "Finding", findingId, "ReturnFinding", f.PreparedByUserId, f.SubmittedByUserId);
            var t = Validation.Clean(note);
            new Validation()
                .Check(f.Status == FindingStatus.InReview, "Only a finding in review can be returned.")
                .Required(t, "Return note", Finding.TextMaxLength)
                .ThrowIfInvalid();
            SetRowVersion(Db, f, rowVersion);
            f.Status = FindingStatus.Draft;
            f.ReturnNote = t;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingReturned, f.OrganisationId, "Finding", f.Id, "Returned");
            }, Conflict);
        }

        /// <summary>
        /// Final judgement by the lead or a partner who neither prepared, submitted nor confirmed the AI suggestion. All review
        /// notes cleared; the evidence rule and every citation re-checked (a clause withdrawn since must be replaced).
        /// </summary>
        public void ApproveFinding(Guid findingId, byte[] rowVersion)
        {
            var a = Require(findingId, "ApproveFinding", x => x.Manager && x.Engagement.IsActive, "the engagement lead or a partner on an open engagement");
            var f = a.Finding;
            RequireDifferentPerson(f.OrganisationId, "Finding", findingId, "ApproveFinding", f.PreparedByUserId, f.SubmittedByUserId, f.AiConfirmedByUserId);
            if (f.Status != FindingStatus.InReview) throw new ValidationFailedException("Only a finding in review can be approved.");
            if (Db.FindingReviewNotes.Any(n => n.FindingId == f.Id && n.Status != ReviewNoteStatus.Cleared))
                throw new ValidationFailedException("Clear every review note before approving.");
            var problems = Problems(f);
            if (problems.Count > 0) throw new ValidationFailedException("The finding is incomplete: " + string.Join("; ", problems) + ".");
            var cited = Db.FindingClauses.Where(c => c.FindingId == f.Id).Select(c => c.ClauseId).ToList();
            var valid = _library.ApplicableCitations(f.EngagementId, cited, out var refused);
            if (cited.Any(c => !valid.ContainsKey(c)))
                throw new ValidationFailedException("A cited clause is not valid for this engagement (" + string.Join("; ", refused.Values.OrderBy(v => v, StringComparer.Ordinal)) + "). Return the finding to replace the citation.");
            SetRowVersion(Db, f, rowVersion);
            f.Status = FindingStatus.Approved;
            f.ApprovedUtc = DateTime.UtcNow;
            f.ApprovedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingApproved, f.OrganisationId, "Finding", f.Id, "Rating=" + f.Rating + "; Origin=" + f.Origin + "; Clauses=" + cited.Count);
            }, Conflict);
        }

        /// <summary>Records that a serious or suspected-irregularity finding was escalated (to whom, when, reference). Nothing is sent.</summary>
        public void RecordEscalation(Guid findingId, EscalationInput input, byte[] rowVersion)
        {
            var a = Require(findingId, "RecordEscalation", x => x.Manager && x.NotCancelled, "the engagement lead or a partner");
            var f = a.Finding;
            var to = Validation.Clean(input?.EscalatedTo);
            var reference = Validation.Clean(input?.Reference);
            new Validation()
                .Check(f.Serious || f.SuspectedIrregularity, "Escalation is recorded for serious or suspected-irregularity findings.")
                .Check(f.Status == FindingStatus.InReview || f.Status == FindingStatus.Approved, "Record the escalation while the finding is in review or approved, before it is issued.")
                .Required(to, "Escalated to", Finding.ShortMaxLength)
                .Optional(reference, "Reference", Finding.ShortMaxLength)
                .Check(input?.EscalatedOn != null, "Enter the date of escalation.")
                .Check(input?.EscalatedOn == null || input.EscalatedOn.Value.Date <= Today, "The escalation date cannot be in the future.")
                .ThrowIfInvalid();
            SetRowVersion(Db, f, rowVersion);
            f.EscalatedTo = to;
            f.EscalatedOn = input.EscalatedOn.Value.Date;
            f.EscalationReference = reference;
            f.EscalationRecordedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingEscalationRecorded, f.OrganisationId, "Finding", f.Id, "On=" + f.EscalatedOn.Value.ToString("yyyy-MM-dd"));
            }, Conflict);
        }

        /// <summary>Issues an approved finding to management: one client contributor of the organisation responds by the due date.</summary>
        public void IssueFinding(Guid findingId, IssueInput input, byte[] rowVersion)
        {
            var a = Require(findingId, "IssueFinding", x => x.Manager && x.NotCancelled, "the engagement lead or a partner");
            var f = a.Finding;
            var responder = input?.ResponderUserId;
            var client = OrganisationRole.ClientContributor;
            var orgId = f.OrganisationId;
            var isClient = responder != null && Db.OrganisationMembers.Any(m => m.OrganisationId == orgId && m.UserId == responder && m.IsActive && (m.Roles & client) == client);
            new Validation()
                .Check(f.Status == FindingStatus.Approved, "Only an approved finding can be issued.")
                .Check(!FindingRules.NeedsEscalation(f), "Record the escalation of this serious or suspected-irregularity finding before issuing it.")
                .Check(isClient, "Choose a client contributor of the organisation to respond.")
                .Check(input?.ResponseDueDate != null, "Enter the response due date.")
                .Check(input?.ResponseDueDate == null || input.ResponseDueDate.Value.Date >= Today, "The response due date cannot be in the past.")
                .ThrowIfInvalid();
            SetRowVersion(Db, f, rowVersion);
            f.Status = FindingStatus.Issued;
            f.IssuedUtc = DateTime.UtcNow;
            f.IssuedByUserId = Access.CurrentUserId;
            f.ResponderUserId = responder;
            f.ResponseDueDate = input.ResponseDueDate.Value.Date;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingIssued, f.OrganisationId, "Finding", f.Id, "Responder=" + responder + "; Due=" + f.ResponseDueDate.Value.ToString("yyyy-MM-dd"));
            }, Conflict);
        }
    }
}
