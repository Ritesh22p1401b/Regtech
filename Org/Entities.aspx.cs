using System;
using System.Linq;
using Regtech.Code;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;

namespace Regtech.Org
{
    public partial class Entities : ReguAuditPage
    {
        private Guid OrganisationId { get { return QueryId("org"); } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var organisation = App.Organisations.GetOrganisation(OrganisationId);
            OrganisationName.Text = organisation.Name;
            Title = "Entities - " + organisation.Name;

            EntitiesGrid.DataSource = App.Organisations.ListEntities(OrganisationId);
            EntitiesGrid.DataBind();
            if (!IsPostBack) BindEnum<EntityCategory>(Category);

            var mine = App.Organisations.GetMyOrganisations().FirstOrDefault(o => o.OrganisationId == OrganisationId);
            CreatePanel.Visible = mine != null && mine.Roles.HasAny(OrganisationRole.OrganisationAdministrator);
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            Guid entityId = Guid.Empty;
            if (Execute(() => entityId = App.Organisations.CreateEntity(OrganisationId, LegalName.Text, ShortName.Text,
                    SelectedEnum<EntityCategory>(Category), Jurisdiction.Text, RegistrationReference.Text)))
            {
                RedirectWithStatus("/Org/Entity?id=" + entityId, "created");
            }
        }
    }
}
