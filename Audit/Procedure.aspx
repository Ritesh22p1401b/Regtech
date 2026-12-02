<%@ Page Title="Audit procedure" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Procedure.aspx.cs" Inherits="Regtech.Audit.ProcedurePage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Procedure library" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /> <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusLabel" Mode="Encode" /></span></h2>
    <p class="small text-muted"><asp:Literal runat="server" ID="ByText" Mode="Encode" /></p>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <asp:PlaceHolder runat="server" ID="StarterNote"><div class="alert alert-warning small">Created from the para 11 starter. The area and sub-points paraphrase the RBI directions;
        check them against the official text and write the remaining fields yourself before approval.</div></asp:PlaceHolder>
    <asp:BulletedList runat="server" ID="MissingList" CssClass="text-warning small" />
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <asp:Panel runat="server" ID="FieldsPanel">
        <div class="row g-3">
            <div class="col-md-2"><label class="form-label">Code</label><asp:TextBox runat="server" ID="CodeBox" CssClass="form-control" Enabled="false" /></div>
            <div class="col-md-4"><label class="form-label">Area</label><asp:TextBox runat="server" ID="AreaBox" CssClass="form-control" MaxLength="200" /></div>
            <div class="col-md-6"><label class="form-label">Title</label><asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="300" /></div>
            <div class="col-md-6"><label class="form-label">Objective</label><asp:TextBox runat="server" ID="ObjectiveBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-6"><label class="form-label">Criterion (what the item must meet)</label><asp:TextBox runat="server" ID="CriterionBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-6"><label class="form-label">Required evidence</label><asp:TextBox runat="server" ID="EvidenceBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-6"><label class="form-label">Population</label><asp:TextBox runat="server" ID="PopulationBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-12"><label class="form-label">Test steps</label><asp:TextBox runat="server" ID="StepsBox" CssClass="form-control" TextMode="MultiLine" Rows="6" /></div>
            <div class="col-md-6"><label class="form-label">Expected result</label><asp:TextBox runat="server" ID="ExpectedBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-6"><label class="form-label">Exception conditions</label><asp:TextBox runat="server" ID="ExceptionsBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-6"><label class="form-label">Limitations</label><asp:TextBox runat="server" ID="LimitationsBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-6"><label class="form-label">Source note</label><asp:TextBox runat="server" ID="SourceBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            <div class="col-md-3"><label class="form-label">Default sampling method</label><asp:DropDownList runat="server" ID="SamplingList" CssClass="form-select" /></div>
            <div class="col-md-3"><label class="form-label">Value tolerance (amount comparisons)</label><asp:TextBox runat="server" ID="ToleranceBox" CssClass="form-control" TextMode="Number" step="0.01" min="0" /></div>
            <div class="col-md-6 pt-4"><asp:CheckBox runat="server" ID="PhysicalBox" Text=" Requires physical verification (recorded by the auditor who performed it; never from documents)" /></div>
            <div class="col-md-6"><label class="form-label">Audit types</label><asp:CheckBoxList runat="server" ID="AuditTypesList" RepeatLayout="Flow" RepeatDirection="Horizontal" CssClass="d-block small" /></div>
            <div class="col-md-6"><label class="form-label">Entity categories</label><asp:CheckBoxList runat="server" ID="CategoriesList" RepeatLayout="Flow" RepeatDirection="Horizontal" CssClass="d-block small" /></div>
            <div class="col-md-12"><label class="form-label">Cited clause ids (verified, published library clauses; comma separated)</label><asp:TextBox runat="server" ID="ClausesBox" CssClass="form-control" /></div>
        </div>
    </asp:Panel>

    <h3 class="h6 mt-3">Citations</h3>
    <asp:BulletedList runat="server" ID="CitationsList" CssClass="small" />

    <div class="my-3">
        <asp:Button runat="server" ID="SaveButton" Text="Save draft" CssClass="btn btn-primary me-2" OnClick="Save_Click" />
        <asp:Button runat="server" ID="ApproveButton" Text="Approve" CssClass="btn btn-success me-2" OnClick="Approve_Click" />
        <asp:Button runat="server" ID="RetireButton" Text="Retire" CssClass="btn btn-outline-danger me-2" OnClick="Retire_Click" />
        <asp:Button runat="server" ID="NewVersionButton" Text="New version" CssClass="btn btn-outline-primary" OnClick="NewVersion_Click" />
    </div>

    <h3 class="h5">Versions</h3>
    <asp:GridView runat="server" ID="VersionsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None">
        <Columns>
            <asp:TemplateField HeaderText="Version"><ItemTemplate><a href='<%#: "/Audit/Procedure?id=" + Eval("Id") %>'><%#: "v" + Eval("Version") %></a></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Title" HeaderText="Title" />
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Status")) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
