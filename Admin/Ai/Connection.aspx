<%@ Page Title="AI provider connection" Language="C#" Async="true" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Connection.aspx.cs" Inherits="Regtech.Admin.AiConnectionPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Admin/Ai/">&larr; AI providers</a></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /></h2>
    <p>
        <asp:Label runat="server" ID="StateBadge" />
        <span class="text-muted ms-2"><asp:Literal runat="server" ID="KindText" Mode="Encode" /></span>
    </p>
    <asp:Panel runat="server" ID="MissingPanel" CssClass="alert alert-warning">
        Not configured: <asp:Literal runat="server" ID="MissingText" Mode="Encode" />
    </asp:Panel>
    <asp:Panel runat="server" ID="GeminiNote" CssClass="alert alert-info small">
        Google's data-use terms for the Gemini API depend on the billing tier. Check the current terms before allowing any profile
        on this connection to receive real (non-synthetic) data. Only API-key access to the Gemini API is offered; Vertex AI is not.
    </asp:Panel>
    <asp:Panel runat="server" ID="CustomNote" CssClass="alert alert-info small">
        The custom model must implement the ReguAudit custom-model contract v1 (<code>docs/CUSTOM_LLM_CONTRACT.md</code>):
        <code>GET v1/health</code>, <code>POST v1/chat</code> and optionally <code>POST v1/embeddings</code>, over HTTPS, with a bearer token or a named API-key header.
    </asp:Panel>

    <div class="card card-body mb-4">
        <h3 class="h5">Settings</h3>
        <asp:HiddenField runat="server" ID="RowVersionField" />
        <div class="row g-3">
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="NameBox" CssClass="form-label">Name</asp:Label>
                <asp:TextBox runat="server" ID="NameBox" CssClass="form-control" MaxLength="100" />
            </div>
            <div class="col-md-8">
                <asp:Label runat="server" AssociatedControlID="EndpointBox" CssClass="form-label">Endpoint (base URL)</asp:Label>
                <asp:TextBox runat="server" ID="EndpointBox" CssClass="form-control" MaxLength="500" />
                <div class="form-text"><asp:Literal runat="server" ID="EndpointHint" Mode="Encode" /></div>
            </div>
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="AuthList" CssClass="form-label">Authentication</asp:Label>
                <asp:DropDownList runat="server" ID="AuthList" CssClass="form-select" />
            </div>
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="HeaderBox" CssClass="form-label">API key header name (named-header scheme only)</asp:Label>
                <asp:TextBox runat="server" ID="HeaderBox" CssClass="form-control" MaxLength="64" />
            </div>
            <div class="col-md-4 d-flex align-items-end">
                <asp:CheckBox runat="server" ID="EnabledBox" Text=" Enabled" />
            </div>
        </div>
        <div><asp:Button runat="server" ID="SaveButton" Text="Save settings" CssClass="btn btn-primary mt-3" OnClick="Save_Click" /></div>
    </div>

    <asp:Panel runat="server" ID="SecretPanel" CssClass="card card-body mb-4" DefaultButton="SetSecretButton">
        <h3 class="h5">Credential</h3>
        <p class="mb-1">Status: <strong><asp:Literal runat="server" ID="SecretStatusText" Mode="Encode" /></strong>
            <asp:Literal runat="server" ID="SecretSetText" Mode="Encode" /></p>
        <p class="small text-muted">The value is stored encrypted on this server (Windows DPAPI) and is never shown, logged or written to the database.
            An environment variable <code><asp:Literal runat="server" ID="EnvVarText" Mode="Encode" /></code>, if set, takes precedence.</p>
        <div class="row g-2 align-items-end">
            <div class="col-md-6">
                <asp:Label runat="server" AssociatedControlID="SecretBox" CssClass="form-label">New credential</asp:Label>
                <asp:TextBox runat="server" ID="SecretBox" TextMode="Password" CssClass="form-control" MaxLength="4096" autocomplete="new-password" />
            </div>
            <div class="col-md-6">
                <asp:Button runat="server" ID="SetSecretButton" Text="Set credential" CssClass="btn btn-primary" OnClick="SetSecret_Click" />
                <asp:Button runat="server" ID="ClearSecretButton" Text="Clear credential" CssClass="btn btn-outline-danger ms-2" OnClick="ClearSecret_Click" />
            </div>
        </div>
    </asp:Panel>

    <div class="card card-body mb-4">
        <h3 class="h5">Health</h3>
        <p class="mb-1">Last check: <asp:Literal runat="server" ID="HealthWhenText" Mode="Encode" /></p>
        <p class="small"><asp:Literal runat="server" ID="HealthDetailText" Mode="Encode" /></p>
        <asp:Panel runat="server" ID="ModelsPanel" Visible="false">
            <p class="small mb-1">Models reported by the provider:</p>
            <asp:Repeater runat="server" ID="ModelsList">
                <HeaderTemplate><ul class="small"></HeaderTemplate>
                <ItemTemplate><li><code><%#: Container.DataItem %></code></li></ItemTemplate>
                <FooterTemplate></ul></FooterTemplate>
            </asp:Repeater>
        </asp:Panel>
        <div><asp:Button runat="server" ID="HealthButton" Text="Run health check" CssClass="btn btn-outline-primary" OnClick="Health_Click" /></div>
        <p class="small text-muted mt-2">The check lists the provider's models (no tokens are used where the provider allows it) and is recorded in the execution log.</p>
    </div>

    <h3 class="h5">Model profiles on this connection</h3>
    <asp:GridView runat="server" ID="ProfilesGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Ai.AiProfileSummary" EmptyDataText="No profiles yet.">
        <Columns>
            <asp:TemplateField HeaderText="Profile"><ItemTemplate><a href="/Admin/Ai/Profile?id=<%#: Item.Id %>"><%#: Item.Name %></a><%#: Item.IsDefault ? " (default)" : "" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Purpose"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Purpose) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Model"><ItemTemplate><code><%#: Item.ModelId %></code></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Allowed data"><ItemTemplate><span class="small"><%#: Regtech.Code.Display.Flags(Item.AllowedClassifications) %></span></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" DefaultButton="AddProfileButton" CssClass="card card-body mb-4">
        <h3 class="h5">Add a model profile</h3>
        <p class="small text-muted mb-2">Type the model id exactly as the provider lists it. New profiles may receive only public and synthetic test data.</p>
        <div class="row g-2 align-items-end">
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="ProfileName" CssClass="form-label">Profile name</asp:Label>
                <asp:TextBox runat="server" ID="ProfileName" CssClass="form-control" MaxLength="100" />
            </div>
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="ProfilePurpose" CssClass="form-label">Purpose</asp:Label>
                <asp:DropDownList runat="server" ID="ProfilePurpose" CssClass="form-select" />
            </div>
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="ProfileModel" CssClass="form-label">Model id</asp:Label>
                <asp:TextBox runat="server" ID="ProfileModel" CssClass="form-control" MaxLength="200" />
            </div>
            <div class="col-md-2"><asp:Button runat="server" ID="AddProfileButton" Text="Add profile" CssClass="btn btn-primary" OnClick="AddProfile_Click" /></div>
        </div>
    </asp:Panel>
</asp:Content>
