<%@ Page Title="Remediation tracker" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Tracker.aspx.cs" Inherits="Regtech.Findings.RemediationTrackerPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Remediation tracker <small class="text-muted"><asp:Literal runat="server" ID="OrganisationText" Mode="Encode" /></small></h2>
    <p class="small text-muted">Issued findings awaiting a management response and remediation actions not yet closed, across the engagements you can see
        (partners: all engagements of the organisation). Overdue is worked out from today's date and is never stored.</p>
    <asp:Panel runat="server" ID="OrganisationPanel" CssClass="row g-2 mb-3">
        <div class="col-md-5"><asp:DropDownList runat="server" ID="OrganisationList" CssClass="form-select" /></div>
        <div class="col-md-2"><asp:Button runat="server" Text="Show" CssClass="btn btn-outline-primary" OnClick="Show_Click" /></div>
    </asp:Panel>
    <asp:Literal runat="server" ID="NoOrganisationText" Mode="Encode" />
    <asp:GridView runat="server" ID="TrackerGrid" AutoGenerateColumns="false" CssClass="table table-sm align-middle" GridLines="None" EmptyDataText="Nothing outstanding.">
        <Columns>
            <asp:BoundField DataField="EngagementReference" HeaderText="Engagement" />
            <asp:TemplateField HeaderText="Finding"><ItemTemplate><a href='<%#: "/Findings/Finding?id=" + Eval("FindingId") %>'><%#: "OBS-" + Eval("Number") + " " + Eval("Title") %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Rating"><ItemTemplate><%#: Eval("Rating") %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Item" HeaderText="Outstanding" />
            <asp:BoundField DataField="Owner" HeaderText="Owner" NullDisplayText="–" />
            <asp:TemplateField HeaderText="Due"><ItemTemplate><%#: Regtech.Code.Display.Date(Eval("DueDate")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate>
                <%#: Eval("Status") %><%# (bool)Eval("Overdue") ? " <span class=\"badge text-bg-danger\">Overdue</span>" : "" %>
            </ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
