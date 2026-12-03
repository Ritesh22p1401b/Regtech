<%@ Page Title="Universe item" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Item.aspx.cs" Inherits="Regtech.Risk.UniverseItemPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Audit universe" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /> <asp:Label runat="server" ID="RatingBadge" /></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted"><asp:Literal runat="server" ID="SummaryText" Mode="Encode" /></p>

    <h3 class="h5 mt-4">Internal audit risk assessments</h3>
    <asp:GridView runat="server" ID="AssessmentsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="Not yet assessed.">
        <Columns>
            <asp:TemplateField HeaderText="As of"><ItemTemplate><a href='<%#: "/Risk/Assessment?id=" + Eval("Id") %>'><%#: Regtech.Code.Display.Date(Eval("AsOfDate")) %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Methodology"><ItemTemplate><%#: "v" + Eval("MethodologyVersion") %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Calculated"><ItemTemplate><%#: Eval("CalculatedRating") == null ? "Incomplete" : Regtech.Code.Display.Name(Eval("CalculatedRating")) + " (" + Eval("CellLabel") + ")" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Effective"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("EffectiveRating")) %> <%#: (Regtech.Domain.Risk.OverrideStatus)Eval("OverrideStatus") == Regtech.Domain.Risk.OverrideStatus.None ? "" : "· override " + Regtech.Code.Display.Name(Eval("OverrideStatus")) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="PreparedBy" HeaderText="Prepared by" />
            <asp:BoundField DataField="ApprovedBy" HeaderText="Approved by" />
        </Columns>
    </asp:GridView>
    <asp:Button runat="server" ID="StartButton" Text="Start assessment" CssClass="btn btn-primary" OnClick="Start_Click" />
    <asp:Literal runat="server" ID="CannotStartText" Mode="Encode" />

    <h3 class="h5 mt-4">Risk register</h3>
    <p class="small text-muted">The Risk Management rating is the RM function's own view, set only by risk managers. It is shown for reference and does not feed the internal audit score.</p>
    <asp:Repeater runat="server" ID="RisksRepeater" OnItemCommand="Risks_ItemCommand">
        <ItemTemplate>
            <div class="card card-body mb-2">
                <div><strong><%#: Eval("Title") %></strong> <span class="text-muted small"><%#: Eval("Category") %> <%#: Eval("RiskOwner") == null ? "" : "· owner " + Eval("RiskOwner") %></span></div>
                <div class="small"><%#: Eval("Description") %></div>
                <div class="small mt-1">RM rating: <strong><%#: Eval("RmRating") == null ? "none" : Regtech.Code.Display.Name(Eval("RmRating")) %></strong> <%#: Eval("RmRatedBy") == null ? "" : "by " + Eval("RmRatedBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("RmRatedUtc")) %> <%#: Eval("RmNote") == null ? "" : "· " + Eval("RmNote") %></div>
                <div class="small">Controls: <%#: Regtech.Code.Display.List(ControlCodes(Container.DataItem)) %></div>
                <asp:HiddenField runat="server" ID="RiskRowVersion" Value='<%# Convert.ToBase64String((byte[])Eval("RowVersion")) %>' />
                <asp:Panel runat="server" Visible='<%# IsRiskManager %>' CssClass="row g-2 mt-1">
                    <div class="col-md-3"><asp:DropDownList runat="server" ID="RmList" CssClass="form-select form-select-sm" /></div>
                    <div class="col-md-6"><asp:TextBox runat="server" ID="RmNoteBox" CssClass="form-control form-control-sm" MaxLength="2000" placeholder="RM note" /></div>
                    <div class="col-md-3"><asp:Button runat="server" CommandName="Rm" CommandArgument='<%# Eval("Id") %>' Text="Set RM rating" CssClass="btn btn-sm btn-outline-primary" /></div>
                </asp:Panel>
                <asp:Panel runat="server" Visible='<%# CanPrepare %>' CssClass="row g-2 mt-1">
                    <div class="col-md-6"><asp:DropDownList runat="server" ID="ControlList" CssClass="form-select form-select-sm" /></div>
                    <div class="col-md-6">
                        <asp:Button runat="server" CommandName="Link" CommandArgument='<%# Eval("Id") %>' Text="Link control" CssClass="btn btn-sm btn-outline-secondary me-1" />
                        <asp:Button runat="server" CommandName="Unlink" CommandArgument='<%# Eval("Id") %>' Text="Unlink" CssClass="btn btn-sm btn-outline-secondary" />
                    </div>
                </asp:Panel>
            </div>
        </ItemTemplate>
    </asp:Repeater>
    <asp:Panel runat="server" ID="AddRiskPanel" CssClass="row g-2 mb-4">
        <div class="col-md-4"><asp:TextBox runat="server" ID="RiskTitle" CssClass="form-control" MaxLength="300" placeholder="Risk title" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="RiskCategory" CssClass="form-control" MaxLength="100" placeholder="Category" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="RiskOwnerBox" CssClass="form-control" MaxLength="200" placeholder="Risk owner" /></div>
        <div class="col-md-3"><asp:TextBox runat="server" ID="RiskDescription" CssClass="form-control" MaxLength="2000" placeholder="Description" /></div>
        <div class="col-md-1"><asp:Button runat="server" Text="Add" CssClass="btn btn-primary" OnClick="AddRisk_Click" /></div>
    </asp:Panel>

    <h3 class="h5 mt-4">Prior findings</h3>
    <p class="small text-muted">Informational input to the "previous internal audit reports" factor (para 21(1)); they do not change the score by themselves.</p>
    <asp:GridView runat="server" ID="FindingsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="None recorded.">
        <Columns>
            <asp:BoundField DataField="Reference" HeaderText="Reference" />
            <asp:BoundField DataField="Title" HeaderText="Finding" />
            <asp:TemplateField HeaderText="Rating"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Rating")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Reported"><ItemTemplate><%#: Regtech.Code.Display.Date(Eval("ReportedOn")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %> <%#: Regtech.Code.Display.Date(Eval("ClosedOn")) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Source" HeaderText="Source" />
        </Columns>
    </asp:GridView>
    <asp:Panel runat="server" ID="AddFindingPanel" CssClass="row g-2 mb-4">
        <div class="col-md-2"><asp:TextBox runat="server" ID="FindingRef" CssClass="form-control" MaxLength="100" placeholder="Reference" /></div>
        <div class="col-md-3"><asp:TextBox runat="server" ID="FindingTitle" CssClass="form-control" MaxLength="300" placeholder="Finding" /></div>
        <div class="col-md-1"><asp:DropDownList runat="server" ID="FindingRatingList" CssClass="form-select" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="FindingReported" CssClass="form-control" TextMode="Date" ToolTip="Reported on" /></div>
        <div class="col-md-1"><asp:DropDownList runat="server" ID="FindingStatusList" CssClass="form-select" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="FindingClosed" CssClass="form-control" TextMode="Date" ToolTip="Closed on" /></div>
        <div class="col-md-1"><asp:Button runat="server" Text="Add" CssClass="btn btn-primary" OnClick="AddFinding_Click" /></div>
        <div class="col-md-6"><asp:TextBox runat="server" ID="FindingSource" CssClass="form-control" MaxLength="300" placeholder="Source (report name)" /></div>
    </asp:Panel>

    <h3 class="h5 mt-4">Audit coverage history</h3>
    <asp:GridView runat="server" ID="CoverageGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="Never audited.">
        <Columns>
            <asp:TemplateField HeaderText="Completed"><ItemTemplate><%#: Regtech.Code.Display.Date(Eval("CompletedOn")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Period"><ItemTemplate><%#: Regtech.Code.Display.Period((DateTime?)Eval("PeriodFrom"), (DateTime?)Eval("PeriodTo")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Engagement"><ItemTemplate><%# Eval("EngagementId") == null ? "" : "<a href=\"/Engagements/Detail?id=" + Eval("EngagementId") + "\">" + Server.HtmlEncode((string)Eval("EngagementReference")) + "</a>" %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Note" HeaderText="Note" />
        </Columns>
    </asp:GridView>
    <asp:Panel runat="server" ID="AddCoveragePanel" CssClass="row g-2 mb-4">
        <div class="col-md-2"><asp:TextBox runat="server" ID="CoverageFrom" CssClass="form-control" TextMode="Date" ToolTip="Period from" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="CoverageTo" CssClass="form-control" TextMode="Date" ToolTip="Period to" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="CoverageCompleted" CssClass="form-control" TextMode="Date" ToolTip="Completed on" /></div>
        <div class="col-md-3"><asp:DropDownList runat="server" ID="CoverageEngagement" CssClass="form-select" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="CoverageNote" CssClass="form-control" MaxLength="1000" placeholder="Note" /></div>
        <div class="col-md-1"><asp:Button runat="server" Text="Record" CssClass="btn btn-primary" OnClick="AddCoverage_Click" /></div>
    </asp:Panel>

    <asp:Panel runat="server" ID="EditPanel" CssClass="card card-body mt-4">
        <h3 class="h5">Item details</h3>
        <asp:HiddenField runat="server" ID="ItemRowVersion" />
        <div class="row g-2">
            <div class="col-md-2"><asp:DropDownList runat="server" ID="KindList" CssClass="form-select" /></div>
            <div class="col-md-2"><asp:TextBox runat="server" ID="CodeBox" CssClass="form-control" MaxLength="50" /></div>
            <div class="col-md-4"><asp:TextBox runat="server" ID="NameBox" CssClass="form-control" MaxLength="200" /></div>
            <div class="col-md-4"><asp:DropDownList runat="server" ID="UnitList" CssClass="form-select" /></div>
            <div class="col-md-4"><asp:TextBox runat="server" ID="OwnerBox" CssClass="form-control" MaxLength="200" placeholder="Risk owner" /></div>
            <div class="col-md-6"><asp:TextBox runat="server" ID="DescriptionBox" CssClass="form-control" MaxLength="2000" placeholder="Description" /></div>
            <div class="col-md-2"><asp:CheckBox runat="server" ID="ActiveBox" Text=" Active" /></div>
        </div>
        <div class="mt-2"><asp:Button runat="server" Text="Save item" CssClass="btn btn-outline-primary" OnClick="Save_Click" /></div>
    </asp:Panel>
</asp:Content>
