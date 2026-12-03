using System;
using System.Linq;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application.Ai;
using Regtech.Code;
using Regtech.Domain.Ai;

namespace Regtech.Admin
{
    public partial class AiConnectionPage : ReguAuditPage
    {
        private Guid _id;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var detail = App.Ai.GetConnection(_id); // platform administrators only; 404 otherwise
            if (!IsPostBack)
            {
                BindForm(detail);
                BindEnum<AiProfilePurpose>(ProfilePurpose);
            }
            BindStatus(detail);
        }

        private void BindForm(AiConnectionDetail detail)
        {
            NameBox.Text = detail.Name;
            EndpointBox.Text = detail.Endpoint;
            AuthList.Items.Clear();
            foreach (var scheme in detail.AllowedAuthSchemes) AuthList.Items.Add(new ListItem(Display.Name(scheme), ((int)scheme).ToString()));
            AuthList.SelectedValue = ((int)detail.AuthScheme).ToString();
            HeaderBox.Text = detail.ApiKeyHeaderName;
            EnabledBox.Checked = detail.Enabled;
            RowVersionField.Value = RowVersionToString(detail.RowVersion);
            ProfilesGrid.DataSource = detail.Profiles;
            ProfilesGrid.DataBind();
        }

        private void BindStatus(AiConnectionDetail detail)
        {
            HeadingText.Text = detail.Name;
            KindText.Text = Display.Name(detail.Kind) + " · implements: " + Display.Flags(detail.Supported);
            StateBadge.Text = Server.HtmlEncode(Display.Name(detail.State));
            StateBadge.CssClass = Display.AiCss(detail.State);
            MissingPanel.Visible = detail.MissingConfiguration != null && detail.Enabled;
            MissingText.Text = detail.MissingConfiguration;
            GeminiNote.Visible = detail.Kind == AiProviderKind.Gemini;
            CustomNote.Visible = detail.Kind == AiProviderKind.CustomHttps;
            EndpointHint.Text = EndpointHintFor(detail.Kind);
            EndpointBox.Enabled = detail.Kind != AiProviderKind.Fake;

            SecretPanel.Visible = detail.AllowedAuthSchemes.Any(AiRules.NeedsSecret);
            SecretStatusText.Text = detail.SecretStatus;
            SecretSetText.Text = detail.SecretSetUtc == null ? "" : " (set " + Display.DateTimeUtc(detail.SecretSetUtc) + " UTC by " + detail.SecretSetBy + ")";
            EnvVarText.Text = detail.SecretEnvironmentVariable;
            ClearSecretButton.Visible = detail.SecretSetUtc != null;

            HealthWhenText.Text = detail.LastHealthUtc == null ? "never" : Display.DateTimeUtc(detail.LastHealthUtc) + " UTC";
            HealthDetailText.Text = detail.LastHealthDetail;
        }

        private static string EndpointHintFor(AiProviderKind kind)
        {
            switch (kind)
            {
                case AiProviderKind.Gemini: return "Leave empty to use the SDK's default Gemini API endpoint.";
                case AiProviderKind.Ollama: return "Leave empty for " + AiRules.DefaultOllamaEndpoint + ". A remote Ollama must be behind HTTPS with a bearer token.";
                case AiProviderKind.OpenAiCompatible: return "The base URL that serves /models, /chat/completions and /embeddings, for example https://models.example.test/v1.";
                case AiProviderKind.CustomHttps: return "The HTTPS base URL of the custom model service (contract v1).";
                default: return "The offline fake provider has no endpoint.";
            }
        }

        private AiConnectionInput ReadForm() => new AiConnectionInput
        {
            Name = NameBox.Text,
            Endpoint = EndpointBox.Text,
            AuthScheme = SelectedEnum<AiAuthScheme>(AuthList),
            ApiKeyHeaderName = HeaderBox.Text,
            Enabled = EnabledBox.Checked
        };

        protected void Save_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Ai.UpdateConnection(_id, ReadForm(), RowVersionFromString(RowVersionField.Value))))
                RedirectWithStatus("/Admin/Ai/Connection?id=" + _id, "saved");
        }

        protected void SetSecret_Click(object sender, EventArgs e)
        {
            var value = SecretBox.Text;
            SecretBox.Text = string.Empty;
            if (Execute(() => App.Ai.SetSecret(_id, value)))
                RedirectWithStatus("/Admin/Ai/Connection?id=" + _id, "secret");
        }

        protected void ClearSecret_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Ai.ClearSecret(_id)))
                RedirectWithStatus("/Admin/Ai/Connection?id=" + _id, "secret");
        }

        protected void Health_Click(object sender, EventArgs e)
        {
            RegisterAsyncTask(new PageAsyncTask(async () =>
            {
                AiHealthView result = null;
                if (await ExecuteAsync(async () => result = await App.Ai.CheckHealthAsync(_id)))
                {
                    BindStatus(App.Ai.GetConnection(_id));
                    HealthDetailText.Text = Display.Name(result.State) + ": " + result.Detail;
                    ModelsPanel.Visible = result.Models.Count > 0;
                    ModelsList.DataSource = result.Models;
                    ModelsList.DataBind();
                }
            }));
        }

        protected void AddProfile_Click(object sender, EventArgs e)
        {
            var purpose = SelectedEnum<AiProfilePurpose>(ProfilePurpose);
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Ai.CreateProfile(_id, new AiProfileInput
            {
                Name = ProfileName.Text,
                Purpose = purpose,
                ModelId = ProfileModel.Text,
                Capabilities = AiRules.BaseCapability(purpose)
            })))
            {
                RedirectWithStatus("/Admin/Ai/Profile?id=" + id, "created");
            }
        }
    }
}
