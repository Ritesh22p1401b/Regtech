using System;
using Regtech.Code;

namespace Regtech.Admin
{
    public partial class AiLogs : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            LogsGrid.DataSource = App.Ai.ListLogs(200); // platform administrators only; 404 otherwise
            LogsGrid.DataBind();
        }
    }
}
