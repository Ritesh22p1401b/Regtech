using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Workpapers;
using Regtech.Code;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Workpapers;

namespace Regtech.Audit
{
    public partial class ProcedurePage : ReguAuditPage
    {
        private Guid _id;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var p = App.Workpapers.GetProcedure(_id); // organisation members only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Audit/Procedures?org=" + p.OrganisationId;
            Heading.Text = p.Values.Code + " v" + p.Version + " · " + p.Values.Title;
            StatusLabel.Text = Display.Name(p.Status);
            ByText.Text = "Drafted by " + p.CreatedBy + " " + Display.DateTimeUtc(p.CreatedUtc)
                + (p.ApprovedBy == null ? "" : " · approved by " + p.ApprovedBy + " " + Display.DateTimeUtc(p.ApprovedUtc));
            StarterNote.Visible = p.FromStarter && p.Status == ProcedureStatus.Draft;
            FieldsPanel.Enabled = p.CanEdit;
            SaveButton.Visible = p.CanEdit;
            ApproveButton.Visible = p.CanApprove;
            RetireButton.Visible = p.CanRetire;
            NewVersionButton.Visible = p.CanNewVersion;

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(p.RowVersion);
                MissingList.Items.Clear();
                if (p.Status == ProcedureStatus.Draft && p.MissingForApproval.Count > 0)
                    MissingList.Items.Add("Needed before approval: " + string.Join(", ", p.MissingForApproval) + ".");
                CitationsList.DataSource = p.Citations.Count == 0 ? new List<string> { "None" } : p.Citations;
                CitationsList.DataBind();
                VersionsGrid.DataSource = p.Versions;
                VersionsGrid.DataBind();

                var v = p.Values;
                CodeBox.Text = v.Code;
                AreaBox.Text = v.Area;
                TitleBox.Text = v.Title;
                ObjectiveBox.Text = v.Objective;
                CriterionBox.Text = v.Criterion;
                EvidenceBox.Text = v.RequiredEvidence;
                PopulationBox.Text = v.Population;
                StepsBox.Text = v.TestSteps;
                ExpectedBox.Text = v.ExpectedResult;
                ExceptionsBox.Text = v.ExceptionConditions;
                LimitationsBox.Text = v.Limitations;
                SourceBox.Text = v.SourceNote;
                BindEnum<SamplingMethod>(SamplingList);
                SamplingList.SelectedValue = ((int)v.SamplingMethod).ToString(CultureInfo.InvariantCulture);
                ToleranceBox.Text = v.ValueTolerance.ToString("0.##", CultureInfo.InvariantCulture);
                PhysicalBox.Checked = v.RequiresPhysicalVerification;
                BindEnum<AuditType>(AuditTypesList);
                foreach (ListItem item in AuditTypesList.Items) item.Selected = v.AuditTypes.Any(t => ((int)t).ToString(CultureInfo.InvariantCulture) == item.Value);
                BindEnum<EntityCategory>(CategoriesList);
                foreach (ListItem item in CategoriesList.Items) item.Selected = v.EntityCategories.Any(c => ((int)c).ToString(CultureInfo.InvariantCulture) == item.Value);
                ClausesBox.Text = string.Join(", ", v.ClauseIds);
            }
        }

        private byte[] RowVersion => RowVersionFromString(RowVersionField.Value);

        private void Back(string msg = "saved") => RedirectWithStatus("/Audit/Procedure?id=" + _id, msg);

        protected void Save_Click(object sender, EventArgs e)
        {
            if (!decimal.TryParse(string.IsNullOrWhiteSpace(ToleranceBox.Text) ? "0" : ToleranceBox.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var tolerance))
            {
                AddError("The value tolerance must be a number.");
                return;
            }
            var clauses = new List<Guid>();
            foreach (var part in (ClausesBox.Text ?? "").Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Guid.TryParse(part.Trim(), out var g)) { AddError("Clause ids must be library clause ids (GUIDs)."); return; }
                clauses.Add(g);
            }
            var input = new ProcedureInput
            {
                Area = AreaBox.Text, Title = TitleBox.Text, Objective = ObjectiveBox.Text, Criterion = CriterionBox.Text, RequiredEvidence = EvidenceBox.Text,
                Population = PopulationBox.Text, TestSteps = StepsBox.Text, ExpectedResult = ExpectedBox.Text, ExceptionConditions = ExceptionsBox.Text,
                Limitations = LimitationsBox.Text, SourceNote = SourceBox.Text, SamplingMethod = SelectedEnum<SamplingMethod>(SamplingList),
                ValueTolerance = tolerance, RequiresPhysicalVerification = PhysicalBox.Checked, ClauseIds = clauses,
                AuditTypes = AuditTypesList.Items.Cast<ListItem>().Where(i => i.Selected).Select(i => (AuditType)int.Parse(i.Value, CultureInfo.InvariantCulture)).ToList(),
                EntityCategories = CategoriesList.Items.Cast<ListItem>().Where(i => i.Selected).Select(i => (EntityCategory)int.Parse(i.Value, CultureInfo.InvariantCulture)).ToList()
            };
            if (Execute(() => App.Workpapers.UpdateProcedure(_id, input, RowVersion))) Back();
        }

        protected void Approve_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.ApproveProcedure(_id, RowVersion))) Back();
        }

        protected void Retire_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.RetireProcedure(_id, RowVersion))) Back();
        }

        protected void NewVersion_Click(object sender, EventArgs e)
        {
            var id = Guid.Empty;
            if (Execute(() => id = App.Workpapers.NewProcedureVersion(_id))) RedirectWithStatus("/Audit/Procedure?id=" + id, "created");
        }
    }
}
