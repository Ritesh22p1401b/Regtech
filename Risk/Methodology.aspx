<%@ Page Title="Risk methodology" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Methodology.aspx.cs" Inherits="Regtech.Risk.MethodologyPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Risk dashboard" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /> <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusLabel" Mode="Encode" /></span></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />

    <dl class="row small">
        <dt class="col-sm-3">Basis</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="BasisText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Applicability</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ApplicabilityText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Formula version</dt><dd class="col-sm-9"><code><asp:Literal runat="server" ID="ShaText" Mode="Encode" /></code></dd>
        <dt class="col-sm-3">Workflow</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="WorkflowText" Mode="Encode" /></dd>
    </dl>

    <asp:Panel runat="server" ID="ProblemsPanel" CssClass="alert alert-warning">
        <strong>Before this version can be submitted:</strong>
        <asp:BulletedList runat="server" ID="ProblemsList" CssClass="mb-0 small" />
    </asp:Panel>

    <h3 class="h5 mt-4">Settings</h3>
    <p class="small text-muted">Scores are 1 (lowest risk / weakest control) to 5. Control-risk score = 6 − weighted control effectiveness. Thresholds decide Low / Medium / High.
        The seeded thresholds (2.33 / 3.67, equal thirds) are neutral defaults, <strong>not</strong> from RBI. RBI prescribes no audit frequencies or maximum interval: set them from the Board-approved policy (paras 10, 23).</p>
    <asp:HiddenField runat="server" ID="RowVersionField" />
    <div class="row g-2">
        <div class="col-md-6"><asp:Label runat="server" AssociatedControlID="NameBox" CssClass="form-label small">Name</asp:Label><asp:TextBox runat="server" ID="NameBox" CssClass="form-control" MaxLength="200" /></div>
        <div class="col-md-4"><asp:Label runat="server" AssociatedControlID="SourceBox" CssClass="form-label small">Source reference</asp:Label><asp:TextBox runat="server" ID="SourceBox" CssClass="form-control" MaxLength="1000" /></div>
        <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="SourceDateBox" CssClass="form-label small">Source effective from</asp:Label><asp:TextBox runat="server" ID="SourceDateBox" CssClass="form-control" TextMode="Date" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="InherentLowBox" CssClass="form-label small">Inherent: Low up to</asp:Label><asp:TextBox runat="server" ID="InherentLowBox" CssClass="form-control" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="InherentMediumBox" CssClass="form-label small">Inherent: Medium up to</asp:Label><asp:TextBox runat="server" ID="InherentMediumBox" CssClass="form-control" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="ControlLowBox" CssClass="form-label small">Control risk: Low up to</asp:Label><asp:TextBox runat="server" ID="ControlLowBox" CssClass="form-control" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="ControlMediumBox" CssClass="form-label small">Control risk: Medium up to</asp:Label><asp:TextBox runat="server" ID="ControlMediumBox" CssClass="form-control" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="DesignWeightBox" CssClass="form-label small">Design effectiveness weight</asp:Label><asp:TextBox runat="server" ID="DesignWeightBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="OperatingWeightBox" CssClass="form-label small">Operating effectiveness weight</asp:Label><asp:TextBox runat="server" ID="OperatingWeightBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="UntestedBox" CssClass="form-label small">Score when operating effectiveness is untested</asp:Label><asp:TextBox runat="server" ID="UntestedBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-3"><asp:Label runat="server" AssociatedControlID="MaxIntervalBox" CssClass="form-label small">Maximum interval, months (para 10)</asp:Label><asp:TextBox runat="server" ID="MaxIntervalBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="FreqLowBox" CssClass="form-label small">Low: every … months</asp:Label><asp:TextBox runat="server" ID="FreqLowBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="FreqMediumBox" CssClass="form-label small">Medium</asp:Label><asp:TextBox runat="server" ID="FreqMediumBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="FreqHighBox" CssClass="form-label small">High</asp:Label><asp:TextBox runat="server" ID="FreqHighBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="FreqVeryHighBox" CssClass="form-label small">Very high</asp:Label><asp:TextBox runat="server" ID="FreqVeryHighBox" CssClass="form-control" TextMode="Number" /></div>
        <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="FreqExtremeBox" CssClass="form-label small">Extremely high</asp:Label><asp:TextBox runat="server" ID="FreqExtremeBox" CssClass="form-control" TextMode="Number" /></div>
    </div>
    <asp:Button runat="server" ID="SaveButton" Text="Save settings" CssClass="btn btn-outline-primary mt-2" OnClick="Save_Click" />

    <h3 class="h5 mt-4">Inherent-risk factors</h3>
    <asp:Repeater runat="server" ID="FactorsRepeater" OnItemCommand="Factors_ItemCommand">
        <HeaderTemplate><table class="table table-sm align-middle"><thead><tr><th>#</th><th>Factor</th><th>Source</th><th style="width:8em">Weight</th><th></th></tr></thead><tbody></HeaderTemplate>
        <ItemTemplate>
            <tr>
                <td><%#: Eval("Sequence") %></td>
                <td><asp:TextBox runat="server" ID="FactorName" CssClass="form-control form-control-sm" Text='<%# Eval("Name") %>' MaxLength="200" Enabled='<%# CanEdit %>' /><div class="small text-muted"><%#: Eval("Guidance") %></div></td>
                <td class="small"><%#: Eval("SourceReference") %><asp:HiddenField runat="server" ID="FactorSource" Value='<%# Eval("SourceReference") %>' /><asp:HiddenField runat="server" ID="FactorGuidance" Value='<%# Eval("Guidance") %>' /></td>
                <td><asp:TextBox runat="server" ID="FactorWeight" CssClass="form-control form-control-sm" TextMode="Number" Text='<%# Eval("Weight") %>' Enabled='<%# CanEdit %>' /></td>
                <td class="text-nowrap"><asp:Button runat="server" CommandName="Save" CommandArgument='<%# Eval("Id") %>' Text="Save" CssClass="btn btn-sm btn-outline-primary me-1" Visible='<%# CanEdit %>' />
                    <asp:Button runat="server" CommandName="Remove" CommandArgument='<%# Eval("Id") %>' Text="Remove" CssClass="btn btn-sm btn-outline-danger" Visible='<%# CanEdit %>' /></td>
            </tr>
        </ItemTemplate>
        <FooterTemplate></tbody></table></FooterTemplate>
    </asp:Repeater>
    <asp:Panel runat="server" ID="AddFactorPanel" CssClass="row g-2 mb-3">
        <div class="col-md-4"><asp:TextBox runat="server" ID="NewFactorName" CssClass="form-control" MaxLength="200" placeholder="Factor name" /></div>
        <div class="col-md-4"><asp:TextBox runat="server" ID="NewFactorSource" CssClass="form-control" MaxLength="300" placeholder="Source (e.g. bank policy section)" /></div>
        <div class="col-md-2"><asp:TextBox runat="server" ID="NewFactorWeight" CssClass="form-control" TextMode="Number" Text="1" /></div>
        <div class="col-md-2"><asp:Button runat="server" Text="Add factor" CssClass="btn btn-outline-primary" OnClick="AddFactor_Click" /></div>
    </asp:Panel>

    <h3 class="h5 mt-4">Risk matrix</h3>
    <asp:Repeater runat="server" ID="CellsRepeater" OnItemCommand="Cells_ItemCommand">
        <HeaderTemplate><table class="table table-sm align-middle"><thead><tr><th>Inherent</th><th>Control risk</th><th>Cell</th><th>Overall rating</th><th>Flags</th><th>Explanation</th><th></th></tr></thead><tbody></HeaderTemplate>
        <ItemTemplate>
            <tr class='<%#: Regtech.Code.Display.RatingCss(Eval("Rating")) %>'>
                <td><%#: Eval("Inherent") %></td>
                <td><%#: Eval("Control") %></td>
                <td style="width:5em"><asp:TextBox runat="server" ID="CellLabel" CssClass="form-control form-control-sm" Text='<%# Eval("Label") %>' MaxLength="10" Enabled='<%# CanEdit %>' /></td>
                <td><asp:DropDownList runat="server" ID="CellRating" CssClass="form-select form-select-sm" Enabled='<%# CanEdit %>' /></td>
                <td class="small text-nowrap">
                    <asp:CheckBox runat="server" ID="CellFull" Text=" 100% testing" Checked='<%# Eval("FullTesting") %>' Enabled='<%# CanEdit %>' /><br />
                    <asp:CheckBox runat="server" ID="CellEscalate" Text=" escalate if increasing" Checked='<%# Eval("EscalateOnIncreasingTrend") %>' Enabled='<%# CanEdit %>' /><br />
                    <asp:CheckBox runat="server" ID="CellSurprise" Text=" surprise testing" Checked='<%# Eval("SurpriseTesting") %>' Enabled='<%# CanEdit %>' />
                </td>
                <td class="small"><%#: Eval("Explanation") %></td>
                <td><asp:Button runat="server" CommandName="Save" CommandArgument='<%# (int)Eval("Inherent") + "|" + (int)Eval("Control") %>' Text="Save" CssClass="btn btn-sm btn-outline-primary" Visible='<%# CanEdit %>' /></td>
            </tr>
        </ItemTemplate>
        <FooterTemplate></tbody></table></FooterTemplate>
    </asp:Repeater>

    <asp:Panel runat="server" ID="SubmitPanel" CssClass="card card-body mb-3">
        <p class="small mb-2">Submitting sends this version for approval. An engagement partner other than you records the Board / Audit Committee approval (para 4).</p>
        <div><asp:Button runat="server" Text="Submit for approval" CssClass="btn btn-primary" OnClick="Submit_Click" /></div>
    </asp:Panel>

    <asp:Panel runat="server" ID="DecidePanel" CssClass="card card-body mb-3">
        <h3 class="h5">Record the decision</h3>
        <div class="row g-2">
            <div class="col-md-5"><asp:TextBox runat="server" ID="BoardRefBox" CssClass="form-control" MaxLength="300" placeholder="Board / ACB resolution reference" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="BoardDateBox" CssClass="form-control" TextMode="Date" ToolTip="Approval date" /></div>
            <div class="col-md-4"><asp:TextBox runat="server" ID="DecisionNoteBox" CssClass="form-control" MaxLength="2000" placeholder="Note (required to return)" /></div>
        </div>
        <div class="mt-2">
            <asp:Button runat="server" Text="Approve and make current" CssClass="btn btn-success me-2" OnClick="Approve_Click" />
            <asp:Button runat="server" Text="Return to draft" CssClass="btn btn-outline-danger" OnClick="Return_Click" />
        </div>
    </asp:Panel>

    <asp:Button runat="server" ID="CopyButton" Text="Create a new draft version from this one" CssClass="btn btn-outline-primary" OnClick="Copy_Click" />
</asp:Content>
