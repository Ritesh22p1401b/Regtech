using System;
using Regtech.Application.Account;
using Regtech.Code;
using Regtech.WebHost;

namespace Regtech.Account
{
    /// <summary>Authenticator enrolment and removal for the signed-in user (Phase 12, H1).</summary>
    public partial class Mfa : ReguAuditPage
    {
        protected override bool AllowWithoutMfa { get { return true; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack) ShowState();
        }

        private void ShowState()
        {
            var status = App.Account.GetMfaStatus();
            EnabledPanel.Visible = status.Enabled;
            EnrolPanel.Visible = !status.Enabled;
            RequiredNotice.Visible = !status.Enabled && ReguAuditWeb.RequireMfa;
            if (status.Enabled)
            {
                EnabledText.Text = "Multi-factor authentication is on" +
                    (status.EnabledUtc.HasValue ? " (since " + status.EnabledUtc.Value.ToString("yyyy-MM-dd HH:mm") + " UTC)" : "") +
                    ". Recovery codes left: " + status.RecoveryCodesLeft + ".";
            }
            else
            {
                var enrolment = App.Account.GetOrStartMfaEnrolment();
                KeyText.Text = enrolment.Key;
                UriText.Text = enrolment.ProvisioningUri;
            }
        }

        protected void Confirm_Click(object sender, EventArgs e)
        {
            MfaEnrolmentResult result = null;
            if (!Execute(() => result = App.Account.ConfirmMfaEnrolment(ConfirmCode.Text, ReguAuditWeb.AuthenticationType)))
            {
                ShowState();
                return;
            }

            // The security stamp changed: re-issue this session's cookie; other sessions end at their next check.
            ReguAuditWeb.RefreshSignIn(Context, result.Identity);
            RequiredNotice.Visible = false;
            EnrolPanel.Visible = false;
            EnabledPanel.Visible = false;
            CodesPanel.Visible = true;
            RecoveryCodesList.DataSource = result.RecoveryCodes;
            RecoveryCodesList.DataBind();
        }

        protected void Disable_Click(object sender, EventArgs e)
        {
            System.Security.Claims.ClaimsIdentity identity = null;
            if (Execute(() => identity = App.Account.DisableMfa(DisablePassword.Text, DisableCode.Text, ReguAuditWeb.AuthenticationType)))
            {
                ReguAuditWeb.RefreshSignIn(Context, identity);
                RedirectWithStatus("/Account/Mfa", "mfaoff");
                return;
            }
            ShowState();
        }
    }
}
