<%@ Page Title="Risk assessment" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Assessment.aspx.cs" Inherits="Regtech.Risk.AssessmentPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Universe item" /></p>
    <h2>Risk assessment <small class="text-muted"><asp:Literal runat="server" ID="ItemText" Mode="Encode" /></small> <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusLabel" Mode="Encode" /></span></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <asp:Panel runat="server" ID="ReturnPanel" CssClass="alert alert-warning"><strong>Returned:</strong> <asp:Literal runat="server" ID="ReturnText" Mode="Encode" /></asp:Panel>
    <p class="small text-muted"><asp:Literal runat="server" ID="WorkflowText" Mode="Encode" /></p>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <div class="row g-4">
        <div class="col-lg-7">
            <h3 class="h5">Inputs (internal audit)</h3>
            <div class="row g-2 mb-2">
                <div class="col-md-4"><asp:Label runat="server" AssociatedControlID="AsOfBox" CssClass="form-label small">Assessment date</asp:Label><asp:TextBox runat="server" ID="AsOfBox" CssClass="form-control" TextMode="Date" /></div>
                <div class="col-md-4"><asp:Label runat="server" AssociatedControlID="TrendList" CssClass="form-label small">Trend</asp:Label><asp:DropDownList runat="server" ID="TrendList" CssClass="form-select" /></div>
            </div>
            <asp:Repeater runat="server" ID="ScoresRepeater">
                <HeaderTemplate><table class="table table-sm align-middle"><thead><tr><th>Factor</th><th>Weight</th><th style="width:7em">Score 1–5</th><th>Note</th></tr></thead><tbody></HeaderTemplate>
                <ItemTemplate>
                    <tr>
                        <td><%#: Eval("Name") %><div class="small text-muted"><%#: Eval("SourceReference") %> · <%#: Eval("Guidance") %></div><asp:HiddenField runat="server" ID="FactorId" Value='<%# Eval("FactorId") %>' /></td>
                        <td><%#: Eval("Weight") %></td>
                        <td><asp:TextBox runat="server" ID="ScoreBox" CssClass="form-control form-control-sm" TextMode="Number" Text='<%# Eval("Score") %>' Enabled='<%# CanEdit %>' /></td>
                        <td><asp:TextBox runat="server" ID="NoteBox" CssClass="form-control form-control-sm" Text='<%# Eval("Note") %>' MaxLength="1000" Enabled='<%# CanEdit %>' /></td>
                    </tr>
                </ItemTemplate>
                <FooterTemplate></tbody></table></FooterTemplate>
            </asp:Repeater>
            <div class="row g-2">
                <div class="col-md-4"><asp:Label runat="server" AssociatedControlID="DesignBox" CssClass="form-label small">Control design effectiveness 1–5</asp:Label><asp:TextBox runat="server" ID="DesignBox" CssClass="form-control" TextMode="Number" /></div>
                <div class="col-md-4"><asp:Label runat="server" AssociatedControlID="OperatingBox" CssClass="form-label small">Operating effectiveness 1–5 (blank = untested)</asp:Label><asp:TextBox runat="server" ID="OperatingBox" CssClass="form-control" TextMode="Number" /></div>
                <div class="col-12"><asp:Label runat="server" AssociatedControlID="RationaleBox" CssClass="form-label small">Rationale</asp:Label><asp:TextBox runat="server" ID="RationaleBox" CssClass="form-control" TextMode="MultiLine" Rows="3" /></div>
            </div>
            <div class="mt-2">
                <asp:Button runat="server" ID="SaveButton" Text="Save and calculate" CssClass="btn btn-outline-primary me-2" OnClick="Save_Click" />
                <asp:Button runat="server" ID="SubmitButton" Text="Submit for approval" CssClass="btn btn-primary" OnClick="Submit_Click" />
            </div>
        </div>
        <div class="col-lg-5">
            <h3 class="h5">Result (deterministic)</h3>
            <asp:Panel runat="server" ID="ResultPanel" CssClass="card card-body">
                <div class="fs-5 mb-1"><asp:Label runat="server" ID="RatingLabel" /></div>
                <div class="small"><asp:Literal runat="server" ID="ScoresText" Mode="Encode" /></div>
                <ol class="small mt-2 mb-2"><asp:Repeater runat="server" ID="ExplanationRepeater"><ItemTemplate><li><%#: Container.DataItem %></li></ItemTemplate></asp:Repeater></ol>
                <div class="small text-muted text-break"><asp:Literal runat="server" ID="HashText" Mode="Encode" /></div>
            </asp:Panel>
            <asp:Literal runat="server" ID="IncompleteText" Mode="Encode" />

            <h3 class="h5 mt-4">Override</h3>
            <p class="small text-muted">An override records a different overall rating with a reason. The calculated rating is kept; the override applies only after another approver accepts it.</p>
            <p class="small"><asp:Literal runat="server" ID="OverrideText" Mode="Encode" /></p>
            <asp:Panel runat="server" ID="ProposePanel" CssClass="mb-2">
                <asp:DropDownList runat="server" ID="OverrideList" CssClass="form-select mb-1" />
                <asp:TextBox runat="server" ID="OverrideReasonBox" CssClass="form-control mb-1" MaxLength="2000" placeholder="Reason (required)" />
                <asp:Button runat="server" Text="Propose override" CssClass="btn btn-sm btn-outline-warning" OnClick="Propose_Click" />
            </asp:Panel>
            <asp:Panel runat="server" ID="DecideOverridePanel" CssClass="mb-2">
                <asp:TextBox runat="server" ID="OverrideNoteBox" CssClass="form-control mb-1" MaxLength="2000" placeholder="Note (required to reject)" />
                <asp:Button runat="server" Text="Approve override" CssClass="btn btn-sm btn-success me-1" OnClick="ApproveOverride_Click" />
                <asp:Button runat="server" Text="Reject override" CssClass="btn btn-sm btn-outline-danger" OnClick="RejectOverride_Click" />
            </asp:Panel>

            <asp:Panel runat="server" ID="DecidePanel" CssClass="card card-body mt-4">
                <h3 class="h6">Approve the assessment</h3>
                <p class="small">You are neither the preparer nor the submitter. Approval re-runs the calculation and refuses if it does not reproduce.</p>
                <asp:TextBox runat="server" ID="DecisionNoteBox" CssClass="form-control mb-2" MaxLength="2000" placeholder="Note (required to return)" />
                <div>
                    <asp:Button runat="server" Text="Approve" CssClass="btn btn-success me-2" OnClick="Approve_Click" />
                    <asp:Button runat="server" Text="Return" CssClass="btn btn-outline-danger" OnClick="Return_Click" />
                </div>
            </asp:Panel>
        </div>
    </div>
</asp:Content>
