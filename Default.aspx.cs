using System;
using Regtech.Code;

namespace Regtech
{
    public partial class _Default : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var organisations = App.Organisations.GetMyOrganisations();
            OrganisationsList.DataSource = organisations;
            OrganisationsList.DataBind();
            OrganisationsList.Visible = organisations.Count > 0;
            NoOrganisations.Visible = organisations.Count == 0;
        }
    }
}
