using System;
using Regtech.Code;
using Regtech.WebHost;

namespace Regtech.Account
{
    public partial class ChangePassword : ReguAuditPage
    {
        protected void Change_Click(object sender, EventArgs e)
        {
            if (NewPassword.Text != ConfirmPassword.Text)
            {
                AddError("The new password and confirmation do not match.");
                return;
            }

            if (Execute(() => App.Account.ChangePassword(CurrentPassword.Text, NewPassword.Text)))
            {
                ReguAuditWeb.SignOut(Context);
                RedirectWithStatus("/Account/Login", "password");
            }
        }
    }
}
