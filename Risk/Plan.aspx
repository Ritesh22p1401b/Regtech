<%@ Page Title="Annual Audit Plan" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Plan.aspx.cs" Inherits="Regtech.Risk.AuditPlanPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Risk dashboard" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /> <span class="badge text-bg-secondary"><asp:Literal runat="server" ID="StatusLabel" Mode="Encode" /></span></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted"><asp:Literal runat="server" ID="SummaryText" Mode="Encode" /></p>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <asp:Panel runat="server" ID="DraftBanner" CssClass="alert alert-warning small">
        <strong>Draft plan.</strong> Generation is deterministic: the same approved assessments, coverage and methodology give the same items, due dates and quarters.
        Generating again replaces manual changes. Publication records the Board / Audit Committee approval (para 4) and needs an engagement partner other than the submitter.
    </asp:Panel>

    <asp:Panel runat="server" ID="GapsPanel" CssClass="alert alert-danger">
        <strong>Cannot be submitted yet:</strong>
        <asp:BulletedList runat="server" ID="GapsList" CssClass="mb-0 small" />
    </asp:Panel>

    <asp:Button runat="server" ID="GenerateButton" Text="Generate from approved assessments" CssClass="btn btn-outline-primary mb-3" OnClick="Generate_Click" />

    <asp:Repeater runat="server" ID="ItemsRepeater" OnItemCommand="Items_ItemCommand">
        <HeaderTemplate><table class="table table-sm align-middle"><thead><tr><th>Item</th><th>Rating</th><th>Due</th><th style="width:7em">Quarter</th><th>In plan</th><th>Rationale</th><th></th></tr></thead><tbody></HeaderTemplate>
        <ItemTemplate>
            <tr class='<%# (bool)Eval("Included") ? "" : "text-muted" %>'>
                <td><a href='<%#: "/Risk/Item?id=" + Eval("UniverseItemId") %>'><%#: Eval("ItemCode") + " " + Eval("ItemName") %></a></td>
                <td><span class='<%#: Regtech.Code.Display.RatingCss(Eval("Rating")) + " px-1" %>'><%#: Eval("Rating") == null ? "Not assessed" : Regtech.Code.Display.Name(Eval("Rating")) + " (" + Eval("CellLabel") + ")" %></span></td>
                <td class="small"><%#: Regtech.Code.Display.Date(Eval("DueDate")) %></td>
                <td><asp:DropDownList runat="server" ID="QuarterList" CssClass="form-select form-select-sm" Enabled='<%# CanEdit %>'>
                        <asp:ListItem Value="1">Q1</asp:ListItem><asp:ListItem Value="2">Q2</asp:ListItem><asp:ListItem Value="3">Q3</asp:ListItem><asp:ListItem Value="4">Q4</asp:ListItem>
                    </asp:DropDownList></td>
                <td><asp:CheckBox runat="server" ID="IncludedBox" Checked='<%# Eval("Included") %>' Enabled='<%# CanEdit %>' /></td>
                <td class="small"><%#: Eval("Rationale") %><%# Eval("ChangeNote") == null ? "" : "<div class=\"text-warning\">Changed: " + Server.HtmlEncode((string)Eval("ChangeNote")) + "</div>" %>
                    <asp:TextBox runat="server" ID="ChangeNoteBox" CssClass="form-control form-control-sm mt-1" MaxLength="1000" placeholder="Reason for change (required)" Visible='<%# CanEdit %>' /></td>
                <td><asp:Button runat="server" CommandName="Save" CommandArgument='<%# Eval("Id") %>' Text="Save" CssClass="btn btn-sm btn-outline-primary" Visible='<%# CanEdit %>' /></td>
            </tr>
        </ItemTemplate>
        <FooterTemplate></tbody></table></FooterTemplate>
    </asp:Repeater>
    <asp:Literal runat="server" ID="EmptyText" Mode="Encode" />

    <asp:Button runat="server" ID="SubmitButton" Text="Submit for Board / ACB approval" CssClass="btn btn-primary mt-2" OnClick="Submit_Click" />

    <asp:Panel runat="server" ID="DecidePanel" CssClass="card card-body mt-3">
        <h3 class="h5">Publish the plan</h3>
        <div class="row g-2">
            <div class="col-md-5"><asp:TextBox runat="server" ID="BoardRefBox" CssClass="form-control" MaxLength="300" placeholder="Board / ACB resolution reference" /></div>
            <div class="col-md-3"><asp:TextBox runat="server" ID="BoardDateBox" CssClass="form-control" TextMode="Date" ToolTip="Approval date" /></div>
            <div class="col-md-4"><asp:TextBox runat="server" ID="DecisionNoteBox" CssClass="form-control" MaxLength="2000" placeholder="Note (required to return)" /></div>
        </div>
        <div class="mt-2">
            <asp:Button runat="server" Text="Publish" CssClass="btn btn-success me-2" OnClick="Publish_Click" />
            <asp:Button runat="server" Text="Return to draft" CssClass="btn btn-outline-danger" OnClick="Return_Click" />
        </div>
    </asp:Panel>
</asp:Content>
