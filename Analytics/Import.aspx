<%@ Page Title="Import" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Import.aspx.cs" Inherits="Regtech.Analytics.ImportPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Analytics" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /> <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusBadgeText" Mode="Encode" /></span></h2>
    <asp:HiddenField runat="server" ID="RowVersionField" />
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <asp:PlaceHolder runat="server" ID="WithdrawnMessage"><div class="alert alert-warning"><asp:Literal runat="server" ID="WithdrawnText" Mode="Encode" /></div></asp:PlaceHolder>

    <dl class="row small">
        <dt class="col-sm-3">Source file</dt><dd class="col-sm-9"><asp:HyperLink runat="server" ID="FileLink" /> <span class="text-muted">SHA-256 <asp:Literal runat="server" ID="FileHashText" Mode="Encode" /></span></dd>
        <dt class="col-sm-3">Dataset</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="DatasetText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Provenance</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ProvenanceText" Mode="Encode" /></dd>
        <dt class="col-sm-3">History</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="HistoryText" Mode="Encode" /></dd>
    </dl>

    <%-- 1. Configure and map --%>
    <div class="card card-body mb-3">
        <h3 class="h5">1. Layout and field mapping</h3>
        <div class="row g-2">
            <div class="col-md-3"><label class="form-label small">Sheet (XLSX)</label><asp:DropDownList runat="server" ID="SheetList" CssClass="form-select form-select-sm" /></div>
            <div class="col-md-2"><label class="form-label small">Header row</label><asp:TextBox runat="server" ID="HeaderRowBox" CssClass="form-control form-control-sm" TextMode="Number" /></div>
            <div class="col-md-2"><label class="form-label small">Delimiter (CSV)</label><asp:DropDownList runat="server" ID="DelimiterList" CssClass="form-select form-select-sm" /></div>
            <div class="col-md-2"><label class="form-label small">Date format</label><asp:DropDownList runat="server" ID="DateFormatList" CssClass="form-select form-select-sm" /></div>
            <div class="col-md-1"><label class="form-label small">Currency</label><asp:TextBox runat="server" ID="CurrencyBox" CssClass="form-control form-control-sm" MaxLength="3" /></div>
            <div class="col-md-2"><label class="form-label small">Extracted on</label><asp:TextBox runat="server" ID="ExtractedBox" CssClass="form-control form-control-sm" TextMode="Date" /></div>
            <div class="col-md-4"><label class="form-label small">Source system</label><asp:TextBox runat="server" ID="SourceSystemBox" CssClass="form-control form-control-sm" MaxLength="200" /></div>
            <div class="col-md-4"><label class="form-label small">Timezone</label><asp:TextBox runat="server" ID="TimezoneBox" CssClass="form-control form-control-sm" MaxLength="200" /></div>
        </div>
        <table class="table table-sm mt-2">
            <thead><tr><th>Field</th><th>Type</th><th>Source column</th></tr></thead>
            <tbody>
                <asp:Repeater runat="server" ID="MappingRepeater" OnItemDataBound="Mapping_ItemDataBound">
                    <ItemTemplate>
                        <tr>
                            <td><asp:HiddenField runat="server" ID="KeyField" Value='<%# Eval("Key") %>' /><%#: Eval("Label") %><%#: (bool)Eval("Required") ? " *" : "" %></td>
                            <td class="small text-muted"><%#: Regtech.Code.Display.Name(Eval("Type")) %></td>
                            <td><asp:DropDownList runat="server" ID="ColumnList" CssClass="form-select form-select-sm" /></td>
                        </tr>
                    </ItemTemplate>
                </asp:Repeater>
            </tbody>
        </table>
        <p class="small text-muted">Mapping was suggested from the header names; check every field. Changing the sheet or header row replaces it with a new suggestion for the new columns. Values are read exactly as stored: dates must follow the declared format and are never guessed.</p>
        <asp:PlaceHolder runat="server" ID="ConfigureButtons">
            <div>
                <asp:Button runat="server" Text="Save layout and mapping" CssClass="btn btn-sm btn-outline-primary" OnClick="Configure_Click" />
                <asp:Button runat="server" Text="Validate rows" CssClass="btn btn-sm btn-primary" OnClick="Validate_Click" />
                <span class="small text-muted ms-2">Save first if you changed anything above. Validating replaces earlier results.</span>
            </div>
        </asp:PlaceHolder>
    </div>

    <%-- 2. Results and control totals --%>
    <asp:Panel runat="server" ID="ResultsPanel" CssClass="card card-body mb-3">
        <h3 class="h5">2. Validation result and completeness</h3>
        <dl class="row small mb-2">
            <dt class="col-sm-3">Rows</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RowsText" Mode="Encode" /></dd>
            <dt class="col-sm-3">Totals of accepted rows</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="TotalsText" Mode="Encode" /></dd>
            <dt class="col-sm-3">Rows hash</dt><dd class="col-sm-9"><code><asp:Literal runat="server" ID="RowsHashText" Mode="Encode" /></code></dd>
            <dt class="col-sm-3">Control totals</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ControlText" Mode="Encode" /></dd>
            <dt class="col-sm-3">Completeness note</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="NoteText" Mode="Encode" /></dd>
        </dl>
        <asp:Panel runat="server" ID="ControlPanel" CssClass="row g-2">
            <div class="col-md-2"><label class="form-label small">Expected row count</label><asp:TextBox runat="server" ID="ExpectedRowsBox" CssClass="form-control form-control-sm" TextMode="Number" /></div>
            <div class="col-md-3"><label class="form-label small">Expected total of</label><asp:DropDownList runat="server" ID="TotalFieldList" CssClass="form-select form-select-sm" /></div>
            <div class="col-md-2"><label class="form-label small">Expected total</label><asp:TextBox runat="server" ID="ExpectedTotalBox" CssClass="form-control form-control-sm" /></div>
            <div class="col-md-5"><label class="form-label small">Completeness note (required if totals are not available or differ)</label><asp:TextBox runat="server" ID="CompletenessBox" CssClass="form-control form-control-sm" MaxLength="2000" /></div>
            <div class="col-md-12">
                <asp:Button runat="server" Text="Record control totals" CssClass="btn btn-sm btn-outline-primary" OnClick="ControlTotals_Click" />
                <asp:Button runat="server" ID="AcceptButton" Text="Accept population" CssClass="btn btn-sm btn-success" OnClick="Accept_Click" />
                <span class="small text-muted ms-2"><asp:Literal runat="server" ID="CannotAcceptText" Mode="Encode" /></span>
            </div>
        </asp:Panel>
        <asp:Panel runat="server" ID="WithdrawPanel" CssClass="row g-2 mt-2">
            <div class="col-md-8"><asp:TextBox runat="server" ID="WithdrawReasonBox" CssClass="form-control form-control-sm" MaxLength="2000" placeholder="Reason for withdrawal (runs based on it stay on record and are flagged)" /></div>
            <div class="col-md-4"><asp:Button runat="server" Text="Withdraw import" CssClass="btn btn-sm btn-outline-danger" OnClick="Withdraw_Click" /></div>
        </asp:Panel>
    </asp:Panel>

    <%-- Rejected rows and preview --%>
    <asp:Panel runat="server" ID="RejectedPanel" CssClass="card card-body mb-3">
        <h3 class="h5">Rejected rows</h3>
        <p class="small text-muted">Rejected rows stay on record with their reasons and are excluded from every rule, sample and total.</p>
        <asp:GridView runat="server" ID="RejectedGrid" AutoGenerateColumns="false" CssClass="table table-sm small" GridLines="None" EmptyDataText="No rows were rejected.">
            <Columns>
                <asp:BoundField DataField="RowNumber" HeaderText="Row" />
                <asp:BoundField DataField="Reasons" HeaderText="Reasons" />
                <asp:BoundField DataField="Values" HeaderText="Source values" />
            </Columns>
        </asp:GridView>
    </asp:Panel>
    <asp:Panel runat="server" ID="PreviewPanel" CssClass="card card-body mb-3">
        <h3 class="h5">Accepted rows (first 20)</h3>
        <asp:GridView runat="server" ID="PreviewGrid" AutoGenerateColumns="false" CssClass="table table-sm small" GridLines="None" EmptyDataText="No accepted rows.">
            <Columns>
                <asp:BoundField DataField="RowNumber" HeaderText="Row" />
                <asp:BoundField DataField="Key" HeaderText="Key" />
                <asp:BoundField DataField="Values" HeaderText="Parsed values" />
            </Columns>
        </asp:GridView>
    </asp:Panel>

    <%-- Triage and sampling --%>
    <asp:Panel runat="server" ID="TriagePanel" CssClass="card card-body mb-3">
        <h3 class="h5">Statistical triage <small class="text-muted"><asp:Literal runat="server" ID="TriageVersionText" Mode="Encode" /></small></h3>
        <p class="small text-muted">Robust outlier scores (median and MAD per group). These are signals to help choose what to look at, not exceptions and not findings.
            <asp:Literal runat="server" ID="TriageValidationText" Mode="Encode" /></p>
        <asp:GridView runat="server" ID="TriageGrid" AutoGenerateColumns="false" CssClass="table table-sm small" GridLines="None" EmptyDataText="No signals computed, or none above the threshold.">
            <Columns>
                <asp:BoundField DataField="RowNumber" HeaderText="Row" />
                <asp:BoundField DataField="TransactionKey" HeaderText="Key" />
                <asp:BoundField DataField="Group" HeaderText="Group" />
                <asp:BoundField DataField="Amount" HeaderText="Amount" DataFormatString="{0:N2}" />
                <asp:BoundField DataField="Median" HeaderText="Group median" DataFormatString="{0:N2}" />
                <asp:BoundField DataField="Score" HeaderText="Score" DataFormatString="{0:N2}" />
            </Columns>
        </asp:GridView>
        <div><asp:Button runat="server" ID="TriageButton" Text="Compute triage signals" CssClass="btn btn-sm btn-outline-primary" OnClick="Triage_Click" /></div>
    </asp:Panel>

    <asp:Panel runat="server" ID="SamplePanel" CssClass="card card-body mb-3">
        <h3 class="h5">Draw a sample</h3>
        <p class="small text-muted">Seeded and reproducible. Risk-based samples take every key item (at or above the threshold, and optionally rows with open exceptions) and a random selection of the rest.
            Thresholds are the engagement team's judgement, not regulatory values.</p>
        <div class="row g-2">
            <div class="col-md-3"><label class="form-label small">Method</label><asp:DropDownList runat="server" ID="MethodList" CssClass="form-select form-select-sm" /></div>
            <div class="col-md-2"><label class="form-label small">De-minimis (exclude below)</label><asp:TextBox runat="server" ID="DeMinimisBox" CssClass="form-control form-control-sm" /></div>
            <div class="col-md-2"><label class="form-label small">Key-item threshold</label><asp:TextBox runat="server" ID="KeyThresholdBox" CssClass="form-control form-control-sm" /></div>
            <div class="col-md-2"><label class="form-label small">Random items</label><asp:TextBox runat="server" ID="RandomSizeBox" CssClass="form-control form-control-sm" TextMode="Number" /></div>
            <div class="col-md-3"><label class="form-label small">Seed</label><asp:TextBox runat="server" ID="SeedBox" CssClass="form-control form-control-sm" TextMode="Number" /></div>
            <div class="col-md-9"><asp:TextBox runat="server" ID="RationaleBox" CssClass="form-control form-control-sm" MaxLength="2000" placeholder="Sampling rationale" /></div>
            <div class="col-md-3"><asp:CheckBox runat="server" ID="OpenExceptionsBox" Text=" Include rows with open exceptions" CssClass="small" /></div>
            <div class="col-md-12"><asp:Button runat="server" Text="Draw sample" CssClass="btn btn-sm btn-primary" OnClick="Sample_Click" /></div>
        </div>
    </asp:Panel>
</asp:Content>
