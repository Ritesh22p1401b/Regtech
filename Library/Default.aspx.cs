using System;
using System.Web.UI.WebControls;
using Regtech.Application.Library;
using Regtech.Code;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;

namespace Regtech.Library
{
    public partial class Default : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var permissions = App.Library.GetPermissions();
            CuratorLinks.Visible = permissions.IsLibrarian || permissions.IsReviewer;
            NewDocumentLink.Visible = permissions.CanEdit;
            ImportButton.Visible = permissions.CanEdit;

            if (!IsPostBack)
            {
                BindEnum<Issuer>(IssuerFilter);
                IssuerFilter.Items.Insert(0, new ListItem("Any", ""));
                BindEnum<EntityCategory>(CategoryFilter);
                CategoryFilter.Items.Insert(0, new ListItem("Any", ""));
                AsOf.Text = DateTime.UtcNow.ToString("yyyy-MM-dd");
                Bind();
            }
        }

        protected void Search_Click(object sender, EventArgs e)
        {
            Bind();
        }

        protected void Import_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.ImportStarterCatalogue())) RedirectWithStatus("/Library/", "saved");
        }

        private void Bind()
        {
            var asOf = ParseDate(AsOf.Text);
            ResultsGrid.DataSource = App.Library.Search(new LibrarySearch
            {
                Text = SearchText.Text,
                Issuer = IssuerFilter.SelectedValue.Length == 0 ? (Issuer?)null : SelectedEnum<Issuer>(IssuerFilter),
                Category = CategoryFilter.SelectedValue.Length == 0 ? (EntityCategory?)null : SelectedEnum<EntityCategory>(CategoryFilter),
                AsOf = asOf == default(DateTime) ? (DateTime?)null : asOf,
                InForceOnly = InForceOnly.Checked
            });
            ResultsGrid.DataBind();
        }
    }
}
