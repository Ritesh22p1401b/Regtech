<%@ Page Title="Risk and audit planning" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech.Risk.RiskDashboardPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Risk-based internal audit <small class="text-muted"><asp:Literal runat="server" ID="EntityText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />

    <asp:Panel runat="server" ID="ChoosePanel">
        <p>Choose a regulated entity. Risk assessment and the Annual Audit Plan are kept per entity.</p>
        <asp:GridView runat="server" ID="EntitiesGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="You are not an audit member of any organisation with entities.">
            <Columns>
                <asp:TemplateField HeaderText="Entity"><ItemTemplate><a href='<%#: "/Risk/?entity=" + Eval("EntityId") %>'><%#: Eval("EntityName") %></a></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Category"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Category")) %></ItemTemplate></asp:TemplateField>
                <asp:BoundField DataField="OrganisationName" HeaderText="Organisation" />
            </Columns>
        </asp:GridView>
    </asp:Panel>

    <asp:Panel runat="server" ID="DashboardPanel" Visible="false">
        <div class="alert alert-secondary small">
            <asp:Literal runat="server" ID="ApplicabilityText" Mode="Encode" />
            Internal Audit's assessment is independent of the Risk Management function's ratings, which are shown alongside but never feed the score (para 13).
            Ratings come only from the approved methodology; AI output is draft and cannot change a score.
        </div>
        <p>
            <asp:HyperLink runat="server" ID="UniverseLink" CssClass="btn btn-outline-primary btn-sm me-2" Text="Audit universe and risk register" />
            <asp:HyperLink runat="server" ID="ControlsLink" CssClass="btn btn-outline-primary btn-sm" Text="Control library" />
        </p>

        <div class="row g-3 mb-4">
            <div class="col-md-3"><div class="card card-body"><div class="small text-muted">Universe items</div><div class="fs-4"><asp:Literal runat="server" ID="UniverseCountText" Mode="Encode" /></div></div></div>
            <div class="col-md-3"><div class="card card-body"><div class="small text-muted">Assessed (approved)</div><div class="fs-4"><asp:Literal runat="server" ID="AssessedText" Mode="Encode" /></div></div></div>
            <div class="col-md-3"><div class="card card-body"><div class="small text-muted">Assessment over 12 months old (para 22)</div><div class="fs-4"><asp:Literal runat="server" ID="StaleText" Mode="Encode" /></div></div></div>
            <div class="col-md-3"><div class="card card-body"><div class="small text-muted">Controls approved / draft</div><div class="fs-4"><asp:Literal runat="server" ID="ControlsText" Mode="Encode" /></div></div></div>
        </div>

        <div class="row g-4">
            <div class="col-lg-5">
                <h3 class="h5">Risk matrix (current approved ratings)</h3>
                <asp:Literal runat="server" ID="HeatHtml" Mode="PassThrough" />
                <asp:Literal runat="server" ID="NoHeatText" Mode="Encode" />
            </div>
            <div class="col-lg-7">
                <h3 class="h5">Waiting for a decision</h3>
                <asp:GridView runat="server" ID="PendingGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="Nothing is waiting.">
                    <Columns>
                        <asp:BoundField DataField="Kind" HeaderText="Kind" />
                        <asp:TemplateField HeaderText="Item"><ItemTemplate><a href='<%#: Eval("Url") %>'><%#: Eval("Title") %></a></ItemTemplate></asp:TemplateField>
                        <asp:BoundField DataField="By" HeaderText="By" />
                        <asp:TemplateField HeaderText="Since"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Eval("Since")) %></ItemTemplate></asp:TemplateField>
                    </Columns>
                </asp:GridView>
                <h3 class="h5 mt-3">Needs attention</h3>
                <asp:Literal runat="server" ID="AttentionHtml" Mode="PassThrough" />
            </div>
        </div>

        <h3 class="h5 mt-4">Methodology versions</h3>
        <asp:GridView runat="server" ID="MethodologiesGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No methodology yet. Create one below; assessments need an approved version.">
            <Columns>
                <asp:TemplateField HeaderText="Version"><ItemTemplate><a href='<%#: "/Risk/Methodology?id=" + Eval("Id") %>'><%#: "v" + Eval("VersionNumber") + " · " + Eval("Name") %></a></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Basis"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Basis")) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %></ItemTemplate></asp:TemplateField>
                <asp:BoundField DataField="BoardApprovalReference" HeaderText="Board / ACB approval" />
            </Columns>
        </asp:GridView>
        <asp:Panel runat="server" ID="NewMethodologyPanel" CssClass="row g-2 col-lg-10 mb-4">
            <div class="col-md-5"><asp:TextBox runat="server" ID="MethodologyName" CssClass="form-control" MaxLength="200" placeholder="Name, e.g. RBIA methodology 2027" /></div>
            <div class="col-md-4"><asp:DropDownList runat="server" ID="BasisList" CssClass="form-select" /></div>
            <div class="col-md-3"><asp:Button runat="server" Text="Create draft" CssClass="btn btn-primary" OnClick="CreateMethodology_Click" /></div>
        </asp:Panel>

        <h3 class="h5 mt-4">Annual Audit Plans</h3>
        <asp:GridView runat="server" ID="PlansGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No plans yet.">
            <Columns>
                <asp:TemplateField HeaderText="Plan"><ItemTemplate><a href='<%#: "/Risk/Plan?id=" + Eval("Id") %>'><%#: Eval("Title") %></a></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Period"><ItemTemplate><%#: Regtech.Code.Display.Period((DateTime?)Eval("PeriodStart"), (DateTime?)Eval("PeriodEnd")) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %></ItemTemplate></asp:TemplateField>
                <asp:BoundField DataField="IncludedItems" HeaderText="Audits planned" />
            </Columns>
        </asp:GridView>
        <asp:Panel runat="server" ID="NewPlanPanel" CssClass="row g-2 col-lg-10 mb-4">
            <div class="col-md-4"><asp:TextBox runat="server" ID="PlanTitle" CssClass="form-control" MaxLength="200" placeholder="Title, e.g. AAP 2027-28" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="PlanStart" CssClass="form-control" TextMode="Date" ToolTip="Period start" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="PlanEnd" CssClass="form-control" TextMode="Date" ToolTip="Period end" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Create plan" CssClass="btn btn-primary" OnClick="CreatePlan_Click" /></div>
        </asp:Panel>
    </asp:Panel>
</asp:Content>
