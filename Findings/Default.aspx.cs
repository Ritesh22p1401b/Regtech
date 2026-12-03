using System;
using System.Web.UI.WebControls;
using Regtech.Application.Findings;
using Regtech.Code;
using Regtech.Domain.Findings;
using Regtech.Domain.Engagements;
using Regtech.Domain.Risk;

namespace Regtech.Findings
{
    public partial class FindingsHomePage : ReguAuditPage
    {
        private Guid _engagementId;

        protected void Page_Load(object sender, EventArgs e)
        {
            _engagementId = QueryId("engagement");
            var o = App.Findings.GetOverview(_engagementId); // engagement team only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Engagements/Detail?id=" + _engagementId;
            EngagementText.Text = o.EngagementReference + " · " + o.EngagementTitle;
            FindingsGrid.DataSource = o.Findings;
            FindingsGrid.DataBind();
            ReportsGrid.DataSource = o.Reports;
            ReportsGrid.DataBind();
            CreatePanel.Visible = o.CanCreate;
            ReportPanel.Visible = o.CanManage;
            RetainedPanel.Visible = o.RetainedAiDrafts > 0;
            if (!IsPostBack)
            {
                BindEnum<FindingRating>(RatingList);
                RatingList.SelectedValue = ((int)FindingRating.Medium).ToString();
                UnitList.Items.Add(new ListItem("Engagement-wide (no single unit)", ""));
                foreach (var u in o.Units) UnitList.Items.Add(new ListItem(u.Text, u.Value));
                foreach (ReportTemplate t in Enum.GetValues(typeof(ReportTemplate)))
                    TemplateList.Items.Add(new ListItem(ReportTemplates.Name(t), ((int)t).ToString()));
                TemplateList.SelectedValue = ((int)(o.AuditType == AuditType.ConcurrentAudit ? ReportTemplate.ConcurrentAudit : ReportTemplate.InternalAudit)).ToString();
                if (RetainedPanel.Visible)
                {
                    RetainedRepeater.DataSource = App.Findings.ListRetainedApprovals(_engagementId);
                    RetainedRepeater.DataBind();
                }
            }
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            var input = new FindingInput
            {
                Title = TitleBox.Text, Condition = ConditionBox.Text, Rating = SelectedEnum<FindingRating>(RatingList), BusinessUnitId = ParseOptionalGuid(UnitList.SelectedValue)
            };
            var id = Guid.Empty;
            if (Execute(() => id = App.Findings.CreateFinding(_engagementId, input))) RedirectWithStatus("/Findings/Finding?id=" + id, "created");
        }

        protected void Retained_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Convert" || !Guid.TryParse(Convert.ToString(e.CommandArgument), out var approval)) return;
            var id = Guid.Empty;
            if (Execute(() => id = App.Findings.ConvertRetainedApproval(approval))) RedirectWithStatus("/Findings/Finding?id=" + id, "created");
        }

        protected void CreateReport_Click(object sender, EventArgs e)
        {
            var id = Guid.Empty;
            if (Execute(() => id = App.Findings.CreateReport(_engagementId, SelectedEnum<ReportTemplate>(TemplateList)))) RedirectWithStatus("/Findings/Report?id=" + id, "created");
        }
    }
}
