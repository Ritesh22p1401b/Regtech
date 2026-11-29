<%@ Page Title="My evidence requests" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Mine.aspx.cs" Inherits="Regtech.Evidence.Mine" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">My evidence requests</h2>
    <p class="text-muted">Requests the audit team has sent to you as a client contributor. Open a request to upload files.</p>
    <asp:GridView runat="server" ID="RequestsGrid" AutoGenerateColumns="false" CssClass="table table-sm table-striped"
        ItemType="Regtech.Application.Evidence.EvidenceRequestSummary" EmptyDataText="No evidence has been requested from you.">
        <Columns>
            <asp:TemplateField HeaderText="Engagement"><ItemTemplate><%#: Item.EngagementReference %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Request"><ItemTemplate><a href="/Evidence/Request?id=<%#: Item.Id %>"><%#: Item.Reference %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="What"><ItemTemplate><%#: Item.Title %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Branch"><ItemTemplate><%#: Item.BranchName %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Due"><ItemTemplate><%#: Regtech.Code.Display.Date(Item.DueDate) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><span class="badge <%#: Regtech.Code.Display.EvidenceCss(Item.DisplayStatus) %>"><%#: Regtech.Code.Display.Name(Item.DisplayStatus) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Files"><ItemTemplate><%#: Item.FileCount %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
