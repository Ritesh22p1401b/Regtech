using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Code;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;

namespace Regtech.Org
{
    public partial class Entity : ReguAuditPage
    {
        private Guid EntityId { get { return QueryId("id"); } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var entity = App.Organisations.GetEntity(EntityId);
            EntityName.Text = entity.LegalName;
            Title = entity.LegalName;
            BackLink.NavigateUrl = "/Org/Entities?org=" + entity.OrganisationId;

            var units = App.Organisations.ListUnits(EntityId);
            UnitsGrid.DataSource = units;
            UnitsGrid.DataBind();

            if (!IsPostBack)
            {
                BindEnum<EntityCategory>(Category);
                BindEnum<BusinessUnitType>(UnitType);
                LegalName.Text = entity.LegalName;
                ShortName.Text = entity.ShortName;
                Category.SelectedValue = ((int)entity.Category).ToString();
                Jurisdiction.Text = entity.JurisdictionCode;
                RegistrationReference.Text = entity.RegistrationReference;
                IsActive.Checked = entity.IsActive;
                RowVersionField.Value = RowVersionToString(entity.RowVersion);

                ParentUnit.Items.Clear();
                ParentUnit.Items.Add(new ListItem("(none)", string.Empty));
                foreach (var unit in units.Where(u => u.IsActive))
                {
                    ParentUnit.Items.Add(new ListItem(unit.Code + " - " + unit.Name, unit.Id.ToString()));
                }
            }

            // Advisory display only; the service checks the administrator role on every write.
            var mine = App.Organisations.GetMyOrganisations().FirstOrDefault(o => o.OrganisationId == entity.OrganisationId);
            var isAdmin = mine != null && mine.Roles.HasAny(OrganisationRole.OrganisationAdministrator);
            DetailsPanel.Enabled = isAdmin;
            SaveButton.Visible = isAdmin;
            UnitPanel.Visible = isAdmin;
        }

        protected void Save_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Organisations.UpdateEntity(EntityId, RowVersionFromString(RowVersionField.Value), LegalName.Text,
                    ShortName.Text, SelectedEnum<EntityCategory>(Category), Jurisdiction.Text, RegistrationReference.Text, IsActive.Checked)))
            {
                RedirectWithStatus("/Org/Entity?id=" + EntityId, "saved");
            }
        }

        protected void AddUnit_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Organisations.CreateUnit(EntityId, UnitCode.Text, UnitName.Text, SelectedEnum<BusinessUnitType>(UnitType),
                    ParseOptionalGuid(ParentUnit.SelectedValue), UnitLocation.Text)))
            {
                RedirectWithStatus("/Org/Entity?id=" + EntityId, "created");
            }
        }
    }
}
