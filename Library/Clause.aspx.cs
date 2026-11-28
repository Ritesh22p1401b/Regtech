using System;
using Regtech.Application.Library;
using Regtech.Code;
using Regtech.Domain.Regulatory;

namespace Regtech.Library
{
    public partial class Clause : ReguAuditPage
    {
        private Guid ClauseId { get { return QueryId("id"); } }
        private string SelfUrl { get { return "/Library/Clause?id=" + ClauseId; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var c = App.Library.GetClause(ClauseId); // 404 if not visible
            var draftClause = c.Status == ClauseStatus.Draft;
            var draftVersion = c.VersionStatus == VersionStatus.Draft;

            Title = "Para " + c.Reference + " - " + c.DocumentTitle;
            VersionLink.Text = "← " + c.DocumentTitle + " - " + c.VersionLabel;
            VersionLink.NavigateUrl = "/Library/Version?id=" + c.VersionId;
            Heading.Text = c.Reference + (string.IsNullOrEmpty(c.Heading) ? "" : " (" + c.Heading + ")");
            ClauseStatusText.Text = Display.Name(c.Status) + (c.VerifiedUtc.HasValue ? " by " + c.VerifiedBy + " on " + Display.DateTimeUtc(c.VerifiedUtc) : "");
            SourceText.Text = Display.Name(c.TextSource) + (c.PageNumber.HasValue ? ", page " + c.PageNumber : ", page not recorded") + "; prepared by " + c.CreatedBy;
            CitationText.Text = c.Citation;
            TraceText.Text = "Text SHA-256 " + c.TextSha256 + (c.FileSha256 == null ? "" : "; source file SHA-256 " + c.FileSha256) + (c.SourceUrl == null ? "" : "; " + c.SourceUrl);
            VerbatimText.Text = c.VerbatimText;

            ObligationsGrid.DataSource = c.Obligations;
            ObligationsGrid.DataBind();

            VerifyPanel.Visible = draftClause && c.Permissions.CanReview;
            OwnWorkText.Text = " A reviewer cannot verify a clause they extracted, transcribed or edited.";
            ObligationTools.Visible = !draftClause && c.Permissions.CanEdit;
            EditPanel.Visible = draftClause && draftVersion && c.Permissions.CanEdit;

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(c.RowVersion);
                ClauseReference.Text = c.Reference;
                ClausePage.Text = c.PageNumber.HasValue ? c.PageNumber.Value.ToString() : "";
                ClauseHeading.Text = c.Heading;
                ClauseText.Text = c.VerbatimText;
            }
        }

        protected void Verify_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.VerifyClause(ClauseId, RowVersionFromString(RowVersionField.Value)))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void Save_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.UpdateClause(ClauseId, RowVersionFromString(RowVersionField.Value), ClauseReference.Text,
                    ClauseHeading.Text, FormFields.OptionalInt(ClausePage.Text), ClauseText.Text)))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        protected void Suggest_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.SuggestObligations(ClauseId))) RedirectWithStatus(SelfUrl, "saved");
        }

        protected void Propose_Click(object sender, EventArgs e)
        {
            var versionId = App.Library.GetClause(ClauseId).VersionId;
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Library.ProposeObligation(new ObligationRequest
                {
                    VersionId = versionId,
                    ClauseIds = new[] { ClauseId },
                    Statement = Statement.Text,
                    Provenance = ObligationProvenance.HumanAuthored,
                    ApplicabilityConditions = Conditions.Text,
                    RelatedRisks = Risks.Text,
                    RelatedControls = RelatedControlsBox.Text,
                    ExpectedEvidence = Evidence.Text
                })))
            {
                RedirectWithStatus("/Library/Obligation?id=" + id, "created");
            }
        }
    }
}
