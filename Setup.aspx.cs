using System;
using Regtech.Application.Common;
using Regtech.Code;
using Regtech.WebHost;

namespace Regtech
{
    /// <summary>
    /// First-run creation of the platform administrator. Three gates, all server-side: the config flag,
    /// a local request, and an empty user table (re-checked inside a serialisable transaction).
    /// When any gate is closed the page answers 404.
    /// </summary>
    public partial class Setup : ReguAuditPage
    {
        protected override bool AllowAnonymous { get { return true; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!ReguAuditWeb.FirstRunSetupEnabled || !Request.IsLocal || !App.Setup.IsFirstRunSetupAvailable())
            {
                throw new AccessDeniedException();
            }
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            if (Password.Text != ConfirmPassword.Text)
            {
                AddError("The password and confirmation do not match.");
                return;
            }
            if (Execute(() => App.Setup.CreateFirstPlatformAdministrator(Email.Text, DisplayName.Text, Password.Text)))
            {
                RedirectWithStatus("/Account/Login", "setup");
            }
        }
    }
}
