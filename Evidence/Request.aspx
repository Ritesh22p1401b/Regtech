<%@ Page Title="Evidence request" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Request.aspx.cs" Inherits="Regtech.Evidence.EvidenceRequestPage" %>
<%@ Register Src="~/Evidence/RequestForm.ascx" TagPrefix="ra" TagName="RequestForm" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" /></p>
    <h2><asp:Literal runat="server" ID="Heading" Mode="Encode" /></h2>
    <p>
        <asp:Label runat="server" ID="RequestStatusBadge" CssClass="badge" />
        <span class="badge bg-light text-dark border"><asp:Literal runat="server" ID="ConfidentialityText" Mode="Encode" /></span>
    </p>
    <asp:Panel runat="server" ID="ReasonPanel" CssClass="alert alert-secondary"><strong>Reviewer note:</strong> <asp:Literal runat="server" ID="ReasonText" Mode="Encode" /></asp:Panel>
    <asp:HiddenField runat="server" ID="RowVersionField" />

    <dl class="row">
        <dt class="col-sm-3">Engagement</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="EngagementText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Checklist category</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="CategoryText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Details</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="DescriptionText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Branch / unit</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="BranchText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Period</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="PeriodText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Due</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="DueText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Provided by</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="AssignedText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Requested</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RequestedText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Reviewed</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="ReviewedText" Mode="Encode" /></dd>
    </dl>

    <h3>Files</h3>
    <asp:GridView runat="server" ID="FilesGrid" AutoGenerateColumns="false" CssClass="table table-sm align-top"
        ItemType="Regtech.Application.Evidence.EvidenceFileView" EmptyDataText="No files received yet.">
        <Columns>
            <asp:TemplateField HeaderText="File">
                <ItemTemplate>
                    <asp:PlaceHolder runat="server" Visible="<%# Item.IsDownloadable %>"><a href="/Evidence/Download?id=<%#: Item.Id %>"><%#: Item.OriginalFileName %></a></asp:PlaceHolder>
                    <asp:PlaceHolder runat="server" Visible="<%# !Item.IsDownloadable %>"><%#: Item.OriginalFileName %> <span class="small text-danger">(download blocked)</span></asp:PlaceHolder>
                    <div class="small">v<%#: Item.Version %><%#: Item.IsCurrentVersion ? "" : " (superseded)" %> · <%#: Regtech.Code.Display.Name(Item.DetectedType) %> · <%#: Regtech.Code.Display.Bytes(Item.SizeBytes) %></div>
                    <div class="small text-muted text-break">SHA-256 <code><%#: Item.Sha256 %></code></div>
                    <asp:PlaceHolder runat="server" Visible="<%# Item.Note != null %>"><div class="small">Note: <%#: Item.Note %></div></asp:PlaceHolder>
                    <asp:PlaceHolder runat="server" Visible="<%# Item.DuplicateOfFileId.HasValue %>"><div class="small text-warning">Duplicate: same content as <%#: Item.DuplicateOfDescription %></div></asp:PlaceHolder>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Uploaded"><ItemTemplate><%#: Item.UploadedByName %><div class="small"><%#: Regtech.Code.Display.DateTimeUtc(Item.UploadedUtc) %></div></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Processing">
                <ItemTemplate>
                    <span class="badge <%#: Regtech.Code.Display.FileCss(Item.ProcessingStatus) %>"><%#: Regtech.Code.Display.Name(Item.ProcessingStatus) %></span>
                    <div class="small">Malware scan: <%#: Regtech.Code.Display.Name(Item.ScanStatus) %></div>
                    <div class="small"><%#: Item.PageCount.HasValue ? Item.PageCount + " page(s)" : "" %><%#: Item.SheetCount.HasValue ? Item.SheetCount + " sheet(s), " + Item.RowCount + " row(s)" : "" %><%#: !Item.SheetCount.HasValue && Item.RowCount.HasValue ? Item.RowCount + " row(s)" : "" %></div>
                    <div class="small text-muted"><%#: Item.ProcessingMessage %></div>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Review">
                <ItemTemplate>
                    <%#: Regtech.Code.Display.Name(Item.ReviewStatus) %>
                    <div class="small"><%#: Item.ReviewedByName %></div>
                    <div class="small text-muted"><%#: Item.ReviewComment %></div>
                </ItemTemplate>
            </asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="UploadPanel" CssClass="card card-body mb-4">
        <h3 class="h5">Upload evidence</h3>
        <p class="small text-muted">Accepted: PDF, Word (.docx), Excel (.xlsx, .xls), CSV (UTF-8), PNG and JPEG, up to <asp:Literal runat="server" ID="MaxSizeText" Mode="Encode" />.
            Macro-enabled files and archives are not accepted. The original is kept unchanged and its SHA-256 recorded.</p>
        <div class="row g-3">
            <div class="col-md-6"><asp:FileUpload runat="server" ID="EvidenceUpload" CssClass="form-control" accept=".pdf,.docx,.xlsx,.xls,.csv,.png,.jpg,.jpeg" /></div>
            <div class="col-md-6">
                <asp:DropDownList runat="server" ID="ReplacesList" CssClass="form-select" />
            </div>
            <div class="col-12"><asp:TextBox runat="server" ID="UploadNote" CssClass="form-control" MaxLength="1000" placeholder="Note (optional)" /></div>
        </div>
        <div><asp:Button runat="server" ID="UploadButton" Text="Upload" CssClass="btn btn-primary mt-3" OnClick="Upload_Click" /></div>
    </asp:Panel>
    <asp:Panel runat="server" ID="UploadClosedPanel" CssClass="alert alert-light border"><asp:Literal runat="server" ID="UploadClosedText" Mode="Encode" /></asp:Panel>

    <asp:Panel runat="server" ID="ReviewPanel" CssClass="card card-body mb-4">
        <h3 class="h5">Review</h3>
        <p class="small text-muted">You cannot review files you uploaded. Rejections need a reason, which the provider sees.</p>
        <asp:Panel runat="server" ID="FileReviewPanel" CssClass="row g-3 align-items-end mb-3">
            <div class="col-md-5">
                <asp:Label runat="server" AssociatedControlID="ReviewFileList" CssClass="form-label">File awaiting review</asp:Label>
                <asp:DropDownList runat="server" ID="ReviewFileList" CssClass="form-select" />
            </div>
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="FileComment" CssClass="form-label">Comment</asp:Label>
                <asp:TextBox runat="server" ID="FileComment" CssClass="form-control" MaxLength="1000" />
            </div>
            <div class="col-md-3">
                <asp:Button runat="server" ID="AcceptFileButton" Text="Accept file" CssClass="btn btn-success me-1" OnClick="AcceptFile_Click" />
                <asp:Button runat="server" ID="RejectFileButton" Text="Reject file" CssClass="btn btn-outline-danger" OnClick="RejectFile_Click" />
            </div>
        </asp:Panel>
        <div class="row g-3 align-items-end">
            <div class="col-md-6">
                <asp:Label runat="server" AssociatedControlID="DecisionReason" CssClass="form-label">Request decision: reason / what is still missing</asp:Label>
                <asp:TextBox runat="server" ID="DecisionReason" CssClass="form-control" MaxLength="2000" />
            </div>
            <div class="col-md-6">
                <asp:Button runat="server" ID="AcceptRequestButton" Text="Accept request" CssClass="btn btn-success me-1" OnClick="AcceptRequest_Click" />
                <asp:Button runat="server" ID="PartialButton" Text="Partially received" CssClass="btn btn-outline-warning me-1" OnClick="Partial_Click" />
                <asp:Button runat="server" ID="RejectRequestButton" Text="Reject" CssClass="btn btn-outline-danger" OnClick="RejectRequest_Click" />
            </div>
        </div>
    </asp:Panel>

    <asp:Panel runat="server" ID="ReprocessPanel" CssClass="card card-body mb-4">
        <h3 class="h5">Reprocess</h3>
        <p class="small text-muted">Runs the malware scan and readability check again, for example after a scanner outage.</p>
        <div class="row g-3 align-items-end">
            <div class="col-md-6"><asp:DropDownList runat="server" ID="ReprocessList" CssClass="form-select" /></div>
            <div class="col-md-6"><asp:Button runat="server" ID="ReprocessButton" Text="Reprocess" CssClass="btn btn-outline-secondary" OnClick="Reprocess_Click" /></div>
        </div>
    </asp:Panel>

    <asp:Panel runat="server" ID="ManagePanel" CssClass="card card-body mb-4">
        <h3 class="h5">Manage request</h3>
        <asp:Panel runat="server" ID="SendPanel" CssClass="mb-3">
            <asp:Button runat="server" ID="SendButton" Text="Send request" CssClass="btn btn-primary" OnClick="Send_Click" />
            <span class="small text-muted ms-2">Makes the request visible to the assigned client contributor.</span>
        </asp:Panel>
        <div class="row g-3 align-items-end mb-3">
            <div class="col-md-6">
                <asp:Label runat="server" AssociatedControlID="ManageReason" CssClass="form-label">Reason</asp:Label>
                <asp:TextBox runat="server" ID="ManageReason" CssClass="form-control" MaxLength="2000" />
            </div>
            <div class="col-md-6">
                <asp:Button runat="server" ID="NotApplicableButton" Text="Mark not applicable" CssClass="btn btn-outline-secondary me-1" OnClick="NotApplicable_Click" />
                <asp:Button runat="server" ID="ReopenButton" Text="Reopen" CssClass="btn btn-outline-secondary" OnClick="Reopen_Click" />
            </div>
        </div>
        <asp:Panel runat="server" ID="EditPanel">
            <h4 class="h6">Edit</h4>
            <ra:RequestForm runat="server" ID="EditForm" />
            <div><asp:Button runat="server" ID="SaveButton" Text="Save changes" CssClass="btn btn-primary mt-3" OnClick="Save_Click" /></div>
        </asp:Panel>
    </asp:Panel>

    <asp:PlaceHolder runat="server" ID="HistorySection">
        <h3>History</h3>
        <asp:GridView runat="server" ID="HistoryGrid" AutoGenerateColumns="false" CssClass="table table-sm small"
            ItemType="Regtech.Application.AuditEventView" EmptyDataText="No history.">
            <Columns>
                <asp:TemplateField HeaderText="When"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Item.OccurredUtc) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Who"><ItemTemplate><%#: Item.ActorDisplayName %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Action"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Action) %></ItemTemplate></asp:TemplateField>
                <asp:TemplateField HeaderText="Details"><ItemTemplate><span class="text-break"><%#: Item.Details %></span></ItemTemplate></asp:TemplateField>
            </Columns>
        </asp:GridView>
    </asp:PlaceHolder>
</asp:Content>
