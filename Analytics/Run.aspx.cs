using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Analytics;
using Regtech.Code;
using Regtech.Domain.Analytics;

namespace Regtech.Analytics
{
    public partial class RunPage : ReguAuditPage
    {
        private Guid _id;

        protected bool CanDispose { get; private set; }

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var r = App.Analytics.GetRun(_id); // team only; 404 otherwise
            CanDispose = r.CanDispose;
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Analytics/?engagement=" + r.EngagementId;
            HeadingText.Text = "RUN-" + r.Number + " · " + r.RuleCode;
            StatusBadgeText.Text = Display.Name(r.Status);
            WithdrawnMessage.Visible = r.BasedOnWithdrawnImport;
            ReproPanel.CssClass = r.Reproduced ? "alert alert-success small" : "alert alert-danger small";
            ReproText.Text = (r.Reproduced ? "Reproduced: re-running the rule on the stored rows gives the same result hash. " : "Not reproduced. ") + r.ReproductionDetail;
            MessageText.Text = r.Message;
            RuleText.Text = r.RuleName + " (" + r.RuleVersion + ", " + r.EngineVersion + ", " + r.DatasetVersion + ") · " + r.Test + " · " + Display.Name(r.Category);
            ParametersText.Text = (string.IsNullOrEmpty(r.Parameters) ? "Defaults only" : r.Parameters) + (r.ParameterSource == null ? "" : " · source: " + r.ParameterSource);
            RowsText.Text = r.RowsEvaluated + " evaluated · " + r.RowsRejected + " rejected at import (excluded) · " + r.ExceptionCount + " exceptions";
            HashText.Text = "parameters " + r.ParametersSha256 + " · result " + r.ResultSha256;
            RunByText.Text = r.RunBy + " · " + Display.DateTimeUtc(r.StartedUtc) + " to " + Display.DateTimeUtc(r.CompletedUtc);
            DisposeHelpText.Text = r.IsRunner ? "You ran this rule, so another reviewer, the lead or a partner records the dispositions." : null;
            InputsGrid.DataSource = r.Inputs;
            InputsGrid.DataBind();
            NoExceptionsText.Text = r.Exceptions.Count == 0 ? (r.Status == RunStatus.Completed ? "No exceptions on this population with these parameters." : "No result: see the status above.") : null;
            if (!IsPostBack)
            {
                ExceptionsRepeater.DataSource = r.Exceptions;
                ExceptionsRepeater.DataBind();
            }
        }

        protected void Exceptions_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (!(e.Item.DataItem is ExceptionView view)) return;
            var list = (DropDownList)e.Item.FindControl("DispositionList");
            BindEnum(list, new[] { AnalyticsDisposition.Confirmed, AnalyticsDisposition.Explained, AnalyticsDisposition.FalsePositive, AnalyticsDisposition.Referred });
            if (view.Disposition != AnalyticsDisposition.Open) list.SelectedValue = ((int)view.Disposition).ToString();
            ((TextBox)e.Item.FindControl("NoteBox")).Text = view.DispositionNote;
            ((TextBox)e.Item.FindControl("ReferenceBox")).Text = view.DispositionReference;
        }

        protected void Exceptions_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Dispose" || !Guid.TryParse(Convert.ToString(e.CommandArgument), out var exceptionId)) return;
            var disposition = SelectedEnum<AnalyticsDisposition>((DropDownList)e.Item.FindControl("DispositionList"));
            var note = ((TextBox)e.Item.FindControl("NoteBox")).Text;
            var reference = ((TextBox)e.Item.FindControl("ReferenceBox")).Text;
            var rowVersion = RowVersionFromString(((HiddenField)e.Item.FindControl("RowVersionField")).Value);
            if (Execute(() => App.Analytics.DisposeException(exceptionId, disposition, note, reference, rowVersion)))
                RedirectWithStatus("/Analytics/Run?id=" + _id, "saved");
        }
    }
}
