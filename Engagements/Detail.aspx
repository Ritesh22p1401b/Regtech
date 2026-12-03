<%@ Page Title="Engagement" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Detail.aspx.cs" Inherits="Regtech.Engagements.Detail" %>
<%@ Register Src="~/Engagements/EngagementForm.ascx" TagPrefix="ra" TagName="EngagementForm" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; All engagements" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /></h2>
    <p>
        <span class="badge bg-secondary"><asp:Literal runat="server" ID="StatusLabel" Mode="Encode" /></span>
        <asp:Literal runat="server" ID="EntityLabel" Mode="Encode" />
        <asp:HyperLink runat="server" ID="EvidenceLink" CssClass="btn btn-sm btn-outline-primary ms-2" Text="Evidence workspace" />
        <asp:HyperLink runat="server" ID="ProgrammeLink" CssClass="btn btn-sm btn-outline-primary ms-2" Text="Audit programme" />
        <asp:HyperLink runat="server" ID="WorkpapersLink" CssClass="btn btn-sm btn-outline-primary ms-2" Text="Workpapers" />
        <asp:HyperLink runat="server" ID="AnalyticsLink" CssClass="btn btn-sm btn-outline-primary ms-2" Text="Transaction analytics" />
        <asp:HyperLink runat="server" ID="FindingsLink" CssClass="btn btn-sm btn-outline-primary ms-2" Text="Findings and reports" />
        <asp:HyperLink runat="server" ID="AgentsLink" CssClass="btn btn-sm btn-outline-primary ms-2" Text="AI agents" />
    </p>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <%-- Status workflow --%>
    <div class="card card-body mb-4">
        <h3 class="h5">Status</h3>
        <asp:BulletedList runat="server" ID="PlanningGaps" CssClass="text-warning" />
        <asp:Panel runat="server" ID="TransitionPanel">
            <div class="mb-2 col-md-8">
                <asp:Label runat="server" AssociatedControlID="Reason" CssClass="form-label">Reason (required to cancel)</asp:Label>
                <asp:TextBox runat="server" ID="Reason" CssClass="form-control" MaxLength="4000" />
            </div>
            <asp:Repeater runat="server" ID="Transitions" OnItemCommand="Transitions_ItemCommand">
                <ItemTemplate>
                    <asp:Button runat="server" CssClass="btn btn-outline-primary me-2" CommandName="Move"
                        CommandArgument='<%# (int)Container.DataItem %>' Text='<%# "Move to " + Regtech.Code.Display.Name(Container.DataItem) %>' />
                </ItemTemplate>
            </asp:Repeater>
        </asp:Panel>
        <asp:PlaceHolder runat="server" ID="NoTransitions"><p class="text-muted mb-0">No status changes are available to you.</p></asp:PlaceHolder>
    </div>

    <%-- Details --%>
    <h3>Details</h3>
    <ra:EngagementForm runat="server" ID="DetailsForm" />
    <asp:Button runat="server" ID="SaveDetailsButton" Text="Save details" CssClass="btn btn-primary mt-3 mb-4" OnClick="SaveDetails_Click" />

    <%-- Scope units --%>
    <h3>Business units in scope</h3>
    <asp:CheckBoxList runat="server" ID="ScopeUnits" RepeatColumns="3" CssClass="mb-2" />
    <asp:PlaceHolder runat="server" ID="NoUnits"><p class="text-muted">The entity has no active business units yet.</p></asp:PlaceHolder>
    <asp:Button runat="server" ID="SaveScopeButton" Text="Save scope" CssClass="btn btn-primary mb-4" OnClick="SaveScope_Click" />

    <%-- Team --%>
    <h3>Audit team</h3>
    <asp:GridView runat="server" ID="TeamGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.TeamMemberView" DataKeyNames="TeamMemberId" OnRowCommand="TeamGrid_RowCommand">
        <Columns>
            <asp:BoundField DataField="DisplayName" HeaderText="Name" />
            <asp:TemplateField HeaderText="Role"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Role) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField>
                <ItemTemplate>
                    <asp:LinkButton runat="server" CommandName="RemoveMember" CommandArgument='<%# Item.TeamMemberId %>' Text="Remove" />
                </ItemTemplate>
            </asp:TemplateField>
        </Columns>
    </asp:GridView>
    <asp:Panel runat="server" ID="AddTeamPanel" CssClass="row g-2 col-md-8 mb-4">
        <div class="col-md-6"><asp:DropDownList runat="server" ID="Candidate" CssClass="form-select" /></div>
        <div class="col-md-3"><asp:DropDownList runat="server" ID="TeamRole" CssClass="form-select" /></div>
        <div class="col-md-3"><asp:Button runat="server" ID="AddTeamButton" Text="Add to team" CssClass="btn btn-primary" OnClick="AddTeam_Click" /></div>
    </asp:Panel>

    <%-- History --%>
    <h3>Regulatory sources for this period</h3>
    <p class="small text-muted">Published library versions whose stated scope includes this entity's category
       (<asp:Literal runat="server" ID="SourcesCategory" Mode="Encode" />) and whose effective dates overlap the engagement period.</p>
    <asp:Panel runat="server" ID="SourcesWarningPanel" CssClass="alert alert-warning"><asp:Literal runat="server" ID="SourcesWarning" Mode="Encode" /></asp:Panel>
    <asp:GridView runat="server" ID="SourcesGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.ApplicableSource">
        <Columns>
            <asp:TemplateField HeaderText="Source">
                <ItemTemplate><a href="/Library/Version?id=<%#: Item.VersionId %>"><%#: Item.Title %></a>
                    <div class="small text-muted"><%#: Item.ReferenceNumber %> &middot; <%#: Item.VersionLabel %></div></ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Applies">
                <ItemTemplate><%#: Regtech.Code.Display.Date(Item.AppliesFrom) %> &ndash; <%#: Regtech.Code.Display.Date(Item.AppliesTo) %><%#: Item.CoversWholePeriod ? "" : " (part of period)" %></ItemTemplate>
            </asp:TemplateField>
            <asp:BoundField DataField="ApprovedObligationCount" HeaderText="Approved obligations" />
        </Columns>
    </asp:GridView>
    <asp:Panel runat="server" ID="ExcludedPanel">
        <p class="small mb-1">Published sources <strong>not applied</strong> because their stated scope excludes this category:</p>
        <asp:Repeater runat="server" ID="ExcludedList" ItemType="Regtech.Application.Library.ExcludedSource">
            <HeaderTemplate><ul class="small text-muted"></HeaderTemplate>
            <ItemTemplate><li><%#: Item.Title %> (<%#: Item.VersionLabel %>): <%#: Regtech.Code.Display.List(Item.Categories) %></li></ItemTemplate>
            <FooterTemplate></ul></FooterTemplate>
        </asp:Repeater>
    </asp:Panel>

    <h3>History</h3>
    <p class="text-muted">From the append-only audit trail.</p>
    <asp:GridView runat="server" ID="HistoryGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.AuditEventView">
        <Columns>
            <asp:TemplateField HeaderText="When"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Item.OccurredUtc) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="ActorDisplayName" HeaderText="By" />
            <asp:BoundField DataField="Action" HeaderText="Action" />
            <asp:BoundField DataField="Details" HeaderText="Details" />
        </Columns>
    </asp:GridView>
</asp:Content>
