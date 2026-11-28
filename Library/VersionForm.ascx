<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="VersionForm.ascx.cs" Inherits="Regtech.Library.VersionForm" %>
<%-- Shared version fields, used by Document (add version) and Version (edit draft).
     Dates must be those the source itself states; leave unknown dates empty. --%>
<div class="row g-3">
    <div class="col-md-6">
        <asp:Label runat="server" AssociatedControlID="VersionLabel" CssClass="form-label">Version label</asp:Label>
        <asp:TextBox runat="server" ID="VersionLabel" CssClass="form-control" MaxLength="200" placeholder="e.g. As issued, 31 July 2026" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="PublicationDate" CssClass="form-label">Publication date</asp:Label>
        <asp:TextBox runat="server" ID="PublicationDate" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="EffectiveFrom" CssClass="form-label">Effective from</asp:Label>
        <asp:TextBox runat="server" ID="EffectiveFrom" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-md-2">
        <asp:Label runat="server" AssociatedControlID="EffectiveTo" CssClass="form-label">Effective to</asp:Label>
        <asp:TextBox runat="server" ID="EffectiveTo" TextMode="Date" CssClass="form-control" />
    </div>
    <div class="col-md-8">
        <asp:Label runat="server" AssociatedControlID="SourceUrl" CssClass="form-label">Official source link (https, issuer's own site)</asp:Label>
        <asp:TextBox runat="server" ID="SourceUrl" CssClass="form-control" MaxLength="1000" />
    </div>
    <div class="col-md-4">
        <asp:Label runat="server" AssociatedControlID="SupersedesList" CssClass="form-label">Supersedes version</asp:Label>
        <asp:DropDownList runat="server" ID="SupersedesList" CssClass="form-select" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="AmendmentReference" CssClass="form-label">Amending instrument (as stated by the source)</asp:Label>
        <asp:TextBox runat="server" ID="AmendmentReference" CssClass="form-control" MaxLength="300" />
    </div>
    <div class="col-12">
        <asp:Label runat="server" AssociatedControlID="VerificationNote" CssClass="form-label">Verification note (what was checked, and what remains unconfirmed)</asp:Label>
        <asp:TextBox runat="server" ID="VerificationNote" TextMode="MultiLine" Rows="2" CssClass="form-control" MaxLength="4000" />
    </div>
</div>
