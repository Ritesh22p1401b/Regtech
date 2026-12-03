<%@ Page Title="Clause" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Clause.aspx.cs" Inherits="Regtech.Library.Clause" %>
<%@ Import Namespace="System.Linq" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="VersionLink" /></p>
    <h2>Para <asp:Literal runat="server" ID="Heading" Mode="Encode" /></h2>
    <p>
        <span class="badge bg-secondary"><asp:Literal runat="server" ID="ClauseStatusText" Mode="Encode" /></span>
        <span class="text-muted small"><asp:Literal runat="server" ID="SourceText" Mode="Encode" /></span>
    </p>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <h3 class="h5">Citation</h3>
    <p><asp:Literal runat="server" ID="CitationText" Mode="Encode" /></p>
    <p class="small text-muted"><asp:Literal runat="server" ID="TraceText" Mode="Encode" /></p>

    <h3 class="h5">Verbatim source text</h3>
    <p class="small text-muted">Exactly as extracted or transcribed from the official source. Not a summary or interpretation.</p>
    <pre class="border rounded p-3 bg-light" style="white-space: pre-wrap;"><asp:Literal runat="server" ID="VerbatimText" Mode="Encode" /></pre>

    <asp:Panel runat="server" ID="VerifyPanel" CssClass="alert alert-warning">
        <p class="mb-2">Compare this text with the official source, word for word, before verifying. Verified clauses cannot be changed.</p>
        <asp:Button runat="server" ID="VerifyButton" Text="Verify clause against source" CssClass="btn btn-success" OnClick="Verify_Click" />
        <asp:Literal runat="server" ID="OwnWorkText" Mode="Encode" />
    </asp:Panel>

    <h3 class="h5 mt-4">Obligations citing this clause</h3>
    <asp:GridView runat="server" ID="ObligationsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.ObligationView" EmptyDataText="None.">
        <Columns>
            <asp:TemplateField HeaderText="Statement"><ItemTemplate><a href="/Library/Obligation?id=<%#: Item.Id %>"><%#: Item.Statement %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Provenance"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Provenance) %> <span class="small text-muted"><%#: Item.SuggestedBy %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Item.Status) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="ObligationTools" CssClass="mb-4">
        <asp:Button runat="server" ID="SuggestButton" Text="Suggest candidates from modal verbs (shall/must/should)" CssClass="btn btn-outline-primary mb-3" OnClick="Suggest_Click" />
        <p class="small text-muted">Suggestions copy the source sentence verbatim and stay drafts until a reviewer approves them.</p>

        <asp:Panel runat="server" DefaultButton="ProposeButton" CssClass="col-md-10">
            <h4>Propose an obligation (human-authored)</h4>
            <div class="row g-3">
                <div class="col-12">
                    <asp:Label runat="server" AssociatedControlID="Statement" CssClass="form-label">Obligation statement</asp:Label>
                    <asp:TextBox runat="server" ID="Statement" TextMode="MultiLine" Rows="3" CssClass="form-control" MaxLength="4000" />
                </div>
                <div class="col-md-6">
                    <asp:Label runat="server" AssociatedControlID="Conditions" CssClass="form-label">Applicability conditions</asp:Label>
                    <asp:TextBox runat="server" ID="Conditions" TextMode="MultiLine" Rows="2" CssClass="form-control" MaxLength="4000" />
                </div>
                <div class="col-md-6">
                    <asp:Label runat="server" AssociatedControlID="Evidence" CssClass="form-label">Expected evidence</asp:Label>
                    <asp:TextBox runat="server" ID="Evidence" TextMode="MultiLine" Rows="2" CssClass="form-control" MaxLength="4000" />
                </div>
                <div class="col-md-6">
                    <asp:Label runat="server" AssociatedControlID="Risks" CssClass="form-label">Related risks</asp:Label>
                    <asp:TextBox runat="server" ID="Risks" TextMode="MultiLine" Rows="2" CssClass="form-control" MaxLength="4000" />
                </div>
                <div class="col-md-6">
                    <asp:Label runat="server" AssociatedControlID="RelatedControlsBox" CssClass="form-label">Related controls</asp:Label>
                    <asp:TextBox runat="server" ID="RelatedControlsBox" TextMode="MultiLine" Rows="2" CssClass="form-control" MaxLength="4000" />
                </div>
            </div>
            <asp:Button runat="server" ID="ProposeButton" Text="Propose obligation" CssClass="btn btn-primary mt-3" OnClick="Propose_Click" />
        </asp:Panel>
    </asp:Panel>

    <asp:Panel runat="server" ID="EditPanel" CssClass="col-md-10 mb-4" DefaultButton="SaveButton">
        <h4>Correct draft clause</h4>
        <div class="row g-3">
            <div class="col-md-2">
                <asp:Label runat="server" AssociatedControlID="ClauseReference" CssClass="form-label">Para</asp:Label>
                <asp:TextBox runat="server" ID="ClauseReference" CssClass="form-control" MaxLength="50" />
            </div>
            <div class="col-md-2">
                <asp:Label runat="server" AssociatedControlID="ClausePage" CssClass="form-label">Page</asp:Label>
                <asp:TextBox runat="server" ID="ClausePage" TextMode="Number" CssClass="form-control" />
            </div>
            <div class="col-md-8">
                <asp:Label runat="server" AssociatedControlID="ClauseHeading" CssClass="form-label">Heading</asp:Label>
                <asp:TextBox runat="server" ID="ClauseHeading" CssClass="form-control" MaxLength="400" />
            </div>
            <div class="col-12">
                <asp:Label runat="server" AssociatedControlID="ClauseText" CssClass="form-label">Verbatim text</asp:Label>
                <asp:TextBox runat="server" ID="ClauseText" TextMode="MultiLine" Rows="8" CssClass="form-control" />
            </div>
        </div>
        <asp:Button runat="server" ID="SaveButton" Text="Save" CssClass="btn btn-primary mt-3" OnClick="Save_Click" />
    </asp:Panel>
</asp:Content>
