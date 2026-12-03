using System;
using System.Web.UI.WebControls;
using Regtech.Application.Library;
using Regtech.Code;

namespace Regtech.Admin
{
    public partial class LibraryRoles : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var holders = App.Library.ListLibraryRoleHolders(); // platform administrators only; 404 otherwise

            // Bound on GET only so the Revoke command survives postback; every command redirects (PRG).
            if (!IsPostBack)
            {
                HoldersGrid.DataSource = holders;
                HoldersGrid.DataBind();
                GrantRole.Items.Add(new ListItem(Display.Name(LibraryRoleNames.Librarian), LibraryRoleNames.Librarian));
                GrantRole.Items.Add(new ListItem(Display.Name(LibraryRoleNames.Reviewer), LibraryRoleNames.Reviewer));
            }
        }

        protected void Grant_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.GrantLibraryRole(GrantEmail.Text, GrantRole.SelectedValue)))
            {
                RedirectWithStatus("/Admin/LibraryRoles", "saved");
            }
        }

        protected void Holders_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "Revoke") return;
            var parts = (e.CommandArgument as string ?? "").Split('|');
            if (parts.Length != 2) return;
            if (Execute(() => App.Library.RevokeLibraryRole(parts[0], parts[1])))
            {
                RedirectWithStatus("/Admin/LibraryRoles", "saved");
            }
        }
    }
}
