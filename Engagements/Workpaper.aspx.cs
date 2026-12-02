using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Workpapers;
using Regtech.Code;
using Regtech.Domain.Workpapers;

namespace Regtech.Engagements
{
    public partial class WorkpaperPage : ReguAuditPage
    {
        private Guid _id;
        private WorkpaperDetail _detail;

        protected bool CanEdit => _detail != null && _detail.CanEdit;
        protected bool CanReview => _detail != null && _detail.CanReview;

        protected static string Amount(object value) =>
            value is decimal d ? d.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty;

        private static decimal? OptionalDecimal(string value, out bool valid)
        {
            valid = true;
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) return d;
            valid = false;
            return null;
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var d = _detail = App.Workpapers.GetWorkpaper(_id); // engagement team only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Engagements/Workpapers?engagement=" + d.EngagementId;
            Heading.Text = "WP-" + d.Number + " · " + d.Title;
            StatusLabel.Text = Display.Name(d.Status);
            ContextText.Text = d.EngagementReference
                + (d.Unit == null ? "" : " · " + d.Unit)
                + (d.ProgrammeStep == null ? "" : " · programme step " + d.ProgrammeStep)
                + " · prepared by " + d.PreparedBy
                + (d.SubmittedBy == null ? "" : " · submitted by " + d.SubmittedBy + " " + Display.DateTimeUtc(d.SubmittedUtc))
                + (d.ReviewedBy == null ? "" : " · reviewed by " + d.ReviewedBy + " " + Display.DateTimeUtc(d.ReviewedUtc));
            ReturnNotePanel.Visible = d.Status == WorkpaperStatus.Draft && d.ReturnNote != null;
            ReturnNoteText.Text = d.ReturnNote;
            FullTestingPanel.Visible = d.FullTestingRequired;
            FullTestingText.Text = d.FullTestingReason;

            var p = d.Procedure;
            ProcedureLink.Text = p.Values.Code + " v" + p.Version + " (" + Display.Name(p.Status) + ")";
            ProcedureLink.NavigateUrl = "/Audit/Procedure?id=" + p.Id;
            ObjectiveText.Text = p.Values.Objective;
            CriterionText.Text = p.Values.Criterion;
            RequiredEvidenceText.Text = p.Values.RequiredEvidence;
            StepsText.Text = p.Values.TestSteps;
            ExpectedText.Text = p.Values.ExpectedResult;
            ExceptionConditionsText.Text = p.Values.ExceptionConditions;
            LimitationsText.Text = p.Values.Limitations;
            ToleranceText.Text = p.Values.ValueTolerance.ToString("0.##", CultureInfo.InvariantCulture);

            var method = d.Population.SamplingMethod;
            PopulationPanel.Enabled = SavePopulationButton.Visible = d.CanEdit;
            DrawPanel.Visible = d.CanEdit && (method == SamplingMethod.Full || method == SamplingMethod.Random);
            SampleSizeBox.Visible = method == SamplingMethod.Random;
            SeedBox.Visible = method == SamplingMethod.Random;
            AddItemPanel.Visible = d.CanEdit && (method == SamplingMethod.Judgemental || method == SamplingMethod.InquiryObservation);
            SampleText.Text = d.SampleDrawnUtc == null
                ? d.Items.Count + " item(s)."
                : d.Items.Count + " item(s) drawn by " + d.SampleDrawnBy + " " + Display.DateTimeUtc(d.SampleDrawnUtc) + " with " + d.SamplingEngineVersion
                  + (d.SampleSeed == null ? "" : ", seed " + d.SampleSeed.Value.ToString(CultureInfo.InvariantCulture) + " (the same seed and sizes always select the same items)") + ".";

            NoExceptionsText.Text = d.Exceptions.Count == 0 ? "No exceptions recorded." : null;
            AddExceptionPanel.Visible = d.CanEdit;
            LinkPanel.Visible = d.CanEdit && d.AvailableEvidence.Count > 0;
            ClausesPanel.Visible = d.CanEdit;

            PhysicalCard.Visible = d.PhysicalVerificationRequired;
            PhysicalPanel.Visible = d.CanEdit;
            PhysicalText.Text = d.PhysicalVerifiedBy == null
                ? "Not recorded yet."
                : "Performed by " + d.PhysicalVerifiedBy + " on " + Display.Date(d.PhysicalVerifiedOn) + " at " + d.PhysicalVerificationPlace
                  + (string.IsNullOrEmpty(d.PhysicalVerificationNote) ? "." : ": " + d.PhysicalVerificationNote);

            AiDraftPanel.Visible = !string.IsNullOrWhiteSpace(d.AiDraftNarrative);
            AiDraftText.Text = d.AiDraftNarrative;
            AdoptButton.Visible = d.CanEdit;
            NarrativeBox.Enabled = SaveNarrativeButton.Visible = d.CanEdit;
            NarrativeSourceText.Text = d.NarrativeAdoptedFromAi ? "Adopted from an AI draft by a team member, who is responsible for it." : null;

            var c = d.Conclusion;
            HashText.Text = "Inputs SHA-256 " + c.InputsSha256
                + (d.StoredResultSha256 == null ? "" : d.StoredResultSha256 == c.InputsSha256 ? " · matches the result stored at submission" : " · DIFFERS from the result stored at submission (" + d.StoredResultSha256 + ")");
            SubmitButton.Visible = d.CanSubmit;

            ReviewPanel.Visible = d.CanReview;
            SignOffButton.Visible = d.CanSignOff;
            ReviewText.Text = d.Status == WorkpaperStatus.Reviewed
                ? "Signed off. Reviewed workpapers cannot change."
                : d.Status == WorkpaperStatus.Submitted && !d.CanReview
                    ? "Waiting for the engagement reviewer, lead or a partner who did not prepare, submit or test this workpaper."
                    : "The reviewer must not be the preparer, the submitter, a tester or the person who recorded physical verification. Every note must be cleared before sign-off.";

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(d.RowVersion);
                PopulationBox.Text = d.Population.PopulationDescription;
                SourceBox.Text = d.Population.PopulationSource;
                CompletenessBox.Text = d.Population.CompletenessNote;
                SizeBox.Text = d.Population.PopulationSize?.ToString(CultureInfo.InvariantCulture);
                RationaleBox.Text = d.Population.SamplingRationale;
                BindEnum<SamplingMethod>(MethodList);
                MethodList.SelectedValue = ((int)method).ToString(CultureInfo.InvariantCulture);
                SampleSizeBox.Text = d.SampleSize?.ToString(CultureInfo.InvariantCulture);
                PhysicalDateBox.Text = FormFields.DateText(DateTime.UtcNow.Date);
                NarrativeBox.Text = d.Narrative;

                ItemsRepeater.DataSource = d.Items;
                ItemsRepeater.DataBind();
                ExceptionsRepeater.DataSource = d.Exceptions;
                ExceptionsRepeater.DataBind();
                EvidenceRepeater.DataSource = d.Evidence;
                EvidenceRepeater.DataBind();
                NotesRepeater.DataSource = d.ReviewNotes;
                NotesRepeater.DataBind();
                ConclusionRepeater.DataSource = c.Lines;
                ConclusionRepeater.DataBind();
                CitationsList.DataSource = d.Citations.Count == 0 ? new List<string> { "None" } : d.Citations;
                CitationsList.DataBind();
                ProblemsList.DataSource = d.Status == WorkpaperStatus.Draft ? d.SubmissionProblems : new List<string>();
                ProblemsList.DataBind();

                foreach (var f in d.AvailableEvidence) EvidenceList.Items.Add(new ListItem(f.Text, f.Id.ToString()));
                ExceptionItemList.Items.Add(new ListItem("Not linked to an item", ""));
                foreach (var i in d.Items.Where(i => i.Result == SampleResult.Exception))
                    ExceptionItemList.Items.Add(new ListItem("Item " + i.Sequence + " · " + i.ItemReference, i.Id.ToString()));
                BindEnum<ExceptionSeverity>(SeverityList);
            }
        }

        private byte[] RowVersion => RowVersionFromString(RowVersionField.Value);

        private void Back(string msg = "saved") => RedirectWithStatus("/Engagements/Workpaper?id=" + _id, msg);

        // ---------------------------------------------------------------- row binding

        protected void Items_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (!(e.Item.DataItem is SampleItemView item)) return;
            var result = (DropDownList)e.Item.FindControl("ResultList");
            BindEnum<SampleResult>(result);
            result.SelectedValue = ((int)item.Result).ToString(CultureInfo.InvariantCulture);
            var files = (DropDownList)e.Item.FindControl("FileList");
            files.Items.Add(new ListItem("No evidence file", ""));
            foreach (var f in _detail.Evidence.Concat(_detail.AvailableEvidence)) files.Items.Add(new ListItem(f.Text, f.Id.ToString()));
            foreach (var box in new[] { "RefBox", "ExpectedBox", "ObservedBox", "NoteBox" }) ((TextBox)e.Item.FindControl(box)).Enabled = CanEdit;
            result.Enabled = files.Enabled = CanEdit;
        }

        protected void Exceptions_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (!(e.Item.DataItem is ExceptionView)) return;
            var list = (DropDownList)e.Item.FindControl("DispositionList");
            BindEnum(list, new[] { ExceptionDisposition.RectifiedOnSpot, ExceptionDisposition.ReportedToControllingOffice, ExceptionDisposition.ReferredForInvestigation, ExceptionDisposition.NotAnException });
        }

        // ---------------------------------------------------------------- population and sample

        protected void SavePopulation_Click(object sender, EventArgs e)
        {
            int? size = null;
            if (!string.IsNullOrWhiteSpace(SizeBox.Text))
            {
                size = FormFields.OptionalInt(SizeBox.Text);
                if (size == null) { AddError("The population size must be a whole number."); return; }
            }
            var input = new WorkpaperPopulationInput
            {
                PopulationDescription = PopulationBox.Text, PopulationSource = SourceBox.Text, PopulationSize = size, CompletenessNote = CompletenessBox.Text,
                SamplingMethod = SelectedEnum<SamplingMethod>(MethodList), SamplingRationale = RationaleBox.Text
            };
            if (Execute(() => App.Workpapers.UpdatePopulation(_id, input, RowVersion))) Back();
        }

        protected void Draw_Click(object sender, EventArgs e)
        {
            var size = FormFields.OptionalInt(SampleSizeBox.Text);
            var seed = FormFields.OptionalInt(SeedBox.Text);
            if (!string.IsNullOrWhiteSpace(SeedBox.Text) && seed == null) { AddError("The seed must be a whole number."); return; }
            if (Execute(() => App.Workpapers.DrawSample(_id, size, seed, RowVersion))) Back();
        }

        protected void AddItem_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.AddSampleItem(_id, ItemReferenceBox.Text))) Back();
        }

        protected void Items_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var itemId)) return;
            if (e.CommandName == "Remove")
            {
                if (Execute(() => App.Workpapers.RemoveSampleItem(_id, itemId))) Back();
                return;
            }
            if (e.CommandName != "Record") return;
            var expected = OptionalDecimal(((TextBox)e.Item.FindControl("ExpectedBox")).Text, out var expectedValid);
            var observed = OptionalDecimal(((TextBox)e.Item.FindControl("ObservedBox")).Text, out var observedValid);
            if (!expectedValid || !observedValid) { AddError("Amounts must be numbers, for example 12500.50."); return; }
            var input = new SampleResultInput
            {
                ItemReference = ((TextBox)e.Item.FindControl("RefBox")).Text,
                ExpectedAmount = expected, ObservedAmount = observed,
                Result = SelectedEnum<SampleResult>((DropDownList)e.Item.FindControl("ResultList")),
                Note = ((TextBox)e.Item.FindControl("NoteBox")).Text,
                EvidenceFileId = ParseOptionalGuid(((DropDownList)e.Item.FindControl("FileList")).SelectedValue)
            };
            if (Execute(() => App.Workpapers.RecordResult(_id, itemId, input))) Back();
        }

        // ---------------------------------------------------------------- exceptions

        protected void AddException_Click(object sender, EventArgs e)
        {
            var input = new ExceptionInput
            {
                SampleItemId = ParseOptionalGuid(ExceptionItemList.SelectedValue), Description = ExceptionTextBox.Text,
                Severity = SelectedEnum<ExceptionSeverity>(SeverityList), SuspectedIrregularity = SuspectedBox.Checked
            };
            if (Execute(() => App.Workpapers.AddException(_id, input))) Back();
        }

        protected void Exceptions_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var exceptionId)) return;
            if (e.CommandName == "Remove")
            {
                if (Execute(() => App.Workpapers.RemoveException(_id, exceptionId))) Back();
                return;
            }
            if (e.CommandName != "Dispose") return;
            var dateText = ((TextBox)e.Item.FindControl("DispDateBox")).Text;
            var date = FormFields.OptionalDate(dateText);
            if (!string.IsNullOrWhiteSpace(dateText) && date == null) { AddError("The date is not valid."); return; }
            var input = new DispositionInput
            {
                Disposition = SelectedEnum<ExceptionDisposition>((DropDownList)e.Item.FindControl("DispositionList")),
                Note = ((TextBox)e.Item.FindControl("DispNoteBox")).Text,
                Reference = ((TextBox)e.Item.FindControl("DispRefBox")).Text,
                Date = date
            };
            if (Execute(() => App.Workpapers.DisposeException(_id, exceptionId, input))) Back();
        }

        // ---------------------------------------------------------------- evidence, citations, physical verification, narrative

        protected void Link_Click(object sender, EventArgs e)
        {
            var file = ParseOptionalGuid(EvidenceList.SelectedValue);
            if (file == null) { AddError("Choose a file."); return; }
            if (Execute(() => App.Workpapers.LinkEvidence(_id, file.Value))) Back();
        }

        protected void Evidence_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "Unlink" || !Guid.TryParse(Convert.ToString(e.CommandArgument), out var file)) return;
            if (Execute(() => App.Workpapers.UnlinkEvidence(_id, file))) Back();
        }

        protected void Clauses_Click(object sender, EventArgs e)
        {
            var clauses = new List<Guid>();
            foreach (var part in (ClausesBox.Text ?? "").Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Guid.TryParse(part.Trim(), out var g)) { AddError("Clause ids must be library clause ids (GUIDs)."); return; }
                clauses.Add(g);
            }
            if (Execute(() => App.Workpapers.SetWorkpaperClauses(_id, clauses))) Back();
        }

        protected void Physical_Click(object sender, EventArgs e)
        {
            var date = FormFields.OptionalDate(PhysicalDateBox.Text);
            if (date == null) { AddError("Enter the date the verification was performed."); return; }
            var input = new PhysicalVerificationInput { PerformedOn = date.Value, Place = PhysicalPlaceBox.Text, Note = PhysicalNoteBox.Text };
            if (Execute(() => App.Workpapers.RecordPhysicalVerification(_id, input))) Back();
        }

        protected void Narrative_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.SaveNarrative(_id, NarrativeBox.Text, RowVersion))) Back();
        }

        protected void Adopt_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.AdoptAiDraft(_id, RowVersion))) Back();
        }

        // ---------------------------------------------------------------- submit, review, sign-off

        protected void Submit_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.SubmitWorkpaper(_id, RowVersion))) Back();
        }

        protected void RaiseNote_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.RaiseReviewNote(_id, ReviewNoteBox.Text))) Back();
        }

        protected void Return_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.ReturnWorkpaper(_id, ReviewNoteBox.Text, RowVersion))) Back();
        }

        protected void Notes_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (!Guid.TryParse(Convert.ToString(e.CommandArgument), out var note)) return;
            if (e.CommandName == "Respond")
            {
                var response = ((TextBox)e.Item.FindControl("ResponseBox")).Text;
                if (Execute(() => App.Workpapers.RespondReviewNote(_id, note, response))) Back();
            }
            else if (e.CommandName == "Clear")
            {
                if (Execute(() => App.Workpapers.ClearReviewNote(_id, note))) Back();
            }
        }

        protected void SignOff_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Workpapers.SignOffWorkpaper(_id, RowVersion))) Back();
        }
    }
}
