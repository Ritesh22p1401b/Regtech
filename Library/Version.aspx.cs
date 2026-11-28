using System;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Code;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;

namespace Regtech.Library
{
    public partial class Version : ReguAuditPage
    {
        private Guid VersionId { get { return QueryId("id"); } }
        private string SelfUrl { get { return "/Library/Version?id=" + VersionId; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var v = App.Library.GetVersion(VersionId); // 404 if not visible to the caller
            var draft = v.Status == VersionStatus.Draft;

            Title = v.DocumentTitle + " - " + v.VersionLabel;
            DocumentLink.Text = "← " + v.DocumentTitle;
            DocumentLink.NavigateUrl = "/Library/Document?id=" + v.DocumentId;
            Heading.Text = v.VersionLabel;
            RecordStatus.Text = Display.Name(v.Status);
            LegalStatusText.Text = "Today: " + Display.Name(v.StatusToday);
            EffectiveText.Text = (v.EffectiveFrom.HasValue ? Display.Date(v.EffectiveFrom) : "Effective date not recorded")
                + " to " + (v.EffectiveTo.HasValue ? Display.Date(v.EffectiveTo) : "open")
                + (v.RepealedOn.HasValue ? " (document repealed w.e.f. " + Display.Date(v.RepealedOn) + ")" : "");
            PublicationText.Text = v.PublicationDate.HasValue ? Display.Date(v.PublicationDate) : "Not recorded";
            ScopeText.Text = Display.List(v.Categories, "None recorded (applies to no entity)");
            SourceLink.Text = v.SourceUrl ?? "Not recorded";
            SourceLink.NavigateUrl = v.SourceUrl;
            AmendmentText.Text = v.AmendmentReference ?? "None recorded";
            SupersedesLink.Text = v.SupersedesVersionLabel ?? "None";
            if (v.SupersedesVersionId.HasValue) SupersedesLink.NavigateUrl = "/Library/Version?id=" + v.SupersedesVersionId;
            NoteText.Text = v.VerificationNote;
            if (v.OriginalFileName != null)
            {
                FileLink.Text = v.OriginalFileName;
                FileLink.NavigateUrl = "/Library/Source?id=" + v.Id;
                FileText.Text = "(" + v.FileSizeBytes + " bytes; " + v.PageCount + " page(s); extraction: " + Display.Name(v.ExtractionStatus) + ")";
                HashText.Text = "SHA-256 " + v.FileSha256;
            }
            else
            {
                FileText.Text = "No file uploaded";
            }
            PeopleText.Text = "Prepared by " + v.CreatedBy + (v.PublishedUtc.HasValue ? "; published by " + v.PublishedBy + " on " + Display.DateTimeUtc(v.PublishedUtc) : "");

            ClausesGrid.DataSource = v.Clauses;
            ClausesGrid.DataBind();
            ObligationsGrid.DataSource = v.Obligations;
            ObligationsGrid.DataBind();

            PublishPanel.Visible = draft && (v.Permissions.IsLibrarian || v.Permissions.IsReviewer);
            PublishGaps.DataSource = v.PublishGaps;
            PublishGaps.DataBind();
            ReadyText.Text = v.PublishGaps.Count == 0 ? "All publication requirements are met. A reviewer who did not create this version may publish it." : "";
            PublishButton.Visible = v.Permissions.CanReview && v.PublishGaps.Count == 0;

            var editable = draft && v.Permissions.CanEdit;
            DraftTools.Visible = editable;
            var hasClauses = v.Clauses.Count > 0;
            UploadPanel.Visible = editable && !hasClauses;
            SegmentPanel.Visible = editable && !hasClauses && v.ExtractionStatus == ExtractionStatus.Extracted;

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(v.RowVersion);
                if (editable)
                {
                    VersionFields.Initialise(App.Library.GetDocument(v.DocumentId).Versions, v.Id);
                    VersionFields.Fill(v);
                    BindEnum<EntityCategory>(ScopeList);
                    foreach (ListItem item in ScopeList.Items)
                    {
                        item.Selected = v.Categories.Any(c => ((int)c).ToString() == item.Value);
                    }
                }
            }
        }

        protected void Save_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.UpdateVersion(VersionId, RowVersionFromString(RowVersionField.Value), VersionFields.Read())))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        protected void SaveScope_Click(object sender, EventArgs e)
        {
            var categories = ScopeList.Items.Cast<ListItem>().Where(i => i.Selected)
                .Select(i => (EntityCategory)int.Parse(i.Value)).ToList();
            if (Execute(() => App.Library.SetVersionScope(VersionId, categories))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void Upload_Click(object sender, EventArgs e)
        {
            if (!SourceUpload.HasFile)
            {
                AddError("Choose a file to upload.");
                return;
            }
            if (Execute(() => App.Library.UploadSourceFile(VersionId, SourceUpload.FileName, SourceUpload.FileBytes)))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        protected void Segment_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.SegmentClauses(VersionId))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void AddClause_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.AddClause(VersionId, ClauseReference.Text, ClauseHeading.Text, FormFields.OptionalInt(ClausePage.Text), ClauseText.Text)))
            {
                RedirectWithStatus(SelfUrl, "created");
            }
        }

        protected void Publish_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.PublishVersion(VersionId, RowVersionFromString(RowVersionField.Value))))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }
    }
}
