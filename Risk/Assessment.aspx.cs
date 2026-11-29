using System;
using System.Globalization;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Risk;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Risk
{
    public partial class AssessmentPage : ReguAuditPage
    {
        private Guid _id;
        protected bool CanEdit;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var d = App.Risk.GetAssessment(_id); // members only; 404 otherwise
            CanEdit = d.CanEdit;
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Risk/Item?id=" + d.UniverseItemId;
            ItemText.Text = d.ItemCode + " " + d.ItemName + " · methodology v" + d.MethodologyVersion;
            StatusLabel.Text = Display.Name(d.Status);
            ReturnPanel.Visible = d.ReturnNote != null && d.Status == AssessmentStatus.Draft;
            ReturnText.Text = d.ReturnNote;
            WorkflowText.Text = "Prepared by " + d.PreparedBy + (d.SubmittedBy != null ? " · submitted by " + d.SubmittedBy : "")
                + (d.ApprovedBy != null ? " · approved by " + d.ApprovedBy + " " + Display.DateTimeUtc(d.ApprovedUtc) : "")
                + ". This is the independent internal audit assessment; the Risk Management function's ratings are shown on the item page and do not feed it.";

            ResultPanel.Visible = d.IsComplete;
            IncompleteText.Text = d.IsComplete ? null : "Score every factor and the control design to calculate a rating.";
            if (d.IsComplete)
            {
                RatingLabel.Text = Server.HtmlEncode("Cell " + d.CellLabel + " · " + Display.Name(d.CalculatedRating)
                    + (d.EffectiveRating != d.CalculatedRating ? " → effective " + Display.Name(d.EffectiveRating) + " (approved override)" : ""));
                RatingLabel.CssClass = "px-2 " + Display.RatingCss(d.EffectiveRating);
                ScoresText.Text = "Inherent " + Num(d.InherentScore) + " (" + d.InherentLevel + ") · control risk " + Num(d.ControlScore) + " (" + d.ControlLevel + ")"
                    + (d.FullTesting ? " · 100 per cent transaction testing" : "") + (d.Escalated ? " · increasing trend: immediate attention" : "");
                ExplanationRepeater.DataSource = d.Explanation;
                ExplanationRepeater.DataBind();
                HashText.Text = d.EngineVersion + " · formula sha256 " + d.MethodologySha256 + " · inputs sha256 " + d.InputsSha256;
            }

            OverrideText.Text = d.OverrideStatus == OverrideStatus.None ? "None."
                : Display.Name(d.OverrideStatus) + ": " + Display.Name(d.OverrideRating) + " proposed by " + d.OverrideProposedBy + " — " + d.OverrideReason
                  + (d.OverrideDecidedBy != null ? " · decided by " + d.OverrideDecidedBy : "") + (d.OverrideDecisionNote != null ? " · " + d.OverrideDecisionNote : "");
            ProposePanel.Visible = d.CanProposeOverride;
            DecideOverridePanel.Visible = d.CanDecideOverride;
            DecidePanel.Visible = d.CanDecide;
            SaveButton.Visible = d.CanEdit;
            SubmitButton.Visible = d.CanSubmit;

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(d.RowVersion);
                AsOfBox.Text = FormFields.DateText(d.AsOfDate);
                BindEnum<RiskTrend>(TrendList);
                TrendList.SelectedValue = ((int)d.Trend).ToString();
                DesignBox.Text = d.DesignScore?.ToString();
                OperatingBox.Text = d.OperatingScore?.ToString();
                RationaleBox.Text = d.Rationale;
                foreach (var c in new WebControl[] { AsOfBox, TrendList, DesignBox, OperatingBox, RationaleBox }) c.Enabled = d.CanEdit;
                ScoresRepeater.DataSource = d.Scores;
                ScoresRepeater.DataBind();
                BindEnum(OverrideList, Enum.GetValues(typeof(OverallRating)).Cast<OverallRating>().Where(r => r != d.EffectiveRating));
            }
        }

        private static string Num(decimal? v) => v?.ToString("0.00", CultureInfo.InvariantCulture);
        private byte[] Rv => RowVersionFromString(RowVersionField.Value);
        private void Back() => RedirectWithStatus("/Risk/Assessment?id=" + _id, "saved");

        protected void Save_Click(object sender, EventArgs e)
        {
            var input = new AssessmentInput
            {
                AsOfDate = FormFields.OptionalDate(AsOfBox.Text), Trend = SelectedEnum<RiskTrend>(TrendList),
                DesignScore = FormFields.OptionalInt(DesignBox.Text), OperatingScore = FormFields.OptionalInt(OperatingBox.Text), Rationale = RationaleBox.Text
            };
            foreach (RepeaterItem item in ScoresRepeater.Items)
            {
                var factor = Guid.Parse(((HiddenField)item.FindControl("FactorId")).Value);
                var text = ((TextBox)item.FindControl("ScoreBox")).Text;
                var score = FormFields.OptionalInt(text);
                if (score == null && !string.IsNullOrWhiteSpace(text)) { AddError("Scores must be whole numbers from 1 to 5."); return; }
                input.Scores[factor] = new FactorScoreInput { Score = score, Note = ((TextBox)item.FindControl("NoteBox")).Text };
            }
            if (Execute(() => App.Risk.SaveAssessment(_id, input, Rv))) Back();
        }

        protected void Submit_Click(object sender, EventArgs e) { if (Execute(() => App.Risk.SubmitAssessment(_id, Rv))) Back(); }
        protected void Approve_Click(object sender, EventArgs e) { if (Execute(() => App.Risk.DecideAssessment(_id, true, DecisionNoteBox.Text, Rv))) Back(); }
        protected void Return_Click(object sender, EventArgs e) { if (Execute(() => App.Risk.DecideAssessment(_id, false, DecisionNoteBox.Text, Rv))) Back(); }

        protected void Propose_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Risk.ProposeOverride(_id, SelectedEnum<OverallRating>(OverrideList), OverrideReasonBox.Text, Rv))) Back();
        }

        protected void ApproveOverride_Click(object sender, EventArgs e) { if (Execute(() => App.Risk.DecideOverride(_id, true, OverrideNoteBox.Text, Rv))) Back(); }
        protected void RejectOverride_Click(object sender, EventArgs e) { if (Execute(() => App.Risk.DecideOverride(_id, false, OverrideNoteBox.Text, Rv))) Back(); }
    }
}
