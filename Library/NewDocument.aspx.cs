using System;
using Regtech.Application.Common;
using Regtech.Code;

namespace Regtech.Library
{
    public partial class NewDocument : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            // Advisory: the service re-checks the librarian role on create.
            if (!App.Library.GetPermissions().CanEdit) throw new AccessDeniedException();
            if (!IsPostBack) DocumentFields.Initialise();
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Library.CreateDocument(DocumentFields.Read())))
            {
                RedirectWithStatus("/Library/Document?id=" + id, "created");
            }
        }
    }
}
