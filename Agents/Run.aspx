<%@ Page Title="Agent run" Language="C#" Async="true" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Run.aspx.cs" Inherits="Regtech.Agents.AgentRunPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; AI agents" /><asp:HyperLink runat="server" ID="ParentLink" CssClass="ms-3" Text="&uarr; Parent run" Visible="false" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /> <asp:Label runat="server" ID="StatusBadge" /></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="text-muted"><asp:Literal runat="server" ID="ReasonText" Mode="Encode" /></p>
    <asp:Panel runat="server" ID="InjectionPanel" CssClass="alert alert-danger" Visible="false">
        <strong>Prompt injection suspected.</strong> Content this run read contains text that resembles instructions. It was passed to the model as data only,
        and nothing was written without approval. Check the flagged steps and any proposals carefully.
    </asp:Panel>

    <dl class="row small">
        <dt class="col-sm-3">Task</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="TaskText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Started</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="StartedText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Model</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ModelText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Prompt</dt><dd class="col-sm-9"><code><asp:Literal runat="server" ID="PromptText" Mode="Encode" /></code></dd>
        <dt class="col-sm-3">Steps</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="StepsText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Highest data class sent</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ClassText" Mode="Encode" /></dd>
    </dl>

    <asp:Panel runat="server" ID="ControlPanel" CssClass="card card-body mb-4">
        <asp:Button runat="server" ID="ContinueButton" Text="Continue run" CssClass="btn btn-primary me-2" OnClick="Continue_Click" />
        <asp:Panel runat="server" ID="CancelPanel" CssClass="mt-2">
            <asp:Label runat="server" AssociatedControlID="CancelReasonBox" CssClass="form-label">Reason for cancelling (optional)</asp:Label>
            <asp:TextBox runat="server" ID="CancelReasonBox" CssClass="form-control mb-2" MaxLength="500" />
            <asp:Button runat="server" ID="CancelButton" Text="Cancel run" CssClass="btn btn-outline-danger" OnClick="Cancel_Click" />
        </asp:Panel>
    </asp:Panel>

    <asp:Panel runat="server" ID="FinalPanel" CssClass="card card-body mb-4" Visible="false">
        <h3 class="h5">Draft output <span class="badge text-bg-warning">Draft for human review, not audit evidence</span></h3>
        <pre class="border rounded p-2 bg-light" style="white-space:pre-wrap"><asp:Literal runat="server" ID="FinalText" Mode="Encode" /></pre>
        <asp:Literal runat="server" ID="RejectedCitationsText" Mode="Encode" />
        <h4 class="h6 mt-2">Validated citations</h4>
        <asp:Repeater runat="server" ID="CitationsRepeater">
            <HeaderTemplate><ul class="small"></HeaderTemplate>
            <ItemTemplate><li><a href='<%#: "/Library/Clause?id=" + Eval("ClauseId") %>'><%#: Eval("CitationText") %></a></li></ItemTemplate>
            <FooterTemplate></ul></FooterTemplate>
        </asp:Repeater>
        <asp:Literal runat="server" ID="NoCitationsText" Mode="Encode" />
    </asp:Panel>

    <h3 class="h5 mt-4" id="approvals">Proposals and questions</h3>
    <asp:Repeater runat="server" ID="ApprovalsRepeater" OnItemCommand="Approvals_ItemCommand">
        <ItemTemplate>
            <div class="card card-body mb-2">
                <div>
                    <span class='<%#: Regtech.Code.Display.AgentCss(Eval("Status")) %>'><%#: Regtech.Code.Display.Name(Eval("Status")) %></span>
                    <strong class="ms-2"><%#: Regtech.Code.Display.Name(Eval("Kind")) %>:</strong> <%#: Eval("Summary") %>
                    <%# (bool)Eval("InjectionSuspected") ? "<span class=\"badge text-bg-danger ms-1\">Injection suspected in this run</span>" : "" %>
                </div>
                <pre class="small border rounded p-2 bg-light mt-2 mb-1" style="white-space:pre-wrap"><%#: Eval("PayloadJson") %></pre>
                <div class="small text-muted"><%#: DecisionText(Container.DataItem) %></div>
                <%# Eval("RetainedNote") == null ? "" : "<div class=\"small text-warning\">" + Server.HtmlEncode((string)Eval("RetainedNote")) + "</div>" %>
                <%# Eval("CreatedEntityId") == null ? "" : "<div class=\"small\"><a href=\"/Evidence/Request?id=" + Eval("CreatedEntityId") + "\">Draft evidence request created (Not requested; send it from the evidence workspace)</a></div>" %>
                <asp:Panel runat="server" Visible='<%# (bool)Eval("CanDecide") %>' CssClass="mt-2">
                    <asp:HiddenField runat="server" ID="ApprovalRowVersion" Value='<%# Convert.ToBase64String((byte[])Eval("RowVersion")) %>' />
                    <asp:TextBox runat="server" ID="NoteBox" CssClass="form-control form-control-sm mb-2" MaxLength="1000" placeholder="Note (required to reject)" />
                    <asp:Button runat="server" CommandName="Approve" CommandArgument='<%# Eval("Id") %>' Text="Approve" CssClass="btn btn-sm btn-success me-2" />
                    <asp:Button runat="server" CommandName="Reject" CommandArgument='<%# Eval("Id") %>' Text="Reject" CssClass="btn btn-sm btn-outline-danger" />
                </asp:Panel>
            </div>
        </ItemTemplate>
    </asp:Repeater>
    <asp:Literal runat="server" ID="NoApprovalsText" Mode="Encode" />

    <asp:Panel runat="server" ID="ChildrenPanel" Visible="false">
        <h3 class="h5 mt-4">Delegated runs</h3>
        <asp:GridView runat="server" ID="ChildrenGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None">
            <Columns>
                <asp:TemplateField HeaderText="Agent"><ItemTemplate><a href='<%#: "/Agents/Run?id=" + Eval("Id") %>'><%#: Eval("AgentName") %></a></ItemTemplate></asp:TemplateField>
                <asp:BoundField DataField="TaskExcerpt" HeaderText="Task" />
                <asp:TemplateField HeaderText="Status"><ItemTemplate><span class='<%#: Regtech.Code.Display.AgentCss(Eval("Status")) %>'><%#: Regtech.Code.Display.Name(Eval("Status")) %></span></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Steps"><ItemTemplate><%#: Eval("StepCount") + " / " + Eval("StepBudget") %></ItemTemplate></asp:TemplateField>
            </Columns>
        </asp:GridView>
    </asp:Panel>

    <h3 class="h5 mt-4">Steps</h3>
    <p class="small text-muted">What the agent asked for, what the server allowed, and exactly what the model was shown. Model calls are also in the AI execution log (hashes only).</p>
    <asp:Repeater runat="server" ID="StepsRepeater">
        <ItemTemplate>
            <div class="border-start border-3 ps-3 mb-3">
                <div>
                    <strong>#<%#: Eval("Sequence") %></strong>
                    <span class="ms-1"><%#: Regtech.Code.Display.Name(Eval("Kind")) %></span>
                    <%# Eval("ToolName") == null ? "" : "<code class=\"ms-1\">" + Server.HtmlEncode((string)Eval("ToolName")) + "</code>" %>
                    <span class='<%#: Regtech.Code.Display.AgentCss(Eval("Outcome")) + " ms-1" %>'><%#: Regtech.Code.Display.Name(Eval("Outcome")) %></span>
                    <%# (bool)Eval("InjectionSuspected") ? "<span class=\"badge text-bg-danger ms-1\">Injection suspected</span>" : "" %>
                    <%# Eval("ChildRunId") == null ? "" : "<a class=\"ms-2 small\" href=\"/Agents/Run?id=" + Eval("ChildRunId") + "\">delegated run</a>" %>
                </div>
                <%# Eval("Reason") == null ? "" : "<div class=\"small text-muted\">Reason given: " + Server.HtmlEncode((string)Eval("Reason")) + "</div>" %>
                <%# Eval("ArgumentsJson") == null ? "" : "<div class=\"small\">Arguments: <code>" + Server.HtmlEncode((string)Eval("ArgumentsJson")) + "</code></div>" %>
                <%# Eval("ResultText") == null ? "" : "<pre class=\"small border rounded p-2 bg-light mt-1 mb-0\" style=\"white-space:pre-wrap;max-height:20em;overflow:auto\">" + Server.HtmlEncode((string)Eval("ResultText")) + "</pre>" %>
            </div>
        </ItemTemplate>
    </asp:Repeater>
</asp:Content>
