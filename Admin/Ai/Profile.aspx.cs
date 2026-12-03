using System;
using System.Globalization;
using System.Linq;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application.Ai;
using Regtech.Code;
using Regtech.Domain.Ai;

namespace Regtech.Admin
{
    public partial class AiProfilePage : ReguAuditPage
    {
        private Guid _id;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var detail = App.Ai.GetProfile(_id); // platform administrators only; 404 otherwise
            HeadingText.Text = detail.Settings.Name;
            ConnectionText.Text = "Connection: " + detail.ConnectionName + " (" + Display.Name(detail.Kind) + ")";
            ConnectionBadge.Text = Server.HtmlEncode(Display.Name(detail.ConnectionState));
            ConnectionBadge.CssClass = Display.AiCss(detail.ConnectionState) + " ms-2";
            BackLink.NavigateUrl = "/Admin/Ai/Connection?id=" + detail.ConnectionId;
            if (!IsPostBack) BindForm(detail);
        }

        private void BindForm(AiProfileDetail detail)
        {
            var s = detail.Settings;
            NameBox.Text = s.Name;
            BindEnum<AiProfilePurpose>(PurposeList);
            PurposeList.SelectedValue = ((int)s.Purpose).ToString();
            ModelBox.Text = s.ModelId;
            MaxInBox.Text = s.MaxInputTokens.ToString(CultureInfo.InvariantCulture);
            MaxOutBox.Text = s.MaxOutputTokens.ToString(CultureInfo.InvariantCulture);
            TimeoutBox.Text = s.TimeoutSeconds.ToString(CultureInfo.InvariantCulture);
            TemperatureBox.Text = s.Temperature.ToString("0.##", CultureInfo.InvariantCulture);
            foreach (var cap in AiRules.CapabilityList.Where(c => (detail.Supported & c) != 0))
                CapabilitiesList.Items.Add(new ListItem(Display.Name(cap), ((int)cap).ToString()) { Selected = (s.Capabilities & cap) != 0 });
            foreach (var cls in AiRules.Classes)
                ClassesList.Items.Add(new ListItem(Display.Name(cls), ((int)cls).ToString()) { Selected = (s.AllowedClassifications & cls) != 0 });
            EnabledBox.Checked = s.Enabled;
            DefaultBox.Checked = s.IsDefault;
            RowVersionField.Value = RowVersionToString(detail.RowVersion);
        }

        private static int Number(TextBox box) =>
            int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : -1;

        private static int Flags(CheckBoxList list) =>
            list.Items.Cast<ListItem>().Where(i => i.Selected).Sum(i => int.Parse(i.Value, CultureInfo.InvariantCulture));

        protected void Save_Click(object sender, EventArgs e)
        {
            var input = new AiProfileInput
            {
                Name = NameBox.Text,
                Purpose = SelectedEnum<AiProfilePurpose>(PurposeList),
                ModelId = ModelBox.Text,
                MaxInputTokens = Number(MaxInBox),
                MaxOutputTokens = Number(MaxOutBox),
                TimeoutSeconds = Number(TimeoutBox),
                Temperature = decimal.TryParse(TemperatureBox.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var t) ? t : -1m,
                Capabilities = (AiCapabilities)Flags(CapabilitiesList),
                AllowedClassifications = (AiDataClassifications)Flags(ClassesList),
                Enabled = EnabledBox.Checked,
                IsDefault = DefaultBox.Checked
            };
            if (Execute(() => App.Ai.UpdateProfile(_id, input, RowVersionFromString(RowVersionField.Value))))
                RedirectWithStatus("/Admin/Ai/Profile?id=" + _id, "saved");
        }

        protected void Test_Click(object sender, EventArgs e)
        {
            var prompt = PromptBox.Text;
            RegisterAsyncTask(new PageAsyncTask(async () =>
            {
                AiTestResult result = null;
                if (!await ExecuteAsync(async () => result = await App.Ai.TestProfileAsync(_id, prompt))) return;
                ResultPanel.Visible = true;
                ResultBadge.Text = Server.HtmlEncode(Display.Name(result.Status));
                ResultBadge.CssClass = Display.AiCss(result.Status);
                ResultMeta.Text = "Model " + (result.ModelId ?? "?") + " · " + result.DurationMs + " ms"
                    + (result.InputTokens == null ? "" : " · tokens in/out " + result.InputTokens + "/" + result.OutputTokens)
                    + " · log " + result.LogId;
                ResultText.Text = result.Status == AiExecutionStatus.Succeeded ? result.Text : result.Message;
            }));
        }
    }
}
