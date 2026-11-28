using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Code;
using Regtech.Domain.Organisations;

namespace Regtech.Org
{
    public partial class Members : ReguAuditPage
    {
        private Guid OrganisationId { get { return QueryId("org"); } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var organisation = App.Organisations.GetOrganisation(OrganisationId);
            OrganisationName.Text = organisation.Name;
            Title = "Members - " + organisation.Name;

            if (!IsPostBack)
            {
                BindRoles(NewRoles, OrganisationRole.None);
                BindGrid();
            }

            // Advisory: only administrators see the forms. The service enforces it regardless.
            var mine = App.Organisations.GetMyOrganisations().FirstOrDefault(o => o.OrganisationId == OrganisationId);
            AddPanel.Visible = mine != null && mine.Roles.HasAny(OrganisationRole.OrganisationAdministrator);
            MembersGrid.Columns[MembersGrid.Columns.Count - 1].Visible = AddPanel.Visible;
        }

        private void BindGrid()
        {
            MembersGrid.DataSource = App.Organisations.ListMembers(OrganisationId);
            MembersGrid.DataBind();
        }

        protected void MembersGrid_SelectedIndexChanged(object sender, EventArgs e)
        {
            var memberId = (Guid)MembersGrid.SelectedDataKey.Value;
            var member = App.Organisations.ListMembers(OrganisationId).FirstOrDefault(m => m.MemberId == memberId);
            if (member == null) return;
            ViewState["EditMemberId"] = memberId;
            EditName.Text = member.DisplayName;
            BindRoles(EditRoles, member.Roles);
            EditActive.Checked = member.IsActive;
            EditPanel.Visible = true;
        }

        protected void SaveMember_Click(object sender, EventArgs e)
        {
            var memberId = ViewState["EditMemberId"] as Guid?;
            if (memberId == null) return;
            if (Execute(() => App.Organisations.UpdateMember(memberId.Value, SelectedRoles(EditRoles), EditActive.Checked)))
            {
                RedirectWithStatus("/Org/Members?org=" + OrganisationId, "saved");
            }
            else
            {
                EditPanel.Visible = true;
            }
        }

        protected void Add_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Organisations.AddMember(OrganisationId, Email.Text, DisplayName.Text, InitialPassword.Text, SelectedRoles(NewRoles))))
            {
                RedirectWithStatus("/Org/Members?org=" + OrganisationId, "created");
            }
        }

        private static void BindRoles(CheckBoxList list, OrganisationRole selected)
        {
            list.Items.Clear();
            foreach (OrganisationRole role in Enum.GetValues(typeof(OrganisationRole)))
            {
                if (role == OrganisationRole.None) continue;
                list.Items.Add(new ListItem(" " + Display.Name(role), ((int)role).ToString()) { Selected = (selected & role) != 0 });
            }
        }

        private static OrganisationRole SelectedRoles(CheckBoxList list)
        {
            var roles = OrganisationRole.None;
            foreach (ListItem item in list.Items)
            {
                int value;
                if (item.Selected && int.TryParse(item.Value, out value)) roles |= (OrganisationRole)value;
            }
            return roles;
        }
    }
}
