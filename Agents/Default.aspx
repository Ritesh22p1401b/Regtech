<%@ Page Title="AI agents" Language="C#" Async="true" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech.Agents.AgentsWorkspace" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Engagement" /></p>
    <h2>AI agents <small class="text-muted"><asp:Literal runat="server" ID="EngagementText" Mode="Encode" /></small></h2>
    <div class="alert alert-info">
        Agents read engagement data through permission-checked tools and produce <strong>drafts for human review</strong>.
        Anything they would create (evidence requests, audit programmes, findings) becomes a <strong>proposal</strong> that the engagement lead or a partner must approve.
        Engagement data is treated as Confidential and is sent only to model profiles allowed to receive it.
    </div>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />

    <h3 class="h5 mt-4">Pending approvals</h3>
    <asp:GridView runat="server" ID="ApprovalsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No proposals are waiting.">
        <Columns>
            <asp:TemplateField HeaderText="Proposal">
                <ItemTemplate>
                    <a href='<%#: "/Agents/Run?id=" + Eval("RunId") + "#approvals" %>'><%#: Eval("Summary") %></a>
                    <%# (bool)Eval("InjectionSuspected") ? "<span class=\"badge text-bg-danger ms-1\">Injection suspected</span>" : "" %>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Kind"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Kind")) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="AgentName" HeaderText="Agent" />
            <asp:TemplateField HeaderText="Raised"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Eval("CreatedUtc")) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="StartPanel" CssClass="card card-body mb-4 mt-4">
        <h3 class="h5">Start a run</h3>
        <div class="row g-3">
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="AgentList" CssClass="form-label">Agent</asp:Label>
                <asp:DropDownList runat="server" ID="AgentList" CssClass="form-select" />
            </div>
            <div class="col-md-8">
                <asp:Label runat="server" AssociatedControlID="ProfileList" CssClass="form-label">Model profile</asp:Label>
                <asp:DropDownList runat="server" ID="ProfileList" CssClass="form-select" />
                <div class="form-text">Only enabled chat profiles with structured output that allow Confidential data are listed. Switching provider (Gemini, custom LLM) is only a profile choice.</div>
            </div>
            <div class="col-md-12">
                <asp:Label runat="server" AssociatedControlID="TaskBox" CssClass="form-label">Task</asp:Label>
                <asp:TextBox runat="server" ID="TaskBox" TextMode="MultiLine" Rows="3" CssClass="form-control" MaxLength="2000" />
                <div class="form-text">Do not paste customer identifiers (Aadhaar, PAN, account numbers) into the task.</div>
            </div>
        </div>
        <div><asp:Button runat="server" ID="StartButton" Text="Start run" CssClass="btn btn-primary mt-3" OnClick="Start_Click" /></div>
    </asp:Panel>
    <asp:Panel runat="server" ID="CannotStartPanel" CssClass="alert alert-warning mt-4" Visible="false">
        <asp:Literal runat="server" ID="CannotStartText" Mode="Encode" />
    </asp:Panel>

    <h3 class="h5 mt-4">Runs</h3>
    <asp:GridView runat="server" ID="RunsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No agent runs yet.">
        <Columns>
            <asp:TemplateField HeaderText="Started"><ItemTemplate><a href='<%#: "/Agents/Run?id=" + Eval("Id") %>'><%#: Regtech.Code.Display.DateTimeUtc(Eval("StartedUtc")) %></a></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="AgentName" HeaderText="Agent" />
            <asp:BoundField DataField="TaskExcerpt" HeaderText="Task" />
            <asp:TemplateField HeaderText="Status">
                <ItemTemplate>
                    <span class='<%#: Regtech.Code.Display.AgentCss(Eval("Status")) %>'><%#: Regtech.Code.Display.Name(Eval("Status")) %></span>
                    <%# (bool)Eval("InjectionSuspected") ? "<span class=\"badge text-bg-danger ms-1\">Injection suspected</span>" : "" %>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Steps"><ItemTemplate><%#: Eval("StepCount") + " / " + Eval("StepBudget") %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="PendingApprovals" HeaderText="Pending" />
            <asp:BoundField DataField="InitiatedByName" HeaderText="By" />
        </Columns>
    </asp:GridView>

    <h3 class="h5 mt-4">Agent catalogue</h3>
    <asp:Repeater runat="server" ID="CatalogueRepeater">
        <ItemTemplate>
            <div class="card card-body mb-2">
                <div>
                    <strong><%#: Eval("Name") %></strong> <code class="ms-2"><%#: Eval("PromptVersion") %></code>
                    <%# Eval("Limitation") == null ? "<span class=\"badge text-bg-success ms-2\">Ready</span>" : "<span class=\"badge text-bg-warning ms-2\">Limited</span>" %>
                </div>
                <div class="small"><%#: Eval("Mission") %></div>
                <%# Eval("Limitation") == null ? "" : "<div class=\"small text-warning\">" + Server.HtmlEncode((string)Eval("Limitation")) + "</div>" %>
                <div class="small text-muted">Tools: <%#: ToolList(Container.DataItem) %></div>
            </div>
        </ItemTemplate>
    </asp:Repeater>
</asp:Content>
