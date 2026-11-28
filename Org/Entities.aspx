<%@ Page Title="Entities" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Entities.aspx.cs" Inherits="Regtech.Org.Entities" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Audited entities of <asp:Literal runat="server" ID="OrganisationName" Mode="Encode" /></h2>

    <asp:GridView runat="server" ID="EntitiesGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.RegulatedEntityView" EmptyDataText="No entities yet.">
        <Columns>
            <asp:TemplateField HeaderText="Legal name">
                <ItemTemplate><a href="/Org/Entity?id=<%#: Item.Id %>"><%#: Item.LegalName %></a></ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="ShortName" HeaderText="Short name" />
            <asp:TemplateField HeaderText="Category"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Category) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="JurisdictionCode" HeaderText="Jurisdiction" />
            <asp:CheckBoxField DataField="IsActive" HeaderText="Active" />
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="CreatePanel" DefaultButton="CreateButton">
        <h3 class="mt-4">Add entity</h3>
        <p class="text-muted">The category is recorded as entered and drives which requirements apply in later phases.
           It is never inferred from the entity's name.</p>
        <div class="row g-3 col-md-9">
            <div class="col-md-8">
                <asp:Label runat="server" AssociatedControlID="LegalName" CssClass="form-label">Legal name</asp:Label>
                <asp:TextBox runat="server" ID="LegalName" CssClass="form-control" MaxLength="300" />
            </div>
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="ShortName" CssClass="form-label">Short name</asp:Label>
                <asp:TextBox runat="server" ID="ShortName" CssClass="form-control" MaxLength="100" />
            </div>
            <div class="col-md-5">
                <asp:Label runat="server" AssociatedControlID="Category" CssClass="form-label">Entity category</asp:Label>
                <asp:DropDownList runat="server" ID="Category" CssClass="form-select" />
            </div>
            <div class="col-md-2">
                <asp:Label runat="server" AssociatedControlID="Jurisdiction" CssClass="form-label">Jurisdiction</asp:Label>
                <asp:TextBox runat="server" ID="Jurisdiction" CssClass="form-control" MaxLength="2" Text="IN" />
            </div>
            <div class="col-md-5">
                <asp:Label runat="server" AssociatedControlID="RegistrationReference" CssClass="form-label">Registration reference (optional)</asp:Label>
                <asp:TextBox runat="server" ID="RegistrationReference" CssClass="form-control" MaxLength="100" />
            </div>
            <div class="col-12">
                <asp:Button runat="server" ID="CreateButton" Text="Add entity" CssClass="btn btn-primary" OnClick="Create_Click" />
            </div>
        </div>
    </asp:Panel>
</asp:Content>
