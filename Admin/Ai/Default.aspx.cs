using System;
using System.Linq;
using Regtech.Application.Ai;
using Regtech.Code;
using Regtech.Domain.Ai;

namespace Regtech.Admin
{
    public partial class AiProviders : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var adapters = App.Ai.ListAdapters(); // platform administrators only; 404 otherwise
            if (!IsPostBack)
            {
                AdaptersGrid.DataSource = adapters;
                AdaptersGrid.DataBind();
                ConnectionsGrid.DataSource = App.Ai.ListConnections();
                ConnectionsGrid.DataBind();
                ProfilesGrid.DataSource = App.Ai.ListProfiles();
                ProfilesGrid.DataBind();
                BindEnum<AiProviderKind>(ConnectionKind);
            }
        }

        protected void Create_Click(object sender, EventArgs e)
        {
            var kind = SelectedEnum<AiProviderKind>(ConnectionKind);
            var schemes = AiRules.AllowedAuthSchemes(kind);
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Ai.CreateConnection(new AiConnectionInput
            {
                Name = ConnectionName.Text,
                Kind = kind,
                AuthScheme = schemes.Count > 0 ? schemes.First() : AiAuthScheme.None,
                Enabled = true
            })))
            {
                RedirectWithStatus("/Admin/Ai/Connection?id=" + id, "created");
            }
        }
    }
}
