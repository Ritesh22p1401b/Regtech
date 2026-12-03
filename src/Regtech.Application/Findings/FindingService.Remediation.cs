using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text.Json;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Evidence;
using Regtech.Domain.Findings;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;
using Regtech.Domain.Workpapers;

namespace Regtech.Application.Findings
{
    public sealed partial class FindingService
    {
        // ================================================================ detail

        public FindingDetail GetFinding(Guid findingId)
        {
            var a = Load(findingId, "ViewFinding");
            var f = a.Finding;
            var e = a.Engagement.Engagement;
            var team = a.IsTeam;
            var today = Today;
            var notes = team ? Db.FindingReviewNotes.AsNoTracking().Where(n => n.FindingId == f.Id).OrderBy(n => n.RaisedUtc).ToList() : new List<FindingReviewNote>();
            var responses = Db.FindingResponses.AsNoTracking().Where(r => r.FindingId == f.Id).OrderBy(r => r.RecordedUtc).ToList();
            var actions = Db.RemediationActions.AsNoTracking().Where(x => x.FindingId == f.Id).OrderBy(x => x.Sequence).ToList();
            var clauseIds = Db.FindingClauses.AsNoTracking().Where(c => c.FindingId == f.Id).Select(c => c.ClauseId).ToList();
            var valid = _library.ApplicableCitations(f.EngagementId, clauseIds, out var refusedClauses);
            var names = Names(new[] { f.AiConfirmedByUserId, f.PreparedByUserId, f.SubmittedByUserId, f.ApprovedByUserId, f.IssuedByUserId, f.ResponderUserId, f.ClosedByUserId }
                .Concat(notes.SelectMany(n => new[] { n.RaisedByUserId, n.RespondedByUserId, n.ClearedByUserId }))
                .Concat(responses.Select(r => r.RecordedByUserId))
                .Concat(actions.SelectMany(x => new[] { x.ImplementedByUserId, x.ClosedByUserId })));
            var units = UnitNames(f.OrganisationId, f.BusinessUnitId.HasValue ? new[] { f.BusinessUnitId.Value } : new Guid[0]);
            string repeatOf = null;
            if (f.RepeatOfFindingId.HasValue)
            {
                var rid = f.RepeatOfFindingId.Value;
                repeatOf = (from p in Db.Findings.AsNoTracking() join pe in Db.Engagements.AsNoTracking() on p.EngagementId equals pe.Id
                            where p.Id == rid select new { pe.Reference, p.Number, p.Title }).ToList()
                           .Select(p => p.Reference + " " + Ref(p.Number) + " " + p.Title).SingleOrDefault();
            }

            var hasResponse = responses.Count > 0;
            var draft = f.Status == FindingStatus.Draft;
            var openForWork = f.Status == FindingStatus.Issued || f.Status == FindingStatus.Responded;
            var closerIsPartner = a.Engagement.IsPartner;
            var label = FindingRules.Label(f);
            var detail = new FindingDetail
            {
                Id = f.Id,
                EngagementId = e.Id,
                EngagementReference = e.Reference,
                Number = f.Number,
                Content = new FindingInput
                {
                    Title = f.Title, BusinessUnitId = f.BusinessUnitId, Area = f.Area, CriteriaNote = f.CriteriaNote, Condition = f.Condition,
                    Cause = f.Cause, CauseBasis = f.CauseBasis, Effect = f.Effect, Recommendation = f.Recommendation, Rating = f.Rating,
                    Serious = f.Serious, SuspectedIrregularity = f.SuspectedIrregularity, RepeatOfFindingId = f.RepeatOfFindingId
                },
                Unit = f.BusinessUnitId.HasValue && units.TryGetValue(f.BusinessUnitId.Value, out var u) ? u : null,
                RepeatOf = repeatOf,
                Status = f.Status,
                Origin = f.Origin,
                Label = label,
                LabelText = FindingRules.LabelText(label),
                EditedSinceAiDraft = f.EditedSinceAiDraft,
                AiDraft = team ? AiDraftFields(f.AiDraftJson) : null,
                AiConfirmedBy = Name(names, f.AiConfirmedByUserId),
                AiConfirmedUtc = f.AiConfirmedUtc,
                PreparedBy = Name(names, f.PreparedByUserId),
                SubmittedBy = Name(names, f.SubmittedByUserId),
                ApprovedBy = Name(names, f.ApprovedByUserId),
                ApprovedUtc = f.ApprovedUtc,
                ReturnNote = team ? f.ReturnNote : null,
                IssuedBy = Name(names, f.IssuedByUserId),
                Responder = Name(names, f.ResponderUserId),
                ResponseDueDate = f.ResponseDueDate,
                ResponseOverdue = FindingRules.IsResponseOverdue(f, hasResponse, today),
                EscalatedTo = team ? f.EscalatedTo : null,
                EscalatedOn = team ? f.EscalatedOn : null,
                EscalationReference = team ? f.EscalationReference : null,
                NeedsEscalation = team && FindingRules.NeedsEscalation(f) && f.Status != FindingStatus.Withdrawn,
                ClosedBy = Name(names, f.ClosedByUserId),
                ClosureNote = f.ClosureNote,
                WithdrawnReason = team ? f.WithdrawnReason : null,
                Links = team ? LinkViews(f.Id) : new List<FindingLinkView>(),
                Clauses = clauseIds.Select(c => new FindingClauseView { ClauseId = c, Valid = valid.ContainsKey(c), Citation = valid.TryGetValue(c, out var cite) ? cite : "(not valid for this engagement: " + refusedClauses[c] + ")" }).ToList(),
                Notes = notes.Select(n => new FindingNoteView
                {
                    Id = n.Id, Text = n.Text, Status = n.Status, RaisedBy = Name(names, n.RaisedByUserId), RaisedUtc = n.RaisedUtc,
                    Response = n.Response, RespondedBy = Name(names, n.RespondedByUserId), ClearedBy = Name(names, n.ClearedByUserId),
                    CanRespond = a.TeamWriter && draft && n.Status != ReviewNoteStatus.Cleared,
                    CanClear = a.Reviewer && a.Engagement.IsActive && n.Status != ReviewNoteStatus.Cleared && !FindingRules.IsFinal(f.Status) && f.Status != FindingStatus.Withdrawn &&
                               (n.RaisedByUserId == Access.CurrentUserId || a.Manager) && Access.CurrentUserId != f.PreparedByUserId && Access.CurrentUserId != n.RespondedByUserId
                }).ToList(),
                Responses = responses.Select(r => new ResponseView
                {
                    Id = r.Id, Stance = r.Stance, Text = r.Text, Source = r.Source, ReceivedFrom = r.ReceivedFrom, RecordedBy = Name(names, r.RecordedByUserId), RecordedUtc = r.RecordedUtc
                }).ToList(),
                Actions = actions.Select(x => new ActionView
                {
                    Id = x.Id, Sequence = x.Sequence, Description = x.Description, Owner = x.Owner, OwnerRole = x.OwnerRole, TargetDate = x.TargetDate,
                    Status = x.Status, Overdue = FindingRules.IsOverdue(x, today), FromAi = x.FromAi, ImplementedNote = x.ImplementedNote,
                    ImplementedBy = Name(names, x.ImplementedByUserId), VerificationNote = x.VerificationNote, RiskAcceptanceReference = x.RiskAcceptanceReference,
                    ClosedBy = Name(names, x.ClosedByUserId), ClosedUtc = x.ClosedUtc, RowVersion = x.RowVersion,
                    CanUpdate = openForWork && (a.Responder || a.FollowUpWriter) && !FindingRules.IsTerminal(x.Status),
                    CanVerify = openForWork && a.Reviewer && a.NotCancelled && x.Status == RemediationStatus.Implemented && x.ImplementedByUserId != Access.CurrentUserId,
                    CanAcceptRisk = openForWork && a.IsTeam && a.Engagement.IsPartner && a.NotCancelled && !FindingRules.IsTerminal(x.Status)
                }).ToList(),
                SubmissionProblems = team && draft ? Problems(f) : new List<string>(),
                IsClientView = !team,
                CanEdit = a.TeamWriter && draft,
                CanConfirm = a.TeamWriter && draft && f.Origin == FindingOrigin.AiSuggestion && f.AiConfirmedUtc == null,
                CanSubmit = a.TeamWriter && draft,
                CanWithdraw = a.TeamWriter && (draft || f.Status == FindingStatus.InReview),
                CanRaiseNote = a.Reviewer && a.Engagement.IsActive && f.Status == FindingStatus.InReview && Access.CurrentUserId != f.PreparedByUserId && Access.CurrentUserId != f.SubmittedByUserId,
                CanDecide = a.Manager && a.Engagement.IsActive && f.Status == FindingStatus.InReview &&
                            !new[] { f.PreparedByUserId, f.SubmittedByUserId, f.AiConfirmedByUserId }.Contains(Access.CurrentUserId),
                CanEscalate = a.Manager && a.NotCancelled && (f.Serious || f.SuspectedIrregularity) && (f.Status == FindingStatus.InReview || f.Status == FindingStatus.Approved),
                CanIssue = a.Manager && a.NotCancelled && f.Status == FindingStatus.Approved,
                CanRespond = openForWork && (a.Responder || a.FollowUpWriter),
                RespondsAsTeam = team,
                CanAddAction = openForWork && (a.Responder || a.FollowUpWriter),
                CanClose = a.Manager && a.NotCancelled && f.Status == FindingStatus.Responded,
                ClosureProblem = f.Status == FindingStatus.Responded ? FindingRules.ClosureProblem(f, hasResponse, actions, closerIsPartner, "(note)") : null,
                RowVersion = f.RowVersion
            };
            if (team && draft && a.TeamWriter)
            {
                detail.LinkOptions = LinkOptions(e);
                detail.Units = ScopeUnits(e.Id);
                detail.PriorFindings = PriorFindingOptions(e);
            }
            if (detail.CanIssue) detail.ClientContributors = ClientContributors(f.OrganisationId);
            return detail;
        }

        private static IReadOnlyList<KeyValuePair<string, string>> AiDraftFields(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var list = new List<KeyValuePair<string, string>>();
            using (var doc = JsonDocument.Parse(json))
            {
                foreach (var key in new[] { "title", "condition", "rating", "recommendation" })
                {
                    if (doc.RootElement.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
                        list.Add(new KeyValuePair<string, string>(char.ToUpperInvariant(key[0]) + key.Substring(1), v.GetString()));
                }
            }
            return list;
        }

        private List<FindingLinkView> LinkViews(Guid findingId)
        {
            var links = Db.FindingLinks.AsNoTracking().Where(l => l.FindingId == findingId).ToList();
            var texts = LinkTexts(links);
            return links.OrderBy(l => l.Kind).ThenBy(l => l.LinkedUtc).Select(l => new FindingLinkView
            {
                Kind = l.Kind,
                TargetId = l.TargetId,
                Text = texts.TryGetValue(l.TargetId, out var t) ? t : "(missing)",
                Url = l.Kind == FindingLinkKind.EvidenceFile ? "/Evidence/Download?id=" + l.TargetId
                    : l.Kind == FindingLinkKind.Workpaper ? "/Engagements/Workpaper?id=" + l.TargetId
                    : null
            }).ToList();
        }

        /// <summary>Display text per linked target id. Callers have already checked access to the findings.</summary>
        private Dictionary<Guid, string> LinkTexts(IReadOnlyCollection<FindingLink> links)
        {
            var result = new Dictionary<Guid, string>();
            var files = links.Where(l => l.Kind == FindingLinkKind.EvidenceFile).Select(l => l.TargetId).ToList();
            var wps = links.Where(l => l.Kind == FindingLinkKind.Workpaper).Select(l => l.TargetId).ToList();
            var wpx = links.Where(l => l.Kind == FindingLinkKind.WorkpaperException).Select(l => l.TargetId).ToList();
            var anx = links.Where(l => l.Kind == FindingLinkKind.AnalyticsException).Select(l => l.TargetId).ToList();
            var ctl = links.Where(l => l.Kind == FindingLinkKind.Control).Select(l => l.TargetId).ToList();
            foreach (var x in Db.EvidenceFiles.AsNoTracking().Where(x => files.Contains(x.Id)).Select(x => new { x.Id, x.OriginalFileName, x.Version, x.Sha256 }).ToList())
                result[x.Id] = x.OriginalFileName + " v" + x.Version + " (SHA-256 " + x.Sha256.Substring(0, 12) + "…)";
            foreach (var x in Db.Workpapers.AsNoTracking().Where(x => wps.Contains(x.Id)).Select(x => new { x.Id, x.Number, x.Title }).ToList())
                result[x.Id] = "WP-" + x.Number + " " + x.Title;
            foreach (var x in (from ex in Db.WorkpaperExceptions.AsNoTracking() join w in Db.Workpapers.AsNoTracking() on ex.WorkpaperId equals w.Id
                               where wpx.Contains(ex.Id) select new { ex.Id, w.Number, ex.Description, ex.Severity }).ToList())
                result[x.Id] = "WP-" + x.Number + " exception (" + x.Severity + "): " + Short(x.Description);
            foreach (var x in (from ex in Db.AnalyticsExceptions.AsNoTracking() join r in Db.AnalyticsRuns.AsNoTracking() on ex.RunId equals r.Id
                               where anx.Contains(ex.Id) select new { ex.Id, r.Number, ex.Sequence, ex.RuleCode, ex.Title }).ToList())
                result[x.Id] = "RUN-" + x.Number + " #" + x.Sequence + " " + x.RuleCode + ": " + Short(x.Title);
            foreach (var x in Db.Controls.AsNoTracking().Where(x => ctl.Contains(x.Id)).Select(x => new { x.Id, x.Code, x.Title }).ToList())
                result[x.Id] = "Control " + x.Code + " " + x.Title;
            return result;
        }

        private static string Short(string s) => s == null ? "" : s.Length <= 90 ? s : s.Substring(0, 90) + "…";

        private Dictionary<FindingLinkKind, IReadOnlyList<FindingOption>> LinkOptions(Engagement e)
        {
            var id = e.Id;
            var files = Db.EvidenceFiles.AsNoTracking().Where(x => x.EngagementId == id).OrderBy(x => x.OriginalFileName).ThenBy(x => x.Version).ToList()
                .Where(EvidenceRules.IsDownloadable).Select(x => new FindingOption { Value = x.Id.ToString(), Text = x.OriginalFileName + " v" + x.Version }).ToList();
            var wps = Db.Workpapers.AsNoTracking().Where(x => x.EngagementId == id).OrderBy(x => x.Number).Select(x => new { x.Id, x.Number, x.Title }).ToList()
                .Select(x => new FindingOption { Value = x.Id.ToString(), Text = "WP-" + x.Number + " " + x.Title }).ToList();
            var wpx = (from ex in Db.WorkpaperExceptions.AsNoTracking() join w in Db.Workpapers.AsNoTracking() on ex.WorkpaperId equals w.Id
                       where w.EngagementId == id orderby w.Number, ex.CreatedUtc select new { ex.Id, w.Number, ex.Description, ex.Severity }).ToList()
                .Select(x => new FindingOption { Value = x.Id.ToString(), Text = "WP-" + x.Number + " (" + x.Severity + "): " + Short(x.Description) }).ToList();
            var anx = (from ex in Db.AnalyticsExceptions.AsNoTracking() join r in Db.AnalyticsRuns.AsNoTracking() on ex.RunId equals r.Id
                       where ex.EngagementId == id orderby r.Number, ex.Sequence select new { ex.Id, r.Number, ex.Sequence, ex.RuleCode, ex.Title }).ToList()
                .Select(x => new FindingOption { Value = x.Id.ToString(), Text = "RUN-" + x.Number + " #" + x.Sequence + " " + x.RuleCode + ": " + Short(x.Title) }).ToList();
            var entityId = e.RegulatedEntityId;
            var orgId = e.OrganisationId;
            var ctl = Db.Controls.AsNoTracking().Where(c => c.OrganisationId == orgId && c.RegulatedEntityId == entityId && c.Status == ControlStatus.Approved)
                .OrderBy(c => c.Code).Select(c => new { c.Id, c.Code, c.Title }).ToList()
                .Select(c => new FindingOption { Value = c.Id.ToString(), Text = c.Code + " " + c.Title }).ToList();
            return new Dictionary<FindingLinkKind, IReadOnlyList<FindingOption>>
            {
                [FindingLinkKind.EvidenceFile] = files,
                [FindingLinkKind.Workpaper] = wps,
                [FindingLinkKind.WorkpaperException] = wpx,
                [FindingLinkKind.AnalyticsException] = anx,
                [FindingLinkKind.Control] = ctl
            };
        }

        /// <summary>Findings of earlier engagements for the same regulated entity (repeat-of choices).</summary>
        private List<FindingOption> PriorFindingOptions(Engagement e)
        {
            var entityId = e.RegulatedEntityId;
            var orgId = e.OrganisationId;
            var id = e.Id;
            return (from p in Db.Findings.AsNoTracking()
                    join pe in Db.Engagements.AsNoTracking() on p.EngagementId equals pe.Id
                    where pe.OrganisationId == orgId && pe.RegulatedEntityId == entityId && pe.Id != id && p.Status != FindingStatus.Withdrawn
                    orderby pe.PeriodEnd descending, p.Number
                    select new { p.Id, pe.Reference, p.Number, p.Title }).Take(200).ToList()
                .Select(p => new FindingOption { Value = p.Id.ToString(), Text = p.Reference + " " + Ref(p.Number) + " " + Short(p.Title) }).ToList();
        }

        private List<FindingOption> ClientContributors(Guid organisationId)
        {
            var client = OrganisationRole.ClientContributor;
            return (from m in Db.OrganisationMembers.AsNoTracking()
                    join u in Db.Users.AsNoTracking() on m.UserId equals u.Id
                    where m.OrganisationId == organisationId && m.IsActive && (m.Roles & client) == client
                    orderby u.DisplayName
                    select new { u.Id, u.DisplayName, u.Email }).ToList()
                .Select(u => new FindingOption { Value = u.Id, Text = u.DisplayName + " (" + u.Email + ")" }).ToList();
        }

        // ================================================================ management response

        /// <summary>
        /// Management's response: entered by the assigned client contributor, or recorded by a team member on management's
        /// behalf (who gave it, how, when) and labelled so. A later response is added, never overwritten.
        /// </summary>
        public Guid RecordResponse(Guid findingId, ResponseInput input, byte[] rowVersion)
        {
            var a = Require(findingId, "RecordResponse", x => x.Responder || x.FollowUpWriter, "the assigned client contributor or a team member");
            var f = a.Finding;
            var text = Validation.Clean(input?.Text);
            var from = Validation.Clean(input?.ReceivedFrom);
            var asTeam = !a.IsClient;
            new Validation()
                .Check(f.Status == FindingStatus.Issued || f.Status == FindingStatus.Responded, "A response is recorded once the finding is issued and before it is closed.")
                .Defined(input?.Stance ?? (ResponseStance)0, "Response")
                .Required(text, "Response text", FindingResponse.TextMaxLength)
                .Check(!asTeam || from != null, "Record who in management gave the response, how and when.")
                .Optional(from, "Received from", FindingResponse.ShortMaxLength)
                .ThrowIfInvalid();
            var r = new FindingResponse
            {
                Id = Guid.NewGuid(), FindingId = f.Id, Stance = input.Stance, Text = text,
                Source = asTeam ? ResponseSource.RecordedByTeam : ResponseSource.Management,
                ReceivedFrom = asTeam ? from : null,
                RecordedUtc = DateTime.UtcNow, RecordedByUserId = Access.CurrentUserId
            };
            SetRowVersion(Db, f, rowVersion);
            f.Status = FindingStatus.Responded;
            return InTransaction(() =>
            {
                Db.FindingResponses.Add(r);
                Db.SaveChanges();
                Audit(AuditActions.FindingResponseRecorded, f.OrganisationId, "Finding", f.Id, "Response=" + r.Id + "; Stance=" + r.Stance + "; Source=" + r.Source);
                return r.Id;
            }, Conflict);
        }

        // ================================================================ remediation actions

        public Guid AddAction(Guid findingId, ActionInput input)
        {
            var a = Require(findingId, "AddRemediationAction", x => x.Responder || x.FollowUpWriter, "the assigned client contributor or a team member");
            var f = a.Finding;
            if (f.Status != FindingStatus.Issued && f.Status != FindingStatus.Responded) throw new ValidationFailedException("Remediation actions are added to an issued finding.");
            var x0 = new RemediationAction { Id = Guid.NewGuid(), FindingId = f.Id, Status = RemediationStatus.Open, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId };
            ApplyAction(x0, input, newAction: true);
            return InTransaction(() =>
            {
                x0.Sequence = (Db.RemediationActions.Where(r => r.FindingId == f.Id).Select(r => (int?)r.Sequence).Max() ?? 0) + 1;
                Db.RemediationActions.Add(x0);
                Db.SaveChanges();
                Audit(AuditActions.RemediationActionChanged, f.OrganisationId, "Finding", f.Id, "Action=" + x0.Id + "; Status=" + x0.Status);
                return x0.Id;
            }, "Another action was added at the same time. Try again.");
        }

        private void ApplyAction(RemediationAction x, ActionInput input, bool newAction)
        {
            var description = Validation.Clean(input?.Description);
            var owner = Validation.Clean(input?.Owner);
            var role = Validation.Clean(input?.OwnerRole);
            var status = input?.Status ?? RemediationStatus.Open;
            new Validation()
                .Required(description, "Action", RemediationAction.TextMaxLength)
                .Optional(owner, "Owner", RemediationAction.ShortMaxLength)
                .Optional(role, "Owner role", RemediationAction.ShortMaxLength)
                .Check(status == RemediationStatus.Open || status == RemediationStatus.InProgress || (!newAction && status == RemediationStatus.Implemented),
                    "Set the status to Open, In progress or Implemented. Closing is done by verification or risk acceptance.")
                .ThrowIfInvalid();
            x.Description = description;
            x.Owner = owner;
            x.OwnerRole = role;
            x.TargetDate = input.TargetDate?.Date;
            x.Status = status;
        }

        /// <summary>Management or the team updates an action; marking it Implemented records who and a note. Closing is a separate verification.</summary>
        public void UpdateAction(Guid actionId, ActionInput input, string implementedNote, byte[] rowVersion)
        {
            var x = Db.RemediationActions.SingleOrDefault(r => r.Id == actionId);
            if (x == null) throw Access.Deny(null, "RemediationAction", actionId, "UpdateRemediationAction: not found");
            var a = Require(x.FindingId, "UpdateRemediationAction", y => y.Responder || y.FollowUpWriter, "the assigned client contributor or a team member");
            var f = a.Finding;
            if (f.Status != FindingStatus.Issued && f.Status != FindingStatus.Responded) throw new ValidationFailedException("The finding is not open for remediation.");
            if (FindingRules.IsTerminal(x.Status)) throw new ValidationFailedException("This action is closed.");
            var note = Validation.Clean(implementedNote);
            SetRowVersion(Db, x, rowVersion);
            var wasImplemented = x.Status == RemediationStatus.Implemented;
            ApplyAction(x, input, newAction: false);
            if (x.Status == RemediationStatus.Implemented && !wasImplemented)
            {
                new Validation().Required(note, "What was implemented", RemediationAction.TextMaxLength).ThrowIfInvalid();
                x.ImplementedNote = note;
                x.ImplementedUtc = DateTime.UtcNow;
                x.ImplementedByUserId = Access.CurrentUserId;
            }
            else if (x.Status != RemediationStatus.Implemented)
            {
                x.ImplementedNote = null; x.ImplementedUtc = null; x.ImplementedByUserId = null;
            }
            x.UpdatedUtc = DateTime.UtcNow;
            x.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.RemediationActionChanged, f.OrganisationId, "Finding", f.Id, "Action=" + x.Id + "; Status=" + x.Status);
            }, "This action was changed by someone else. Reload and try again.");
        }

        /// <summary>Closes an implemented action after verification by a reviewer, lead or partner who did not mark it implemented.</summary>
        public void VerifyAction(Guid actionId, string verificationNote, Guid? evidenceFileId, byte[] rowVersion)
        {
            var x = Db.RemediationActions.SingleOrDefault(r => r.Id == actionId);
            if (x == null) throw Access.Deny(null, "RemediationAction", actionId, "VerifyRemediationAction: not found");
            var a = Require(x.FindingId, "VerifyRemediationAction", y => y.Reviewer && y.NotCancelled, "the engagement reviewer, lead or a partner");
            var f = a.Finding;
            RequireDifferentPerson(f.OrganisationId, "RemediationAction", actionId, "VerifyRemediationAction", x.ImplementedByUserId);
            var note = Validation.Clean(verificationNote);
            new Validation()
                .Check(f.Status == FindingStatus.Issued || f.Status == FindingStatus.Responded, "The finding is not open for remediation.")
                .Check(x.Status == RemediationStatus.Implemented, "Only an action marked implemented can be verified and closed.")
                .Required(note, "Verification note", RemediationAction.TextMaxLength)
                .ThrowIfInvalid();
            if (evidenceFileId.HasValue)
            {
                var fileId = evidenceFileId.Value;
                var file = Db.EvidenceFiles.AsNoTracking().SingleOrDefault(e => e.Id == fileId && e.EngagementId == f.EngagementId);
                if (file == null) throw Access.Deny(f.OrganisationId, "EvidenceFile", fileId, "VerifyRemediationAction: not in engagement");
                if (!EvidenceRules.IsDownloadable(file)) throw new ValidationFailedException("The verification evidence file is quarantined or failed its scan.");
            }
            SetRowVersion(Db, x, rowVersion);
            x.Status = RemediationStatus.Closed;
            x.VerificationNote = note;
            x.VerificationEvidenceFileId = evidenceFileId;
            x.ClosedUtc = DateTime.UtcNow;
            x.ClosedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.RemediationActionClosed, f.OrganisationId, "Finding", f.Id, "Action=" + x.Id + "; Status=Closed" + (evidenceFileId.HasValue ? "; Evidence=" + evidenceFileId : ""));
            }, "This action was changed by someone else. Reload and try again.");
        }

        /// <summary>A partner accepts the residual risk of an open action, with a reference (Board / ACB / delegated authority).</summary>
        public void AcceptRisk(Guid actionId, string reference, string note, byte[] rowVersion)
        {
            var x = Db.RemediationActions.SingleOrDefault(r => r.Id == actionId);
            if (x == null) throw Access.Deny(null, "RemediationAction", actionId, "AcceptRisk: not found");
            var a = Require(x.FindingId, "AcceptRisk", y => y.IsTeam && y.Engagement.IsPartner && y.NotCancelled, "a partner");
            var f = a.Finding;
            var r = Validation.Clean(reference);
            var n = Validation.Clean(note);
            new Validation()
                .Check(f.Status == FindingStatus.Issued || f.Status == FindingStatus.Responded, "The finding is not open for remediation.")
                .Check(!FindingRules.IsTerminal(x.Status), "This action is already closed.")
                .Required(r, "Risk acceptance reference", RemediationAction.ShortMaxLength)
                .Optional(n, "Note", RemediationAction.TextMaxLength)
                .ThrowIfInvalid();
            SetRowVersion(Db, x, rowVersion);
            x.Status = RemediationStatus.RiskAccepted;
            x.RiskAcceptanceReference = r;
            x.VerificationNote = n;
            x.ClosedUtc = DateTime.UtcNow;
            x.ClosedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.RemediationActionClosed, f.OrganisationId, "Finding", f.Id, "Action=" + x.Id + "; Status=RiskAccepted");
            }, "This action was changed by someone else. Reload and try again.");
        }

        public void CloseFinding(Guid findingId, string note, byte[] rowVersion)
        {
            var a = Require(findingId, "CloseFinding", x => x.Manager && x.NotCancelled, "the engagement lead or a partner");
            var f = a.Finding;
            var t = Validation.Clean(note);
            new Validation().Optional(t, "Closure note", Finding.TextMaxLength).ThrowIfInvalid();
            var hasResponse = Db.FindingResponses.Any(r => r.FindingId == f.Id);
            var actions = Db.RemediationActions.AsNoTracking().Where(r => r.FindingId == f.Id).ToList();
            var problem = FindingRules.ClosureProblem(f, hasResponse, actions, a.Engagement.IsPartner, t);
            if (problem != null) throw new ValidationFailedException(problem);
            SetRowVersion(Db, f, rowVersion);
            f.Status = FindingStatus.Closed;
            f.ClosedUtc = DateTime.UtcNow;
            f.ClosedByUserId = Access.CurrentUserId;
            f.ClosureNote = t;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.FindingClosed, f.OrganisationId, "Finding", f.Id, "Actions=" + actions.Count);
            }, Conflict);
        }

        // ================================================================ client and tracker views

        /// <summary>Findings issued to the current user as a client contributor (active membership, engagement not cancelled).</summary>
        public IReadOnlyList<MyFindingView> ListMine()
        {
            var userId = Access.CurrentUserId;
            if (userId == null) return new List<MyFindingView>();
            var client = OrganisationRole.ClientContributor;
            var issued = FindingStatus.Issued;
            var responded = FindingStatus.Responded;
            var closed = FindingStatus.Closed;
            var cancelled = EngagementStatus.Cancelled;
            var rows = (from f in Db.Findings.AsNoTracking()
                        join e in Db.Engagements.AsNoTracking() on f.EngagementId equals e.Id
                        join m in Db.OrganisationMembers.AsNoTracking() on e.OrganisationId equals m.OrganisationId
                        join o in Db.Organisations.AsNoTracking() on e.OrganisationId equals o.Id
                        where f.ResponderUserId == userId && m.UserId == userId && m.IsActive && o.IsActive && (m.Roles & client) == client &&
                              e.Status != cancelled && (f.Status == issued || f.Status == responded || f.Status == closed)
                        orderby f.ResponseDueDate, e.Reference, f.Number
                        select new { f, e.Reference }).ToList();
            var ids = rows.Select(r => r.f.Id).ToList();
            var withResponse = new HashSet<Guid>(Db.FindingResponses.AsNoTracking().Where(r => ids.Contains(r.FindingId)).Select(r => r.FindingId).Distinct().ToList());
            var actions = Db.RemediationActions.AsNoTracking().Where(x => ids.Contains(x.FindingId)).ToList().ToLookup(x => x.FindingId);
            var today = Today;
            return rows.Select(r => new MyFindingView
            {
                Id = r.f.Id, EngagementReference = r.Reference, Number = r.f.Number, Title = r.f.Title, Rating = r.f.Rating, Status = r.f.Status,
                ResponseDueDate = r.f.ResponseDueDate, HasResponse = withResponse.Contains(r.f.Id),
                ResponseOverdue = FindingRules.IsResponseOverdue(r.f, withResponse.Contains(r.f.Id), today),
                OpenActions = actions[r.f.Id].Count(x => !FindingRules.IsTerminal(x.Status)),
                OverdueActions = actions[r.f.Id].Count(x => FindingRules.IsOverdue(x, today))
            }).ToList();
        }

        /// <summary>Organisations whose remediation tracker the user may open (non-client members).</summary>
        public IReadOnlyList<FindingOption> ListTrackerOrganisations()
        {
            var userId = Access.CurrentUserId;
            var client = OrganisationRole.ClientContributor;
            return (from m in Db.OrganisationMembers.AsNoTracking()
                    join o in Db.Organisations.AsNoTracking() on m.OrganisationId equals o.Id
                    where m.UserId == userId && m.IsActive && o.IsActive && (m.Roles & ~client) != 0
                    orderby o.Name
                    select new { o.Id, o.Name }).ToList()
                .Select(o => new FindingOption { Value = o.Id.ToString(), Text = o.Name }).ToList();
        }

        /// <summary>
        /// Outstanding follow-up across the engagements the user can view in one organisation (partners: all; others: their
        /// teams): issued findings awaiting a response, and remediation actions not closed. Overdue is derived.
        /// </summary>
        public TrackerView GetTracker(Guid organisationId)
        {
            var member = Access.RequireRole(organisationId, OrganisationRole.None, "Organisation", organisationId, "ViewRemediationTracker");
            var userId = Access.CurrentUserId;
            var partner = member.Roles.HasAny(OrganisationRole.EngagementPartner);
            var engagements = Db.Engagements.AsNoTracking().Where(e => e.OrganisationId == organisationId && e.Status != EngagementStatus.Cancelled);
            if (!partner) engagements = engagements.Where(e => Db.EngagementTeamMembers.Any(t => t.EngagementId == e.Id && t.UserId == userId));
            var visible = engagements.Select(e => new { e.Id, e.Reference }).ToList().ToDictionary(e => e.Id, e => e.Reference);
            var ids = visible.Keys.ToList();
            var issued = FindingStatus.Issued;
            var responded = FindingStatus.Responded;
            var findings = Db.Findings.AsNoTracking().Where(f => ids.Contains(f.EngagementId) && (f.Status == issued || f.Status == responded)).ToList();
            var fids = findings.Select(f => f.Id).ToList();
            var withResponse = new HashSet<Guid>(Db.FindingResponses.AsNoTracking().Where(r => fids.Contains(r.FindingId)).Select(r => r.FindingId).Distinct().ToList());
            var actions = Db.RemediationActions.AsNoTracking().Where(x => fids.Contains(x.FindingId)).ToList().ToLookup(x => x.FindingId);
            var names = Names(findings.Select(f => f.ResponderUserId));
            var today = Today;
            var rows = new List<TrackerRow>();
            foreach (var f in findings)
            {
                if (!withResponse.Contains(f.Id))
                {
                    rows.Add(new TrackerRow
                    {
                        FindingId = f.Id, EngagementReference = visible[f.EngagementId], Number = f.Number, Title = f.Title, Rating = f.Rating,
                        Item = "Management response", Owner = Name(names, f.ResponderUserId), DueDate = f.ResponseDueDate, Status = "Awaiting response",
                        Overdue = FindingRules.IsResponseOverdue(f, false, today)
                    });
                }
                foreach (var x in actions[f.Id].Where(x => !FindingRules.IsTerminal(x.Status)).OrderBy(x => x.Sequence))
                {
                    rows.Add(new TrackerRow
                    {
                        FindingId = f.Id, EngagementReference = visible[f.EngagementId], Number = f.Number, Title = f.Title, Rating = f.Rating,
                        Item = "Action " + x.Sequence + ": " + Short(x.Description), Owner = x.Owner, DueDate = x.TargetDate,
                        Status = x.Status == RemediationStatus.Implemented ? "Implemented – awaiting verification" : x.Status == RemediationStatus.InProgress ? "In progress" : "Open",
                        Overdue = FindingRules.IsOverdue(x, today)
                    });
                }
            }
            return new TrackerView
            {
                OrganisationId = organisationId,
                OrganisationName = Db.Organisations.AsNoTracking().Where(o => o.Id == organisationId).Select(o => o.Name).Single(),
                Rows = rows.OrderByDescending(r => r.Overdue).ThenBy(r => r.DueDate ?? DateTime.MaxValue).ThenBy(r => r.EngagementReference).ThenBy(r => r.Number).ToList()
            };
        }
    }
}
