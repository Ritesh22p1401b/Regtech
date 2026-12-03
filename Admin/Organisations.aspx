<%@ Page Title="Organisations" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Organisations.aspx.cs" Inherits="Regtech.Admin.Organisations" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Organisations</h2>
    <p class="text-muted">Platform administration provisions tenants. It gives no access to any organisation's entities or engagements.</p>

    <asp:GridView runat="server" ID="OrganisationsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.OrganisationSummary" EmptyDataText="No organisations yet.">
        <Columns>
            <asp:BoundField DataField="Name" HeaderText="Name" />
            <asp:TemplateField HeaderText="Type"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Kind) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="JurisdictionCode" HeaderText="Jurisdiction" />
            <asp:BoundField DataField="ActiveMemberCount" HeaderText="Active members" />
            <asp:CheckBoxField DataField="IsActive" HeaderText="Active" />
        </Columns>
    </asp:GridView>

    <h3 class="mt-4">Create organisation</h3>
    <asp:Panel runat="server" DefaultButton="CreateButton" CssClass="row g-3 col-md-8">
        <div class="col-md-8">
            <asp:Label runat="server" AssociatedControlID="Name" CssClass="form-label">Organisation name</asp:Label>
            <asp:TextBox runat="server" ID="Name" CssClass="form-control" MaxLength="200" />
        </div>
        <div class="col-md-4">
            <asp:Label runat="server" AssociatedControlID="Jurisdiction" CssClass="form-label">Jurisdiction (ISO code)</asp:Label>
            <asp:TextBox runat="server" ID="Jurisdiction" CssClass="form-control" MaxLength="2" Text="IN" />
        </div>
        <div class="col-md-6">
            <asp:Label runat="server" AssociatedControlID="Kind" CssClass="form-label">Type</asp:Label>
            <asp:DropDownList runat="server" ID="Kind" CssClass="form-select" />
        </div>
        <div class="col-12"><strong>First organisation administrator</strong></div>
        <div class="col-md-6">
            <asp:Label runat="server" AssociatedControlID="AdminEmail" CssClass="form-label">Email</asp:Label>
            <asp:TextBox runat="server" ID="AdminEmail" TextMode="Email" CssClass="form-control" MaxLength="256" />
        </div>
        <div class="col-md-6">
            <asp:Label runat="server" AssociatedControlID="AdminDisplayName" CssClass="form-label">Display name</asp:Label>
            <asp:TextBox runat="server" ID="AdminDisplayName" CssClass="form-control" MaxLength="200" />
        </div>
        <div class="col-md-6">
            <asp:Label runat="server" AssociatedControlID="AdminPassword" CssClass="form-label">Initial password (new users only)</asp:Label>
            <asp:TextBox runat="server" ID="AdminPassword" TextMode="Password" CssClass="form-control" autocomplete="new-password" />
        </div>
        <div class="col-12">
            <asp:Button runat="server" ID="CreateButton" Text="Create organisation" CssClass="btn btn-primary" OnClick="Create_Click" />
        </div>
    </asp:Panel>
</asp:Content>
