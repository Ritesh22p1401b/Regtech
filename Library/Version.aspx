<%@ Page Title="Document version" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Version.aspx.cs" Inherits="Regtech.Library.Version" %>
<%@ Import Namespace="System.Linq" %>
<%@ Register Src="~/Library/VersionForm.ascx" TagPrefix="ra" TagName="VersionForm" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="DocumentLink" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /></h2>
    <p>
        <span class="badge bg-secondary"><asp:Literal runat="server" ID="RecordStatus" Mode="Encode" /></span>
        <span class="badge bg-info text-dark"><asp:Literal runat="server" ID="LegalStatusText" Mode="Encode" /></span>
    </p>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <dl class="row">
        <dt class="col-sm-3">Effective</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="EffectiveText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Publication date</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="PublicationText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Stated scope</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ScopeText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Official source</dt><dd class="col-sm-9"><asp:HyperLink runat="server" ID="SourceLink" Target="_blank" rel="noopener noreferrer" /></dd>
        <dt class="col-sm-3">Amending instrument</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="AmendmentText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Supersedes</dt><dd class="col-sm-9"><asp:HyperLink runat="server" ID="SupersedesLink" /></dd>
        <dt class="col-sm-3">Verification note</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="NoteText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Source file</dt>
        <dd class="col-sm-9">
            <asp:HyperLink runat="server" ID="FileLink" /> <asp:Literal runat="server" ID="FileText" Mode="Encode" />
            <div class="small text-muted"><asp:Literal runat="server" ID="HashText" Mode="Encode" /></div>
        </dd>
        <dt class="col-sm-3">Prepared / published</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="PeopleText" Mode="Encode" /></dd>
    </dl>

    <asp:Panel runat="server" ID="PublishPanel" CssClass="alert alert-light border mb-4">
        <h4>Publication</h4>
        <asp:BulletedList runat="server" ID="PublishGaps" CssClass="mb-2" />
        <asp:Literal runat="server" ID="ReadyText" Mode="Encode" />
        <div><asp:Button runat="server" ID="PublishButton" Text="Publish version" CssClass="btn btn-success mt-2" OnClick="Publish_Click"
            OnClientClick="return confirm('Publishing makes this version and its verified clauses read-only and applicable to the stated categories. Continue?');" /></div>
    </asp:Panel>

    <h3>Clauses</h3>
    <p class="small text-muted">Verbatim source text, split by paragraph. Draft clauses must be checked against the official source by a reviewer.</p>
    <asp:GridView runat="server" ID="ClausesGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.ClauseSummary" EmptyDataText="No clauses yet.">
        <Columns>
            <asp:TemplateField HeaderText="Para"><ItemTemplate><a href="/Library/Clause?id=<%#: Item.Id %>"><%#: Item.Reference %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Page"><ItemTemplate><%#: Item.PageNumber %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Text (excerpt)"><ItemTemplate><div class="small text-muted"><%#: Item.Heading %></div><%#: Item.Excerpt %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Item.Status) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Text source"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.TextSource) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <h3>Obligations</h3>
    <asp:GridView runat="server" ID="ObligationsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.ObligationView" EmptyDataText="No obligations recorded.">
        <Columns>
            <asp:TemplateField HeaderText="Statement"><ItemTemplate><a href="/Library/Obligation?id=<%#: Item.Id %>"><%#: Item.Statement %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Cites"><ItemTemplate><%#: string.Join(", ", Item.Citations.Select(c => "para " + c.Reference)) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Provenance"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Provenance) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Item.Status) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="DraftTools">
        <h3 class="mt-4">Prepare this version (librarian)</h3>

        <asp:Panel runat="server" ID="UploadPanel" CssClass="mb-4">
            <h4>Source file</h4>
            <p class="text-muted small">Upload the official PDF (text layer only, no OCR; up to 25 MB and 500 pages) or a UTF-8 .txt file copied from the official page.
               The file's SHA-256 is recorded so every clause can be traced back to it.</p>
            <asp:FileUpload runat="server" ID="SourceUpload" CssClass="form-control mb-2" accept=".pdf,.txt" />
            <asp:Button runat="server" ID="UploadButton" Text="Upload and extract text" CssClass="btn btn-primary" OnClick="Upload_Click" />
        </asp:Panel>

        <asp:Panel runat="server" ID="SegmentPanel" CssClass="mb-4">
            <h4>Split into clauses</h4>
            <p class="text-muted small">Creates draft clauses from numbered paragraphs ("1.", "2.", ...) in the extracted text, keeping page numbers. Nothing is reworded.</p>
            <asp:Button runat="server" ID="SegmentButton" Text="Create draft clauses" CssClass="btn btn-primary" OnClick="Segment_Click" />
        </asp:Panel>

        <asp:Panel runat="server" ID="AddClausePanel" CssClass="mb-4 col-md-10" DefaultButton="AddClauseButton">
            <h4>Transcribe a clause</h4>
            <p class="text-muted small">For sources without usable text. Copy the paragraph exactly as it appears in the official source.</p>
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
                    <asp:Label runat="server" AssociatedControlID="ClauseHeading" CssClass="form-label">Heading (optional)</asp:Label>
                    <asp:TextBox runat="server" ID="ClauseHeading" CssClass="form-control" MaxLength="400" />
                </div>
                <div class="col-12">
                    <asp:Label runat="server" AssociatedControlID="ClauseText" CssClass="form-label">Verbatim text</asp:Label>
                    <asp:TextBox runat="server" ID="ClauseText" TextMode="MultiLine" Rows="5" CssClass="form-control" />
                </div>
            </div>
            <asp:Button runat="server" ID="AddClauseButton" Text="Add clause" CssClass="btn btn-primary mt-3" OnClick="AddClause_Click" />
        </asp:Panel>

        <asp:Panel runat="server" ID="ScopePanel" CssClass="mb-4">
            <h4>Stated scope</h4>
            <p class="text-muted small">Tick only the entity categories the source itself says it applies to. An empty scope applies to nobody.</p>
            <asp:CheckBoxList runat="server" ID="ScopeList" RepeatColumns="3" CssClass="mb-2" />
            <asp:Button runat="server" ID="SaveScopeButton" Text="Save scope" CssClass="btn btn-primary" OnClick="SaveScope_Click" />
        </asp:Panel>

        <asp:Panel runat="server" ID="EditPanel" CssClass="mb-4 col-md-10" DefaultButton="SaveButton">
            <h4>Edit version details</h4>
            <ra:VersionForm runat="server" ID="VersionFields" />
            <asp:Button runat="server" ID="SaveButton" Text="Save" CssClass="btn btn-primary mt-3" OnClick="Save_Click" />
        </asp:Panel>
    </asp:Panel>
</asp:Content>
