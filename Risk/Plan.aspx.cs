using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Risk
{
    public partial class AuditPlanPage : ReguAuditPage
    {
        private Guid _id;
        protected bool CanEdit;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var d = App.Risk.GetPlan(_id); // members only; 404 otherwise
            CanEdit = d.CanEdit;
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Risk/?entity=" + d.Header.EntityId;
            HeadingText.Text = d.Title;
            StatusLabel.Text = Display.Name(d.Status);
            SummaryText.Text = d.Header.EntityName + " · " + Display.Period(d.PeriodStart, d.PeriodEnd)
                + (d.MethodologyVersion != null ? " · methodology v" + d.MethodologyVersion : "")
                + (d.GeneratedUtc != null ? " · generated " + Display.DateTimeUtc(d.GeneratedUtc) : " · not generated yet")
                + " · " + d.Items.Count(i => i.Included) + " of " + d.Items.Count + " items planned"
                + " · created by " + d.CreatedBy + (d.SubmittedBy != null ? " · submitted by " + d.SubmittedBy : "")
                + (d.PublishedBy != null ? " · published by " + d.PublishedBy + " " + Display.DateTimeUtc(d.PublishedUtc) + " · Board / ACB " + d.BoardApprovalReference + " on " + Display.Date(d.BoardApprovalDate) : "")
                + (d.DecisionNote != null ? " · note: " + d.DecisionNote : "");
            DraftBanner.Visible = d.Status == PlanStatus.Draft;
            GapsPanel.Visible = d.Gaps.Count > 0;
            GapsList.DataSource = d.Gaps;
            GapsList.DataBind();
            GenerateButton.Visible = d.CanEdit;
            SubmitButton.Visible = d.CanSubmit;
            DecidePanel.Visible = d.CanPublish;
            EmptyText.Text = d.Items.Count == 0 ? "No items yet." : null;
            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(d.RowVersion);
                // Bound only on first load so the row commands fire on postback.
                ItemsRepeater.DataSource = d.Items;
                ItemsRepeater.DataBind();
                for (var i = 0; i < ItemsRepeater.Items.Count; i++)
                    ((DropDownList)ItemsRepeater.Items[i].FindControl("QuarterList")).SelectedValue = d.Items[i].Quarter.ToString();
            }
        }

        private byte[] Rv => RowVersionFromString(RowVersionField.Value);
        private void Back() => RedirectWithStatus("/Risk/Plan?id=" + _id, "saved");

        protected void Generate_Click(object sender, EventArgs e) { if (Execute(() => App.Risk.GeneratePlan(_id, Rv))) Back(); }
        protected void Submit_Click(object sender, EventArgs e) { if (Execute(() => App.Risk.SubmitPlan(_id, Rv))) Back(); }
        protected void Publish_Click(object sender, EventArgs e) => Decide(true);
        protected void Return_Click(object sender, EventArgs e) => Decide(false);

        private void Decide(bool publish)
        {
            if (Execute(() => App.Risk.DecidePlan(_id, publish, BoardRefBox.Text, FormFields.OptionalDate(BoardDateBox.Text), DecisionNoteBox.Text, Rv))) Back();
        }

        protected void Items_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Save" || !Guid.TryParse(Convert.ToString(e.CommandArgument), out var itemId)) return;
            var quarter = FormFields.OptionalInt(((DropDownList)e.Item.FindControl("QuarterList")).SelectedValue) ?? 0;
            var included = ((CheckBox)e.Item.FindControl("IncludedBox")).Checked;
            var note = ((TextBox)e.Item.FindControl("ChangeNoteBox")).Text;
            if (Execute(() => App.Risk.UpdatePlanItem(_id, itemId, quarter, included, note, Rv))) Back();
        }
    }
}
