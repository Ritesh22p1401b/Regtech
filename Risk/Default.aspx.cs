using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web;
using System.Web.UI.WebControls;
using Regtech.Application.Risk;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Risk
{
    public partial class RiskDashboardPage : ReguAuditPage
    {
        private Guid _entityId;

        protected void Page_Load(object sender, EventArgs e)
        {
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;

            var entity = ParseOptionalGuid(Request.QueryString["entity"]);
            if (entity == null)
            {
                EntitiesGrid.DataSource = App.Risk.ListEntities();
                EntitiesGrid.DataBind();
                return;
            }
            _entityId = entity.Value;
            var d = App.Risk.GetDashboard(_entityId); // members only; 404 otherwise
            ChoosePanel.Visible = false;
            DashboardPanel.Visible = true;
            EntityText.Text = d.Header.EntityName + " · " + Display.Name(d.Header.Category);
            ApplicabilityText.Text = d.Header.ApplicabilityNote;
            UniverseLink.NavigateUrl = "/Risk/Universe?entity=" + _entityId;
            ControlsLink.NavigateUrl = "/Risk/Controls?entity=" + _entityId;
            UniverseCountText.Text = d.UniverseCount.ToString();
            AssessedText.Text = d.AssessedCount + " of " + d.UniverseCount;
            StaleText.Text = d.StaleCount.ToString();
            ControlsText.Text = d.ApprovedControls + " / " + d.DraftControls;

            HeatHtml.Text = d.CurrentMethodology == null ? null : HeatTable(d.Heat);
            NoHeatText.Text = d.CurrentMethodology == null ? "No approved methodology yet." : null;
            AttentionHtml.Text = Attention(d);

            PendingGrid.DataSource = d.Pending;
            PendingGrid.DataBind();
            MethodologiesGrid.DataSource = d.Methodologies;
            MethodologiesGrid.DataBind();
            PlansGrid.DataSource = d.Plans;
            PlansGrid.DataBind();

            var p = d.Header.Permissions;
            NewMethodologyPanel.Visible = p.CanDraftMethodology;
            NewPlanPanel.Visible = p.CanDraftMethodology && d.CurrentMethodology != null;
            if (!IsPostBack)
            {
                var bases = d.Header.RbiBasisApplies
                    ? new[] { MethodologyBasis.RbiIafDirections2026, MethodologyBasis.BankPolicy }
                    : new[] { MethodologyBasis.BankPolicy };
                BindEnum(BasisList, bases);
            }
        }

        /// <summary>Inherent risk rows (High at the top) by control risk columns, with the count of items in each cell.</summary>
        internal static string HeatTable(IReadOnlyList<HeatCell> cells)
        {
            var sb = new StringBuilder("<table class=\"table table-bordered text-center small risk-matrix\"><thead><tr><th>Inherent \\ Control risk</th>");
            foreach (RiskLevel c in new[] { RiskLevel.Low, RiskLevel.Medium, RiskLevel.High }) sb.Append("<th>").Append(c).Append("</th>");
            sb.Append("</tr></thead><tbody>");
            foreach (RiskLevel i in new[] { RiskLevel.High, RiskLevel.Medium, RiskLevel.Low })
            {
                sb.Append("<tr><th>").Append(i).Append("</th>");
                foreach (RiskLevel c in new[] { RiskLevel.Low, RiskLevel.Medium, RiskLevel.High })
                {
                    var cell = cells.FirstOrDefault(x => x.Inherent == i && x.Control == c);
                    if (cell == null) { sb.Append("<td>–</td>"); continue; }
                    sb.Append("<td class=\"").Append(Display.RatingCss(cell.Rating)).Append("\"><strong>").Append(HttpUtility.HtmlEncode(cell.Label)).Append("</strong> ")
                      .Append(HttpUtility.HtmlEncode(Display.Name(cell.Rating))).Append("<br /><span class=\"fs-5\">").Append(cell.Count).Append("</span></td>");
                }
                sb.Append("</tr>");
            }
            return sb.Append("</tbody></table>").ToString();
        }

        private static string Attention(RiskDashboard d)
        {
            var sb = new StringBuilder();
            void Section(string title, IEnumerable<UniverseRow> rows, Func<UniverseRow, string> extra)
            {
                var list = rows.ToList();
                if (list.Count == 0) return;
                sb.Append("<h4 class=\"h6\">").Append(HttpUtility.HtmlEncode(title)).Append(" (").Append(list.Count).Append(")</h4><ul class=\"small\">");
                foreach (var r in list.Take(20))
                    sb.Append("<li><a href=\"/Risk/Item?id=").Append(r.Id).Append("\">").Append(HttpUtility.HtmlEncode(r.Code + " " + r.Name)).Append("</a> ")
                      .Append(HttpUtility.HtmlEncode(extra(r))).Append("</li>");
                sb.Append("</ul>");
            }
            Section("Not yet risk-assessed", d.Unassessed, r => "");
            Section("Increasing trend or 100 per cent testing", d.Escalated, r => "cell " + r.CellLabel + ", " + Display.Name(r.Rating));
            Section("Audit overdue", d.Overdue, r => "due " + Display.Date(r.DueDate));
            return sb.Length == 0 ? "<p class=\"small text-muted\">Nothing outstanding.</p>" : sb.ToString();
        }

        protected void CreateMethodology_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Risk.CreateMethodology(_entityId, SelectedEnum<MethodologyBasis>(BasisList), MethodologyName.Text)))
                RedirectWithStatus("/Risk/Methodology?id=" + id, "created");
        }

        protected void CreatePlan_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            var input = new PlanInput { Title = PlanTitle.Text, PeriodStart = FormFields.OptionalDate(PlanStart.Text), PeriodEnd = FormFields.OptionalDate(PlanEnd.Text) };
            if (Execute(() => id = App.Risk.CreatePlan(_entityId, input)))
                RedirectWithStatus("/Risk/Plan?id=" + id, "created");
        }
    }
}
