using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Analytics;
using Regtech.Code;
using Regtech.Domain.Analytics;

namespace Regtech.Analytics
{
    public partial class AnalyticsHomePage : ReguAuditPage
    {
        private Guid _engagementId;

        protected bool CanImport { get; private set; }
        protected bool CanRecordParameters { get; private set; }

        protected void Page_Load(object sender, EventArgs e)
        {
            _engagementId = QueryId("engagement");
            var o = App.Analytics.GetOverview(_engagementId); // team only; 404 otherwise
            CanImport = o.CanImport;
            CanRecordParameters = o.CanRecordParameters;
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Engagements/Detail?id=" + _engagementId;
            EngagementText.Text = o.EngagementReference + " · " + o.EngagementTitle;
            ImportPanel.Visible = o.CanImport;
            NoFilesText.Text = o.SourceFiles.Count == 0 ? "Upload the extract as engagement evidence first (CSV or XLSX); it is scanned and hashed there." : null;
            ImportsGrid.DataSource = o.Imports;
            ImportsGrid.DataBind();
            RunsGrid.DataSource = o.Runs;
            RunsGrid.DataBind();
            SamplesGrid.DataSource = o.Samples;
            SamplesGrid.DataBind();
            if (!IsPostBack)
            {
                RulesRepeater.DataSource = o.Rules;
                RulesRepeater.DataBind();
                FileList.Items.Add(new ListItem("Choose a file", ""));
                foreach (var f in o.SourceFiles) FileList.Items.Add(new ListItem(f.Text, f.Id.ToString()));
                foreach (var d in DatasetCatalogue.All) DatasetList.Items.Add(new ListItem(d.Name, ((int)d.Type).ToString()));
            }
        }

        protected void CreateImport_Click(object sender, EventArgs e)
        {
            var file = ParseOptionalGuid(FileList.SelectedValue);
            if (file == null) { AddError("Choose an evidence file."); return; }
            var extracted = FormFields.OptionalDate(ExtractedBox.Text);
            if (!string.IsNullOrWhiteSpace(ExtractedBox.Text) && extracted == null) { AddError("The extraction date is not valid."); return; }
            var input = new ImportCreateInput
            {
                EvidenceFileId = file.Value, Dataset = SelectedEnum<DatasetType>(DatasetList), Currency = CurrencyBox.Text, SourceSystem = SourceSystemBox.Text,
                ExtractedOn = extracted, Timezone = TimezoneBox.Text
            };
            var id = Guid.Empty;
            if (Execute(() => id = App.Analytics.CreateImport(_engagementId, input))) RedirectWithStatus("/Analytics/Import?id=" + id, "created");
        }

        protected void Rules_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            var code = Convert.ToString(e.CommandArgument);
            if (e.CommandName == "Run")
            {
                var run = Guid.Empty;
                if (Execute(() => run = App.Analytics.RunRule(_engagementId, code))) RedirectWithStatus("/Analytics/Run?id=" + run, "created");
                return;
            }
            if (e.CommandName != "Save") return;
            var values = new Dictionary<string, string>();
            var parameters = (Repeater)e.Item.FindControl("ParamsRepeater");
            foreach (RepeaterItem item in parameters.Items)
                values[((HiddenField)item.FindControl("KeyField")).Value] = ((TextBox)item.FindControl("ValueBox")).Text;
            var reference = ((TextBox)e.Item.FindControl("SourceBox")).Text;
            if (Execute(() => App.Analytics.SaveParameters(_engagementId, code, values, reference)))
                RedirectWithStatus("/Analytics/?engagement=" + _engagementId, "saved");
        }
    }
}
