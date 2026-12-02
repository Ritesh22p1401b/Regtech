<%@ Page Title="Workpapers" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Workpapers.aspx.cs" Inherits="Regtech.Engagements.WorkpapersPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Engagement" /></p>
    <h2>Workpapers <small class="text-muted"><asp:Literal runat="server" ID="EngagementText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted"><asp:Literal runat="server" ID="ApplicabilityText" Mode="Encode" /></p>

    <asp:GridView runat="server" ID="WorkpapersGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No workpapers yet.">
        <Columns>
            <asp:TemplateField HeaderText="#"><ItemTemplate><a href='<%#: "/Engagements/Workpaper?id=" + Eval("Id") %>'><%#: "WP-" + Eval("Number") %></a></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Title" HeaderText="Title" />
            <asp:BoundField DataField="Procedure" HeaderText="Procedure" />
            <asp:BoundField DataField="Unit" HeaderText="Branch / unit" />
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Status")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Outcome"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Outcome")) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Items" HeaderText="Items" />
            <asp:TemplateField HeaderText="Exceptions (open)"><ItemTemplate><%#: Eval("Exceptions") + " (" + Eval("OpenExceptions") + ")" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Prepared / reviewed"><ItemTemplate><span class="small"><%#: Eval("PreparedBy") %><br /><%#: Eval("ReviewedBy") %></span></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="CreatePanel" CssClass="card card-body">
        <h3 class="h5">New workpaper</h3>
        <p class="small"><asp:Literal runat="server" ID="NoProceduresText" Mode="Encode" /></p>
        <div class="row g-2">
            <div class="col-md-6"><asp:DropDownList runat="server" ID="ProcedureList" CssClass="form-select" /></div>
            <div class="col-md-6"><asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="300" placeholder="Title (defaults to the procedure title)" /></div>
            <div class="col-md-5"><asp:DropDownList runat="server" ID="StepList" CssClass="form-select" /></div>
            <div class="col-md-5"><asp:DropDownList runat="server" ID="UnitList" CssClass="form-select" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Create" CssClass="btn btn-primary" OnClick="Create_Click" /></div>
        </div>
    </asp:Panel>
</asp:Content>
