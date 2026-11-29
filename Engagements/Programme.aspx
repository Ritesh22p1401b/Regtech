<%@ Page Title="Audit programme" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Programme.aspx.cs" Inherits="Regtech.Engagements.ProgrammePage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Engagement" /></p>
    <h2>Audit programme <small class="text-muted"><asp:Literal runat="server" ID="EngagementText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted">Steps may cite only clauses verified in a published version of the regulatory library. A programme drafted from an AI agent proposal is still a draft:
        the engagement lead or a partner other than its preparer approves it here.</p>

    <asp:Repeater runat="server" ID="ProgrammesRepeater" OnItemCommand="Programmes_ItemCommand">
        <ItemTemplate>
            <div class="card card-body mb-3">
                <div>
                    <strong><%#: Eval("Title") %></strong>
                    <span class="badge text-bg-secondary ms-1"><%#: Regtech.Code.Display.Name(Eval("Status")) %></span>
                    <%# (bool)Eval("FromAgent") ? "<span class=\"badge text-bg-info ms-1\">From an approved agent proposal</span>" : "" %>
                </div>
                <div class="small"><%#: Eval("Objectives") %></div>
                <div class="small text-muted"><%#: "Prepared by " + Eval("CreatedBy") %><%#: Eval("ApprovedBy") == null ? "" : " · approved by " + Eval("ApprovedBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("ApprovedUtc")) %></div>
                <table class="table table-sm mt-2 mb-1">
                    <thead><tr><th>#</th><th>Area</th><th>Procedure</th><th>Links</th><th>Citations</th><th></th></tr></thead>
                    <tbody>
                        <asp:Repeater runat="server" DataSource='<%# Eval("Steps") %>' OnItemCommand="Steps_ItemCommand">
                            <ItemTemplate>
                                <tr>
                                    <td><%#: Eval("Sequence") %></td>
                                    <td><%#: Eval("Area") %></td>
                                    <td><%#: Eval("Procedure") %><div class="small text-muted"><%#: Eval("ExpectedEvidence") == null ? "" : "Evidence: " + Eval("ExpectedEvidence") %></div></td>
                                    <td class="small"><%#: Eval("UniverseItem") %><br /><%#: Eval("Risk") %><br /><%#: Eval("Control") %></td>
                                    <td class="small"><%#: Regtech.Code.Display.List((System.Collections.IEnumerable)Eval("Citations")) %></td>
                                    <td><asp:Button runat="server" CommandName="Remove" CommandArgument='<%# DataBinder.Eval(((RepeaterItem)Container.Parent.Parent).DataItem, "Id") + "|" + Eval("Id") %>' Text="Remove" CssClass="btn btn-sm btn-outline-danger" Visible='<%# (bool)DataBinder.Eval(((RepeaterItem)Container.Parent.Parent).DataItem, "CanEdit") %>' /></td>
                                </tr>
                            </ItemTemplate>
                        </asp:Repeater>
                    </tbody>
                </table>
                <asp:HiddenField runat="server" ID="ProgrammeRowVersion" Value='<%# Convert.ToBase64String((byte[])Eval("RowVersion")) %>' />
                <div><asp:Button runat="server" CommandName="Approve" CommandArgument='<%# Eval("Id") %>' Text="Approve programme" CssClass="btn btn-sm btn-success" Visible='<%# (bool)Eval("CanApprove") %>' /></div>
            </div>
        </ItemTemplate>
    </asp:Repeater>
    <asp:Literal runat="server" ID="EmptyText" Mode="Encode" />

    <asp:Panel runat="server" ID="CreatePanel" CssClass="card card-body mb-3">
        <h3 class="h5">New programme</h3>
        <div class="row g-2">
            <div class="col-md-5"><asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="300" placeholder="Title" /></div>
            <div class="col-md-5"><asp:TextBox runat="server" ID="ObjectivesBox" CssClass="form-control" MaxLength="4000" placeholder="Objectives" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Create" CssClass="btn btn-primary" OnClick="Create_Click" /></div>
        </div>
    </asp:Panel>

    <asp:Panel runat="server" ID="StepPanel" CssClass="card card-body">
        <h3 class="h5">Add a step to a draft programme</h3>
        <div class="row g-2">
            <div class="col-md-4"><asp:DropDownList runat="server" ID="ProgrammeList" CssClass="form-select" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="AreaBox" CssClass="form-control" MaxLength="200" placeholder="Area" /></div>
            <div class="col-md-5"><asp:TextBox runat="server" ID="ProcedureBox" CssClass="form-control" MaxLength="4000" placeholder="Procedure" /></div>
            <div class="col-md-4"><asp:TextBox runat="server" ID="EvidenceBox" CssClass="form-control" MaxLength="2000" placeholder="Expected evidence" /></div>
            <div class="col-md-4"><asp:DropDownList runat="server" ID="ItemList" CssClass="form-select" /></div>
            <div class="col-md-4"><asp:DropDownList runat="server" ID="RiskList" CssClass="form-select" /></div>
            <div class="col-md-4"><asp:DropDownList runat="server" ID="ControlList" CssClass="form-select" /></div>
            <div class="col-md-8"><asp:TextBox runat="server" ID="ClausesBox" CssClass="form-control" placeholder="Clause ids from the regulatory library, comma separated (optional)" /></div>
        </div>
        <div class="mt-2"><asp:Button runat="server" Text="Add step" CssClass="btn btn-outline-primary" OnClick="AddStep_Click" /></div>
    </asp:Panel>
</asp:Content>
