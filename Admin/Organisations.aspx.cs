using System;
using Regtech.Code;
using Regtech.Domain.Organisations;

namespace Regtech.Admin
{
    public partial class Organisations : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            // ListOrganisations enforces the platform-administrator check (and records denials).
            OrganisationsGrid.DataSource = App.Platform.ListOrganisations();
            OrganisationsGrid.DataBind();
            if (!IsPostBack) BindEnum<OrganisationKind>(Kind);
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Platform.CreateOrganisation(Name.Text, SelectedEnum<OrganisationKind>(Kind), Jurisdiction.Text,
                    AdminEmail.Text, AdminDisplayName.Text, AdminPassword.Text)))
            {
                RedirectWithStatus("/Admin/Organisations", "created");
            }
        }
    }
}
