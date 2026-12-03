<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="EngagementForm.ascx.cs" Inherits="Regtech.Engagements.EngagementForm" %>
<%-- Shared engagement detail fields, used by New and Detail. --%>
<div class="row g-3">
    <div class="col-md-8">
        <asp:Label runat="server" AssociatedControlID="TitleBox" CssClass="form-label">Title</asp:Label>
        <asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="200" />
    </div>
    <div class="col-md-4">
        <asp:Label runat="server" AssociatedControlID="AuditTypeList" CssClass="form-label">Audit type</asp:Label>
        <asp:DropDownList runat="server" ID="AuditTypeList" CssClass="form-select" />
    </div>
    <div class="col-md-3">
        <asp:Label runat="server" AssociatedControlID="PeriodStart" CssClass="form-label">Period start</asp:Label>
        <asp:TextBox runat="server" ID="PeriodStart" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-md-3">
        <asp:Label runat="server" AssociatedControlID="PeriodEnd" CssClass="form-label">Period end</asp:Label>
        <asp:TextBox runat="server" ID="PeriodEnd" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="Objectives" CssClass="form-label">Objectives</asp:Label>
        <asp:TextBox runat="server" ID="Objectives" TextMode="MultiLine" Rows="3" CssClass="form-control" MaxLength="4000" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="ScopeBox" CssClass="form-label">Scope</asp:Label>
        <asp:TextBox runat="server" ID="ScopeBox" TextMode="MultiLine" Rows="3" CssClass="form-control" MaxLength="4000" />
    </div>
    <div class="col-md-6">
        <asp:Label runat="server" AssociatedControlID="PriorEngagement" CssClass="form-label">Prior engagement in ReguAudit (optional)</asp:Label>
        <asp:DropDownList runat="server" ID="PriorEngagement" CssClass="form-select" />
    </div>
    <div class="col-md-6">
        <asp:Label runat="server" AssociatedControlID="PriorAuditReference" CssClass="form-label">Prior audit reference (optional, e.g. earlier report number)</asp:Label>
        <asp:TextBox runat="server" ID="PriorAuditReference" CssClass="form-control" MaxLength="200" />
    </div>
</div>
