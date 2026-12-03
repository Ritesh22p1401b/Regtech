using System;
using Regtech.Code;
using Regtech.WebHost;

namespace Regtech.Account
{
    /// <summary>Sign-out is a POST (button), so another site cannot sign users out with a link.</summary>
    public partial class Logout : ReguAuditPage
    {
        protected override bool AllowWithoutMfa { get { return true; } }

        protected void SignOut_Click(object sender, EventArgs e)
        {
            App.Account.RecordSignOut();
            ReguAuditWeb.SignOut(Context);
            RedirectWithStatus("/Account/Login", "signedout");
        }
    }
}
