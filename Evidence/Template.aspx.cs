using System;
using System.Web.UI.WebControls;
using Regtech.Code;
using Regtech.Domain.Evidence;

namespace Regtech.Evidence
{
    public partial class Template : ReguAuditPage
    {
        private Guid TemplateId { get { return QueryId("id"); } }
        private string SelfUrl { get { return "/Evidence/Template?id=" + TemplateId; } }
        private bool _active;

        protected void Page_Load(object sender, EventArgs e)
        {
            var t = App.Evidence.GetTemplate(TemplateId); // 404 for non-members
            _active = t.IsActive;
            Title = t.Name;
            BackLink.NavigateUrl = "/Evidence/Templates?org=" + t.OrganisationId;
            Heading.Text = t.Name;
            StateText.Text = t.IsActive ? "Active" : "Inactive";
            DescriptionText.Text = t.Description;
            ItemsGrid.DataSource = t.Items;
            ItemsGrid.DataBind();

            ManagePanel.Visible = t.CanManage;
            ToggleActiveButton.Text = t.IsActive ? "Deactivate checklist" : "Activate checklist";
            if (!IsPostBack)
            {
                BindEnum(ItemConfidentiality, new[] { ConfidentialityClass.Internal, ConfidentialityClass.Confidential, ConfidentialityClass.Restricted });
                ItemConfidentiality.SelectedValue = ((int)ConfidentialityClass.Confidential).ToString();
                RemoveList.Items.Clear();
                foreach (var i in t.Items) RemoveList.Items.Add(new ListItem(i.Sequence + ". " + i.Category + ": " + i.Title, i.Id.ToString()));
                RemoveButton.Enabled = t.Items.Count > 0;
            }
        }

        protected void AddItem_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Evidence.AddTemplateItem(TemplateId, ItemCategory.Text, ItemTitle.Text, ItemDescription.Text,
                SelectedEnum<ConfidentialityClass>(ItemConfidentiality))))
            {
                RedirectWithStatus(SelfUrl, "created");
            }
        }

        protected void Remove_Click(object sender, EventArgs e)
        {
            var id = ParseOptionalGuid(RemoveList.SelectedValue);
            if (!id.HasValue)
            {
                AddError("Choose an item.");
                return;
            }
            if (Execute(() => App.Evidence.RemoveTemplateItem(id.Value))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void ToggleActive_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Evidence.SetTemplateActive(TemplateId, !_active))) RedirectWithStatus(SelfUrl, "saved");
        }
    }
}
