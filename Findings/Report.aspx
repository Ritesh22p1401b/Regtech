<%@ Page Title="Audit report" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Report.aspx.cs" Inherits="Regtech.Findings.FindingReportPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Findings and reports" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /></h2>
    <asp:Panel runat="server" ID="BannerPanel"><strong><asp:Literal runat="server" ID="BannerText" Mode="Encode" /></strong></asp:Panel>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <asp:Panel runat="server" ID="DraftCard" CssClass="card card-body mb-3">
        <h3 class="h5">Draft</h3>
        <asp:PlaceHolder runat="server" ID="AiSummaryPanel">
            <div class="alert alert-info small">
                <strong>AI draft summary (approved agent proposal). Not the executive summary until the lead or a partner adopts it.</strong>
                <div style="white-space: pre-line" class="mt-1"><asp:Literal runat="server" ID="AiSummaryText" Mode="Encode" /></div>
                <asp:Button runat="server" ID="AdoptButton" Text="Adopt as the executive summary" CssClass="btn btn-sm btn-outline-primary mt-2" OnClick="Adopt_Click" />
            </div>
        </asp:PlaceHolder>
        <label class="form-label">Executive summary</label>
        <asp:TextBox runat="server" ID="SummaryBox" CssClass="form-control" TextMode="MultiLine" Rows="5" />
        <p class="small text-muted mb-2"><asp:Literal runat="server" ID="SummarySourceText" Mode="Encode" /></p>
        <label class="form-label">Limitations</label>
        <asp:TextBox runat="server" ID="LimitationsBox" CssClass="form-control" TextMode="MultiLine" Rows="3" />
        <div class="mt-2">
            <asp:Button runat="server" ID="SaveButton" Text="Save" CssClass="btn btn-primary" OnClick="Save_Click" />
            <asp:Button runat="server" ID="GenerateButton" Text="Generate from the records" CssClass="btn btn-outline-primary ms-2" OnClick="Generate_Click" />
        </div>
        <p class="small text-muted mt-2 mb-0">Saving discards the generated content; generate again before signing. The same records give the same content and hash on the same day.</p>
    </asp:Panel>

    <asp:Panel runat="server" ID="SignCard" CssClass="card card-body mb-3">
        <h3 class="h5">Sign-off</h3>
        <asp:BulletedList runat="server" ID="SignProblemsList" CssClass="text-warning small" />
        <p class="small"><asp:Literal runat="server" ID="SignText" Mode="Encode" /></p>
        <asp:Panel runat="server" ID="SignPanel" CssClass="row g-2">
            <div class="col-md-12"><asp:CheckBox runat="server" ID="AcknowledgeBox" Text=" I have read the unresolved items in the last section and sign with them disclosed" /></div>
            <div class="col-md-9"><asp:TextBox runat="server" ID="SignNoteBox" CssClass="form-control" MaxLength="2000" placeholder="Sign-off note" /></div>
            <div class="col-md-3"><asp:Button runat="server" Text="Sign report" CssClass="btn btn-success" OnClick="Sign_Click" /></div>
        </asp:Panel>
    </asp:Panel>

    <div class="card card-body mb-3">
        <p class="small text-muted mb-2"><asp:Literal runat="server" ID="HashText" Mode="Encode" /></p>
        <%-- The stored snapshot is built by the application with every value HTML-encoded, and shown only when its SHA-256 verifies. --%>
        <asp:Literal runat="server" ID="ContentHtml" Mode="PassThrough" />
        <asp:Literal runat="server" ID="NoContentText" Mode="Encode" />
    </div>
</asp:Content>
