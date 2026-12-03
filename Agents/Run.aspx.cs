using System;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application.Agents;
using Regtech.Code;
using Regtech.Domain.Agents;

namespace Regtech.Agents
{
    public partial class AgentRunPage : ReguAuditPage
    {
        private Guid _id;
        private Guid _engagementId;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var run = App.Agents.GetRun(_id); // team only; 404 otherwise
            _engagementId = run.EngagementId;
            BackLink.NavigateUrl = "/Agents/?engagement=" + run.EngagementId;
            if (run.ParentRunId.HasValue)
            {
                ParentLink.Visible = true;
                ParentLink.NavigateUrl = "/Agents/Run?id=" + run.ParentRunId;
            }
            HeadingText.Text = run.AgentName + " run · " + run.EngagementReference;
            StatusBadge.Text = Server.HtmlEncode(Display.Name(run.Status));
            StatusBadge.CssClass = Display.AgentCss(run.Status);
            var status = Request.QueryString["msg"] == "created" ? "Run started." : StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            ReasonText.Text = run.StatusReason;
            InjectionPanel.Visible = run.InjectionSuspected;

            TaskText.Text = run.Task;
            StartedText.Text = Display.DateTimeUtc(run.StartedUtc) + " by " + run.InitiatedByName +
                               (run.CompletedUtc.HasValue ? " · finished " + Display.DateTimeUtc(run.CompletedUtc) : "");
            ModelText.Text = run.ProfileName + " · " + Display.Name(run.ProviderKind) + " · " + run.ModelId;
            PromptText.Text = run.PromptVersion + " · sha256 " + run.PromptSha256;
            StepsText.Text = run.StepCount + " of " + run.StepBudget + " used";
            ClassText.Text = Display.Name(run.HighestClassification);

            ContinueButton.Visible = run.CanContinue;
            CancelPanel.Visible = run.CanCancel;
            ControlPanel.Visible = run.CanContinue || run.CanCancel;

            FinalPanel.Visible = run.FinalSummary != null;
            FinalText.Text = run.FinalSummary;
            RejectedCitationsText.Text = run.RejectedCitationCount > 0
                ? run.RejectedCitationCount + " citation(s) the model gave were removed: they were not clause ids returned by the library search in this run, or are no longer verified."
                : null;
            CitationsRepeater.DataSource = run.Citations;
            CitationsRepeater.DataBind();
            NoCitationsText.Text = run.Citations.Count == 0 ? "None." : null;

            ChildrenPanel.Visible = run.Children.Count > 0;
            ChildrenGrid.DataSource = run.Children;
            ChildrenGrid.DataBind();
            StepsRepeater.DataSource = run.Steps;
            StepsRepeater.DataBind();

            NoApprovalsText.Text = run.Approvals.Count == 0 ? "None." : null;
            if (!IsPostBack)
            {
                // Bound only on first load so the approve and reject commands fire on postback.
                ApprovalsRepeater.DataSource = run.Approvals;
                ApprovalsRepeater.DataBind();
            }
        }

        /// <summary>Link to what an approved proposal created (ids only; nothing user-typed is emitted).</summary>
        protected string CreatedLink(object item)
        {
            var a = (AgentApprovalView)item;
            if (a.CreatedEntityId == null) return "";
            return a.Kind == AgentApprovalKind.AuditProgramme
                ? "<div class=\"small\"><a href=\"/Engagements/Programme?engagement=" + _engagementId + "\">Draft audit programme created (approve it on the programme page)</a></div>"
                : "<div class=\"small\"><a href=\"/Evidence/Request?id=" + a.CreatedEntityId + "\">Draft evidence request created (Not requested; send it from the evidence workspace)</a></div>";
        }

        protected static string DecisionText(object item)
        {
            var a = (AgentApprovalView)item;
            if (a.Status == AgentApprovalStatus.Pending) return "Raised " + Display.DateTimeUtc(a.CreatedUtc) + "; waiting for the engagement lead or a partner.";
            return Display.Name(a.Status) + (a.DecidedByName != null ? " by " + a.DecidedByName : "") + " " + Display.DateTimeUtc(a.DecidedUtc) +
                   (a.DecisionNote != null ? ". Note: " + a.DecisionNote : "");
        }

        protected void Approvals_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var approvalId)) return;
            var note = ((TextBox)e.Item.FindControl("NoteBox")).Text;
            var rowVersion = RowVersionFromString(((HiddenField)e.Item.FindControl("ApprovalRowVersion")).Value);
            var approve = e.CommandName == "Approve";
            if (Execute(() => App.Agents.DecideApproval(approvalId, approve, note, rowVersion)))
                RedirectWithStatus("/Agents/Run?id=" + _id + "#approvals", "saved");
        }

        protected void Continue_Click(object sender, EventArgs e)
        {
            RegisterAsyncTask(new PageAsyncTask(async () =>
            {
                if (await ExecuteAsync(() => App.Agents.AdvanceAsync(_id))) RedirectWithStatus("/Agents/Run?id=" + _id, "saved");
            }));
        }

        protected void Cancel_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Agents.CancelRun(_id, CancelReasonBox.Text))) RedirectWithStatus("/Agents/Run?id=" + _id, "saved");
        }
    }
}
