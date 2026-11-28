<%@ Page Title="Obligation" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Obligation.aspx.cs" Inherits="Regtech.Library.Obligation" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="DocumentLink" /></p>
    <h2>Obligation</h2>
    <p>
        <span class="badge bg-secondary"><asp:Literal runat="server" ID="ObligationStatusText" Mode="Encode" /></span>
        <span class="badge bg-warning text-dark"><asp:Literal runat="server" ID="ProvenanceText" Mode="Encode" /></span>
    </p>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <h3 class="h5"><asp:Literal runat="server" ID="StatementLabel" Mode="Encode" /></h3>
    <p class="border rounded p-3"><asp:Literal runat="server" ID="StatementText" Mode="Encode" /></p>
    <dl class="row">
        <dt class="col-sm-3">Applicability conditions</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ConditionsText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Related risks</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RisksText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Related controls</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ControlsText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Expected evidence</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="EvidenceText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Proposed</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ProposedText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Review</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ReviewText" Mode="Encode" /></dd>
    </dl>

    <h3 class="h5">Source citations (verbatim)</h3>
    <asp:Repeater runat="server" ID="CitationsList" ItemType="Regtech.Application.Library.CitedClause">
        <ItemTemplate>
            <div class="mb-3">
                <a href="/Library/Clause?id=<%#: Item.ClauseId %>"><%#: Item.Citation %></a>
                <span class="small text-muted">(<%#: Regtech.Code.Display.Name(Item.Status) %>)</span>
                <pre class="border rounded p-2 bg-light small" style="white-space: pre-wrap;"><%#: Item.VerbatimText %></pre>
            </div>
        </ItemTemplate>
    </asp:Repeater>

    <asp:Panel runat="server" ID="ReviewPanel" CssClass="alert alert-light border col-md-10" DefaultButton="ApproveButton">
        <h4>Review (reviewer)</h4>
        <p class="small text-muted">Approve only if the statement is supported by the cited source text. A reason is required to reject.</p>
        <asp:Label runat="server" AssociatedControlID="ReviewComment" CssClass="form-label">Comment</asp:Label>
        <asp:TextBox runat="server" ID="ReviewComment" TextMode="MultiLine" Rows="2" CssClass="form-control" MaxLength="4000" />
        <asp:Button runat="server" ID="ApproveButton" Text="Approve" CssClass="btn btn-success mt-2" OnClick="Approve_Click" />
        <asp:Button runat="server" ID="RejectButton" Text="Reject" CssClass="btn btn-outline-danger mt-2" OnClick="Reject_Click" />
    </asp:Panel>
    <asp:Panel runat="server" ID="OwnWorkPanel" CssClass="alert alert-secondary">You proposed this obligation, so another reviewer must review it.</asp:Panel>

    <asp:Panel runat="server" ID="EditPanel" CssClass="col-md-10 mb-4" DefaultButton="SaveButton">
        <h4>Edit proposal (librarian)</h4>
        <div class="row g-3">
            <div class="col-12">
                <asp:Label runat="server" AssociatedControlID="Statement" CssClass="form-label">Statement</asp:Label>
                <asp:TextBox runat="server" ID="Statement" TextMode="MultiLine" Rows="3" CssClass="form-control" MaxLength="4000" />
                <asp:Literal runat="server" ID="StatementLockedText" Mode="Encode" />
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
        <asp:Button runat="server" ID="SaveButton" Text="Save" CssClass="btn btn-primary mt-3" OnClick="Save_Click" />
    </asp:Panel>
</asp:Content>
