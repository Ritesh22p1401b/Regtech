<%@ Page Title="Evidence workspace" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech.Evidence.Default" %>
<%@ Register Src="~/Evidence/RequestForm.ascx" TagPrefix="ra" TagName="RequestForm" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="EngagementLink" /></p>
    <h2>Evidence workspace</h2>
    <p class="text-muted"><asp:Literal runat="server" ID="EngagementText" Mode="Encode" /></p>

    <asp:Panel runat="server" ID="ScannerWarning" CssClass="alert alert-warning">
        <strong>Malware scanning is not configured on this server.</strong>
        Uploaded files are recorded as &ldquo;Not scanned&rdquo;. A malware scanning service is a required production dependency.
    </asp:Panel>
    <p class="small text-muted">Malware scanner: <asp:Literal runat="server" ID="ScannerText" Mode="Encode" />.
        Originals are kept unchanged outside the web site, with a SHA-256 hash checked again on every download.</p>

    <div class="mb-3">
        <asp:Repeater runat="server" ID="CountsRepeater" ItemType="Regtech.Evidence.EvidenceStatusCount">
            <ItemTemplate><span class="badge <%#: Item.Css %> me-1 fs-6"><%#: Item.Label %>: <%#: Item.Count %></span></ItemTemplate>
        </asp:Repeater>
    </div>

    <h3 class="mt-4">Missing evidence</h3>
    <p class="small text-muted">Requested and not yet usable: requested, partially received, rejected or unreadable. Overdue items are past their due date.</p>
    <asp:GridView runat="server" ID="MissingGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Evidence.EvidenceRequestSummary" EmptyDataText="Nothing is missing.">
        <Columns>
            <asp:TemplateField HeaderText="Request"><ItemTemplate><a href="/Evidence/Request?id=<%#: Item.Id %>"><%#: Item.Reference %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="What"><ItemTemplate><%#: Item.Title %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Branch"><ItemTemplate><%#: Item.BranchName %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Due"><ItemTemplate><%#: Regtech.Code.Display.Date(Item.DueDate) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><span class="badge <%#: Regtech.Code.Display.EvidenceCss(Item.DisplayStatus) %>"><%#: Regtech.Code.Display.Name(Item.DisplayStatus) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="With"><ItemTemplate><%#: Item.AssignedClientName ?? "Audit team" %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <h3>Unreadable or quarantined files</h3>
    <asp:GridView runat="server" ID="ProblemGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Evidence.EvidenceProblemFile" EmptyDataText="No unreadable or quarantined files.">
        <Columns>
            <asp:TemplateField HeaderText="Request"><ItemTemplate><a href="/Evidence/Request?id=<%#: Item.RequestId %>"><%#: Item.RequestReference %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="File"><ItemTemplate><%#: Item.FileName %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><span class="badge bg-danger"><%#: Regtech.Code.Display.Name(Item.ProcessingStatus) %></span> <span class="small">Scan: <%#: Regtech.Code.Display.Name(Item.ScanStatus) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Reason"><ItemTemplate><span class="small"><%#: Item.Message %></span></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <h3>All requests</h3>
    <asp:GridView runat="server" ID="RequestsGrid" AutoGenerateColumns="false" CssClass="table table-sm table-striped"
        ItemType="Regtech.Application.Evidence.EvidenceRequestSummary" EmptyDataText="No evidence requests yet.">
        <Columns>
            <asp:TemplateField HeaderText="Request"><ItemTemplate><a href="/Evidence/Request?id=<%#: Item.Id %>"><%#: Item.Reference %></a></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Category"><ItemTemplate><%#: Item.Category %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="What"><ItemTemplate><%#: Item.Title %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Branch"><ItemTemplate><%#: Item.BranchName %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Period"><ItemTemplate><%#: Regtech.Code.Display.Period(Item.PeriodFrom, Item.PeriodTo) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Due"><ItemTemplate><%#: Regtech.Code.Display.Date(Item.DueDate) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status"><ItemTemplate><span class="badge <%#: Regtech.Code.Display.EvidenceCss(Item.DisplayStatus) %>"><%#: Regtech.Code.Display.Name(Item.DisplayStatus) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Files"><ItemTemplate><%#: Item.FileCount %><%#: Item.UnreadableFileCount > 0 ? " (" + Item.UnreadableFileCount + " unreadable)" : "" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Class"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Confidentiality) %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="ManagePanel">
        <div class="card card-body mb-4">
            <h3 class="h5">Send requests</h3>
            <p class="mb-2"><asp:Literal runat="server" ID="UnsentText" Mode="Encode" /></p>
            <div><asp:Button runat="server" ID="SendAllButton" Text="Send all unsent requests" CssClass="btn btn-primary" OnClick="SendAll_Click" /></div>
        </div>

        <div class="card card-body mb-4">
            <h3 class="h5">Apply a checklist</h3>
            <p class="small text-muted">Creates unsent requests from a checklist (items already applied are skipped).
                <asp:HyperLink runat="server" ID="TemplatesLink" Text="Manage checklists" /></p>
            <div class="row g-3 align-items-end">
                <div class="col-md-5">
                    <asp:Label runat="server" AssociatedControlID="TemplateList" CssClass="form-label">Checklist</asp:Label>
                    <asp:DropDownList runat="server" ID="TemplateList" CssClass="form-select" />
                </div>
                <div class="col-md-3">
                    <asp:Label runat="server" AssociatedControlID="TemplateDueDate" CssClass="form-label">Due date</asp:Label>
                    <asp:TextBox runat="server" ID="TemplateDueDate" TextMode="Date" CssClass="form-control" />
                </div>
                <div class="col-md-4"><asp:Button runat="server" ID="ApplyTemplateButton" Text="Apply checklist" CssClass="btn btn-outline-primary" OnClick="ApplyTemplate_Click" /></div>
            </div>
        </div>

        <div class="card card-body mb-4">
            <h3 class="h5">Add a request</h3>
            <ra:RequestForm runat="server" ID="NewRequestForm" />
            <div><asp:Button runat="server" ID="CreateRequestButton" Text="Add request" CssClass="btn btn-primary mt-3" OnClick="CreateRequest_Click" /></div>
        </div>
    </asp:Panel>
</asp:Content>
