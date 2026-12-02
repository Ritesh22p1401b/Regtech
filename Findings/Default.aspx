<%@ Page Title="Findings" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech.Findings.FindingsHomePage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Engagement" /></p>
    <h2>Findings and reports <small class="text-muted"><asp:Literal runat="server" ID="EngagementText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />
    <p class="small text-muted">A finding states the condition, the criteria (cited clauses or the bank's own policy), the effect and a recommendation, and links the evidence
        it rests on. The cause is recorded only with the basis that established it. AI suggestions stay labelled until an auditor confirms them against the evidence;
        only approval by the engagement lead or a partner who did not prepare, submit or confirm the finding makes it final.</p>

    <div class="card card-body mb-3">
        <h3 class="h5">Findings</h3>
        <asp:GridView runat="server" ID="FindingsGrid" AutoGenerateColumns="false" CssClass="table table-sm align-middle" GridLines="None" EmptyDataText="No findings yet.">
            <Columns>
                <asp:TemplateField HeaderText="#"><ItemTemplate><a href='<%#: "/Findings/Finding?id=" + Eval("Id") %>'><%#: "OBS-" + Eval("Number") %></a></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Finding"><ItemTemplate>
                    <%#: Eval("Title") %>
                    <%# (bool)Eval("SuspectedIrregularity") ? "<span class=\"badge text-bg-dark ms-1\">Suspected irregularity</span>" : (bool)Eval("Serious") ? "<span class=\"badge text-bg-danger ms-1\">Serious</span>" : "" %>
                    <%# (bool)Eval("NeedsEscalation") ? "<span class=\"badge text-bg-warning ms-1\">Escalation not recorded</span>" : "" %>
                    <div class="small text-muted"><%#: Eval("Unit") ?? "" %><%#: Eval("Area") == null ? "" : " · " + Eval("Area") %></div>
                </ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Rating"><ItemTemplate><%#: Eval("Rating") %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Status"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Status")) %><div class="small text-muted"><%#: Eval("LabelText") %></div></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Response"><ItemTemplate>
                    <%#: Eval("Response") == null ? "–" : Regtech.Code.Display.Name(Eval("Response")) %>
                    <%# (bool)Eval("ResponseOverdue") ? "<span class=\"badge text-bg-danger ms-1\">Overdue</span>" : "" %>
                </ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Open actions"><ItemTemplate>
                    <%#: Eval("OpenActions") %><%# (int)Eval("OverdueActions") > 0 ? " <span class=\"badge text-bg-danger\">" + Eval("OverdueActions") + " overdue</span>" : "" %>
                </ItemTemplate></asp:TemplateField>
            </Columns>
        </asp:GridView>
        <asp:Panel runat="server" ID="CreatePanel" CssClass="row g-2">
            <div class="col-md-5"><label class="form-label small">Title</label><asp:TextBox runat="server" ID="TitleBox" CssClass="form-control" MaxLength="300" /></div>
            <div class="col-md-2"><label class="form-label small">Rating</label><asp:DropDownList runat="server" ID="RatingList" CssClass="form-select" /></div>
            <div class="col-md-5"><label class="form-label small">Branch / unit</label><asp:DropDownList runat="server" ID="UnitList" CssClass="form-select" /></div>
            <div class="col-md-10"><label class="form-label small">Condition (what was found)</label><asp:TextBox runat="server" ID="ConditionBox" CssClass="form-control" TextMode="MultiLine" Rows="2" /></div>
            <div class="col-md-2 align-self-end"><asp:Button runat="server" Text="Start finding" CssClass="btn btn-primary" OnClick="Create_Click" /></div>
        </asp:Panel>
    </div>

    <asp:Panel runat="server" ID="RetainedPanel" CssClass="card card-body mb-3">
        <h3 class="h5">AI finding proposals approved before findings existed</h3>
        <p class="small text-muted">These proposals were approved and kept as drafts. Converting one creates an AI-suggested draft finding that an auditor must still confirm
            against the evidence; nothing becomes final on conversion.</p>
        <asp:Repeater runat="server" ID="RetainedRepeater" OnItemCommand="Retained_ItemCommand">
            <ItemTemplate>
                <div class="d-flex align-items-center mb-1">
                    <span class="me-2"><%#: Eval("Text") %></span>
                    <asp:Button runat="server" CommandName="Convert" CommandArgument='<%# Eval("Value") %>' Text="Convert to draft finding" CssClass="btn btn-sm btn-outline-primary" />
                </div>
            </ItemTemplate>
        </asp:Repeater>
    </asp:Panel>

    <div class="card card-body mb-3">
        <h3 class="h5">Audit reports</h3>
        <p class="small text-muted">A report is generated from the records and hashed. Only an Engagement partner who neither started nor generated it signs it; a signed
            report cannot change, and signing a later version supersedes it.</p>
        <asp:GridView runat="server" ID="ReportsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="No report versions yet.">
            <Columns>
                <asp:TemplateField HeaderText="Version"><ItemTemplate><a href='<%#: "/Findings/Report?id=" + Eval("Id") %>'><%#: "v" + Eval("Version") %></a></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Template"><ItemTemplate><%#: Regtech.Domain.Findings.ReportTemplates.Name((Regtech.Domain.Findings.ReportTemplate)Eval("Template")) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Status"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Status")) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Generated"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Eval("GeneratedUtc")) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Signed"><ItemTemplate><%#: Eval("SignedBy") == null ? "–" : Eval("SignedBy") + " " + Regtech.Code.Display.DateTimeUtc(Eval("SignedUtc")) %></ItemTemplate></asp:TemplateField>
            </Columns>
        </asp:GridView>
        <asp:Panel runat="server" ID="ReportPanel" CssClass="row g-2">
            <div class="col-md-4"><asp:DropDownList runat="server" ID="TemplateList" CssClass="form-select" /></div>
            <div class="col-md-3"><asp:Button runat="server" Text="Start a report version" CssClass="btn btn-outline-primary" OnClick="CreateReport_Click" /></div>
        </asp:Panel>
    </div>
</asp:Content>
