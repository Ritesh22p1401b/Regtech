using System;
using Regtech.Code;
using Regtech.WebHost;

namespace Regtech.Account
{
    /// <summary>
    /// Second sign-in step (Phase 12, H1). Reachable only with the short-lived pending cookie that the password step issued;
    /// without it the user goes back to the sign-in page.
    /// </summary>
    public partial class Verify : ReguAuditPage
    {
        protected override bool AllowAnonymous { get { return true; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (ReguAuditWeb.PendingMfaUserId(Context) == null)
            {
                Response.Redirect("/Account/Login", false);
                Context.ApplicationInstance.CompleteRequest();
            }
        }

        protected void Verify_Click(object sender, EventArgs e)
        {
            var userId = ReguAuditWeb.PendingMfaUserId(Context);
            if (userId == null)
            {
                AddError("The sign-in has expired. Start again.");
                return;
            }

            var result = App.Account.CompleteMfaSignIn(userId, Code.Text, ReguAuditWeb.AuthenticationType);
            if (!result.Succeeded)
            {
                if (result.LockedOut) ReguAuditWeb.EndMfaSignIn(Context);
                AddError(result.LockedOut
                    ? "The account is temporarily locked. Try again later."
                    : "The code is not valid or has already been used.");
                return;
            }

            ReguAuditWeb.SignIn(Context, result.Identity); // also clears the pending cookie
            Response.Redirect(Login.SafeReturnUrl(Request.QueryString["ReturnUrl"]), false);
            Context.ApplicationInstance.CompleteRequest();
        }
    }
}
