using System;
using Regtech.Application.Workpapers;
using Regtech.Code;

namespace Regtech.Audit
{
    public partial class ProceduresPage : ReguAuditPage
    {
        private Guid? _organisationId;

        protected void Page_Load(object sender, EventArgs e)
        {
            var status = Request.QueryString["msg"] == "starter" ? "Starter drafts added. Complete each one before approval." : StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            _organisationId = ParseOptionalGuid(Request.QueryString["org"]);
            if (_organisationId == null)
            {
                OrganisationsGrid.DataSource = App.Workpapers.ListOrganisations();
                OrganisationsGrid.DataBind();
                return;
            }
            var library = App.Workpapers.GetProcedures(_organisationId.Value); // members only; 404 otherwise
            ChoosePanel.Visible = false;
            LibraryPanel.Visible = true;
            OrganisationText.Text = library.OrganisationName;
            DraftPanel.Visible = library.CanDraft;
            ProceduresGrid.DataSource = library.Procedures;
            ProceduresGrid.DataBind();
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            if (_organisationId == null) return;
            var id = Guid.Empty;
            var input = new ProcedureInput { Code = CodeBox.Text, Area = AreaBox.Text, Title = TitleBox.Text };
            if (Execute(() => id = App.Workpapers.CreateProcedure(_organisationId.Value, input)))
                RedirectWithStatus("/Audit/Procedure?id=" + id, "created");
        }

        protected void Starter_Click(object sender, EventArgs e)
        {
            if (_organisationId == null) return;
            if (Execute(() => App.Workpapers.AddConcurrentAuditStarter(_organisationId.Value)))
                RedirectWithStatus("/Audit/Procedures?org=" + _organisationId, "starter");
        }
    }
}
