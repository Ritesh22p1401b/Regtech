using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Risk;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Engagements
{
    public partial class ProgrammePage : ReguAuditPage
    {
        private Guid _engagementId;

        protected void Page_Load(object sender, EventArgs e)
        {
            _engagementId = QueryId("engagement");
            var w = App.Risk.GetProgrammes(_engagementId); // team only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Engagements/Detail?id=" + _engagementId;
            EngagementText.Text = w.EngagementReference + " · " + w.EngagementTitle;
            EmptyText.Text = w.Programmes.Count == 0 ? "No programmes yet." : null;
            var drafts = w.Programmes.Where(p => p.CanEdit).ToList();
            CreatePanel.Visible = w.CanCreate;
            StepPanel.Visible = drafts.Count > 0;
            if (!IsPostBack)
            {
                // Bound only on first load so the row commands fire on postback.
                ProgrammesRepeater.DataSource = w.Programmes;
                ProgrammesRepeater.DataBind();
                foreach (var p in drafts) ProgrammeList.Items.Add(new ListItem(p.Title, p.Id.ToString()));
                Fill(ItemList, "No universe item", w.UniverseItems);
                Fill(RiskList, "No register risk", w.Risks);
                Fill(ControlList, "No approved control", w.Controls);
            }
        }

        private static void Fill(DropDownList list, string none, IEnumerable<ProgrammeOption> options)
        {
            list.Items.Add(new ListItem(none, ""));
            foreach (var o in options) list.Items.Add(new ListItem(o.Text, o.Id.ToString()));
        }

        private void Back(string msg = "saved") => RedirectWithStatus("/Engagements/Programme?engagement=" + _engagementId, msg);

        protected void Create_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Risk.CreateProgramme(_engagementId, TitleBox.Text, ObjectivesBox.Text))) Back("created");
        }

        protected void AddStep_Click(object sender, EventArgs e)
        {
            var programme = ParseOptionalGuid(ProgrammeList.SelectedValue);
            if (programme == null) { AddError("Choose a draft programme."); return; }
            var clauses = new List<Guid>();
            foreach (var part in (ClausesBox.Text ?? "").Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Guid.TryParse(part.Trim(), out var g)) { AddError("Clause ids must be library clause ids (GUIDs)."); return; }
                clauses.Add(g);
            }
            var input = new ProgrammeStepInput
            {
                Area = AreaBox.Text, Procedure = ProcedureBox.Text, ExpectedEvidence = EvidenceBox.Text, ClauseIds = clauses,
                UniverseItemId = ParseOptionalGuid(ItemList.SelectedValue), RiskEntryId = ParseOptionalGuid(RiskList.SelectedValue), ControlId = ParseOptionalGuid(ControlList.SelectedValue)
            };
            if (Execute(() => App.Risk.AddProgrammeStep(programme.Value, input))) Back();
        }

        protected void Programmes_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Approve" || !Guid.TryParse(Convert.ToString(e.CommandArgument), out var id)) return;
            var rv = RowVersionFromString(((HiddenField)e.Item.FindControl("ProgrammeRowVersion")).Value);
            if (Execute(() => App.Risk.ApproveProgramme(id, rv))) Back();
        }

        protected void Steps_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            var parts = Convert.ToString(e.CommandArgument).Split('|');
            if (e.CommandName != "Remove" || parts.Length != 2 || !Guid.TryParse(parts[0], out var programme) || !Guid.TryParse(parts[1], out var step)) return;
            if (Execute(() => App.Risk.RemoveProgrammeStep(programme, step))) Back();
        }
    }
}
