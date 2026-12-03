<%@ Page Title="Security posture" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Security.aspx.cs" Inherits="Regtech.Admin.Security" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Admin/Organisations">&larr; Platform administration</a></p>
    <h2>Security posture</h2>
    <p class="text-muted">The effective configuration of this server. Critical items stop a Release deployment from starting
       (<code>ReguAudit.EnforceProductionPosture</code>). See <code>docs/DEPLOYMENT_GUIDE.md</code>.</p>

    <asp:GridView runat="server" ID="PostureGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Platform.PostureItem">
        <Columns>
            <asp:BoundField DataField="Name" HeaderText="Check" />
            <asp:TemplateField HeaderText="Result">
                <ItemTemplate><span class='<%#: Item.Severity == Regtech.Application.Platform.PostureSeverity.Ok ? "text-success" : Item.Severity == Regtech.Application.Platform.PostureSeverity.Critical ? "text-danger fw-bold" : "text-warning" %>'><%#: Item.Severity %></span></ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="Detail" HeaderText="Detail" />
        </Columns>
    </asp:GridView>

    <h3 class="h5 mt-4">Audit trail integrity</h3>
    <p class="text-muted">Recomputes the hash chain of every audit event. The result is itself recorded in the audit trail.</p>
    <asp:PlaceHolder runat="server" ID="ChainResult" Visible="false">
        <div runat="server" id="ChainResultBox" class="alert"><asp:Literal runat="server" ID="ChainResultText" Mode="Encode" /></div>
    </asp:PlaceHolder>
    <asp:Button runat="server" ID="VerifyButton" Text="Verify audit chain now" CssClass="btn btn-outline-primary" OnClick="Verify_Click" />
</asp:Content>
