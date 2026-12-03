using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Evidence;
using Regtech.Code;
using Regtech.Domain.Evidence;

namespace Regtech.Evidence
{
    /// <summary>One evidence request: its files, upload, review and management. Every action is re-checked by the service.</summary>
    public partial class EvidenceRequestPage : ReguAuditPage
    {
        private Guid RequestId { get { return QueryId("id"); } }
        private string SelfUrl { get { return "/Evidence/Request?id=" + RequestId; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var r = App.Evidence.GetRequest(RequestId); // 404 if not visible to the caller
            var p = r.Permissions;

            Title = r.Reference + " " + r.Title;
            BackLink.Text = p.IsClientView ? "← My evidence requests" : "← Evidence workspace";
            BackLink.NavigateUrl = p.IsClientView ? "/Evidence/Mine" : "/Evidence/?engagement=" + r.EngagementId;
            Heading.Text = r.Reference + ": " + r.Title;
            RequestStatusBadge.Text = Server.HtmlEncode(Display.Name(r.DisplayStatus));
            RequestStatusBadge.CssClass = "badge " + Display.EvidenceCss(r.DisplayStatus);
            ConfidentialityText.Text = Display.Name(r.Confidentiality);
            ReasonPanel.Visible = r.StatusReason != null;
            ReasonText.Text = r.StatusReason;

            EngagementText.Text = r.EngagementReference + " – " + r.EngagementTitle;
            CategoryText.Text = r.Category;
            DescriptionText.Text = r.Description ?? "None";
            BranchText.Text = r.BranchName ?? "Whole engagement";
            PeriodText.Text = r.PeriodFrom.HasValue || r.PeriodTo.HasValue ? Display.Period(r.PeriodFrom, r.PeriodTo) : "Not specified";
            DueText.Text = r.DueDate.HasValue ? Display.Date(r.DueDate) + (r.DisplayStatus == EvidenceDisplayStatus.Overdue ? " (overdue)" : "") : "No due date";
            AssignedText.Text = r.AssignedClientName ?? "Audit team";
            RequestedText.Text = r.RequestedUtc.HasValue ? Display.DateTimeUtc(r.RequestedUtc) + " by " + r.RequestedByName : "Not sent yet";
            ReviewedText.Text = r.ReviewedUtc.HasValue ? Display.DateTimeUtc(r.ReviewedUtc) + " by " + r.ReviewedByName : "Not reviewed";

            FilesGrid.DataSource = r.Files;
            FilesGrid.DataBind();

            var current = r.Files.Where(f => f.IsCurrentVersion).ToList();
            UploadPanel.Visible = p.CanUpload;
            UploadClosedPanel.Visible = !p.CanUpload;
            UploadClosedText.Text = r.AcceptsUploads ? "You cannot upload to this request." : "This request is not accepting evidence (" + Display.Name(r.Status) + ").";
            MaxSizeText.Text = Display.Bytes(r.MaxUploadBytes);

            var reviewable = current.Where(f => f.ProcessingStatus == FileProcessingStatus.Readable && f.ReviewStatus == FileReviewStatus.Pending && f.UploadedByUserId != CurrentUserId).ToList();
            ReviewPanel.Visible = p.CanReview && (r.Status == EvidenceRequestStatus.NeedsReview || r.Status == EvidenceRequestStatus.Unreadable);
            FileReviewPanel.Visible = reviewable.Count > 0;

            var reprocessable = current.Where(f => f.ProcessingStatus != FileProcessingStatus.Readable && f.ScanStatus != MalwareScanStatus.Infected).ToList();
            ReprocessPanel.Visible = (p.CanManageRequests || p.CanReview) && r.AcceptsUploads && reprocessable.Count > 0;

            ManagePanel.Visible = p.CanManageRequests;
            SendPanel.Visible = r.Status == EvidenceRequestStatus.NotRequested;
            NotApplicableButton.Visible = r.Status != EvidenceRequestStatus.Accepted && r.Status != EvidenceRequestStatus.NotApplicable;
            ReopenButton.Visible = r.Status == EvidenceRequestStatus.Accepted || r.Status == EvidenceRequestStatus.NotApplicable;
            EditPanel.Visible = r.Status != EvidenceRequestStatus.Accepted && r.Status != EvidenceRequestStatus.NotApplicable;

            HistorySection.Visible = !p.IsClientView;
            HistoryGrid.DataSource = r.History;
            HistoryGrid.DataBind();

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(r.RowVersion);

                ReplacesList.Items.Clear();
                ReplacesList.Items.Add(new ListItem("New document", ""));
                foreach (var f in current) ReplacesList.Items.Add(new ListItem("New version of " + f.OriginalFileName + " (v" + f.Version + ")", f.Id.ToString()));

                ReviewFileList.Items.Clear();
                foreach (var f in reviewable) ReviewFileList.Items.Add(new ListItem(f.OriginalFileName + " (v" + f.Version + ", " + f.UploadedByName + ")", f.Id.ToString()));

                ReprocessList.Items.Clear();
                foreach (var f in reprocessable) ReprocessList.Items.Add(new ListItem(f.OriginalFileName + " (v" + f.Version + ", " + Display.Name(f.ProcessingStatus) + ")", f.Id.ToString()));

                if (p.CanManageRequests)
                {
                    EditForm.Initialise(r.Branches, r.ClientContributors);
                    EditForm.Fill(r);
                }
            }
        }

        protected void Upload_Click(object sender, EventArgs e)
        {
            if (!EvidenceUpload.HasFile)
            {
                AddError("Choose a file to upload.");
                return;
            }
            EvidenceUploadResult result = null;
            var posted = EvidenceUpload.PostedFile;
            if (Execute(() => result = App.Evidence.Upload(new EvidenceUpload
                {
                    RequestId = RequestId,
                    FileName = posted.FileName,
                    DeclaredContentType = posted.ContentType,
                    Content = posted.InputStream,
                    Note = UploadNote.Text,
                    ReplacesFileId = ParseOptionalGuid(ReplacesList.SelectedValue)
                })))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        private Guid? SelectedFile(ListControl list)
        {
            var id = ParseOptionalGuid(list.SelectedValue);
            if (!id.HasValue) AddError("Choose a file.");
            return id;
        }

        protected void AcceptFile_Click(object sender, EventArgs e) { ReviewFile(true); }

        protected void RejectFile_Click(object sender, EventArgs e) { ReviewFile(false); }

        private void ReviewFile(bool accept)
        {
            var id = SelectedFile(ReviewFileList);
            if (id.HasValue && Execute(() => App.Evidence.ReviewFile(id.Value, accept, FileComment.Text))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void AcceptRequest_Click(object sender, EventArgs e) { Decide(EvidenceRequestDecision.Accept); }

        protected void Partial_Click(object sender, EventArgs e) { Decide(EvidenceRequestDecision.PartiallyReceived); }

        protected void RejectRequest_Click(object sender, EventArgs e) { Decide(EvidenceRequestDecision.Reject); }

        private void Decide(EvidenceRequestDecision decision)
        {
            if (Execute(() => App.Evidence.DecideRequest(RequestId, decision, DecisionReason.Text, RowVersionFromString(RowVersionField.Value))))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        protected void Reprocess_Click(object sender, EventArgs e)
        {
            var id = SelectedFile(ReprocessList);
            if (id.HasValue && Execute(() => App.Evidence.Reprocess(id.Value))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void Send_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Evidence.SendRequest(RequestId))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void NotApplicable_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Evidence.MarkNotApplicable(RequestId, ManageReason.Text))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void Reopen_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Evidence.ReopenRequest(RequestId, ManageReason.Text))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void Save_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Evidence.UpdateRequest(RequestId, EditForm.Read(), RowVersionFromString(RowVersionField.Value))))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }
    }
}
