<%@ Page Title="AI providers" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech.Admin.AiProviders" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Admin/Organisations">&larr; Platform administration</a></p>
    <h2>AI provider gateway</h2>
    <p class="text-muted">Platform-wide model providers and profiles. Every AI call goes through a profile, which limits the data classifications
       it may receive, the capabilities it may use, its token limits and its timeout. Credentials are kept in server-side secret storage,
       never in the database, and are never shown again after they are set. AI output is always a draft for human review.</p>
    <p><a href="/Admin/Ai/Logs">Execution log</a></p>

    <h3 class="h5 mt-4">Adapters</h3>
    <asp:GridView runat="server" ID="AdaptersGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Ai.AiAdapterInfo">
        <Columns>
            <asp:TemplateField HeaderText="Provider"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Kind) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Implemented capabilities"><ItemTemplate><span class="small"><%#: Regtech.Code.Display.Flags(Item.Supported) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Authentication"><ItemTemplate><span class="small"><%#: Regtech.Code.Display.List(Item.AuthSchemes) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Connections"><ItemTemplate><%#: Item.ConnectionCount %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="State"><ItemTemplate><span class="<%#: Regtech.Code.Display.AiCss(Item.State) %>"><%#: Regtech.Code.Display.Name(Item.State) %></span></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <h3 class="h5 mt-4">Connections</h3>
    <asp:GridView runat="server" ID="ConnectionsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Ai.AiConnectionSummary" EmptyDataText="No provider connections yet.">
        <Columns>
            <asp:TemplateField HeaderText="Name"><ItemTemplate><a href="/Admin/Ai/Connection?id=<%#: Item.Id %>"><%#: Item.Name %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Provider"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Kind) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Endpoint"><ItemTemplate><span class="small"><%#: Item.Endpoint ?? "(provider default)" %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="State"><ItemTemplate><span class="<%#: Regtech.Code.Display.AiCss(Item.State) %>"><%#: Regtech.Code.Display.Name(Item.State) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Last check (UTC)"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Item.LastHealthUtc) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Profiles"><ItemTemplate><%#: Item.ProfileCount %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <h3 class="h5 mt-4">Model profiles</h3>
    <asp:GridView runat="server" ID="ProfilesGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Ai.AiProfileSummary" EmptyDataText="No model profiles yet. Open a connection to add one.">
        <Columns>
            <asp:TemplateField HeaderText="Profile"><ItemTemplate><a href="/Admin/Ai/Profile?id=<%#: Item.Id %>"><%#: Item.Name %></a><%#: Item.IsDefault ? " (default)" : "" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Connection"><ItemTemplate><%#: Item.ConnectionName %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Purpose"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Purpose) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Model"><ItemTemplate><code><%#: Item.ModelId %></code></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Allowed data"><ItemTemplate><span class="small"><%#: Regtech.Code.Display.Flags(Item.AllowedClassifications) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="State"><ItemTemplate><%#: Item.Enabled ? "Enabled" : "Disabled" %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" DefaultButton="CreateButton" CssClass="card card-body mb-4">
        <h3 class="h5">Add a connection</h3>
        <p class="small text-muted mb-2">The connection starts as <em>Not configured</em> until its endpoint and credential are set. Nothing is contacted until you run a health check.</p>
        <div class="row g-2 align-items-end">
            <div class="col-md-5">
                <asp:Label runat="server" AssociatedControlID="ConnectionName" CssClass="form-label">Name</asp:Label>
                <asp:TextBox runat="server" ID="ConnectionName" CssClass="form-control" MaxLength="100" />
            </div>
            <div class="col-md-5">
                <asp:Label runat="server" AssociatedControlID="ConnectionKind" CssClass="form-label">Provider</asp:Label>
                <asp:DropDownList runat="server" ID="ConnectionKind" CssClass="form-select" />
            </div>
            <div class="col-md-2"><asp:Button runat="server" ID="CreateButton" Text="Add" CssClass="btn btn-primary" OnClick="Create_Click" /></div>
        </div>
    </asp:Panel>
</asp:Content>
