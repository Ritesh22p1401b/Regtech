<%@ Page Title="My audit findings" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Mine.aspx.cs" Inherits="Regtech.Findings.MyFindingsPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">My audit findings</h2>
    <p class="small text-muted">Findings the audit team has issued to you for a management response. Open one to record your response and the remediation actions.</p>
    <asp:GridView runat="server" ID="FindingsGrid" AutoGenerateColumns="false" CssClass="table table-sm align-middle" GridLines="None" EmptyDataText="No findings have been issued to you.">
        <Columns>
            <asp:BoundField DataField="EngagementReference" HeaderText="Engagement" />
            <asp:TemplateField HeaderText="Finding"><ItemTemplate><a href='<%#: "/Findings/Finding?id=" + Eval("Id") %>'><%#: "OBS-" + Eval("Number") + " " + Eval("Title") %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Rating"><ItemTemplate><%#: Eval("Rating") %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Response due"><ItemTemplate>
                <%#: Regtech.Code.Display.Date(Eval("ResponseDueDate")) %><%#: (bool)Eval("HasResponse") ? " (responded)" : "" %>
                <%# (bool)Eval("ResponseOverdue") ? "<span class=\"badge text-bg-danger ms-1\">Overdue</span>" : "" %>
            </ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Open actions"><ItemTemplate>
                <%#: Eval("OpenActions") %><%# (int)Eval("OverdueActions") > 0 ? " <span class=\"badge text-bg-danger\">" + Eval("OverdueActions") + " overdue</span>" : "" %>
            </ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
