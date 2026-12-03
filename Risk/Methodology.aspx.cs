using System;
using System.Globalization;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Risk;
using Regtech.Code;
using Regtech.Domain.Risk;

namespace Regtech.Risk
{
    public partial class MethodologyPage : ReguAuditPage
    {
        private Guid _id;
        private MethodologyDetail _d;
        protected bool CanEdit;

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            _d = App.Risk.GetMethodology(_id); // members only; 404 otherwise
            var d = _d;
            CanEdit = d.CanEdit;
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Risk/?entity=" + d.Header.EntityId;
            HeadingText.Text = d.Name + " · v" + d.VersionNumber;
            StatusLabel.Text = Display.Name(d.Status);
            BasisText.Text = Display.Name(d.Basis) + (d.SourceReference != null ? " · " + d.SourceReference : "") + (d.SourceEffectiveFrom != null ? " · effective " + Display.Date(d.SourceEffectiveFrom) : "");
            ApplicabilityText.Text = d.Header.EntityName + ": " + d.Header.ApplicabilityNote;
            ShaText.Text = d.MethodologySha256 != null ? RbiaEngine.Version + " · sha256 " + d.MethodologySha256 : "Fixed when the version is approved.";
            WorkflowText.Text = "Created by " + d.CreatedBy + (d.SubmittedBy != null ? " · submitted by " + d.SubmittedBy : "")
                + (d.ApprovedBy != null ? " · approved by " + d.ApprovedBy + " " + Display.DateTimeUtc(d.ApprovedUtc) + " · Board / ACB " + d.BoardApprovalReference + " on " + Display.Date(d.BoardApprovalDate) : "")
                + (d.DecisionNote != null ? " · note: " + d.DecisionNote : "");
            ProblemsPanel.Visible = d.Problems.Count > 0;
            ProblemsList.DataSource = d.Problems;
            ProblemsList.DataBind();

            SaveButton.Visible = d.CanEdit;
            AddFactorPanel.Visible = d.CanEdit;
            SubmitPanel.Visible = d.CanSubmit;
            DecidePanel.Visible = d.CanDecide;
            CopyButton.Visible = d.CanCopy;

            if (!IsPostBack)
            {
                var s = d.Settings;
                NameBox.Text = s.Name; SourceBox.Text = s.SourceReference; SourceDateBox.Text = FormFields.DateText(s.SourceEffectiveFrom);
                InherentLowBox.Text = Num(s.InherentLowMax); InherentMediumBox.Text = Num(s.InherentMediumMax);
                ControlLowBox.Text = Num(s.ControlLowMax); ControlMediumBox.Text = Num(s.ControlMediumMax);
                DesignWeightBox.Text = s.DesignWeight.ToString(); OperatingWeightBox.Text = s.OperatingWeight.ToString(); UntestedBox.Text = s.UntestedOperatingScore.ToString();
                MaxIntervalBox.Text = s.MaxIntervalMonths?.ToString(); FreqLowBox.Text = s.FrequencyLowMonths?.ToString(); FreqMediumBox.Text = s.FrequencyMediumMonths?.ToString();
                FreqHighBox.Text = s.FrequencyHighMonths?.ToString(); FreqVeryHighBox.Text = s.FrequencyVeryHighMonths?.ToString(); FreqExtremeBox.Text = s.FrequencyExtremelyHighMonths?.ToString();
                RowVersionField.Value = RowVersionToString(d.RowVersion);
                foreach (var box in new[] { NameBox, SourceBox, SourceDateBox, InherentLowBox, InherentMediumBox, ControlLowBox, ControlMediumBox, DesignWeightBox, OperatingWeightBox,
                                            UntestedBox, MaxIntervalBox, FreqLowBox, FreqMediumBox, FreqHighBox, FreqVeryHighBox, FreqExtremeBox })
                    box.Enabled = d.CanEdit;

                FactorsRepeater.DataSource = d.Factors;
                FactorsRepeater.DataBind();
                CellsRepeater.DataSource = d.Cells;
                CellsRepeater.DataBind();
                for (var i = 0; i < CellsRepeater.Items.Count; i++)
                {
                    var list = (DropDownList)CellsRepeater.Items[i].FindControl("CellRating");
                    BindEnum<OverallRating>(list);
                    list.SelectedValue = ((int)d.Cells[i].Rating).ToString();
                }
            }
        }

        private static string Num(decimal? v) => v?.ToString("0.00", CultureInfo.InvariantCulture);

        private static decimal? Dec(string text) =>
            decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : (decimal?)null;

        private void Back(string msg = "saved") => RedirectWithStatus("/Risk/Methodology?id=" + _id, msg);

        protected void Save_Click(object sender, EventArgs e)
        {
            var input = new MethodologySettingsInput
            {
                Name = NameBox.Text, SourceReference = SourceBox.Text, SourceEffectiveFrom = FormFields.OptionalDate(SourceDateBox.Text),
                InherentLowMax = Dec(InherentLowBox.Text), InherentMediumMax = Dec(InherentMediumBox.Text), ControlLowMax = Dec(ControlLowBox.Text), ControlMediumMax = Dec(ControlMediumBox.Text),
                DesignWeight = FormFields.OptionalInt(DesignWeightBox.Text) ?? -1, OperatingWeight = FormFields.OptionalInt(OperatingWeightBox.Text) ?? -1,
                UntestedOperatingScore = FormFields.OptionalInt(UntestedBox.Text) ?? 0, MaxIntervalMonths = FormFields.OptionalInt(MaxIntervalBox.Text),
                FrequencyLowMonths = FormFields.OptionalInt(FreqLowBox.Text), FrequencyMediumMonths = FormFields.OptionalInt(FreqMediumBox.Text),
                FrequencyHighMonths = FormFields.OptionalInt(FreqHighBox.Text), FrequencyVeryHighMonths = FormFields.OptionalInt(FreqVeryHighBox.Text),
                FrequencyExtremelyHighMonths = FormFields.OptionalInt(FreqExtremeBox.Text)
            };
            if (Execute(() => App.Risk.UpdateMethodology(_id, input, RowVersionFromString(RowVersionField.Value)))) Back();
        }

        protected void Factors_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var factorId)) return;
            if (e.CommandName == "Remove")
            {
                if (Execute(() => App.Risk.RemoveFactor(_id, factorId))) Back();
                return;
            }
            var input = new FactorInput
            {
                Name = ((TextBox)e.Item.FindControl("FactorName")).Text,
                Weight = FormFields.OptionalInt(((TextBox)e.Item.FindControl("FactorWeight")).Text) ?? 0,
                SourceReference = ((HiddenField)e.Item.FindControl("FactorSource")).Value,
                Guidance = ((HiddenField)e.Item.FindControl("FactorGuidance")).Value
            };
            if (Execute(() => App.Risk.UpdateFactor(_id, factorId, input))) Back();
        }

        protected void AddFactor_Click(object sender, EventArgs e)
        {
            var input = new FactorInput { Name = NewFactorName.Text, SourceReference = NewFactorSource.Text, Weight = FormFields.OptionalInt(NewFactorWeight.Text) ?? 0 };
            if (Execute(() => App.Risk.AddFactor(_id, input))) Back();
        }

        protected void Cells_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            var parts = Convert.ToString(e.CommandArgument).Split('|');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var i) || !int.TryParse(parts[1], out var c)) return;
            var input = new CellInput
            {
                Inherent = (RiskLevel)i, Control = (RiskLevel)c,
                Label = ((TextBox)e.Item.FindControl("CellLabel")).Text,
                Rating = SelectedEnum<OverallRating>((DropDownList)e.Item.FindControl("CellRating")),
                FullTesting = ((CheckBox)e.Item.FindControl("CellFull")).Checked,
                EscalateOnIncreasingTrend = ((CheckBox)e.Item.FindControl("CellEscalate")).Checked,
                SurpriseTesting = ((CheckBox)e.Item.FindControl("CellSurprise")).Checked
            };
            if (Execute(() => App.Risk.UpdateCell(_id, input))) Back();
        }

        protected void Submit_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Risk.SubmitMethodology(_id, RowVersionFromString(RowVersionField.Value)))) Back();
        }

        protected void Approve_Click(object sender, EventArgs e) => Decide(true);
        protected void Return_Click(object sender, EventArgs e) => Decide(false);

        private void Decide(bool approve)
        {
            if (Execute(() => App.Risk.DecideMethodology(_id, approve, BoardRefBox.Text, FormFields.OptionalDate(BoardDateBox.Text), DecisionNoteBox.Text, RowVersionFromString(RowVersionField.Value)))) Back();
        }

        protected void Copy_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Risk.CreateMethodology(_d.Header.EntityId, _d.Basis, _d.Name, copyFrom: _id)))
                RedirectWithStatus("/Risk/Methodology?id=" + id, "created");
        }
    }
}
