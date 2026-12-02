using System;
using System.Globalization;
using Regtech.Code;
using Regtech.Domain.Analytics;

namespace Regtech.Analytics
{
    public partial class SamplePage : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var s = App.Analytics.GetSample(QueryId("id")); // team only; 404 otherwise
            var status = StatusText;
            StatusMessage.Visible = status != null;
            StatusMessageText.Text = status;
            BackLink.NavigateUrl = "/Analytics/?engagement=" + s.EngagementId;
            HeadingText.Text = "S-" + s.Number + " · sample of IMP-" + s.ImportNumber;
            ReproPanel.CssClass = s.Reproduced ? "alert alert-success small" : "alert alert-danger small";
            ReproText.Text = s.Reproduced
                ? "Reproduced: drawing again with the recorded seed and settings selects the same rows from the same population."
                : "Not reproduced: the population or the selection no longer matches what was recorded.";
            ImportLink.Text = "IMP-" + s.ImportNumber;
            ImportLink.NavigateUrl = "/Analytics/Import?id=" + s.ImportId;
            PopulationText.Text = s.DatasetName + " · " + s.FileName + " · " + s.PopulationSize + " rows in scope, " + s.ExcludedCount + " excluded below de-minimis";
            MethodText.Text = Display.Name(s.Method) + " on " + (s.AmountField ?? "amount")
                + (s.DeMinimis.HasValue ? " · de-minimis " + Money(s.DeMinimis.Value) : "")
                + (s.KeyItemThreshold.HasValue ? " · key items at or above " + Money(s.KeyItemThreshold.Value) : "")
                + (s.IncludeOpenExceptions ? " · rows with open exceptions are key items" : "")
                + " · seed " + s.Seed.ToString(CultureInfo.InvariantCulture);
            SelectionText.Text = s.SelectedCount + " selected: " + s.KeyItemCount + " key items and " + (s.SelectedCount - s.KeyItemCount) + " random (requested " + s.RandomSize + ")";
            RationaleText.Text = s.Rationale;
            HashText.Text = "population " + s.PopulationSha256 + " · " + s.SamplerVersion + " · " + s.EngineVersion + " · file " + s.FileSha256;
            DrawnText.Text = s.DrawnBy + " · " + Display.DateTimeUtc(s.DrawnUtc);
            RowsGrid.DataSource = s.Rows;
            RowsGrid.DataBind();
        }

        private static string Money(decimal value) => value.ToString("N2", CultureInfo.GetCultureInfo("en-IN"));
    }
}
