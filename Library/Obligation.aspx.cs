using System;
using Regtech.Code;
using Regtech.Domain.Regulatory;

namespace Regtech.Library
{
    public partial class Obligation : ReguAuditPage
    {
        private Guid ObligationId { get { return QueryId("id"); } }
        private string SelfUrl { get { return "/Library/Obligation?id=" + ObligationId; } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var d = App.Library.GetObligation(ObligationId); // 404 if not visible
            var o = d.Obligation;
            var proposed = o.Status == ObligationStatus.Proposed;

            DocumentLink.Text = "← " + d.DocumentTitle + " - " + d.VersionLabel;
            DocumentLink.NavigateUrl = "/Library/Version?id=" + o.VersionId;
            ObligationStatusText.Text = Display.Name(o.Status);
            ProvenanceText.Text = Display.Name(o.Provenance) + (o.SuggestedBy == null ? "" : " - " + o.SuggestedBy);
            StatementLabel.Text = o.Provenance == ObligationProvenance.HumanAuthored
                ? "Statement (written by a person; not source text)"
                : "Statement (copied from the source by " + o.SuggestedBy + "; not an interpretation)";
            StatementText.Text = o.Statement;
            ConditionsText.Text = o.ApplicabilityConditions;
            RisksText.Text = o.RelatedRisks;
            ControlsText.Text = o.RelatedControls;
            EvidenceText.Text = o.ExpectedEvidence;
            ProposedText.Text = o.ProposedBy + " on " + Display.DateTimeUtc(o.ProposedUtc);
            ReviewText.Text = o.ReviewedUtc.HasValue
                ? Display.Name(o.Status) + " by " + o.ReviewedBy + " on " + Display.DateTimeUtc(o.ReviewedUtc) + (o.ReviewComment == null ? "" : ": " + o.ReviewComment)
                : "Awaiting review";

            CitationsList.DataSource = d.CitedClauses;
            CitationsList.DataBind();

            ReviewPanel.Visible = proposed && d.Permissions.CanReview && !d.IsOwnProposal;
            OwnWorkPanel.Visible = proposed && d.Permissions.CanReview && d.IsOwnProposal;
            EditPanel.Visible = proposed && d.Permissions.CanEdit;

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(o.RowVersion);
                Statement.Text = o.Statement;
                Statement.ReadOnly = o.Provenance != ObligationProvenance.HumanAuthored;
                StatementLockedText.Text = Statement.ReadOnly ? "Suggested statements are source text and cannot be reworded; propose a human-authored obligation instead." : "";
                Conditions.Text = o.ApplicabilityConditions;
                Risks.Text = o.RelatedRisks;
                RelatedControlsBox.Text = o.RelatedControls;
                Evidence.Text = o.ExpectedEvidence;
            }
        }

        protected void Approve_Click(object sender, EventArgs e) { Review(true); }

        protected void Reject_Click(object sender, EventArgs e) { Review(false); }

        private void Review(bool approve)
        {
            if (Execute(() => App.Library.ReviewObligation(ObligationId, RowVersionFromString(RowVersionField.Value), approve, ReviewComment.Text)))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }

        protected void Save_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.UpdateObligation(ObligationId, RowVersionFromString(RowVersionField.Value), Statement.Text,
                    Conditions.Text, Risks.Text, RelatedControlsBox.Text, Evidence.Text)))
            {
                RedirectWithStatus(SelfUrl, "saved");
            }
        }
    }
}
