using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Findings;
using Regtech.Code;
using Regtech.Domain.Findings;
using Regtech.Domain.Risk;

namespace Regtech.Findings
{
    public partial class FindingPage : ReguAuditPage
    {
        private Guid _id;
        private FindingDetail _detail;

        protected bool CanEdit => _detail != null && _detail.CanEdit;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var d = _detail = App.Findings.GetFinding(_id); // team, or the assigned client contributor once issued; 404 otherwise
            var team = !d.IsClientView;
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = team ? "/Findings/?engagement=" + d.EngagementId : "/Findings/Mine";
            BackLink.Text = team ? "← Findings" : "← My audit findings";
            Heading.Text = "OBS-" + d.Number + " · " + d.Content.Title;
            StatusLabel.Text = Display.Name(d.Status);
            ProvenanceBadge.Text = Server.HtmlEncode(d.LabelText);
            ProvenanceBadge.CssClass = d.Label == ProvenanceLabel.AiSuggestion ? "badge text-bg-warning" : d.Label == ProvenanceLabel.Final ? "badge text-bg-success" : "badge text-bg-light border";
            ContextText.Text = d.EngagementReference
                + (d.Unit == null ? "" : " · " + d.Unit)
                + (d.RepeatOf == null ? "" : " · repeat of " + d.RepeatOf)
                + (d.PreparedBy == null ? "" : " · prepared by " + d.PreparedBy)
                + (d.SubmittedBy == null ? "" : " · submitted by " + d.SubmittedBy)
                + (d.ApprovedBy == null ? "" : " · approved by " + d.ApprovedBy + " " + Display.DateTimeUtc(d.ApprovedUtc))
                + (d.IssuedBy == null ? "" : " · issued by " + d.IssuedBy);
            ReturnNotePanel.Visible = d.Status == FindingStatus.Draft && d.ReturnNote != null;
            ReturnNoteText.Text = d.ReturnNote;
            WithdrawnPanel.Visible = d.Status == FindingStatus.Withdrawn;
            WithdrawnText.Text = d.WithdrawnReason;

            AiPanel.Visible = team && d.Origin == FindingOrigin.AiSuggestion;
            AiHeading.Text = d.AiConfirmedBy == null
                ? "AI suggestion – not confirmed. Proposed by an AI agent and approved as a draft; an auditor must check the condition against the linked evidence before it can be submitted. The approver must be someone else."
                : "Originated as an AI suggestion; confirmed against the evidence by " + d.AiConfirmedBy + " " + Display.DateTimeUtc(d.AiConfirmedUtc) + (d.EditedSinceAiDraft ? ". Edited since confirmation." : ".") + " The AI draft as proposed:";
            ConfirmButton.Visible = d.CanConfirm;

            ContentPanel.Enabled = SaveButton.Visible = d.CanEdit;

            TracePanel.Visible = team;
            ClausePanel.Visible = d.CanEdit;
            LinkPanel.Visible = d.CanEdit && d.LinkOptions != null && d.LinkOptions.Values.Any(v => v.Count > 0);
            SubmitButton.Visible = d.CanSubmit;
            WithdrawPanel.Visible = d.CanWithdraw;

            ReviewCard.Visible = team && d.Status != FindingStatus.Withdrawn;
            NotePanel.Visible = d.CanRaiseNote || d.CanDecide;
            RaiseNoteButton.Visible = d.CanRaiseNote;
            ReturnButton.Visible = ApproveButton.Visible = d.CanDecide;
            ReviewText.Text = d.Status == FindingStatus.InReview && !d.CanDecide
                ? "Waiting for approval by the engagement lead or a partner who did not prepare, submit or confirm this finding."
                : FindingRules.IsFinal(d.Status) ? "Approved. The content no longer changes." : "The approver must not be the preparer, the submitter or the person who confirmed an AI suggestion. Every note must be cleared first.";

            EscalationCard.Visible = team && (d.Content.Serious || d.Content.SuspectedIrregularity);
            EscalationPanel.Visible = d.CanEscalate;
            EscalationText.Text = d.EscalatedOn.HasValue
                ? "Escalated to " + d.EscalatedTo + " on " + Display.Date(d.EscalatedOn) + (d.EscalationReference == null ? "" : " (" + d.EscalationReference + ")") + "."
                : d.NeedsEscalation ? "Not recorded. Record the escalation before the finding is issued." : "Not recorded.";

            IssueCard.Visible = d.CanIssue;

            var issued = d.Status == FindingStatus.Issued || d.Status == FindingStatus.Responded || d.Status == FindingStatus.Closed;
            ResponsesCard.Visible = issued;
            DueText.Text = d.ResponseDueDate == null ? null
                : "Responder: " + d.Responder + " · due " + Display.Date(d.ResponseDueDate) + (d.ResponseOverdue ? " · OVERDUE" : "");
            NoResponseText.Text = d.Responses.Count == 0 ? "No response recorded yet." : null;
            RespondPanel.Visible = d.CanRespond;
            ReceivedFromPanel.Visible = d.RespondsAsTeam;

            ActionsCard.Visible = issued;
            NoActionsText.Text = d.Actions.Count == 0 ? "No actions recorded." : null;
            AddActionPanel.Visible = d.CanAddAction;

            CloseCard.Visible = team && (d.CanClose || d.Status == FindingStatus.Closed);
            ClosePanel.Visible = d.CanClose;
            CloseText.Text = d.Status == FindingStatus.Closed
                ? "Closed by " + d.ClosedBy + (d.ClosureNote == null ? "." : ": " + d.ClosureNote)
                : d.ClosureProblem ?? "Ready to close: a response is recorded and every action is verified or risk-accepted.";
            if (!team && d.Status == FindingStatus.Closed) { CloseCard.Visible = true; ClosePanel.Visible = false; }

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(d.RowVersion);
                var c = d.Content;
                TitleBox.Text = c.Title;
                BindEnum<FindingRating>(RatingList);
                RatingList.SelectedValue = ((int)c.Rating).ToString();
                UnitList.Items.Add(new ListItem("Engagement-wide (no single unit)", ""));
                foreach (var u in d.Units ?? new List<FindingOption>()) UnitList.Items.Add(new ListItem(u.Text, u.Value));
                if (c.BusinessUnitId.HasValue && UnitList.Items.FindByValue(c.BusinessUnitId.Value.ToString()) == null)
                    UnitList.Items.Add(new ListItem(d.Unit ?? "(unit)", c.BusinessUnitId.Value.ToString()));
                UnitList.SelectedValue = c.BusinessUnitId?.ToString() ?? "";
                RepeatList.Items.Add(new ListItem("Not a repeat", ""));
                foreach (var p in d.PriorFindings ?? new List<FindingOption>()) RepeatList.Items.Add(new ListItem(p.Text, p.Value));
                if (c.RepeatOfFindingId.HasValue && RepeatList.Items.FindByValue(c.RepeatOfFindingId.Value.ToString()) == null)
                    RepeatList.Items.Add(new ListItem(d.RepeatOf ?? "(earlier finding)", c.RepeatOfFindingId.Value.ToString()));
                RepeatList.SelectedValue = c.RepeatOfFindingId?.ToString() ?? "";
                AreaBox.Text = c.Area;
                ConditionBox.Text = c.Condition;
                CriteriaBox.Text = c.CriteriaNote;
                CauseBox.Text = c.Cause;
                BasisBox.Text = c.CauseBasis;
                EffectBox.Text = c.Effect;
                RecommendationBox.Text = c.Recommendation;
                SeriousBox.Checked = c.Serious;
                IrregularityBox.Checked = c.SuspectedIrregularity;

                AiDraftRepeater.DataSource = d.AiDraft ?? new List<KeyValuePair<string, string>>();
                AiDraftRepeater.DataBind();
                ClausesRepeater.DataSource = d.Clauses;
                ClausesRepeater.DataBind();
                LinksRepeater.DataSource = d.Links;
                LinksRepeater.DataBind();
                if (d.LinkOptions != null)
                    foreach (var kind in d.LinkOptions)
                        foreach (var o in kind.Value)
                            LinkList.Items.Add(new ListItem(Display.Name(kind.Key) + ": " + o.Text, (int)kind.Key + "|" + o.Value));
                ProblemsList.DataSource = d.SubmissionProblems;
                ProblemsList.DataBind();
                NotesRepeater.DataSource = d.Notes;
                NotesRepeater.DataBind();
                EscalatedOnBox.Text = FormFields.DateText(DateTime.UtcNow.Date);
                ResponderList.Items.Add(new ListItem("Choose a client contributor", ""));
                foreach (var r in d.ClientContributors ?? new List<FindingOption>()) ResponderList.Items.Add(new ListItem(r.Text, r.Value));
                DueBox.Text = FormFields.DateText(DateTime.UtcNow.Date.AddDays(30));
                BindEnum<ResponseStance>(StanceList);
                ResponsesRepeater.DataSource = d.Responses;
                ResponsesRepeater.DataBind();
                ActionsRepeater.DataSource = d.Actions;
                ActionsRepeater.DataBind();
            }
        }

        private byte[] RowVersion => RowVersionFromString(RowVersionField.Value);

        private void Back(string msg = "saved") => RedirectWithStatus("/Findings/Finding?id=" + _id, msg);

        private static bool TryDate(string text, out DateTime? date)
        {
            date = FormFields.OptionalDate(text);
            return string.IsNullOrWhiteSpace(text) || date != null;
        }

        // ---------------------------------------------------------------- content and traceability

        protected void Save_Click(object sender, EventArgs e)
        {
            var input = new FindingInput
            {
                Title = TitleBox.Text, Rating = SelectedEnum<FindingRating>(RatingList), BusinessUnitId = ParseOptionalGuid(UnitList.SelectedValue), Area = AreaBox.Text,
                RepeatOfFindingId = ParseOptionalGuid(RepeatList.SelectedValue), Condition = ConditionBox.Text, CriteriaNote = CriteriaBox.Text, Cause = CauseBox.Text,
                CauseBasis = BasisBox.Text, Effect = EffectBox.Text, Recommendation = RecommendationBox.Text, Serious = SeriousBox.Checked, SuspectedIrregularity = IrregularityBox.Checked
            };
            if (Execute(() => App.Findings.UpdateFinding(_id, input, RowVersion))) Back();
        }

        protected void Confirm_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Findings.ConfirmAiSuggestion(_id, RowVersion))) Back();
        }

        protected void AddClause_Click(object sender, EventArgs e)
        {
            if (!Guid.TryParse((ClauseBox.Text ?? "").Trim(), out var clause)) { AddError("Enter a library clause id."); return; }
            if (Execute(() => App.Findings.AddClause(_id, clause))) Back();
        }

        protected void Clauses_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Remove" || !Guid.TryParse(Convert.ToString(e.CommandArgument), out var clause)) return;
            if (Execute(() => App.Findings.RemoveClause(_id, clause))) Back();
        }

        private static bool ParseLink(string value, out FindingLinkKind kind, out Guid target)
        {
            kind = 0; target = Guid.Empty;
            var parts = (value ?? "").Split('|');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var k) || !Guid.TryParse(parts[1], out target)) return false;
            kind = (FindingLinkKind)k;
            return true;
        }

        protected void AddLink_Click(object sender, EventArgs e)
        {
            if (!ParseLink(LinkList.SelectedValue, out var kind, out var target)) { AddError("Choose what to link."); return; }
            if (Execute(() => App.Findings.AddLink(_id, kind, target))) Back();
        }

        protected void Links_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Remove" || !ParseLink(Convert.ToString(e.CommandArgument), out var kind, out var target)) return;
            if (Execute(() => App.Findings.RemoveLink(_id, kind, target))) Back();
        }

        protected void Submit_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Findings.SubmitFinding(_id, RowVersion))) Back();
        }

        protected void Withdraw_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Findings.WithdrawFinding(_id, WithdrawBox.Text, RowVersion))) Back();
        }

        // ---------------------------------------------------------------- review, escalation, issue

        protected void RaiseNote_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Findings.RaiseReviewNote(_id, ReviewNoteBox.Text))) Back();
        }

        protected void Return_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Findings.ReturnFinding(_id, ReviewNoteBox.Text, RowVersion))) Back();
        }

        protected void Notes_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var note)) return;
            if (e.CommandName == "Respond")
            {
                var response = ((TextBox)e.Item.FindControl("ResponseBox")).Text;
                if (Execute(() => App.Findings.RespondReviewNote(_id, note, response))) Back();
            }
            else if (e.CommandName == "Clear")
            {
                if (Execute(() => App.Findings.ClearReviewNote(_id, note))) Back();
            }
        }

        protected void Approve_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Findings.ApproveFinding(_id, RowVersion))) Back();
        }

        protected void Escalate_Click(object sender, EventArgs e)
        {
            if (!TryDate(EscalatedOnBox.Text, out var on)) { AddError("The escalation date is not valid."); return; }
            var input = new EscalationInput { EscalatedTo = EscalatedToBox.Text, EscalatedOn = on, Reference = EscalationRefBox.Text };
            if (Execute(() => App.Findings.RecordEscalation(_id, input, RowVersion))) Back();
        }

        protected void Issue_Click(object sender, EventArgs e)
        {
            if (!TryDate(DueBox.Text, out var due)) { AddError("The due date is not valid."); return; }
            var input = new IssueInput { ResponderUserId = string.IsNullOrEmpty(ResponderList.SelectedValue) ? null : ResponderList.SelectedValue, ResponseDueDate = due };
            if (Execute(() => App.Findings.IssueFinding(_id, input, RowVersion))) Back();
        }

        // ---------------------------------------------------------------- responses, remediation, closure

        protected void Respond_Click(object sender, EventArgs e)
        {
            var input = new ResponseInput { Stance = SelectedEnum<ResponseStance>(StanceList), Text = ResponseTextBox.Text, ReceivedFrom = ReceivedFromBox.Text };
            if (Execute(() => App.Findings.RecordResponse(_id, input, RowVersion))) Back();
        }

        protected void AddAction_Click(object sender, EventArgs e)
        {
            if (!TryDate(NewTargetBox.Text, out var target)) { AddError("The target date is not valid."); return; }
            var input = new ActionInput { Description = NewActionBox.Text, Owner = NewOwnerBox.Text, OwnerRole = NewOwnerRoleBox.Text, TargetDate = target };
            if (Execute(() => App.Findings.AddAction(_id, input))) Back();
        }

        protected void Actions_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (!(e.Item.DataItem is ActionView a)) return;
            var list = (DropDownList)e.Item.FindControl("ActionStatusList");
            BindEnum(list, new[] { RemediationStatus.Open, RemediationStatus.InProgress, RemediationStatus.Implemented });
            if (a.Status == RemediationStatus.Open || a.Status == RemediationStatus.InProgress || a.Status == RemediationStatus.Implemented)
                list.SelectedValue = ((int)a.Status).ToString();
            ((TextBox)e.Item.FindControl("DescriptionBox")).Text = a.Description;
            ((TextBox)e.Item.FindControl("OwnerBox")).Text = a.Owner;
            ((TextBox)e.Item.FindControl("OwnerRoleBox")).Text = a.OwnerRole;
            ((TextBox)e.Item.FindControl("TargetBox")).Text = FormFields.DateText(a.TargetDate);
            ((TextBox)e.Item.FindControl("ImplementedBox")).Text = a.ImplementedNote;
        }

        protected void Actions_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var action)) return;
            var rowVersion = RowVersionFromString(((HiddenField)e.Item.FindControl("ActionRowVersion")).Value);
            switch (e.CommandName)
            {
                case "Update":
                    if (!TryDate(((TextBox)e.Item.FindControl("TargetBox")).Text, out var target)) { AddError("The target date is not valid."); return; }
                    var input = new ActionInput
                    {
                        Description = ((TextBox)e.Item.FindControl("DescriptionBox")).Text, Owner = ((TextBox)e.Item.FindControl("OwnerBox")).Text,
                        OwnerRole = ((TextBox)e.Item.FindControl("OwnerRoleBox")).Text, TargetDate = target,
                        Status = SelectedEnum<RemediationStatus>((DropDownList)e.Item.FindControl("ActionStatusList"))
                    };
                    var implemented = ((TextBox)e.Item.FindControl("ImplementedBox")).Text;
                    if (Execute(() => App.Findings.UpdateAction(action, input, implemented, rowVersion))) Back();
                    break;
                case "Verify":
                    var note = ((TextBox)e.Item.FindControl("VerifyBox")).Text;
                    if (Execute(() => App.Findings.VerifyAction(action, note, null, rowVersion))) Back();
                    break;
                case "AcceptRisk":
                    var reference = ((TextBox)e.Item.FindControl("RiskRefBox")).Text;
                    var riskNote = ((TextBox)e.Item.FindControl("RiskNoteBox")).Text;
                    if (Execute(() => App.Findings.AcceptRisk(action, reference, riskNote, rowVersion))) Back();
                    break;
            }
        }

        protected void Close_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Findings.CloseFinding(_id, CloseNoteBox.Text, RowVersion))) Back();
        }
    }
}
