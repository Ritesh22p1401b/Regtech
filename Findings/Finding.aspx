<%@ Page Title="Finding" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Finding.aspx.cs" Inherits="Regtech.Findings.FindingPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Findings" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" />
        <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusLabel" Mode="Encode" /></span>
        <asp:Label runat="server" ID="ProvenanceBadge" /></h2>
    <p class="small text-muted"><asp:Literal runat="server" ID="ContextText" Mode="Encode" /></p>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <asp:PlaceHolder runat="server" ID="ReturnNotePanel"><div class="alert alert-warning">Returned by the reviewer: <asp:Literal runat="server" ID="ReturnNoteText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:PlaceHolder runat="server" ID="WithdrawnPanel"><div class="alert alert-secondary">Withdrawn: <asp:Literal runat="server" ID="WithdrawnText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <%-- AI provenance --%>
    <asp:Panel runat="server" ID="AiPanel" CssClass="alert alert-info small">
        <strong><asp:Literal runat="server" ID="AiHeading" Mode="Encode" /></strong>
        <dl class="row mb-1 mt-1">
            <asp:Repeater runat="server" ID="AiDraftRepeater">
                <ItemTemplate><dt class="col-md-2"><%#: Eval("Key") %></dt><dd class="col-md-10" style="white-space: pre-line"><%#: Eval("Value") %></dd></ItemTemplate>
            </asp:Repeater>
        </dl>
        <asp:Button runat="server" ID="ConfirmButton" Text="I checked the condition against the linked evidence – confirm" CssClass="btn btn-sm btn-outline-primary" OnClick="Confirm_Click" />
    </asp:Panel>

    <%-- Content --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Finding</h3>
        <asp:Panel runat="server" ID="ContentPanel">
            <div class="row g-2">
                <div class="col-md-6"><label class="form-label small">Title</label><asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="300" /></div>
                <div class="col-md-2"><label class="form-label small">Rating</label><asp:DropDownList runat="server" ID="RatingList" CssClass="form-select" /></div>
                <div class="col-md-4"><label class="form-label small">Branch / unit</label><asp:DropDownList runat="server" ID="UnitList" CssClass="form-select" /></div>
                <div class="col-md-6"><label class="form-label small">Area</label><asp:TextBox runat="server" ID="AreaBox" CssClass="form-control" MaxLength="200" /></div>
                <div class="col-md-6"><label class="form-label small">Repeat of an earlier finding</label><asp:DropDownList runat="server" ID="RepeatList" CssClass="form-select" /></div>
                <div class="col-md-12"><label class="form-label small">Condition (what was found)</label><asp:TextBox runat="server" ID="ConditionBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
                <div class="col-md-12"><label class="form-label small">Criteria source note (bank policy and paragraph, when no library clause applies)</label><asp:TextBox runat="server" ID="CriteriaBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-6"><label class="form-label small">Cause (leave empty if not established)</label><asp:TextBox runat="server" ID="CauseBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-6"><label class="form-label small">Basis for the cause (what established it)</label><asp:TextBox runat="server" ID="BasisBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-6"><label class="form-label small">Effect / risk</label><asp:TextBox runat="server" ID="EffectBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-6"><label class="form-label small">Recommendation</label><asp:TextBox runat="server" ID="RecommendationBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-10">
                    <asp:CheckBox runat="server" ID="SeriousBox" Text=" Serious" CssClass="me-3" />
                    <asp:CheckBox runat="server" ID="IrregularityBox" Text=" Suspected irregularity – requires investigation" />
                    <div class="small text-muted">Both need an escalation record before the finding is issued. The system never concludes that an irregularity occurred.</div>
                </div>
                <div class="col-md-2 text-end"><asp:Button runat="server" ID="SaveButton" Text="Save" CssClass="btn btn-primary" OnClick="Save_Click" /></div>
            </div>
        </asp:Panel>
    </div>

    <%-- Criteria and evidence (team only) --%>
    <asp:Panel runat="server" ID="TracePanel" CssClass="card card-body mb-3">
        <h3 class="h5">Criteria and evidence</h3>
        <div class="small">Cited clauses:</div>
        <ul class="small">
            <asp:Repeater runat="server" ID="ClausesRepeater" OnItemCommand="Clauses_ItemCommand">
                <ItemTemplate>
                    <li class='<%#: (bool)Eval("Valid") ? "" : "text-danger" %>'><%#: Eval("Citation") %>
                        <asp:LinkButton runat="server" CommandName="Remove" CommandArgument='<%# Eval("ClauseId") %>' Text="remove" CssClass="ms-2 text-danger" Visible='<%# CanEdit %>' /></li>
                </ItemTemplate>
            </asp:Repeater>
        </ul>
        <asp:Panel runat="server" ID="ClausePanel" CssClass="row g-2 mb-3">
            <div class="col-md-8"><asp:TextBox runat="server" ID="ClauseBox" CssClass="form-control" placeholder="Clause id (a verified clause of a published library version)" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Cite clause" CssClass="btn btn-outline-primary" OnClick="AddClause_Click" /></div>
        </asp:Panel>
        <div class="small">Evidence and sources:</div>
        <ul class="small">
            <asp:Repeater runat="server" ID="LinksRepeater" OnItemCommand="Links_ItemCommand">
                <ItemTemplate>
                    <li><%#: Regtech.Code.Display.Name(Eval("Kind")) %>:
                        <asp:HyperLink runat="server" NavigateUrl='<%# Eval("Url") %>' Text='<%#: Eval("Text") %>' Visible='<%# Eval("Url") != null %>' />
                        <%#: Eval("Url") == null ? Eval("Text") : "" %>
                        <asp:LinkButton runat="server" CommandName="Remove" CommandArgument='<%# (int)Eval("Kind") + "|" + Eval("TargetId") %>' Text="unlink" CssClass="ms-2 text-danger" Visible='<%# CanEdit %>' /></li>
                </ItemTemplate>
            </asp:Repeater>
        </ul>
        <asp:Panel runat="server" ID="LinkPanel" CssClass="row g-2">
            <div class="col-md-8"><asp:DropDownList runat="server" ID="LinkList" CssClass="form-select" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Link" CssClass="btn btn-outline-primary" OnClick="AddLink_Click" /></div>
        </asp:Panel>
        <asp:BulletedList runat="server" ID="ProblemsList" CssClass="text-warning small mt-2" />
        <div class="mt-1">
            <asp:Button runat="server" ID="SubmitButton" Text="Submit for review" CssClass="btn btn-success" OnClick="Submit_Click" />
        </div>
        <asp:Panel runat="server" ID="WithdrawPanel" CssClass="row g-2 mt-2">
            <div class="col-md-8"><asp:TextBox runat="server" ID="WithdrawBox" CssClass="form-control" MaxLength="4000" placeholder="Reason for withdrawing (kept on record)" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Withdraw" CssClass="btn btn-outline-danger" OnClick="Withdraw_Click" /></div>
        </asp:Panel>
    </asp:Panel>

    <%-- Review (team only) --%>
    <asp:Panel runat="server" ID="ReviewCard" CssClass="card card-body mb-3">
        <h3 class="h5">Review and approval</h3>
        <p class="small"><asp:Literal runat="server" ID="ReviewText" Mode="Encode" /></p>
        <asp:Repeater runat="server" ID="NotesRepeater" OnItemCommand="Notes_ItemCommand">
            <ItemTemplate>
                <div class="border rounded p-2 mb-2">
                    <div><span class="badge text-bg-secondary"><%#: Regtech.Code.Display.Name(Eval("Status")) %></span> <%#: Eval("Text") %></div>
                    <div class="small text-muted"><%#: "Raised by " + Eval("RaisedBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("RaisedUtc")) %><%#: Eval("ClearedBy") == null ? "" : " · cleared by " + Eval("ClearedBy") %></div>
                    <div class="small"><%#: Eval("Response") == null ? "" : "Response (" + Eval("RespondedBy") + "): " + Eval("Response") %></div>
                    <asp:Panel runat="server" CssClass="row g-1 mt-1" Visible='<%# (bool)Eval("CanRespond") %>'>
                        <div class="col-md-9"><asp:TextBox runat="server" ID="ResponseBox" CssClass="form-control form-control-sm" MaxLength="2000" placeholder="Response" /></div>
                        <div class="col-md-3"><asp:Button runat="server" CommandName="Respond" CommandArgument='<%# Eval("Id") %>' Text="Respond" CssClass="btn btn-sm btn-outline-primary" /></div>
                    </asp:Panel>
                    <asp:Button runat="server" CommandName="Clear" CommandArgument='<%# Eval("Id") %>' Text="Clear" CssClass="btn btn-sm btn-outline-success mt-1" Visible='<%# (bool)Eval("CanClear") %>' />
                </div>
            </ItemTemplate>
        </asp:Repeater>
        <asp:Panel runat="server" ID="NotePanel" CssClass="row g-2">
            <div class="col-md-9"><asp:TextBox runat="server" ID="ReviewNoteBox" CssClass="form-control" MaxLength="4000" placeholder="Review note, or the reason for returning" /></div>
            <div class="col-md-3 text-nowrap">
                <asp:Button runat="server" ID="RaiseNoteButton" Text="Raise note" CssClass="btn btn-outline-primary" OnClick="RaiseNote_Click" />
                <asp:Button runat="server" ID="ReturnButton" Text="Return" CssClass="btn btn-outline-danger" OnClick="Return_Click" />
            </div>
        </asp:Panel>
        <div class="mt-2"><asp:Button runat="server" ID="ApproveButton" Text="Approve finding" CssClass="btn btn-success" OnClick="Approve_Click" /></div>
    </asp:Panel>

    <%-- Escalation (team only, serious or suspected irregularity) --%>
    <asp:Panel runat="server" ID="EscalationCard" CssClass="card card-body mb-3">
        <h3 class="h5">Escalation</h3>
        <p class="small"><asp:Literal runat="server" ID="EscalationText" Mode="Encode" /></p>
        <asp:Panel runat="server" ID="EscalationPanel" CssClass="row g-2">
            <div class="col-md-4"><asp:TextBox runat="server" ID="EscalatedToBox" CssClass="form-control" MaxLength="500" placeholder="Escalated to (role / committee)" /></div>
            <div class="col-md-2"><asp:TextBox runat="server" ID="EscalatedOnBox" CssClass="form-control" TextMode="Date" ToolTip="Date escalated" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="EscalationRefBox" CssClass="form-control" MaxLength="500" placeholder="Reference" /></div>
            <div class="col-md-3"><asp:Button runat="server" Text="Record escalation" CssClass="btn btn-outline-primary" OnClick="Escalate_Click" /></div>
            <div class="col-md-12 small text-muted">This records an escalation made outside the system. Nothing is sent.</div>
        </asp:Panel>
    </asp:Panel>

    <%-- Issue (lead or partner) --%>
    <asp:Panel runat="server" ID="IssueCard" CssClass="card card-body mb-3">
        <h3 class="h5">Issue to management</h3>
        <div class="row g-2">
            <div class="col-md-5"><label class="form-label small">Responder (client contributor)</label><asp:DropDownList runat="server" ID="ResponderList" CssClass="form-select" /></div>
            <div class="col-md-3"><label class="form-label small">Response due</label><asp:TextBox runat="server" ID="DueBox" CssClass="form-control" TextMode="Date" /></div>
            <div class="col-md-3 align-self-end"><asp:Button runat="server" Text="Issue finding" CssClass="btn btn-primary" OnClick="Issue_Click" /></div>
        </div>
    </asp:Panel>

    <%-- Management responses --%>
    <asp:Panel runat="server" ID="ResponsesCard" CssClass="card card-body mb-3">
        <h3 class="h5">Management response</h3>
        <p class="small"><asp:Literal runat="server" ID="DueText" Mode="Encode" /></p>
        <asp:Repeater runat="server" ID="ResponsesRepeater">
            <ItemTemplate>
                <div class="border rounded p-2 mb-2">
                    <div><span class="badge text-bg-info"><%#: Regtech.Code.Display.Name(Eval("Stance")) %></span> <span style="white-space: pre-line"><%#: Eval("Text") %></span></div>
                    <div class="small text-muted"><%#: Eval("SourceText") + " · " + Eval("RecordedBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("RecordedUtc")) %></div>
                </div>
            </ItemTemplate>
        </asp:Repeater>
        <asp:Literal runat="server" ID="NoResponseText" Mode="Encode" />
        <asp:Panel runat="server" ID="RespondPanel" CssClass="row g-2 mt-1">
            <div class="col-md-3"><asp:DropDownList runat="server" ID="StanceList" CssClass="form-select" /></div>
            <div class="col-md-9"><asp:TextBox runat="server" ID="ResponseTextBox" CssClass="form-control" TextMode="MultiLine" Rows="2" placeholder="Response" /></div>
            <asp:PlaceHolder runat="server" ID="ReceivedFromPanel">
                <div class="col-md-9"><asp:TextBox runat="server" ID="ReceivedFromBox" CssClass="form-control" MaxLength="300" placeholder="Received from (who in management, how and when)" /></div>
                <div class="col-md-12 small text-muted">You are recording management's response on its behalf; it is labelled as recorded by the audit team.</div>
            </asp:PlaceHolder>
            <div class="col-md-3"><asp:Button runat="server" Text="Record response" CssClass="btn btn-primary" OnClick="Respond_Click" /></div>
        </asp:Panel>
    </asp:Panel>

    <%-- Remediation --%>
    <asp:Panel runat="server" ID="ActionsCard" CssClass="card card-body mb-3">
        <h3 class="h5">Remediation actions</h3>
        <p class="small text-muted">Management or the team marks an action implemented. A reviewer, the lead or a partner who did not mark it implemented verifies and closes it;
            only a partner accepts the remaining risk, with a reference.</p>
        <asp:Repeater runat="server" ID="ActionsRepeater" OnItemCommand="Actions_ItemCommand" OnItemDataBound="Actions_ItemDataBound">
            <ItemTemplate>
                <div class="border rounded p-2 mb-2">
                    <asp:HiddenField runat="server" ID="ActionRowVersion" Value='<%# RowVersionToString((byte[])Eval("RowVersion")) %>' />
                    <div>
                        <strong><%#: Eval("Sequence") %>.</strong> <%#: Eval("Description") %>
                        <span class="badge text-bg-secondary ms-1"><%#: Regtech.Code.Display.Name(Eval("Status")) %></span>
                        <%# (bool)Eval("Overdue") ? "<span class=\"badge text-bg-danger ms-1\">Overdue</span>" : "" %>
                        <%# (bool)Eval("FromAi") ? "<span class=\"badge text-bg-info ms-1\">Drafted by an AI agent</span>" : "" %>
                    </div>
                    <div class="small text-muted"><%#: "Owner: " + (Eval("Owner") ?? "–") + (Eval("OwnerRole") == null ? "" : " (" + Eval("OwnerRole") + ")") + " · target " + Regtech.Code.Display.Date(Eval("TargetDate")) %></div>
                    <div class="small"><%#: Eval("ImplementedNote") == null ? "" : "Implemented (" + Eval("ImplementedBy") + "): " + Eval("ImplementedNote") %></div>
                    <div class="small"><%#: Eval("ClosedBy") == null ? "" : (Eval("RiskAcceptanceReference") == null ? "Verified and closed by " : "Risk accepted (" + Eval("RiskAcceptanceReference") + ") by ") + Eval("ClosedBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("ClosedUtc")) + (Eval("VerificationNote") == null ? "" : ": " + Eval("VerificationNote")) %></div>
                    <asp:Panel runat="server" CssClass="row g-1 mt-1" Visible='<%# (bool)Eval("CanUpdate") %>'>
                        <div class="col-md-5"><asp:TextBox runat="server" ID="DescriptionBox" CssClass="form-control form-control-sm" MaxLength="2000" /></div>
                        <div class="col-md-2"><asp:TextBox runat="server" ID="OwnerBox" CssClass="form-control form-control-sm" MaxLength="200" placeholder="Owner" /></div>
                        <div class="col-md-2"><asp:TextBox runat="server" ID="OwnerRoleBox" CssClass="form-control form-control-sm" MaxLength="200" placeholder="Owner role" /></div>
                        <div class="col-md-3"><asp:TextBox runat="server" ID="TargetBox" CssClass="form-control form-control-sm" TextMode="Date" ToolTip="Target date" /></div>
                        <div class="col-md-3"><asp:DropDownList runat="server" ID="ActionStatusList" CssClass="form-select form-select-sm" /></div>
                        <div class="col-md-7"><asp:TextBox runat="server" ID="ImplementedBox" CssClass="form-control form-control-sm" MaxLength="2000" placeholder="What was implemented (when marking Implemented)" /></div>
                        <div class="col-md-2"><asp:Button runat="server" CommandName="Update" CommandArgument='<%# Eval("Id") %>' Text="Update" CssClass="btn btn-sm btn-outline-primary" /></div>
                    </asp:Panel>
                    <asp:Panel runat="server" CssClass="row g-1 mt-1" Visible='<%# (bool)Eval("CanVerify") %>'>
                        <div class="col-md-10"><asp:TextBox runat="server" ID="VerifyBox" CssClass="form-control form-control-sm" MaxLength="2000" placeholder="How the implementation was verified" /></div>
                        <div class="col-md-2"><asp:Button runat="server" CommandName="Verify" CommandArgument='<%# Eval("Id") %>' Text="Verify and close" CssClass="btn btn-sm btn-success" /></div>
                    </asp:Panel>
                    <asp:Panel runat="server" CssClass="row g-1 mt-1" Visible='<%# (bool)Eval("CanAcceptRisk") %>'>
                        <div class="col-md-4"><asp:TextBox runat="server" ID="RiskRefBox" CssClass="form-control form-control-sm" MaxLength="200" placeholder="Board / ACB / delegated-authority reference" /></div>
                        <div class="col-md-6"><asp:TextBox runat="server" ID="RiskNoteBox" CssClass="form-control form-control-sm" MaxLength="2000" placeholder="Note" /></div>
                        <div class="col-md-2"><asp:Button runat="server" CommandName="AcceptRisk" CommandArgument='<%# Eval("Id") %>' Text="Accept risk" CssClass="btn btn-sm btn-outline-danger" /></div>
                    </asp:Panel>
                </div>
            </ItemTemplate>
        </asp:Repeater>
        <asp:Literal runat="server" ID="NoActionsText" Mode="Encode" />
        <asp:Panel runat="server" ID="AddActionPanel" CssClass="row g-2 mt-1">
            <div class="col-md-5"><asp:TextBox runat="server" ID="NewActionBox" CssClass="form-control" MaxLength="2000" placeholder="Action" /></div>
            <div class="col-md-2"><asp:TextBox runat="server" ID="NewOwnerBox" CssClass="form-control" MaxLength="200" placeholder="Owner" /></div>
            <div class="col-md-2"><asp:TextBox runat="server" ID="NewOwnerRoleBox" CssClass="form-control" MaxLength="200" placeholder="Owner role" /></div>
            <div class="col-md-2"><asp:TextBox runat="server" ID="NewTargetBox" CssClass="form-control" TextMode="Date" ToolTip="Target date" /></div>
            <div class="col-md-1"><asp:Button runat="server" Text="Add" CssClass="btn btn-outline-primary" OnClick="AddAction_Click" /></div>
        </asp:Panel>
    </asp:Panel>

    <%-- Closure --%>
    <asp:Panel runat="server" ID="CloseCard" CssClass="card card-body mb-3">
        <h3 class="h5">Closure</h3>
        <p class="small"><asp:Literal runat="server" ID="CloseText" Mode="Encode" /></p>
        <asp:Panel runat="server" ID="ClosePanel" CssClass="row g-2">
            <div class="col-md-9"><asp:TextBox runat="server" ID="CloseNoteBox" CssClass="form-control" MaxLength="4000" placeholder="Closure note (required for a partner closing a finding with no actions)" /></div>
            <div class="col-md-3"><asp:Button runat="server" Text="Close finding" CssClass="btn btn-success" OnClick="Close_Click" /></div>
        </asp:Panel>
    </asp:Panel>
</asp:Content>
