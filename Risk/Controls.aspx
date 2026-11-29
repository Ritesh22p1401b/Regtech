<%@ Page Title="Control library" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Controls.aspx.cs" Inherits="Regtech.Risk.ControlLibraryPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Risk dashboard" /></p>
    <h2>Control library <small class="text-muted"><asp:Literal runat="server" ID="EntityText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted">A control is usable in programmes and visible to agents only once someone other than its author approves it. Approved controls cannot be edited; retire them and add a new one.</p>

    <asp:Repeater runat="server" ID="ControlsRepeater" OnItemCommand="Controls_ItemCommand">
        <HeaderTemplate><table class="table table-sm align-middle"><thead><tr><th>Control</th><th>Type</th><th>Owner / frequency</th><th>Source</th><th>Risks</th><th>Status</th><th></th></tr></thead><tbody></HeaderTemplate>
        <ItemTemplate>
            <tr>
                <td><strong><%#: Eval("Code") %></strong> <%#: Eval("Title") %><div class="small text-muted"><%#: Eval("Description") %></div></td>
                <td class="small"><%#: Regtech.Code.Display.Name(Eval("ControlType")) + ", " + Regtech.Code.Display.Name(Eval("Nature")) %></td>
                <td class="small"><%#: Eval("Owner") %> <%#: Eval("Frequency") %></td>
                <td class="small"><%#: Eval("SourceReference") %></td>
                <td><%#: Eval("LinkedRisks") %></td>
                <td class="small"><%#: Regtech.Code.Display.Name(Eval("Status")) %><div class="text-muted"><%#: "by " + Eval("CreatedBy") %><%#: Eval("ApprovedBy") == null ? "" : ", approved by " + Eval("ApprovedBy") %></div></td>
                <td class="text-nowrap">
                    <asp:HiddenField runat="server" ID="ControlRowVersion" Value='<%# Convert.ToBase64String((byte[])Eval("RowVersion")) %>' />
                    <asp:Button runat="server" CommandName="Approve" CommandArgument='<%# Eval("Id") %>' Text="Approve" CssClass="btn btn-sm btn-success me-1" Visible='<%# (bool)Eval("CanApprove") %>' />
                    <asp:Button runat="server" CommandName="Retire" CommandArgument='<%# Eval("Id") %>' Text="Retire" CssClass="btn btn-sm btn-outline-secondary" Visible='<%# CanApprove && (Regtech.Domain.Risk.ControlStatus)Eval("Status") != Regtech.Domain.Risk.ControlStatus.Retired %>' />
                </td>
            </tr>
        </ItemTemplate>
        <FooterTemplate></tbody></table></FooterTemplate>
    </asp:Repeater>
    <asp:Literal runat="server" ID="EmptyText" Mode="Encode" />

    <asp:Panel runat="server" ID="AddPanel" CssClass="card card-body mt-3">
        <h3 class="h5">Add a control (draft)</h3>
        <div class="row g-2">
            <div class="col-md-2"><asp:TextBox runat="server" ID="CodeBox" CssClass="form-control" MaxLength="50" placeholder="Code" /></div>
            <div class="col-md-5"><asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="300" placeholder="Title" /></div>
            <div class="col-md-2"><asp:DropDownList runat="server" ID="TypeList" CssClass="form-select" /></div>
            <div class="col-md-3"><asp:DropDownList runat="server" ID="NatureList" CssClass="form-select" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="OwnerBox" CssClass="form-control" MaxLength="200" placeholder="Owner" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="FrequencyBox" CssClass="form-control" MaxLength="200" placeholder="Frequency, e.g. daily" /></div>
            <div class="col-md-6"><asp:TextBox runat="server" ID="SourceBox" CssClass="form-control" MaxLength="200" placeholder="Source (bank policy / SOP reference)" /></div>
            <div class="col-12"><asp:TextBox runat="server" ID="DescriptionBox" CssClass="form-control" MaxLength="4000" placeholder="Description" /></div>
        </div>
        <div class="mt-2"><asp:Button runat="server" Text="Add control" CssClass="btn btn-primary" OnClick="Add_Click" /></div>
    </asp:Panel>
</asp:Content>
