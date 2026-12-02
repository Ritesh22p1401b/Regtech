<%@ Page Title="Workpaper" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Workpaper.aspx.cs" Inherits="Regtech.Engagements.WorkpaperPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Workpapers" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /> <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusLabel" Mode="Encode" /></span></h2>
    <p class="small text-muted"><asp:Literal runat="server" ID="ContextText" Mode="Encode" /></p>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <asp:PlaceHolder runat="server" ID="ReturnNotePanel"><div class="alert alert-warning">Returned by the reviewer: <asp:Literal runat="server" ID="ReturnNoteText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:PlaceHolder runat="server" ID="FullTestingPanel"><div class="alert alert-warning"><asp:Literal runat="server" ID="FullTestingText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <%-- Procedure --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Procedure <asp:HyperLink runat="server" ID="ProcedureLink" CssClass="small ms-2" /></h3>
        <dl class="row small mb-0">
            <dt class="col-md-2">Objective</dt><dd class="col-md-10"><asp:Literal runat="server" ID="ObjectiveText" Mode="Encode" /></dd>
            <dt class="col-md-2">Criterion</dt><dd class="col-md-10"><asp:Literal runat="server" ID="CriterionText" Mode="Encode" /></dd>
            <dt class="col-md-2">Required evidence</dt><dd class="col-md-10"><asp:Literal runat="server" ID="RequiredEvidenceText" Mode="Encode" /></dd>
            <dt class="col-md-2">Test steps</dt><dd class="col-md-10" style="white-space: pre-line"><asp:Literal runat="server" ID="StepsText" Mode="Encode" /></dd>
            <dt class="col-md-2">Expected result</dt><dd class="col-md-10"><asp:Literal runat="server" ID="ExpectedText" Mode="Encode" /></dd>
            <dt class="col-md-2">Exception conditions</dt><dd class="col-md-10"><asp:Literal runat="server" ID="ExceptionConditionsText" Mode="Encode" /></dd>
            <dt class="col-md-2">Limitations</dt><dd class="col-md-10"><asp:Literal runat="server" ID="LimitationsText" Mode="Encode" /></dd>
            <dt class="col-md-2">Value tolerance</dt><dd class="col-md-10"><asp:Literal runat="server" ID="ToleranceText" Mode="Encode" /></dd>
        </dl>
    </div>

    <%-- Population and sampling --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Population and sample</h3>
        <asp:Panel runat="server" ID="PopulationPanel">
            <div class="row g-2">
                <div class="col-md-6"><label class="form-label">Population</label><asp:TextBox runat="server" ID="PopulationBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-6"><label class="form-label">Source (system, report, extraction)</label><asp:TextBox runat="server" ID="SourceBox" CssClass="form-control" MaxLength="500" /></div>
                <div class="col-md-6"><label class="form-label">How completeness was checked (never assumed)</label><asp:TextBox runat="server" ID="CompletenessBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-2"><label class="form-label">Population size</label><asp:TextBox runat="server" ID="SizeBox" CssClass="form-control" TextMode="Number" min="1" /></div>
                <div class="col-md-4"><label class="form-label">Sampling method</label><asp:DropDownList runat="server" ID="MethodList" CssClass="form-select" /></div>
                <div class="col-md-10"><label class="form-label">Rationale (Judgemental and Inquiry/observation)</label><asp:TextBox runat="server" ID="RationaleBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
                <div class="col-md-2 pt-4"><asp:Button runat="server" ID="SavePopulationButton" Text="Save" CssClass="btn btn-primary" OnClick="SavePopulation_Click" /></div>
            </div>
        </asp:Panel>
        <p class="small mt-2 mb-1"><asp:Literal runat="server" ID="SampleText" Mode="Encode" /></p>
        <asp:Panel runat="server" ID="DrawPanel" CssClass="row g-2 mb-2">
            <div class="col-md-3"><asp:TextBox runat="server" ID="SampleSizeBox" CssClass="form-control" TextMode="Number" min="1" placeholder="Sample size (Random)" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="SeedBox" CssClass="form-control" TextMode="Number" placeholder="Seed (optional; generated if empty)" /></div>
            <div class="col-md-3"><asp:Button runat="server" Text="Draw / redraw sample" CssClass="btn btn-outline-primary" OnClick="Draw_Click" /></div>
        </asp:Panel>
        <asp:Panel runat="server" ID="AddItemPanel" CssClass="row g-2 mb-2">
            <div class="col-md-6"><asp:TextBox runat="server" ID="ItemReferenceBox" CssClass="form-control" MaxLength="300" placeholder="Item reference (account, voucher, test point)" /></div>
            <div class="col-md-3"><asp:Button runat="server" Text="Add item" CssClass="btn btn-outline-primary" OnClick="AddItem_Click" /></div>
        </asp:Panel>

        <table class="table table-sm align-middle">
            <thead><tr><th>#</th><th>Item</th><th>Expected</th><th>Observed</th><th>Result</th><th>Note / evidence</th><th>Tested by</th><th></th></tr></thead>
            <tbody>
                <asp:Repeater runat="server" ID="ItemsRepeater" OnItemCommand="Items_ItemCommand" OnItemDataBound="Items_ItemDataBound">
                    <ItemTemplate>
                        <tr>
                            <td><%#: Eval("Sequence") %><div class="small text-muted"><%#: Eval("PopulationIndex") == null ? "" : "pop. #" + Eval("PopulationIndex") %></div></td>
                            <td><asp:TextBox runat="server" ID="RefBox" CssClass="form-control form-control-sm" MaxLength="300" Text='<%# Eval("ItemReference") %>' /></td>
                            <td><asp:TextBox runat="server" ID="ExpectedBox" CssClass="form-control form-control-sm" Text='<%# Amount(Eval("ExpectedAmount")) %>' /></td>
                            <td><asp:TextBox runat="server" ID="ObservedBox" CssClass="form-control form-control-sm" Text='<%# Amount(Eval("ObservedAmount")) %>' /></td>
                            <td><asp:DropDownList runat="server" ID="ResultList" CssClass="form-select form-select-sm" />
                                <div class="small text-muted"><%#: Eval("ResultSource") == null ? "" : Regtech.Code.Display.Name(Eval("ResultSource")) %></div></td>
                            <td><asp:TextBox runat="server" ID="NoteBox" CssClass="form-control form-control-sm" MaxLength="2000" Text='<%# Eval("Note") %>' />
                                <asp:DropDownList runat="server" ID="FileList" CssClass="form-select form-select-sm mt-1" />
                                <div class="small text-muted"><%#: Eval("EvidenceFile") %></div></td>
                            <td class="small"><%#: Eval("TestedBy") %><br /><%#: Regtech.Code.Display.DateTimeUtc(Eval("TestedUtc")) %></td>
                            <td class="text-nowrap">
                                <asp:Button runat="server" CommandName="Record" CommandArgument='<%# Eval("Id") %>' Text="Record" CssClass="btn btn-sm btn-primary" Visible='<%# CanEdit %>' />
                                <asp:Button runat="server" CommandName="Remove" CommandArgument='<%# Eval("Id") %>' Text="Remove" CssClass="btn btn-sm btn-outline-danger" Visible='<%# CanEdit && Eval("PopulationIndex") == null %>' />
                            </td>
                        </tr>
                    </ItemTemplate>
                </asp:Repeater>
            </tbody>
        </table>
        <p class="small text-muted mb-0">With both amounts, the result is computed: Pass when |observed − expected| is within the procedure's tolerance, otherwise Exception.
            Without amounts, the auditor chooses the result. A Not applicable result needs a note.</p>
    </div>

    <%-- Exceptions --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Exceptions</h3>
        <p class="small text-muted">Severity follows para 22: minor irregularities may be rectified on the spot; major ones are reported to the controlling office.
            A suspected irregularity is referred for investigation (para 24); the system never draws that conclusion itself.</p>
        <asp:Repeater runat="server" ID="ExceptionsRepeater" OnItemCommand="Exceptions_ItemCommand" OnItemDataBound="Exceptions_ItemDataBound">
            <ItemTemplate>
                <div class="border rounded p-2 mb-2">
                    <div>
                        <span class='<%#: (Regtech.Domain.Workpapers.ExceptionSeverity)Eval("Severity") == Regtech.Domain.Workpapers.ExceptionSeverity.Major ? "badge text-bg-danger" : "badge text-bg-warning" %>'><%#: Regtech.Code.Display.Name(Eval("Severity")) %></span>
                        <%# (bool)Eval("SuspectedIrregularity") ? "<span class=\"badge text-bg-dark ms-1\">Suspected irregularity</span>" : "" %>
                        <span class="small text-muted ms-1"><%#: Eval("SampleSequence") == null ? "Not linked to an item" : "Item " + Eval("SampleSequence") %></span>
                        <span class="badge text-bg-secondary ms-1"><%#: Regtech.Code.Display.Name(Eval("Disposition")) %></span>
                    </div>
                    <div><%#: Eval("Description") %></div>
                    <div class="small text-muted"><%#: Eval("DispositionNote") %> <%#: Eval("DispositionReference") == null ? "" : "Ref " + Eval("DispositionReference") %> <%#: Regtech.Code.Display.Date(Eval("DispositionDate")) %> <%#: Eval("DispositionBy") == null ? "" : "· " + Eval("DispositionBy") %></div>
                    <div class="small text-warning"><%#: Regtech.Code.Display.List((System.Collections.IEnumerable)Eval("Problems"), "") %></div>
                    <asp:Panel runat="server" CssClass="row g-1 mt-1" Visible='<%# CanEdit %>'>
                        <div class="col-md-3"><asp:DropDownList runat="server" ID="DispositionList" CssClass="form-select form-select-sm" /></div>
                        <div class="col-md-3"><asp:TextBox runat="server" ID="DispNoteBox" CssClass="form-control form-control-sm" MaxLength="4000" placeholder="Note / reason" /></div>
                        <div class="col-md-2"><asp:TextBox runat="server" ID="DispRefBox" CssClass="form-control form-control-sm" MaxLength="200" placeholder="Reference" /></div>
                        <div class="col-md-2"><asp:TextBox runat="server" ID="DispDateBox" CssClass="form-control form-control-sm" TextMode="Date" /></div>
                        <div class="col-md-2 text-nowrap">
                            <asp:Button runat="server" CommandName="Dispose" CommandArgument='<%# Eval("Id") %>' Text="Dispose" CssClass="btn btn-sm btn-primary" />
                            <asp:Button runat="server" CommandName="Remove" CommandArgument='<%# Eval("Id") %>' Text="Remove" CssClass="btn btn-sm btn-outline-danger" />
                        </div>
                    </asp:Panel>
                </div>
            </ItemTemplate>
        </asp:Repeater>
        <asp:Literal runat="server" ID="NoExceptionsText" Mode="Encode" />
        <asp:Panel runat="server" ID="AddExceptionPanel" CssClass="row g-2 mt-1">
            <div class="col-md-3"><asp:DropDownList runat="server" ID="ExceptionItemList" CssClass="form-select" /></div>
            <div class="col-md-5"><asp:TextBox runat="server" ID="ExceptionTextBox" CssClass="form-control" MaxLength="4000" placeholder="What was found" /></div>
            <div class="col-md-2"><asp:DropDownList runat="server" ID="SeverityList" CssClass="form-select" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Add exception" CssClass="btn btn-outline-primary" OnClick="AddException_Click" /></div>
            <div class="col-md-12"><asp:CheckBox runat="server" ID="SuspectedBox" Text=" Suspected irregularity: must be referred for investigation" /></div>
        </asp:Panel>
    </div>

    <%-- Evidence and citations --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Evidence and sources</h3>
        <ul class="small">
            <asp:Repeater runat="server" ID="EvidenceRepeater" OnItemCommand="Evidence_ItemCommand">
                <ItemTemplate>
                    <li><a href='<%#: "/Evidence/Download?id=" + Eval("Id") %>'><%#: Eval("Text") %></a>
                        <asp:LinkButton runat="server" CommandName="Unlink" CommandArgument='<%# Eval("Id") %>' Text="unlink" CssClass="ms-2 text-danger" Visible='<%# CanEdit %>' /></li>
                </ItemTemplate>
            </asp:Repeater>
        </ul>
        <asp:Panel runat="server" ID="LinkPanel" CssClass="row g-2 mb-3">
            <div class="col-md-6"><asp:DropDownList runat="server" ID="EvidenceList" CssClass="form-select" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Link file" CssClass="btn btn-outline-primary" OnClick="Link_Click" /></div>
        </asp:Panel>
        <div class="small">Workpaper citations:</div>
        <asp:BulletedList runat="server" ID="CitationsList" CssClass="small" />
        <asp:Panel runat="server" ID="ClausesPanel" CssClass="row g-2">
            <div class="col-md-10"><asp:TextBox runat="server" ID="ClausesBox" CssClass="form-control" placeholder="Clause ids (verified, published library clauses; comma separated). Replaces the current citations." /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Set citations" CssClass="btn btn-outline-primary" OnClick="Clauses_Click" /></div>
        </asp:Panel>
    </div>

    <%-- Physical verification --%>
    <asp:Panel runat="server" ID="PhysicalCard" CssClass="card card-body mb-3">
        <h3 class="h5">Physical verification</h3>
        <p class="small">The procedure requires physical verification. Only the team member who performed it records it, for themselves.
            Documents, scans and AI output are not physical verification.</p>
        <p><asp:Literal runat="server" ID="PhysicalText" Mode="Encode" /></p>
        <asp:Panel runat="server" ID="PhysicalPanel" CssClass="row g-2">
            <div class="col-md-2"><asp:TextBox runat="server" ID="PhysicalDateBox" CssClass="form-control" TextMode="Date" ToolTip="Date performed" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="PhysicalPlaceBox" CssClass="form-control" MaxLength="500" placeholder="Place" /></div>
            <div class="col-md-5"><asp:TextBox runat="server" ID="PhysicalNoteBox" CssClass="form-control" MaxLength="4000" placeholder="What was verified and how" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="I performed it" CssClass="btn btn-primary" OnClick="Physical_Click" /></div>
        </asp:Panel>
    </asp:Panel>

    <%-- Narrative --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Narrative</h3>
        <asp:PlaceHolder runat="server" ID="AiDraftPanel">
            <div class="alert alert-info small">
                <strong>AI draft (approved agent proposal). Not the narrative until a team member adopts it.</strong>
                <div style="white-space: pre-line" class="mt-1"><asp:Literal runat="server" ID="AiDraftText" Mode="Encode" /></div>
                <asp:Button runat="server" ID="AdoptButton" Text="Adopt as my narrative" CssClass="btn btn-sm btn-outline-primary mt-2" OnClick="Adopt_Click" />
            </div>
        </asp:PlaceHolder>
        <asp:TextBox runat="server" ID="NarrativeBox" CssClass="form-control" TextMode="MultiLine" Rows="6" />
        <p class="small text-muted mb-1"><asp:Literal runat="server" ID="NarrativeSourceText" Mode="Encode" /></p>
        <div><asp:Button runat="server" ID="SaveNarrativeButton" Text="Save narrative" CssClass="btn btn-primary" OnClick="Narrative_Click" /></div>
    </div>

    <%-- Conclusion and submission --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Conclusion (computed)</h3>
        <ul class="small mb-1">
            <asp:Repeater runat="server" ID="ConclusionRepeater"><ItemTemplate><li><%#: Container.DataItem %></li></ItemTemplate></asp:Repeater>
        </ul>
        <p class="small text-muted mb-2"><asp:Literal runat="server" ID="HashText" Mode="Encode" /></p>
        <asp:BulletedList runat="server" ID="ProblemsList" CssClass="text-warning small" />
        <div><asp:Button runat="server" ID="SubmitButton" Text="Submit for review" CssClass="btn btn-success" OnClick="Submit_Click" /></div>
    </div>

    <%-- Review --%>
    <div class="card card-body mb-3">
        <h3 class="h5">Review</h3>
        <p class="small"><asp:Literal runat="server" ID="ReviewText" Mode="Encode" /></p>
        <asp:Repeater runat="server" ID="NotesRepeater" OnItemCommand="Notes_ItemCommand">
            <ItemTemplate>
                <div class="border rounded p-2 mb-2">
                    <div><span class="badge text-bg-secondary"><%#: Regtech.Code.Display.Name(Eval("Status")) %></span> <%#: Eval("Text") %></div>
                    <div class="small text-muted"><%#: "Raised by " + Eval("RaisedBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("RaisedUtc")) %><%#: Eval("ClearedBy") == null ? "" : " · cleared by " + Eval("ClearedBy") %></div>
                    <div class="small"><%#: Eval("Response") == null ? "" : "Response (" + Eval("RespondedBy") + "): " + Eval("Response") %></div>
                    <asp:Panel runat="server" CssClass="row g-1 mt-1" Visible='<%# CanEdit && (Regtech.Domain.Workpapers.ReviewNoteStatus)Eval("Status") != Regtech.Domain.Workpapers.ReviewNoteStatus.Cleared %>'>
                        <div class="col-md-9"><asp:TextBox runat="server" ID="ResponseBox" CssClass="form-control form-control-sm" MaxLength="4000" placeholder="Response" /></div>
                        <div class="col-md-3"><asp:Button runat="server" CommandName="Respond" CommandArgument='<%# Eval("Id") %>' Text="Respond" CssClass="btn btn-sm btn-outline-primary" /></div>
                    </asp:Panel>
                    <asp:Button runat="server" CommandName="Clear" CommandArgument='<%# Eval("Id") %>' Text="Clear" CssClass="btn btn-sm btn-outline-success mt-1"
                        Visible='<%# CanReview && (Regtech.Domain.Workpapers.ReviewNoteStatus)Eval("Status") != Regtech.Domain.Workpapers.ReviewNoteStatus.Cleared %>' />
                </div>
            </ItemTemplate>
        </asp:Repeater>
        <asp:Panel runat="server" ID="ReviewPanel" CssClass="row g-2">
            <div class="col-md-9"><asp:TextBox runat="server" ID="ReviewNoteBox" CssClass="form-control" MaxLength="4000" placeholder="Review note, or the reason for returning" /></div>
            <div class="col-md-3 text-nowrap">
                <asp:Button runat="server" Text="Raise note" CssClass="btn btn-outline-primary" OnClick="RaiseNote_Click" />
                <asp:Button runat="server" Text="Return" CssClass="btn btn-outline-danger" OnClick="Return_Click" />
            </div>
        </asp:Panel>
        <div class="mt-2"><asp:Button runat="server" ID="SignOffButton" Text="Sign off as reviewed" CssClass="btn btn-success" OnClick="SignOff_Click" /></div>
    </div>
</asp:Content>
