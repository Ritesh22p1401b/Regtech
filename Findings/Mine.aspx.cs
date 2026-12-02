using System;
using Regtech.Code;

namespace Regtech.Findings
{
    public partial class MyFindingsPage : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            FindingsGrid.DataSource = App.Findings.ListMine(); // only findings issued to the current client contributor
            FindingsGrid.DataBind();
        }
    }
}
