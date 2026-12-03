using System;
using System.Web;
using Regtech.Code;
using Regtech.WebHost;

namespace Regtech.Account
{
    public partial class Login : ReguAuditPage
    {
        protected override bool AllowAnonymous { get { return true; } }

        protected void SignIn_Click(object sender, EventArgs e)
        {
            var result = App.Account.ValidateCredentials(Email.Text, Password.Text, ReguAuditWeb.AuthenticationType);
            if (result.MfaRequired)
            {
                // Password right, second factor still to come: no auth cookie yet.
                ReguAuditWeb.BeginMfaSignIn(Context, result.UserId);
                Response.Redirect("/Account/Verify?ReturnUrl=" + HttpUtility.UrlEncode(SafeReturnUrl(Request.QueryString["ReturnUrl"])), false);
                Context.ApplicationInstance.CompleteRequest();
                return;
            }
            if (!result.Succeeded)
            {
                // One message for unknown account, wrong password and lockout, so it reveals nothing.
                AddError("The email or password is incorrect, or the account is temporarily locked.");
                return;
            }

            ReguAuditWeb.SignIn(Context, result.Identity);
            Response.Redirect(SafeReturnUrl(Request.QueryString["ReturnUrl"]), false);
            Context.ApplicationInstance.CompleteRequest();
        }

        /// <summary>Only same-site relative paths are followed (prevents open redirects).</summary>
        internal static string SafeReturnUrl(string returnUrl)
        {
            if (string.IsNullOrEmpty(returnUrl) || returnUrl[0] != '/' ||
                returnUrl.StartsWith("//", StringComparison.Ordinal) || returnUrl.IndexOf('\\') >= 0)
            {
                return "/";
            }
            return returnUrl;
        }
    }
}
