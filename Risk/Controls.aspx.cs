using System;
using System.Web.UI.WebControls;
using Regtech.Application.Risk;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Risk
{
    public partial class ControlLibraryPage : ReguAuditPage
    {
        private Guid _entityId;
        protected bool CanApprove;

        protected void Page_Load(object sender, EventArgs e)
        {
            _entityId = QueryId("entity");
            var v = App.Risk.GetControls(_entityId); // members only; 404 otherwise
            CanApprove = v.Header.Permissions.CanApprove;
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Risk/?entity=" + _entityId;
            EntityText.Text = v.Header.EntityName;
            EmptyText.Text = v.Controls.Count == 0 ? "No controls yet." : null;
            AddPanel.Visible = v.Header.Permissions.CanPrepare;
            if (!IsPostBack)
            {
                // Bound only on first load so the row commands fire on postback.
                ControlsRepeater.DataSource = v.Controls;
                ControlsRepeater.DataBind();
                BindEnum<ControlType>(TypeList);
                BindEnum<ControlNature>(NatureList);
            }
        }

        protected void Controls_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var id)) return;
            var rv = RowVersionFromString(((HiddenField)e.Item.FindControl("ControlRowVersion")).Value);
            var ok = e.CommandName == "Approve" ? Execute(() => App.Risk.ApproveControl(id, rv))
                   : e.CommandName == "Retire" && Execute(() => App.Risk.RetireControl(id, rv));
            if (ok) RedirectWithStatus("/Risk/Controls?entity=" + _entityId, "saved");
        }

        protected void Add_Click(object sender, EventArgs e)
        {
            var input = new ControlInput
            {
                Code = CodeBox.Text, Title = TitleBox.Text, Description = DescriptionBox.Text, ControlType = SelectedEnum<ControlType>(TypeList),
                Nature = SelectedEnum<ControlNature>(NatureList), Owner = OwnerBox.Text, Frequency = FrequencyBox.Text, SourceReference = SourceBox.Text
            };
            if (Execute(() => App.Risk.CreateControl(_entityId, input))) RedirectWithStatus("/Risk/Controls?entity=" + _entityId, "created");
        }
    }
}
