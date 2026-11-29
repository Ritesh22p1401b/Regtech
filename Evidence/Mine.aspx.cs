using System;
using Regtech.Code;

namespace Regtech.Evidence
{
    /// <summary>Client contributor landing page: only requests sent and assigned to the signed-in user.</summary>
    public partial class Mine : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            RequestsGrid.DataSource = App.Evidence.GetMyRequests();
            RequestsGrid.DataBind();
        }
    }
}
