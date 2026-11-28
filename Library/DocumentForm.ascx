<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="DocumentForm.ascx.cs" Inherits="Regtech.Library.DocumentForm" %>
<%-- Shared document metadata fields, used by NewDocument and Document. Enter values exactly as the source states them. --%>
<div class="row g-3">
    <div class="col-md-4">
        <asp:Label runat="server" AssociatedControlID="IssuerList" CssClass="form-label">Issuer</asp:Label>
        <asp:DropDownList runat="server" ID="IssuerList" CssClass="form-select" />
    </div>
    <div class="col-md-4">
        <asp:Label runat="server" AssociatedControlID="TypeList" CssClass="form-label">Document type</asp:Label>
        <asp:DropDownList runat="server" ID="TypeList" CssClass="form-select" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="Jurisdiction" CssClass="form-label">Jurisdiction</asp:Label>
        <asp:TextBox runat="server" ID="Jurisdiction" CssClass="form-control" MaxLength="2" Text="IN" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="IssuedOn" CssClass="form-label">Issued on</asp:Label>
        <asp:TextBox runat="server" ID="IssuedOn" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="TitleBox" CssClass="form-label">Title (as on the source)</asp:Label>
        <asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="400" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="ReferenceNumber" CssClass="form-label">Reference number(s)</asp:Label>
        <asp:TextBox runat="server" ID="ReferenceNumber" CssClass="form-control" MaxLength="300" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="Notes" CssClass="form-label">Librarian notes (not source text)</asp:Label>
        <asp:TextBox runat="server" ID="Notes" TextMode="MultiLine" Rows="3" CssClass="form-control" MaxLength="4000" />
    </div>
</div>
