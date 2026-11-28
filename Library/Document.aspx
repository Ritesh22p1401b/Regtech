<%@ Page Title="Regulatory document" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Document.aspx.cs" Inherits="Regtech.Library.Document" %>
<%@ Register Src="~/Library/DocumentForm.ascx" TagPrefix="ra" TagName="DocumentForm" %>
<%@ Register Src="~/Library/VersionForm.ascx" TagPrefix="ra" TagName="VersionForm" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Library/">&larr; Regulatory library</a></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /></h2>
    <dl class="row">
        <dt class="col-sm-3">Issuer</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="IssuerText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Type</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="TypeText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Reference</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ReferenceText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Jurisdiction</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="JurisdictionText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Issued on</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="IssuedText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Repeal</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RepealText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Librarian notes</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="NotesText" Mode="Encode" /></dd>
    </dl>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <h3>Versions</h3>
    <asp:GridView runat="server" ID="VersionsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.VersionSummary" EmptyDataText="No versions yet.">
        <Columns>
            <asp:TemplateField HeaderText="Version"><ItemTemplate><a href="/Library/Version?id=<%#: Item.Id %>"><%#: Item.VersionLabel %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Record"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Status) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Effective"><ItemTemplate><%#: Regtech.Code.Display.Date(Item.EffectiveFrom) %> &ndash; <%#: Item.EffectiveTo.HasValue ? Regtech.Code.Display.Date(Item.EffectiveTo) : "open" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status today"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.StatusToday) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Stated scope"><ItemTemplate><%#: Regtech.Code.Display.List(Item.Categories, "Not recorded") %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Clauses (verified)"><ItemTemplate><%#: Item.ClauseCount %> (<%#: Item.VerifiedClauseCount %>)</ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="ApprovedObligationCount" HeaderText="Approved obligations" />
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="AddVersionPanel" CssClass="col-md-10 mb-4" DefaultButton="AddVersionButton">
        <h4>Add version</h4>
        <ra:VersionForm runat="server" ID="NewVersionFields" />
        <asp:Button runat="server" ID="AddVersionButton" Text="Add version" CssClass="btn btn-primary mt-3" OnClick="AddVersion_Click" />
    </asp:Panel>

    <asp:Panel runat="server" ID="EditPanel" CssClass="col-md-10 mb-4" DefaultButton="SaveButton">
        <h4>Edit document</h4>
        <ra:DocumentForm runat="server" ID="DocumentFields" />
        <asp:Button runat="server" ID="SaveButton" Text="Save" CssClass="btn btn-primary mt-3" OnClick="Save_Click" />
    </asp:Panel>

    <asp:Panel runat="server" ID="RepealPanel" CssClass="col-md-10 mb-4" DefaultButton="RepealButton">
        <h4>Record repeal (reviewer)</h4>
        <p class="text-muted">Record only what the repealing instrument states. The document stops applying from the repeal date.</p>
        <div class="row g-3">
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="RepealedOn" CssClass="form-label">Repealed with effect from</asp:Label>
                <asp:TextBox runat="server" ID="RepealedOn" TextMode="Date" CssClass="form-control" />
            </div>
            <div class="col-md-9">
                <asp:Label runat="server" AssociatedControlID="RepealReference" CssClass="form-label">Repealing instrument reference</asp:Label>
                <asp:TextBox runat="server" ID="RepealReference" CssClass="form-control" MaxLength="300" />
            </div>
            <div class="col-12">
                <asp:Label runat="server" AssociatedControlID="RepealSourceUrl" CssClass="form-label">Repealing instrument official link</asp:Label>
                <asp:TextBox runat="server" ID="RepealSourceUrl" CssClass="form-control" MaxLength="1000" />
            </div>
        </div>
        <asp:Button runat="server" ID="RepealButton" Text="Record repeal" CssClass="btn btn-outline-danger mt-3" OnClick="Repeal_Click" />
    </asp:Panel>
</asp:Content>
