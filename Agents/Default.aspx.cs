using System;
using System.Linq;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application.Agents;
using Regtech.Code;
using Regtech.Domain.Agents;

namespace Regtech.Agents
{
    public partial class AgentsWorkspace : ReguAuditPage
    {
        private Guid _engagementId;

        protected void Page_Load(object sender, EventArgs e)
        {
            _engagementId = QueryId("engagement");
            var workspace = App.Agents.GetWorkspace(_engagementId); // team only; 404 otherwise
            BackLink.NavigateUrl = "/Engagements/Detail?id=" + workspace.EngagementId;
            EngagementText.Text = workspace.EngagementReference + " · " + workspace.EngagementTitle;
            StartPanel.Visible = workspace.CanStart;
            CannotStartPanel.Visible = !workspace.CanStart;
            CannotStartText.Text = workspace.CannotStartReason;

            ApprovalsGrid.DataSource = workspace.PendingApprovals;
            ApprovalsGrid.DataBind();
            RunsGrid.DataSource = workspace.Runs;
            RunsGrid.DataBind();
            CatalogueRepeater.DataSource = workspace.Agents;
            CatalogueRepeater.DataBind();

            if (!IsPostBack)
            {
                foreach (var agent in workspace.Agents)
                    AgentList.Items.Add(new ListItem(agent.Name + (agent.Limitation != null ? " (limited)" : ""), ((int)agent.Kind).ToString()));
                foreach (var p in workspace.Profiles)
                    ProfileList.Items.Add(new ListItem(p.Name + " · " + Display.Name(p.ProviderKind) + " · " + p.ModelId + (p.IsDefault ? " (default)" : ""), p.Id.ToString()));
            }
        }

        protected static string ToolList(object item)
        {
            var agent = (AgentCatalogueItem)item;
            return string.Join(", ", agent.Tools.Select(t => t.Name + (t.IsAvailable ? "" : " (Phase " + t.AvailableFromPhase + ")") + (t.IsWrite ? " [approval]" : "")));
        }

        protected void Start_Click(object sender, EventArgs e)
        {
            var input = new StartAgentRunInput
            {
                EngagementId = _engagementId,
                Agent = SelectedEnum<AgentKind>(AgentList),
                Task = TaskBox.Text,
                ProfileId = ParseOptionalGuid(ProfileList.SelectedValue)
            };
            RegisterAsyncTask(new PageAsyncTask(async () =>
            {
                Guid runId = Guid.Empty;
                if (await ExecuteAsync(async () => runId = await App.Agents.StartRunAsync(input)))
                    RedirectWithStatus("/Agents/Run?id=" + runId, "created");
            }));
        }
    }
}
