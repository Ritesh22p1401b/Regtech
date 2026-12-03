using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Evidence;
using Regtech.Code;
using Regtech.Domain.Evidence;

namespace Regtech.Evidence
{
    public sealed class EvidenceStatusCount
    {
        public string Label { get; set; }
        public string Css { get; set; }
        public int Count { get; set; }
    }

    /// <summary>The engagement's evidence requests: status counts, missing and unreadable evidence, and request management.</summary>
    public partial class Default : ReguAuditPage
    {
        private Guid EngagementId { get { return QueryId("engagement"); } }
        private string SelfUrl { get { return "/Evidence/?engagement=" + EngagementId; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var ws = App.Evidence.GetWorkspace(EngagementId); // 404 if not on the engagement

            EngagementLink.Text = "← Engagement " + ws.EngagementReference;
            EngagementLink.NavigateUrl = "/Engagements/Detail?id=" + ws.EngagementId;
            EngagementText.Text = ws.EngagementReference + " – " + ws.EngagementTitle + " (" + Display.Name(ws.EngagementStatus) + "), period " +
                Display.Date(ws.PeriodStart) + " to " + Display.Date(ws.PeriodEnd);
            ScannerWarning.Visible = !ws.MalwareScannerConfigured;
            ScannerText.Text = ws.MalwareScannerConfigured ? ws.MalwareScanner : "none configured";

            CountsRepeater.DataSource = ((EvidenceDisplayStatus[])Enum.GetValues(typeof(EvidenceDisplayStatus)))
                .Where(s => ws.CountsByStatus.ContainsKey(s))
                .Select(s => new EvidenceStatusCount { Label = Display.Name(s), Css = Display.EvidenceCss(s), Count = ws.CountsByStatus[s] })
                .ToList();
            CountsRepeater.DataBind();

            MissingGrid.DataSource = ws.Missing;
            MissingGrid.DataBind();
            ProblemGrid.DataSource = ws.ProblemFiles;
            ProblemGrid.DataBind();
            RequestsGrid.DataSource = ws.Requests;
            RequestsGrid.DataBind();

            ManagePanel.Visible = ws.Permissions.CanManageRequests;
            var unsent = ws.Requests.Count(r => r.Status == EvidenceRequestStatus.NotRequested);
            UnsentText.Text = unsent == 0 ? "Every request has been sent." : unsent + " request(s) not yet sent.";
            SendAllButton.Enabled = unsent > 0;
            TemplatesLink.NavigateUrl = "/Evidence/Templates?org=" + ws.OrganisationId;

            if (!IsPostBack)
            {
                TemplateList.Items.Clear();
                foreach (var t in ws.Templates) TemplateList.Items.Add(new ListItem(t.Text, t.Value));
                ApplyTemplateButton.Enabled = ws.Templates.Count > 0;
                if (ws.Templates.Count == 0) TemplateList.Items.Add(new ListItem("(no active checklists)", ""));
                NewRequestForm.Initialise(ws.Branches, ws.ClientContributors);
                NewRequestForm.SetPeriod(ws.PeriodStart, ws.PeriodEnd);
            }
        }

        protected void SendAll_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Evidence.SendAllUnsent(EngagementId))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void ApplyTemplate_Click(object sender, EventArgs e)
        {
            Guid template;
            if (!Guid.TryParse(TemplateList.SelectedValue, out template))
            {
                AddError("Choose a checklist.");
                return;
            }
            if (Execute(() => App.Evidence.ApplyTemplate(EngagementId, template, FormFields.OptionalDate(TemplateDueDate.Text))))
            {
                RedirectWithStatus(SelfUrl, "created");
            }
        }

        protected void CreateRequest_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Evidence.CreateRequest(EngagementId, NewRequestForm.Read())))
            {
                RedirectWithStatus("/Evidence/Request?id=" + id, "created");
            }
        }
    }
}
