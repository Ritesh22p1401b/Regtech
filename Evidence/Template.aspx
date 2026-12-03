<%@ Page Title="Evidence checklist" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Template.aspx.cs" Inherits="Regtech.Evidence.Template" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; All checklists" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /></h2>
    <p><span class="badge bg-secondary"><asp:Literal runat="server" ID="StateText" Mode="Encode" /></span></p>
    <p class="text-muted"><asp:Literal runat="server" ID="DescriptionText" Mode="Encode" /></p>

    <asp:GridView runat="server" ID="ItemsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Evidence.ChecklistItemView" EmptyDataText="No items yet.">
        <Columns>
            <asp:TemplateField HeaderText="#"><ItemTemplate><%#: Item.Sequence %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Category"><ItemTemplate><%#: Item.Category %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Request"><ItemTemplate><%#: Item.Title %><div class="small text-muted"><%#: Item.Description %></div></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Class"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.DefaultConfidentiality) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="ManagePanel">
        <div class="card card-body mb-4">
            <h3 class="h5">Add an item</h3>
            <div class="row g-3">
                <div class="col-md-3">
                    <asp:Label runat="server" AssociatedControlID="ItemCategory" CssClass="form-label">Category</asp:Label>
                    <asp:TextBox runat="server" ID="ItemCategory" CssClass="form-control" MaxLength="100" />
                </div>
                <div class="col-md-5">
                    <asp:Label runat="server" AssociatedControlID="ItemTitle" CssClass="form-label">What to request</asp:Label>
                    <asp:TextBox runat="server" ID="ItemTitle" CssClass="form-control" MaxLength="300" />
                </div>
                <div class="col-md-2">
                    <asp:Label runat="server" AssociatedControlID="ItemConfidentiality" CssClass="form-label">Confidentiality</asp:Label>
                    <asp:DropDownList runat="server" ID="ItemConfidentiality" CssClass="form-select" />
                </div>
                <div class="col-12">
                    <asp:Label runat="server" AssociatedControlID="ItemDescription" CssClass="form-label">Details</asp:Label>
                    <asp:TextBox runat="server" ID="ItemDescription" CssClass="form-control" MaxLength="2000" />
                </div>
            </div>
            <div><asp:Button runat="server" ID="AddItemButton" Text="Add item" CssClass="btn btn-primary mt-3" OnClick="AddItem_Click" /></div>
        </div>
        <div class="card card-body mb-4">
            <h3 class="h5">Remove an item</h3>
            <div class="row g-3 align-items-end">
                <div class="col-md-8"><asp:DropDownList runat="server" ID="RemoveList" CssClass="form-select" /></div>
                <div class="col-md-4"><asp:Button runat="server" ID="RemoveButton" Text="Remove" CssClass="btn btn-outline-danger" OnClick="Remove_Click" /></div>
            </div>
        </div>
        <asp:Button runat="server" ID="ToggleActiveButton" CssClass="btn btn-outline-secondary mb-4" OnClick="ToggleActive_Click" />
    </asp:Panel>
</asp:Content>
