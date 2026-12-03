<%@ Page Title="Analytics" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech.Analytics.AnalyticsHomePage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Engagement" /></p>
    <h2>Transaction analytics <small class="text-muted"><asp:Literal runat="server" ID="EngagementText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted">Populations come from engagement evidence (CSV or XLSX), re-verified by SHA-256 before every read. Rules are deterministic and versioned;
        their results are exceptions for an auditor to evaluate, never conclusions. Parameters come from the bank's own policy: none is an RBI value.</p>

    <%-- Imports --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Imports</h3>
        <asp:GridView runat="server" ID="ImportsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No imports yet.">
            <Columns>
                <asp:TemplateField HeaderText="#"><ItemTemplate><a href='<%#: "/Analytics/Import?id=" + Eval("Id") %>'><%#: "IMP-" + Eval("Number") %></a></ItemTemplate></asp:TemplateField>
                <asp:BoundField DataField="DatasetName" HeaderText="Dataset" />
                <asp:BoundField DataField="FileName" HeaderText="File" />
                <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Rows (accepted / rejected)"><ItemTemplate><%#: Eval("RowsRead") + " (" + Eval("RowsAccepted") + " / " + Eval("RowsRejected") + ")" %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Control totals"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("ControlStatus")) %></ItemTemplate></asp:TemplateField>
                <asp:BoundField DataField="CreatedBy" HeaderText="By" />
            </Columns>
        </asp:GridView>
        <asp:Panel runat="server" ID="ImportPanel" CssClass="row g-2">
            <div class="col-md-4"><label class="form-label small">Evidence file (CSV or XLSX)</label><asp:DropDownList runat="server" ID="FileList" CssClass="form-select" /></div>
            <div class="col-md-3"><label class="form-label small">Dataset</label><asp:DropDownList runat="server" ID="DatasetList" CssClass="form-select" /></div>
            <div class="col-md-1"><label class="form-label small">Currency</label><asp:TextBox runat="server" ID="CurrencyBox" CssClass="form-control" MaxLength="3" Text="INR" /></div>
            <div class="col-md-2"><label class="form-label small">Source system</label><asp:TextBox runat="server" ID="SourceSystemBox" CssClass="form-control" MaxLength="200" /></div>
            <div class="col-md-2"><label class="form-label small">Extracted on</label><asp:TextBox runat="server" ID="ExtractedBox" CssClass="form-control" TextMode="Date" /></div>
            <div class="col-md-4"><label class="form-label small">Timezone of the times in the file</label><asp:TextBox runat="server" ID="TimezoneBox" CssClass="form-control" MaxLength="200" Text="IST (UTC+05:30)" /></div>
            <div class="col-md-2 align-self-end"><asp:Button runat="server" Text="Start import" CssClass="btn btn-primary" OnClick="CreateImport_Click" /></div>
            <div class="col-md-12 small text-muted"><asp:Literal runat="server" ID="NoFilesText" Mode="Encode" /></div>
        </asp:Panel>
    </div>

    <%-- Rules --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Rules</h3>
        <asp:Repeater runat="server" ID="RulesRepeater" OnItemCommand="Rules_ItemCommand">
            <ItemTemplate>
                <div class="border rounded p-2 mb-2">
                    <div>
                        <strong><%#: Eval("Code") %></strong> <span class="small text-muted"><%#: Eval("Version") %> · <%#: Eval("Test") %> · <%#: Regtech.Code.Display.Name(Eval("Category")) %></span>
                        <span class="ms-2"><%#: Eval("Name") %></span>
                        <span class="float-end small">
                            <%# Eval("LatestRunId") == null ? "<span class=\"text-muted\">Never run</span>" : "" %>
                            <asp:HyperLink runat="server" Visible='<%# Eval("LatestRunId") != null %>' NavigateUrl='<%# "/Analytics/Run?id=" + Eval("LatestRunId") %>'
                                Text='<%#: "Run " + Eval("LatestRunNumber") + ": " + Regtech.Code.Display.Name(Eval("LatestStatus")) + ", " + Eval("LatestExceptions") + " exceptions (" + Eval("LatestOpen") + " open)" %>' />
                        </span>
                    </div>
                    <div class="small"><%#: Eval("Description") %></div>
                    <div class="small text-muted">Needs: <%#: Eval("Datasets") %>
                        <%#: Eval("ParameterSource") == null ? "" : " · Parameters from " + Eval("ParameterSource") + " (" + Eval("ParametersUpdatedBy") + ")" %></div>
                    <asp:Repeater runat="server" ID="ParamsRepeater" DataSource='<%# Eval("Parameters") %>'>
                        <HeaderTemplate><div class="row g-1 mt-1"></HeaderTemplate>
                        <ItemTemplate>
                            <div class="col-md-3">
                                <asp:HiddenField runat="server" ID="KeyField" Value='<%# Eval("Key") %>' />
                                <label class="form-label small mb-0"><%#: Eval("Label") %><%#: (bool)Eval("Required") ? " *" : "" %></label>
                                <asp:TextBox runat="server" ID="ValueBox" CssClass="form-control form-control-sm" MaxLength="1000" Text='<%# Eval("Recorded") %>'
                                    Enabled='<%# CanRecordParameters %>' placeholder='<%# Eval("Default") == null ? "" : "default " + Eval("Default") %>' />
                                <div class="small text-muted"><%#: Eval("Help") %><%#: ((System.Collections.Generic.IReadOnlyList<string>)Eval("Choices")).Count == 0 ? "" : " (" + string.Join(", ", (System.Collections.Generic.IReadOnlyList<string>)Eval("Choices")) + ")" %></div>
                            </div>
                        </ItemTemplate>
                        <FooterTemplate></div></FooterTemplate>
                    </asp:Repeater>
                    <div class="row g-1 mt-1">
                        <asp:PlaceHolder runat="server" Visible='<%# CanRecordParameters && ((System.Collections.ICollection)Eval("Parameters")).Count > 0 %>'>
                            <div class="col-md-6"><asp:TextBox runat="server" ID="SourceBox" CssClass="form-control form-control-sm" MaxLength="300" Text='<%# Eval("ParameterSource") %>' placeholder="Source: bank policy and paragraph" /></div>
                            <div class="col-md-2"><asp:Button runat="server" CommandName="Save" CommandArgument='<%# Eval("Code") %>' Text="Save parameters" CssClass="btn btn-sm btn-outline-primary" /></div>
                        </asp:PlaceHolder>
                        <div class="col-md-2"><asp:Button runat="server" CommandName="Run" CommandArgument='<%# Eval("Code") %>' Text="Run rule" CssClass="btn btn-sm btn-primary" Visible='<%# CanImport %>' /></div>
                    </div>
                </div>
            </ItemTemplate>
        </asp:Repeater>
    </div>

    <%-- Runs and samples --%>
    <div class="row">
        <div class="col-md-7">
            <div class="card card-body mb-3">
                <h3 class="h5">Run history</h3>
                <asp:GridView runat="server" ID="RunsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No runs yet.">
                    <Columns>
                        <asp:TemplateField HeaderText="#"><ItemTemplate><a href='<%#: "/Analytics/Run?id=" + Eval("Id") %>'><%#: "RUN-" + Eval("Number") %></a></ItemTemplate></asp:TemplateField>
                        <asp:BoundField DataField="RuleCode" HeaderText="Rule" />
                        <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %></ItemTemplate></asp:TemplateField>
                        <asp:TemplateField HeaderText="Exceptions (open)"><ItemTemplate><%#: Eval("ExceptionCount") + " (" + Eval("OpenCount") + ")" %></ItemTemplate></asp:TemplateField>
                        <asp:TemplateField HeaderText="Completed"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Eval("CompletedUtc")) %></ItemTemplate></asp:TemplateField>
                        <asp:BoundField DataField="RunBy" HeaderText="By" />
                    </Columns>
                </asp:GridView>
            </div>
        </div>
        <div class="col-md-5">
            <div class="card card-body mb-3">
                <h3 class="h5">Samples</h3>
                <asp:GridView runat="server" ID="SamplesGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No samples yet. Draw one from an accepted import.">
                    <Columns>
                        <asp:TemplateField HeaderText="#"><ItemTemplate><a href='<%#: "/Analytics/Sample?id=" + Eval("Id") %>'><%#: "S-" + Eval("Number") %></a></ItemTemplate></asp:TemplateField>
                        <asp:TemplateField HeaderText="Import"><ItemTemplate><%#: "IMP-" + Eval("ImportNumber") %></ItemTemplate></asp:TemplateField>
                        <asp:TemplateField HeaderText="Method"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Method")) %></ItemTemplate></asp:TemplateField>
                        <asp:TemplateField HeaderText="Selected"><ItemTemplate><%#: Eval("SelectedCount") + " of " + Eval("PopulationSize") %></ItemTemplate></asp:TemplateField>
                        <asp:BoundField DataField="DrawnBy" HeaderText="By" />
                    </Columns>
                </asp:GridView>
            </div>
        </div>
    </div>
</asp:Content>
