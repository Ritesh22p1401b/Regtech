using System;
using System.Web.UI.WebControls;
using Regtech.Code;

namespace Regtech.Admin
{
    /// <summary>Phase 12: users' sign-in security and MFA reset (platform administrators only; the service enforces it).</summary>
    public partial class Users : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var users = App.Platform.ListUsers(); // 404 for anyone else
            if (!IsPostBack)
            {
                UsersGrid.DataSource = users;
                UsersGrid.DataBind();
            }
        }

        protected void Users_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "ResetMfa") return;
            if (Execute(() => App.Platform.ResetMfa(e.CommandArgument as string)))
            {
                RedirectWithStatus("/Admin/Users", "mfareset");
            }
        }
    }
}
