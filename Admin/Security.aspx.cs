using System;
using Regtech.Code;
using Regtech.WebHost;

namespace Regtech.Admin
{
    /// <summary>Phase 12: security posture and on-demand audit-chain verification (platform administrators only).</summary>
    public partial class Security : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            PostureGrid.DataSource = App.Platform.GetSecurityPosture(ReguAuditWeb.PostureInputs()); // 404 for anyone else
            PostureGrid.DataBind();
        }

        protected void Verify_Click(object sender, EventArgs e)
        {
            var result = App.Platform.VerifyAuditChain();
            ChainResult.Visible = true;
            ChainResultBox.Attributes["class"] = result.Intact ? "alert alert-success" : "alert alert-danger";
            ChainResultText.Text = result.Intact
                ? "Intact: " + result.EventsChecked + " events checked."
                : "BROKEN at event " + result.FirstBrokenEventId + ": " + result.Reason + " Preserve the database and investigate.";
        }
    }
}
