using System;
using Regtech.Code;

namespace Regtech.Evidence
{
    public partial class Templates : ReguAuditPage
    {
        private Guid OrganisationId { get { return QueryId("org"); } }

        protected void Page_Load(object sender, EventArgs e)
        {
            TemplatesGrid.DataSource = App.Evidence.ListTemplates(OrganisationId); // 404 for non-members
            TemplatesGrid.DataBind();
            ManagePanel.Visible = App.Evidence.CanManageTemplates(OrganisationId);
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Evidence.CreateTemplate(OrganisationId, TemplateName.Text, TemplateDescription.Text)))
            {
                RedirectWithStatus("/Evidence/Template?id=" + id, "created");
            }
        }

        protected void Starter_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Evidence.CreateConcurrentAuditStarterTemplate(OrganisationId)))
            {
                RedirectWithStatus("/Evidence/Template?id=" + id, "created");
            }
        }
    }
}
