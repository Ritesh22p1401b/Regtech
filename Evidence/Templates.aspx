<%@ Page Title="Evidence checklists" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Templates.aspx.cs" Inherits="Regtech.Evidence.Templates" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Evidence request checklists</h2>
    <p class="text-muted">Reusable lists of evidence requests for this organisation. Applying a checklist to an engagement creates unsent requests that the team edits before sending.</p>

    <asp:GridView runat="server" ID="TemplatesGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Evidence.ChecklistTemplateSummary" EmptyDataText="No checklists yet.">
        <Columns>
            <asp:TemplateField HeaderText="Checklist"><ItemTemplate><a href="/Evidence/Template?id=<%#: Item.Id %>"><%#: Item.Name %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Items"><ItemTemplate><%#: Item.ItemCount %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="State"><ItemTemplate><%#: Item.IsActive ? "Active" : "Inactive" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Description"><ItemTemplate><span class="small"><%#: Item.Description %></span></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="ManagePanel">
        <div class="card card-body mb-4">
            <h3 class="h5">New checklist</h3>
            <div class="row g-3">
                <div class="col-md-4">
                    <asp:Label runat="server" AssociatedControlID="TemplateName" CssClass="form-label">Name</asp:Label>
                    <asp:TextBox runat="server" ID="TemplateName" CssClass="form-control" MaxLength="200" />
                </div>
                <div class="col-md-8">
                    <asp:Label runat="server" AssociatedControlID="TemplateDescription" CssClass="form-label">Description</asp:Label>
                    <asp:TextBox runat="server" ID="TemplateDescription" CssClass="form-control" MaxLength="2000" />
                </div>
            </div>
            <div><asp:Button runat="server" ID="CreateButton" Text="Create checklist" CssClass="btn btn-primary mt-3" OnClick="Create_Click" /></div>
        </div>
        <div class="card card-body mb-4">
            <h3 class="h5">Starter checklist: concurrent audit areas</h3>
            <p class="small mb-2">Creates one placeholder item for each of the 14 concurrent-audit areas named in the Commercial Banks Concurrent Audit Directions, 2026 (para 11),
                as summarised in the Phase 0 research. It does not say which documents to request: edit each item, and check the area list against the official text.</p>
            <div><asp:Button runat="server" ID="StarterButton" Text="Create starter checklist" CssClass="btn btn-outline-primary" OnClick="Starter_Click" /></div>
        </div>
    </asp:Panel>
</asp:Content>
