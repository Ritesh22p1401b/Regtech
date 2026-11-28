<%@ Page Title="Entity" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Entity.aspx.cs" Inherits="Regtech.Org.Entity" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; All entities" /></p>
    <h2><asp:Literal runat="server" ID="EntityName" Mode="Encode" /></h2>

    <asp:Panel runat="server" ID="DetailsPanel" DefaultButton="SaveButton" CssClass="row g-3 col-md-9 mb-4">
        <asp:HiddenField runat="server" ID="RowVersionField" />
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
            <asp:TextBox runat="server" ID="Jurisdiction" CssClass="form-control" MaxLength="2" />
        </div>
        <div class="col-md-5">
            <asp:Label runat="server" AssociatedControlID="RegistrationReference" CssClass="form-label">Registration reference</asp:Label>
            <asp:TextBox runat="server" ID="RegistrationReference" CssClass="form-control" MaxLength="100" />
        </div>
        <div class="col-12">
            <asp:CheckBox runat="server" ID="IsActive" Text=" Active" />
        </div>
        <div class="col-12">
            <asp:Button runat="server" ID="SaveButton" Text="Save entity" CssClass="btn btn-primary" OnClick="Save_Click" />
        </div>
    </asp:Panel>

    <h3>Branches and business units</h3>
    <asp:GridView runat="server" ID="UnitsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.BusinessUnitView" EmptyDataText="No units yet.">
        <Columns>
            <asp:BoundField DataField="Code" HeaderText="Code" />
            <asp:BoundField DataField="Name" HeaderText="Name" />
            <asp:TemplateField HeaderText="Type"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.UnitType) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="ParentName" HeaderText="Reports to" />
            <asp:BoundField DataField="Location" HeaderText="Location" />
            <asp:CheckBoxField DataField="IsActive" HeaderText="Active" />
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="UnitPanel" DefaultButton="AddUnitButton" CssClass="row g-3 col-md-9">
        <div class="col-md-3">
            <asp:Label runat="server" AssociatedControlID="UnitCode" CssClass="form-label">Code</asp:Label>
            <asp:TextBox runat="server" ID="UnitCode" CssClass="form-control" MaxLength="50" />
        </div>
        <div class="col-md-5">
            <asp:Label runat="server" AssociatedControlID="UnitName" CssClass="form-label">Name</asp:Label>
            <asp:TextBox runat="server" ID="UnitName" CssClass="form-control" MaxLength="200" />
        </div>
        <div class="col-md-4">
            <asp:Label runat="server" AssociatedControlID="UnitType" CssClass="form-label">Type</asp:Label>
            <asp:DropDownList runat="server" ID="UnitType" CssClass="form-select" />
        </div>
        <div class="col-md-5">
            <asp:Label runat="server" AssociatedControlID="ParentUnit" CssClass="form-label">Reports to (optional)</asp:Label>
            <asp:DropDownList runat="server" ID="ParentUnit" CssClass="form-select" />
        </div>
        <div class="col-md-5">
            <asp:Label runat="server" AssociatedControlID="UnitLocation" CssClass="form-label">Location (optional)</asp:Label>
            <asp:TextBox runat="server" ID="UnitLocation" CssClass="form-control" MaxLength="200" />
        </div>
        <div class="col-12">
            <asp:Button runat="server" ID="AddUnitButton" Text="Add unit" CssClass="btn btn-primary" OnClick="AddUnit_Click" />
        </div>
    </asp:Panel>
</asp:Content>
