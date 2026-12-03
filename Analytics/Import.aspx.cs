using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.UI.WebControls;
using Regtech.Application.Analytics;
using Regtech.Code;
using Regtech.Domain.Analytics;

namespace Regtech.Analytics
{
    public partial class ImportPage : ReguAuditPage
    {
        private Guid _id;
        private ImportDetail _detail;

        private byte[] RowVersion => RowVersionFromString(RowVersionField.Value);

        protected void Page_Load(object sender, EventArgs e)
        {
            _id = QueryId("id");
            var d = _detail = App.Analytics.GetImport(_id); // team only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Analytics/?engagement=" + d.EngagementId;
            HeadingText.Text = "IMP-" + d.Number + " · " + d.DatasetName;
            StatusBadgeText.Text = Display.Name(d.Status);
            WithdrawnMessage.Visible = d.Status == ImportStatus.Withdrawn;
            WithdrawnText.Text = d.Status == ImportStatus.Withdrawn ? "Withdrawn by " + d.WithdrawnBy + " on " + Display.DateTimeUtc(d.WithdrawnUtc) + ": " + d.WithdrawnReason : null;
            FileLink.Text = d.FileName;
            FileLink.NavigateUrl = "/Evidence/Download?id=" + d.EvidenceFileId;
            FileHashText.Text = d.FileSha256;
            DatasetText.Text = d.DatasetName + " (" + d.DatasetVersion + ", " + Display.Name(d.FileKind) + ")";
            ProvenanceText.Text = "Source system " + (d.SourceSystem ?? "not stated") + " · extracted " + (d.ExtractedOn.HasValue ? Display.Date(d.ExtractedOn) : "date not stated")
                + " · timezone " + (d.Timezone ?? "not stated") + " · currency " + d.Currency;
            HistoryText.Text = "Created by " + d.CreatedBy + " " + Display.DateTimeUtc(d.CreatedUtc)
                + (d.ValidatedBy == null ? "" : " · validated by " + d.ValidatedBy + " " + Display.DateTimeUtc(d.ValidatedUtc))
                + (d.AcceptedBy == null ? "" : " · accepted by " + d.AcceptedBy + " " + Display.DateTimeUtc(d.AcceptedUtc));

            var editable = d.CanEdit && (d.Status == ImportStatus.Draft || d.Status == ImportStatus.Validated);
            ConfigureButtons.Visible = editable;
            foreach (var c in new WebControl[] { SheetList, HeaderRowBox, DelimiterList, DateFormatList, CurrencyBox, ExtractedBox, SourceSystemBox, TimezoneBox }) c.Enabled = editable;
            SheetList.Enabled = editable && d.FileKind == ImportFileKind.Xlsx;
            DelimiterList.Enabled = editable && d.FileKind == ImportFileKind.Csv;

            var validated = d.Status != ImportStatus.Draft;
            ResultsPanel.Visible = validated;
            RejectedPanel.Visible = validated;
            PreviewPanel.Visible = validated;
            RowsText.Text = d.RowsRead + " read · " + d.RowsAccepted + " accepted · " + d.RowsRejected + " rejected";
            TotalsText.Text = d.Totals == null || d.Totals.Count == 0 ? "None" : string.Join(" · ", d.Totals.Select(t => t.Key + " " + Amount(t.Value)));
            RowsHashText.Text = d.RowsSha256;
            ControlText.Text = Display.Name(d.ControlStatus) + (string.IsNullOrEmpty(d.ControlDetail) ? "" : ": " + d.ControlDetail);
            NoteText.Text = d.CompletenessNote ?? "None";
            ControlPanel.Visible = d.CanEdit && d.Status == ImportStatus.Validated;
            AcceptButton.Enabled = d.CannotAcceptReason == null;
            CannotAcceptText.Text = d.CannotAcceptReason;
            WithdrawPanel.Visible = d.CanEdit && d.Status != ImportStatus.Withdrawn;
            RejectedGrid.DataSource = d.Rejected;
            RejectedGrid.DataBind();
            PreviewGrid.DataSource = d.Preview;
            PreviewGrid.DataBind();

            TriagePanel.Visible = d.TriageSupported && d.Status == ImportStatus.Accepted;
            TriageButton.Visible = d.CanTriage;
            TriageVersionText.Text = TriageEngine.Version + " · threshold " + TriageEngine.Threshold.ToString(CultureInfo.InvariantCulture);
            TriageValidationText.Text = TriageEngine.ValidationStatus;
            TriageGrid.DataSource = d.Triage;
            TriageGrid.DataBind();
            SamplePanel.Visible = d.CanSample && d.Status == ImportStatus.Accepted;

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(d.RowVersion);
                foreach (var s in d.Sheets ?? new string[0]) SheetList.Items.Add(new ListItem(s, s));
                if (d.Sheet != null && SheetList.Items.FindByValue(d.Sheet) != null) SheetList.SelectedValue = d.Sheet;
                HeaderRowBox.Text = d.HeaderRow.ToString(CultureInfo.InvariantCulture);
                BindEnum<CsvDelimiter>(DelimiterList);
                DelimiterList.SelectedValue = ((int)d.Delimiter).ToString();
                BindEnum<ImportDateFormat>(DateFormatList);
                DateFormatList.SelectedValue = ((int)d.DateFormat).ToString();
                CurrencyBox.Text = d.Currency;
                ExtractedBox.Text = FormFields.DateText(d.ExtractedOn);
                SourceSystemBox.Text = d.SourceSystem;
                TimezoneBox.Text = d.Timezone;
                MappingRepeater.DataSource = d.Mapping;
                MappingRepeater.DataBind();

                ExpectedRowsBox.Text = d.ExpectedRowCount?.ToString(CultureInfo.InvariantCulture);
                foreach (var f in d.AmountFields ?? new string[0]) TotalFieldList.Items.Add(new ListItem(f, f));
                if (d.ExpectedTotalField != null && TotalFieldList.Items.FindByValue(d.ExpectedTotalField) != null) TotalFieldList.SelectedValue = d.ExpectedTotalField;
                ExpectedTotalBox.Text = d.ExpectedTotal?.ToString(CultureInfo.InvariantCulture);
                CompletenessBox.Text = d.CompletenessNote;

                BindEnum<PopulationSamplingMethod>(MethodList);
                MethodList.SelectedValue = ((int)PopulationSamplingMethod.RiskBased).ToString();
                SeedBox.Text = new Random().Next(1, 1000000).ToString(CultureInfo.InvariantCulture);
                OpenExceptionsBox.Checked = true;
            }
        }

        private static string Amount(string canonical)
        {
            return decimal.TryParse(canonical, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v.ToString("N2", CultureInfo.GetCultureInfo("en-IN")) : canonical;
        }

        protected void Mapping_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (!(e.Item.DataItem is MappingRow row)) return;
            var list = (DropDownList)e.Item.FindControl("ColumnList");
            list.Items.Add(new ListItem("Not mapped", "-1"));
            var headers = _detail.Headers ?? new string[0];
            for (var i = 0; i < headers.Count; i++) list.Items.Add(new ListItem((i + 1) + ": " + headers[i], i.ToString(CultureInfo.InvariantCulture)));
            list.SelectedValue = row.Column.HasValue && row.Column.Value < headers.Count ? row.Column.Value.ToString(CultureInfo.InvariantCulture) : "-1";
            list.Enabled = _detail.CanEdit && (_detail.Status == ImportStatus.Draft || _detail.Status == ImportStatus.Validated);
        }

        private void Back(string code) => RedirectWithStatus("/Analytics/Import?id=" + _id, code);

        protected void Configure_Click(object sender, EventArgs e)
        {
            var header = FormFields.OptionalInt(HeaderRowBox.Text);
            if (header == null) { AddError("The header row must be a whole number."); return; }
            var extracted = FormFields.OptionalDate(ExtractedBox.Text);
            if (!string.IsNullOrWhiteSpace(ExtractedBox.Text) && extracted == null) { AddError("The extraction date is not valid."); return; }
            var mapping = new Dictionary<string, int>();
            foreach (RepeaterItem item in MappingRepeater.Items)
            {
                var column = FormFields.OptionalInt(((DropDownList)item.FindControl("ColumnList")).SelectedValue) ?? -1;
                if (column >= 0) mapping[((HiddenField)item.FindControl("KeyField")).Value] = column;
            }
            var input = new ImportConfigInput
            {
                Sheet = SheetList.Items.Count == 0 ? null : SheetList.SelectedValue, HeaderRow = header.Value,
                Delimiter = SelectedEnum<CsvDelimiter>(DelimiterList), DateFormat = SelectedEnum<ImportDateFormat>(DateFormatList),
                Currency = CurrencyBox.Text, ExtractedOn = extracted, SourceSystem = SourceSystemBox.Text, Timezone = TimezoneBox.Text, Mapping = mapping
            };
            if (Execute(() => App.Analytics.ConfigureImport(_id, input, RowVersion))) Back("saved");
        }

        protected void Validate_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Analytics.ValidateImport(_id, RowVersion))) Back("saved");
        }

        protected void ControlTotals_Click(object sender, EventArgs e)
        {
            int? rows = null;
            if (!string.IsNullOrWhiteSpace(ExpectedRowsBox.Text))
            {
                rows = FormFields.OptionalInt(ExpectedRowsBox.Text);
                if (rows == null) { AddError("The expected row count must be a whole number."); return; }
            }
            decimal? total = null;
            if (!string.IsNullOrWhiteSpace(ExpectedTotalBox.Text))
            {
                total = FormFields.OptionalDecimal(ExpectedTotalBox.Text);
                if (total == null) { AddError("The expected total is not an amount."); return; }
            }
            var input = new ControlTotalsInput
            {
                ExpectedRowCount = rows, ExpectedTotal = total, ExpectedTotalField = total == null ? null : TotalFieldList.SelectedValue, CompletenessNote = CompletenessBox.Text
            };
            if (Execute(() => App.Analytics.SetControlTotals(_id, input, RowVersion))) Back("saved");
        }

        protected void Accept_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Analytics.AcceptImport(_id, RowVersion))) Back("saved");
        }

        protected void Withdraw_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Analytics.WithdrawImport(_id, WithdrawReasonBox.Text, RowVersion))) Back("saved");
        }

        protected void Triage_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Analytics.ComputeTriage(_id))) Back("saved");
        }

        protected void Sample_Click(object sender, EventArgs e)
        {
            decimal? deMinimis = null, threshold = null;
            if (!string.IsNullOrWhiteSpace(DeMinimisBox.Text) && (deMinimis = FormFields.OptionalDecimal(DeMinimisBox.Text)) == null) { AddError("The de-minimis is not an amount."); return; }
            if (!string.IsNullOrWhiteSpace(KeyThresholdBox.Text) && (threshold = FormFields.OptionalDecimal(KeyThresholdBox.Text)) == null) { AddError("The key-item threshold is not an amount."); return; }
            var size = FormFields.OptionalInt(RandomSizeBox.Text);
            var seed = FormFields.OptionalInt(SeedBox.Text);
            if (size == null || seed == null) { AddError("The random item count and the seed must be whole numbers."); return; }
            var input = new SampleInput
            {
                Method = SelectedEnum<PopulationSamplingMethod>(MethodList), DeMinimis = deMinimis, KeyItemThreshold = threshold,
                IncludeOpenExceptions = OpenExceptionsBox.Checked, RandomSize = size.Value, Seed = seed.Value, Rationale = RationaleBox.Text
            };
            var id = Guid.Empty;
            if (Execute(() => id = App.Analytics.DrawSample(_id, input))) RedirectWithStatus("/Analytics/Sample?id=" + id, "created");
        }
    }
}
