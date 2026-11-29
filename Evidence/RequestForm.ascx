<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="RequestForm.ascx.cs" Inherits="Regtech.Evidence.RequestForm" %>
<%-- Shared evidence request fields, used by the workspace (new request) and the request page (edit). --%>
<div class="row g-3">
    <div class="col-md-4">
        <asp:Label runat="server" AssociatedControlID="Category" CssClass="form-label">Checklist category</asp:Label>
        <asp:TextBox runat="server" ID="Category" CssClass="form-control" MaxLength="100" placeholder="e.g. Cash" />
    </div>
    <div class="col-md-8">
        <asp:Label runat="server" AssociatedControlID="RequestTitle" CssClass="form-label">What is requested</asp:Label>
        <asp:TextBox runat="server" ID="RequestTitle" CssClass="form-control" MaxLength="300" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="Description" CssClass="form-label">Details for the person providing it</asp:Label>
        <asp:TextBox runat="server" ID="Description" CssClass="form-control" TextMode="MultiLine" Rows="2" MaxLength="2000" />
    </div>
    <div class="col-md-4">
        <asp:Label runat="server" AssociatedControlID="BranchList" CssClass="form-label">Branch / unit (in scope)</asp:Label>
        <asp:DropDownList runat="server" ID="BranchList" CssClass="form-select" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="PeriodFrom" CssClass="form-label">Period from</asp:Label>
        <asp:TextBox runat="server" ID="PeriodFrom" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="PeriodTo" CssClass="form-label">Period to</asp:Label>
        <asp:TextBox runat="server" ID="PeriodTo" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="DueDate" CssClass="form-label">Due date</asp:Label>
        <asp:TextBox runat="server" ID="DueDate" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="ConfidentialityList" CssClass="form-label">Confidentiality</asp:Label>
        <asp:DropDownList runat="server" ID="ConfidentialityList" CssClass="form-select" />
    </div>
    <div class="col-md-6">
        <asp:Label runat="server" AssociatedControlID="ClientList" CssClass="form-label">Client contributor who can upload</asp:Label>
        <asp:DropDownList runat="server" ID="ClientList" CssClass="form-select" />
    </div>
</div>
