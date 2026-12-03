<%@ Page Title="Audit procedures" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Procedures.aspx.cs" Inherits="Regtech.Audit.ProceduresPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Audit procedures <small class="text-muted"><asp:Literal runat="server" ID="OrganisationText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />

    <asp:Panel runat="server" ID="ChoosePanel">
        <p>Choose an organisation. Each organisation keeps its own procedure library.</p>
        <asp:GridView runat="server" ID="OrganisationsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="You are not an audit member of any organisation.">
            <Columns>
                <asp:TemplateField HeaderText="Organisation"><ItemTemplate><a href='<%#: "/Audit/Procedures?org=" + Eval("Id") %>'><%#: Eval("Text") %></a></ItemTemplate></asp:TemplateField>
            </Columns>
        </asp:GridView>
        <p><a href="/Audit/Auditors">Concurrent-auditor register</a></p>
    </asp:Panel>

    <asp:Panel runat="server" ID="LibraryPanel" Visible="false">
        <div class="alert alert-secondary small">
            A procedure is used in workpapers only once a manager or partner other than its author approves it, with every field filled.
            Approved versions never change: edit a new version instead. Workpapers keep the version they were created from.
            The concurrent-audit starter adds the minimum areas of para 11 of the RBI (Commercial Banks – Concurrent Audit) Directions, 2026 as drafts
            (area and sub-points only, paraphrased). Objective, criterion, population, expected result, exception conditions and limitations are left for you to write.
        </div>

        <asp:GridView runat="server" ID="ProceduresGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No procedures yet.">
            <Columns>
                <asp:TemplateField HeaderText="Code"><ItemTemplate><a href='<%#: "/Audit/Procedure?id=" + Eval("Id") %>'><%#: Eval("Code") + " v" + Eval("Version") %></a></ItemTemplate></asp:TemplateField>
                <asp:BoundField DataField="Area" HeaderText="Area" />
                <asp:BoundField DataField="Title" HeaderText="Title" />
                <asp:TemplateField HeaderText="Status"><ItemTemplate><%# Regtech.Code.Display.Badge(Eval("Status")) %><%#: (bool)Eval("FromStarter") ? " · starter" : "" %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Applies to"><ItemTemplate><span class="small"><%#: Eval("AuditTypes") %><br /><%#: Eval("EntityCategories") %></span></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Physical verification"><ItemTemplate><%#: (bool)Eval("RequiresPhysicalVerification") ? "Required" : "" %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Complete"><ItemTemplate><%#: (bool)Eval("Complete") ? "Yes" : "Fields missing" %></ItemTemplate></asp:TemplateField>
            </Columns>
        </asp:GridView>

        <asp:Panel runat="server" ID="DraftPanel">
            <div class="card card-body mb-3">
                <h3 class="h5">New procedure</h3>
                <div class="row g-2">
                    <div class="col-md-2"><asp:TextBox runat="server" ID="CodeBox" CssClass="form-control" MaxLength="40" placeholder="Code, e.g. CA-01" /></div>
                    <div class="col-md-3"><asp:TextBox runat="server" ID="AreaBox" CssClass="form-control" MaxLength="200" placeholder="Area" /></div>
                    <div class="col-md-5"><asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="300" placeholder="Title" /></div>
                    <div class="col-md-2"><asp:Button runat="server" Text="Create draft" CssClass="btn btn-primary" OnClick="Create_Click" /></div>
                </div>
            </div>
            <div class="card card-body mb-3">
                <h3 class="h5">Concurrent-audit starter (commercial banks)</h3>
                <p class="small mb-2">Adds the 14 para 11 areas as draft procedures. Codes already in the library are skipped.</p>
                <div><asp:Button runat="server" Text="Add starter drafts" CssClass="btn btn-outline-primary" OnClick="Starter_Click" /></div>
            </div>
        </asp:Panel>
    </asp:Panel>
</asp:Content>
