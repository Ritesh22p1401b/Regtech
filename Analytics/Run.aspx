<%@ Page Title="Analytics run" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Run.aspx.cs" Inherits="Regtech.Analytics.RunPage" %>
<%@ Import Namespace="System.Linq" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Analytics" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /> <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusBadgeText" Mode="Encode" /></span></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <asp:PlaceHolder runat="server" ID="WithdrawnMessage"><div class="alert alert-warning">An import this run used has since been withdrawn. The run stays on record; re-run the rule on the corrected population.</div></asp:PlaceHolder>
    <asp:Panel runat="server" ID="ReproPanel"><asp:Literal runat="server" ID="ReproText" Mode="Encode" /></asp:Panel>

    <p><asp:Literal runat="server" ID="MessageText" Mode="Encode" /></p>
    <dl class="row small">
        <dt class="col-sm-3">Rule</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RuleText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Parameters</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ParametersText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Rows</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RowsText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Hashes</dt><dd class="col-sm-9"><code><asp:Literal runat="server" ID="HashText" Mode="Encode" /></code></dd>
        <dt class="col-sm-3">Run</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RunByText" Mode="Encode" /></dd>
    </dl>

    <h3 class="h5">Inputs</h3>
    <asp:GridView runat="server" ID="InputsGrid" AutoGenerateColumns="false" CssClass="table table-sm small" GridLines="None" EmptyDataText="No accepted import was available.">
        <Columns>
            <asp:TemplateField HeaderText="Import"><ItemTemplate><a href='<%#: "/Analytics/Import?id=" + Eval("ImportId") %>'><%#: "IMP-" + Eval("ImportNumber") %></a></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="DatasetName" HeaderText="Dataset" />
            <asp:BoundField DataField="FileName" HeaderText="File" />
            <asp:BoundField DataField="RowsAccepted" HeaderText="Rows" />
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="RowsSha256" HeaderText="Rows SHA-256" />
        </Columns>
    </asp:GridView>

    <h3 class="h5">Exceptions</h3>
    <p class="small text-muted">Each exception is a lead for the auditor to evaluate against the source rows. It is not a finding until a human concludes on it.
        <asp:Literal runat="server" ID="DisposeHelpText" Mode="Encode" /></p>
    <asp:Repeater runat="server" ID="ExceptionsRepeater" OnItemCommand="Exceptions_ItemCommand" OnItemDataBound="Exceptions_ItemDataBound">
        <ItemTemplate>
            <div class="border rounded p-2 mb-2">
                <asp:HiddenField runat="server" ID="RowVersionField" Value='<%# Convert.ToBase64String((byte[])Eval("RowVersion")) %>' />
                <div>
                    <strong><%#: "#" + Eval("Sequence") %></strong>
                    <span class='<%#: (Regtech.Domain.Analytics.AnalyticsSeverity)Eval("Severity") == Regtech.Domain.Analytics.AnalyticsSeverity.High ? "badge text-bg-danger" : "badge text-bg-warning" %>'><%#: Regtech.Code.Display.Name(Eval("Severity")) %></span>
                    <span class="badge text-bg-light ms-1"><%#: Regtech.Code.Display.Name(Eval("Category")) %></span>
                    <span class="badge text-bg-secondary ms-1"><%#: Regtech.Code.Display.Name(Eval("Disposition")) %></span>
                    <span class="ms-1"><%#: Eval("Title") %></span>
                </div>
                <div class="small"><%#: Eval("Rationale") %></div>
                <div class="small text-muted">Source rows: <%#: string.Join("; ", ((System.Collections.Generic.IEnumerable<Regtech.Application.Analytics.SourceView>)Eval("Sources")).Select(s => s.Text)) %></div>
                <div class="small text-muted"><%#: Eval("DispositionNote") %> <%#: Eval("DispositionReference") == null ? "" : "Ref " + Eval("DispositionReference") %> <%#: Eval("DispositionBy") == null ? "" : "· " + Eval("DispositionBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("DispositionUtc")) %></div>
                <asp:Panel runat="server" CssClass="row g-1 mt-1" Visible='<%# CanDispose %>'>
                    <div class="col-md-3"><asp:DropDownList runat="server" ID="DispositionList" CssClass="form-select form-select-sm" /></div>
                    <div class="col-md-5"><asp:TextBox runat="server" ID="NoteBox" CssClass="form-control form-control-sm" MaxLength="4000" placeholder="Explanation (required for Explained / False positive)" /></div>
                    <div class="col-md-2"><asp:TextBox runat="server" ID="ReferenceBox" CssClass="form-control form-control-sm" MaxLength="200" placeholder="Reference (Referred)" /></div>
                    <div class="col-md-2"><asp:Button runat="server" CommandName="Dispose" CommandArgument='<%# Eval("Id") %>' Text="Record" CssClass="btn btn-sm btn-primary" /></div>
                </asp:Panel>
            </div>
        </ItemTemplate>
    </asp:Repeater>
    <asp:Literal runat="server" ID="NoExceptionsText" Mode="Encode" />
</asp:Content>
