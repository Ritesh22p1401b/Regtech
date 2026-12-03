using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Code;

namespace Regtech.Findings
{
    public partial class RemediationTrackerPage : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var organisations = App.Findings.ListTrackerOrganisations();
            OrganisationPanel.Visible = organisations.Count > 1;
            NoOrganisationText.Text = organisations.Count == 0 ? "The tracker is for audit-firm members. Client contributors see their findings under My audit findings." : null;
            if (!IsPostBack)
                foreach (var o in organisations) OrganisationList.Items.Add(new ListItem(o.Text, o.Value));

            var requested = ParseOptionalGuid(Request.QueryString["org"]);
            Guid? org = requested ?? (organisations.Count > 0 ? Guid.Parse(organisations[0].Value) : (Guid?)null);
            TrackerGrid.Visible = org.HasValue;
            if (!org.HasValue) return;
            var view = App.Findings.GetTracker(org.Value); // members only; 404 otherwise
            OrganisationText.Text = view.OrganisationName;
            if (!IsPostBack && OrganisationList.Items.FindByValue(org.Value.ToString()) != null) OrganisationList.SelectedValue = org.Value.ToString();
            TrackerGrid.DataSource = view.Rows;
            TrackerGrid.DataBind();
        }

        protected void Show_Click(object sender, EventArgs e)
        {
            if (Guid.TryParse(OrganisationList.SelectedValue, out var org)) { Response.Redirect("/Findings/Tracker?org=" + org, false); Context.ApplicationInstance.CompleteRequest(); }
        }
    }
}
