using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Risk;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Risk
{
    public partial class UniverseItemPage : ReguAuditPage
    {
        private Guid _id;
        protected bool IsRiskManager;
        protected bool CanPrepare;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var d = App.Risk.GetUniverseItem(_id); // members only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            IsRiskManager = d.Header.Permissions.IsRiskManager;
            CanPrepare = d.Header.Permissions.CanPrepare;

            BackLink.NavigateUrl = "/Risk/Universe?entity=" + d.Header.EntityId;
            HeadingText.Text = d.Code + " " + d.Name;
            var row = d.Status;
            RatingBadge.Text = Server.HtmlEncode(row.Rating == null ? "Not assessed" : Display.Name(row.Rating) + " · cell " + row.CellLabel);
            RatingBadge.CssClass = "badge text-dark " + Display.RatingCss(row.Rating);
            SummaryText.Text = Display.Name(d.Kind) + (row.BusinessUnitName != null ? " · " + row.BusinessUnitName : "") + (d.RiskOwner != null ? " · risk owner " + d.RiskOwner : "")
                + " · last audited " + (row.LastAudited == null ? "never" : Display.Date(row.LastAudited))
                + (row.DueDate != null ? " · next due " + Display.Date(row.DueDate) + " (" + row.FrequencyMonths + "-month frequency)" : "")
                + (row.IsOverdue ? " · OVERDUE" : "") + (row.IsStale ? " · assessment older than 12 months (para 22)" : "")
                + (d.IsActive ? "" : " · inactive");

            AssessmentsGrid.DataSource = d.Assessments;
            AssessmentsGrid.DataBind();
            StartButton.Visible = d.CanStartAssessment;
            CannotStartText.Text = d.CanStartAssessment ? null : d.CannotStartReason;
            FindingsGrid.DataSource = d.PriorFindings;
            FindingsGrid.DataBind();
            CoverageGrid.DataSource = d.Coverage;
            CoverageGrid.DataBind();

            AddRiskPanel.Visible = CanPrepare;
            AddFindingPanel.Visible = CanPrepare;
            AddCoveragePanel.Visible = CanPrepare;
            EditPanel.Visible = CanPrepare;

            if (!IsPostBack)
            {
                // Bound only on first load so the row commands fire on postback.
                RisksRepeater.DataSource = d.Risks;
                RisksRepeater.DataBind();
                foreach (RepeaterItem item in RisksRepeater.Items)
                {
                    var rm = (DropDownList)item.FindControl("RmList");
                    rm.Items.Add(new ListItem("No rating", ""));
                    foreach (RiskLevel l in Enum.GetValues(typeof(RiskLevel))) rm.Items.Add(new ListItem(Display.Name(l), ((int)l).ToString()));
                    var controls = (DropDownList)item.FindControl("ControlList");
                    foreach (var c in d.LinkableControls) controls.Items.Add(new ListItem(c.Code + " " + c.Title + " (" + Display.Name(c.Status) + ")", c.Id.ToString()));
                }
                BindEnum<FindingRating>(FindingRatingList);
                BindEnum<PriorFindingStatus>(FindingStatusList);
                CoverageEngagement.Items.Add(new ListItem("No engagement in this system", ""));
                foreach (var en in d.Engagements) CoverageEngagement.Items.Add(new ListItem(en.Reference + " " + en.Title, en.Id.ToString()));

                BindEnum<UniverseItemKind>(KindList);
                KindList.SelectedValue = ((int)d.Kind).ToString();
                UnitList.Items.Add(new ListItem("None (entity-wide)", ""));
                foreach (var u in d.Units) UnitList.Items.Add(new ListItem(u.Code + " " + u.Name, u.Id.ToString()));
                UnitList.SelectedValue = d.BusinessUnitId?.ToString() ?? "";
                CodeBox.Text = d.Code; NameBox.Text = d.Name; OwnerBox.Text = d.RiskOwner; DescriptionBox.Text = d.Description; ActiveBox.Checked = d.IsActive;
                ItemRowVersion.Value = RowVersionToString(d.RowVersion);
            }
        }

        protected static IEnumerable<string> ControlCodes(object item) => ((RiskEntryView)item).Controls.Select(c => c.Code + " " + c.Title);

        private void Back() => RedirectWithStatus("/Risk/Item?id=" + _id, "saved");

        protected void Risks_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var riskId)) return;
            var rv = RowVersionFromString(((HiddenField)e.Item.FindControl("RiskRowVersion")).Value);
            bool ok;
            switch (e.CommandName)
            {
                case "Rm":
                    var value = FormFields.OptionalInt(((DropDownList)e.Item.FindControl("RmList")).SelectedValue);
                    var note = ((TextBox)e.Item.FindControl("RmNoteBox")).Text;
                    ok = Execute(() => App.Risk.SetRiskManagementRating(riskId, value == null ? (RiskLevel?)null : (RiskLevel)value.Value, note, rv));
                    break;
                case "Link":
                case "Unlink":
                    var control = ParseOptionalGuid(((DropDownList)e.Item.FindControl("ControlList")).SelectedValue);
                    if (control == null) { AddError("Choose a control."); return; }
                    var link = e.CommandName == "Link";
                    ok = Execute(() => App.Risk.LinkControl(riskId, control.Value, link));
                    break;
                default: return;
            }
            if (ok) Back();
        }

        protected void Start_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Risk.StartAssessment(_id))) RedirectWithStatus("/Risk/Assessment?id=" + id, "created");
        }

        protected void AddRisk_Click(object sender, EventArgs e)
        {
            var input = new RiskEntryInput { Title = RiskTitle.Text, Category = RiskCategory.Text, RiskOwner = RiskOwnerBox.Text, Description = RiskDescription.Text };
            if (Execute(() => App.Risk.AddRisk(_id, input))) Back();
        }

        protected void AddFinding_Click(object sender, EventArgs e)
        {
            var input = new PriorFindingInput
            {
                Reference = FindingRef.Text, Title = FindingTitle.Text, Rating = SelectedEnum<FindingRating>(FindingRatingList),
                ReportedOn = FormFields.OptionalDate(FindingReported.Text), Status = SelectedEnum<PriorFindingStatus>(FindingStatusList),
                ClosedOn = FormFields.OptionalDate(FindingClosed.Text), Source = FindingSource.Text
            };
            if (Execute(() => App.Risk.AddPriorFinding(_id, input))) Back();
        }

        protected void AddCoverage_Click(object sender, EventArgs e)
        {
            var input = new CoverageInput
            {
                PeriodFrom = FormFields.OptionalDate(CoverageFrom.Text), PeriodTo = FormFields.OptionalDate(CoverageTo.Text),
                CompletedOn = FormFields.OptionalDate(CoverageCompleted.Text), EngagementId = ParseOptionalGuid(CoverageEngagement.SelectedValue), Note = CoverageNote.Text
            };
            if (Execute(() => App.Risk.RecordCoverage(_id, input))) Back();
        }

        protected void Save_Click(object sender, EventArgs e)
        {
            var input = new UniverseItemInput
            {
                Kind = SelectedEnum<UniverseItemKind>(KindList), Code = CodeBox.Text, Name = NameBox.Text, Description = DescriptionBox.Text,
                RiskOwner = OwnerBox.Text, BusinessUnitId = ParseOptionalGuid(UnitList.SelectedValue), IsActive = ActiveBox.Checked
            };
            if (Execute(() => App.Risk.UpdateUniverseItem(_id, input, RowVersionFromString(ItemRowVersion.Value)))) Back();
        }
    }
}
