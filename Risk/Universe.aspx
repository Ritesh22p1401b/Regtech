<%@ Page Title="Audit universe" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Universe.aspx.cs" Inherits="Regtech.Risk.UniversePage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Risk dashboard" /></p>
    <h2>Audit universe <small class="text-muted"><asp:Literal runat="server" ID="EntityText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted">Branches, business units, products, processes, functions and activities. Every one must be risk-assessed (para 13). Due dates are derived from the approved rating, the methodology's frequency and the last completed audit; they are never stored.</p>

    <asp:GridView runat="server" ID="ItemsGrid" AutoGenerateColumns="false" CssClass="table table-sm align-middle" GridLines="None" EmptyDataText="The universe is empty. Add items below.">
        <Columns>
            <asp:TemplateField HeaderText="Item"><ItemTemplate><a href='<%#: "/Risk/Item?id=" + Eval("Id") %>'><%#: Eval("Code") + " " + Eval("Name") %></a><%# (bool)Eval("IsActive") ? "" : " <span class=\"badge text-bg-secondary\">Inactive</span>" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Kind"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Kind")) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="BusinessUnitName" HeaderText="Branch / unit" />
            <asp:TemplateField HeaderText="IA rating"><ItemTemplate><span class='<%#: Regtech.Code.Display.RatingCss(Eval("Rating")) + " px-2" %>'><%#: Eval("Rating") == null ? "Not assessed" : Regtech.Code.Display.Name(Eval("Rating")) + " (" + Eval("CellLabel") + ")" %></span><%# (bool)Eval("OverrideApplied") ? " <span class=\"badge text-bg-warning\">Override</span>" : "" %><%# (bool)Eval("Escalated") ? " <span class=\"badge text-bg-danger\">Increasing</span>" : "" %><%# (bool)Eval("IsStale") ? " <span class=\"badge text-bg-secondary\">Over 12 months</span>" : "" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Last audited"><ItemTemplate><%#: Eval("LastAudited") == null ? "Never" : Regtech.Code.Display.Date(Eval("LastAudited")) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Frequency"><ItemTemplate><%#: Eval("FrequencyMonths") == null ? "" : Eval("FrequencyMonths") + " months" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Due"><ItemTemplate><%#: Regtech.Code.Display.Date(Eval("DueDate")) %><%# (bool)Eval("IsOverdue") ? " <span class=\"badge text-bg-danger\">Overdue</span>" : "" %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="OpenPriorFindings" HeaderText="Open prior findings" />
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="AddPanel" CssClass="card card-body mt-4">
        <h3 class="h5">Add an item</h3>
        <div class="row g-2">
            <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="KindList" CssClass="form-label">Kind</asp:Label><asp:DropDownList runat="server" ID="KindList" CssClass="form-select" /></div>
            <div class="col-md-2"><asp:Label runat="server" AssociatedControlID="CodeBox" CssClass="form-label">Code</asp:Label><asp:TextBox runat="server" ID="CodeBox" CssClass="form-control" MaxLength="50" /></div>
            <div class="col-md-4"><asp:Label runat="server" AssociatedControlID="NameBox" CssClass="form-label">Name</asp:Label><asp:TextBox runat="server" ID="NameBox" CssClass="form-control" MaxLength="200" /></div>
            <div class="col-md-4"><asp:Label runat="server" AssociatedControlID="UnitList" CssClass="form-label">Branch / unit (optional)</asp:Label><asp:DropDownList runat="server" ID="UnitList" CssClass="form-select" /></div>
            <div class="col-md-6"><asp:Label runat="server" AssociatedControlID="OwnerBox" CssClass="form-label">Risk owner</asp:Label><asp:TextBox runat="server" ID="OwnerBox" CssClass="form-control" MaxLength="200" /></div>
            <div class="col-md-6"><asp:Label runat="server" AssociatedControlID="DescriptionBox" CssClass="form-label">Description</asp:Label><asp:TextBox runat="server" ID="DescriptionBox" CssClass="form-control" MaxLength="2000" /></div>
        </div>
        <div class="mt-3">
            <asp:Button runat="server" Text="Add item" CssClass="btn btn-primary me-2" OnClick="Add_Click" />
            <asp:Button runat="server" ID="AddUnitsButton" CssClass="btn btn-outline-primary" OnClick="AddUnits_Click" />
        </div>
    </asp:Panel>
</asp:Content>
