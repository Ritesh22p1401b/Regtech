using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application;
using Regtech.Code;
using Regtech.Domain.Engagements;

namespace Regtech.Engagements
{
    /// <summary>Engagement detail fields shared by the New and Detail pages. Holds no business rules.</summary>
    public partial class EngagementForm : UserControl
    {
        public string TitleValue { get { return TitleBox.Text; } }
        public AuditType AuditTypeValue
        {
            get { int v; return int.TryParse(AuditTypeList.SelectedValue, out v) ? (AuditType)v : default(AuditType); }
        }
        public DateTime PeriodStartValue { get { return ParseDate(PeriodStart.Text); } }
        public DateTime PeriodEndValue { get { return ParseDate(PeriodEnd.Text); } }
        public string ObjectivesValue { get { return Objectives.Text; } }
        public string ScopeValue { get { return ScopeBox.Text; } }
        public Guid? PriorEngagementValue
        {
            get { Guid id; return Guid.TryParse(PriorEngagement.SelectedValue, out id) ? id : (Guid?)null; }
        }
        public string PriorAuditReferenceValue { get { return PriorAuditReference.Text; } }

        public bool ReadOnly
        {
            set
            {
                TitleBox.ReadOnly = Objectives.ReadOnly = ScopeBox.ReadOnly = PriorAuditReference.ReadOnly = PeriodStart.ReadOnly = PeriodEnd.ReadOnly = value;
                AuditTypeList.Enabled = PriorEngagement.Enabled = !value;
            }
        }

        /// <summary>Populates the lists. <paramref name="priorCandidates"/> are engagements the user can see.</summary>
        public void Initialise(IEnumerable<EngagementSummary> priorCandidates, Guid? excludeEngagementId)
        {
            AuditTypeList.Items.Clear();
            foreach (AuditType type in Enum.GetValues(typeof(AuditType)))
            {
                AuditTypeList.Items.Add(new ListItem(Display.Name(type), ((int)type).ToString()));
            }

            PriorEngagement.Items.Clear();
            PriorEngagement.Items.Add(new ListItem("(none)", string.Empty));
            foreach (var e in priorCandidates)
            {
                if (e.Id == excludeEngagementId) continue;
                PriorEngagement.Items.Add(new ListItem(e.Reference + " - " + e.Title + " (" + e.EntityName + ")", e.Id.ToString()));
            }
        }

        public void Fill(EngagementDetail detail)
        {
            TitleBox.Text = detail.Title;
            AuditTypeList.SelectedValue = ((int)detail.AuditType).ToString();
            PeriodStart.Text = detail.PeriodStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            PeriodEnd.Text = detail.PeriodEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Objectives.Text = detail.Objectives;
            ScopeBox.Text = detail.Scope;
            PriorAuditReference.Text = detail.PriorAuditReference;
            var prior = detail.PriorEngagementId.HasValue ? detail.PriorEngagementId.Value.ToString() : string.Empty;
            if (PriorEngagement.Items.FindByValue(prior) == null && detail.PriorEngagementId.HasValue)
            {
                // The prior engagement may not be visible to this user; keep the link without revealing details.
                PriorEngagement.Items.Add(new ListItem(detail.PriorEngagementReference ?? "(linked engagement)", prior));
            }
            PriorEngagement.SelectedValue = prior;
        }

        private static DateTime ParseDate(string value)
        {
            DateTime date;
            return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date : default(DateTime);
        }
    }
}
