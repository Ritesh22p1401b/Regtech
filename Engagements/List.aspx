<%@ Page Title="Engagements" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="List.aspx.cs" Inherits="Regtech.Engagements.List" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Engagements - <asp:Literal runat="server" ID="OrganisationName" Mode="Encode" /></h2>
    <p class="text-muted">Engagement partners see every engagement in the organisation; others see only engagements whose team they are on.</p>
    <p><asp:HyperLink runat="server" ID="NewLink" CssClass="btn btn-primary" Text="New engagement" /></p>

    <asp:GridView runat="server" ID="EngagementsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.EngagementSummary" EmptyDataText="No engagements to show.">
        <Columns>
            <asp:TemplateField HeaderText="Reference">
                <ItemTemplate><a href="/Engagements/Detail?id=<%#: Item.Id %>"><%#: Item.Reference %></a></ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="Title" HeaderText="Title" />
            <asp:BoundField DataField="EntityName" HeaderText="Entity" />
            <asp:TemplateField HeaderText="Audit type"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.AuditType) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Period"><ItemTemplate><%#: Regtech.Code.Display.Date(Item.PeriodStart) %> to <%#: Regtech.Code.Display.Date(Item.PeriodEnd) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Status) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
