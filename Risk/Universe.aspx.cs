using System;
using System.Web.UI.WebControls;
using Regtech.Application.Risk;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Risk
{
    public partial class UniversePage : ReguAuditPage
    {
        private Guid _entityId;

        protected void Page_Load(object sender, EventArgs e)
        {
            _entityId = QueryId("entity");
            var v = App.Risk.GetUniverse(_entityId); // members only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Risk/?entity=" + _entityId;
            EntityText.Text = v.Header.EntityName;
            ItemsGrid.DataSource = v.Items;
            ItemsGrid.DataBind();
            AddPanel.Visible = v.Header.Permissions.CanPrepare;
            AddUnitsButton.Text = "Add all branches and units not yet listed (" + v.UnitsNotInUniverse + ")";
            AddUnitsButton.Enabled = v.UnitsNotInUniverse > 0;
            if (!IsPostBack)
            {
                BindEnum<UniverseItemKind>(KindList);
                UnitList.Items.Add(new ListItem("None (entity-wide)", ""));
                foreach (var u in v.Units) UnitList.Items.Add(new ListItem(u.Code + " " + u.Name, u.Id.ToString()));
            }
        }

        protected void Add_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            var input = new UniverseItemInput
            {
                Kind = SelectedEnum<UniverseItemKind>(KindList), Code = CodeBox.Text, Name = NameBox.Text, Description = DescriptionBox.Text,
                RiskOwner = OwnerBox.Text, BusinessUnitId = ParseOptionalGuid(UnitList.SelectedValue)
            };
            if (Execute(() => id = App.Risk.CreateUniverseItem(_entityId, input))) RedirectWithStatus("/Risk/Item?id=" + id, "created");
        }

        protected void AddUnits_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Risk.AddUnitsToUniverse(_entityId))) RedirectWithStatus("/Risk/Universe?entity=" + _entityId, "saved");
        }
    }
}
