using System;
using System.Web.UI.WebControls;
using Regtech.Application.Workpapers;
using Regtech.Code;

namespace Regtech.Engagements
{
    public partial class WorkpapersPage : ReguAuditPage
    {
        private Guid _engagementId;

        protected void Page_Load(object sender, EventArgs e)
        {
            _engagementId = QueryId("engagement");
            var w = App.Workpapers.GetWorkpapers(_engagementId); // team only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Engagements/Detail?id=" + _engagementId;
            EngagementText.Text = w.EngagementReference + " · " + w.EngagementTitle;
            ApplicabilityText.Text = "Only approved procedures for " + Display.Name(w.AuditType) + " and " + Display.Name(w.Category)
                + " can be used. Results come from the recorded test results, never from AI.";
            CreatePanel.Visible = w.CanCreate;
            NoProceduresText.Text = w.Procedures.Count == 0 ? "No approved procedure applies to this engagement yet. Approve one in the procedure library first." : null;
            WorkpapersGrid.DataSource = w.Workpapers;
            WorkpapersGrid.DataBind();
            if (!IsPostBack)
            {
                ProcedureList.Items.Add(new ListItem("Choose an approved procedure", ""));
                foreach (var p in w.Procedures) ProcedureList.Items.Add(new ListItem(p.Text, p.Id.ToString()));
                StepList.Items.Add(new ListItem("No programme step", ""));
                foreach (var s in w.ProgrammeSteps) StepList.Items.Add(new ListItem(s.Text, s.Id.ToString()));
                UnitList.Items.Add(new ListItem("No branch or unit", ""));
                foreach (var u in w.Units) UnitList.Items.Add(new ListItem(u.Text, u.Id.ToString()));
            }
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            var procedure = ParseOptionalGuid(ProcedureList.SelectedValue);
            if (procedure == null) { AddError("Choose an approved procedure."); return; }
            var input = new WorkpaperCreateInput
            {
                ProcedureId = procedure.Value, Title = TitleBox.Text,
                ProgrammeStepId = ParseOptionalGuid(StepList.SelectedValue), BusinessUnitId = ParseOptionalGuid(UnitList.SelectedValue)
            };
            var id = Guid.Empty;
            if (Execute(() => id = App.Workpapers.CreateWorkpaper(_engagementId, input))) RedirectWithStatus("/Engagements/Workpaper?id=" + id, "created");
        }
    }
}
