using System;
using System.Linq;
using Regtech.Code;
using Regtech.Domain.Organisations;

namespace Regtech.Engagements
{
    public partial class List : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var organisationId = QueryId("org");
            EngagementsGrid.DataSource = App.Engagements.ListEngagements(organisationId); // enforces membership
            EngagementsGrid.DataBind();

            var mine = App.Organisations.GetMyOrganisations().First(o => o.OrganisationId == organisationId);
            OrganisationName.Text = mine.Name;
            Title = "Engagements - " + mine.Name;
            NewLink.NavigateUrl = "/Engagements/New?org=" + organisationId;
            NewLink.Visible = mine.Roles.HasAny(OrganisationRole.EngagementPartner | OrganisationRole.AuditManager);
        }
    }
}
