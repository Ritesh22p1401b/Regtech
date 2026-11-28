using System;
using Regtech.Code;

namespace Regtech.Library
{
    public partial class Review : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var queue = App.Library.GetReviewQueue(); // curators only; 404 otherwise
            VersionCount.Text = queue.Versions.Count.ToString();
            ClauseCount.Text = queue.Clauses.Count.ToString();
            ObligationCount.Text = queue.Obligations.Count.ToString();
            VersionsGrid.DataSource = queue.Versions;
            VersionsGrid.DataBind();
            ClausesGrid.DataSource = queue.Clauses;
            ClausesGrid.DataBind();
            ObligationsGrid.DataSource = queue.Obligations;
            ObligationsGrid.DataBind();
        }
    }
}
