using System;
using System.Collections.Generic;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application.Evidence;
using Regtech.Code;
using Regtech.Domain.Evidence;

namespace Regtech.Evidence
{
    public partial class RequestForm : UserControl
    {
        /// <summary>Fills the lists. Call only when the page is not posting back, so selections survive.</summary>
        public void Initialise(IEnumerable<NamedOption> branches, IEnumerable<NamedOption> clients)
        {
            BranchList.Items.Clear();
            BranchList.Items.Add(new ListItem("(whole engagement)", ""));
            foreach (var b in branches) BranchList.Items.Add(new ListItem(b.Text, b.Value));

            ClientList.Items.Clear();
            ClientList.Items.Add(new ListItem("(none: auditors upload)", ""));
            foreach (var c in clients) ClientList.Items.Add(new ListItem(c.Text, c.Value));

            ConfidentialityList.Items.Clear();
            foreach (ConfidentialityClass value in Enum.GetValues(typeof(ConfidentialityClass)))
            {
                ConfidentialityList.Items.Add(new ListItem(Display.Name(value), ((int)value).ToString()));
            }
            ConfidentialityList.SelectedValue = ((int)ConfidentialityClass.Confidential).ToString();
        }

        public void SetPeriod(DateTime from, DateTime to)
        {
            PeriodFrom.Text = FormFields.DateText(from);
            PeriodTo.Text = FormFields.DateText(to);
        }

        public void Fill(EvidenceRequestDetail detail)
        {
            Category.Text = detail.Category;
            RequestTitle.Text = detail.Title;
            Description.Text = detail.Description;
            Select(BranchList, detail.BusinessUnitId.HasValue ? detail.BusinessUnitId.Value.ToString() : "");
            PeriodFrom.Text = FormFields.DateText(detail.PeriodFrom);
            PeriodTo.Text = FormFields.DateText(detail.PeriodTo);
            DueDate.Text = FormFields.DateText(detail.DueDate);
            Select(ConfidentialityList, ((int)detail.Confidentiality).ToString());
            Select(ClientList, detail.AssignedClientUserId ?? "");
        }

        private static void Select(ListControl list, string value)
        {
            if (list.Items.FindByValue(value) != null) list.SelectedValue = value;
        }

        public EvidenceRequestInput Read()
        {
            Guid branch;
            int confidentiality;
            return new EvidenceRequestInput
            {
                Category = Category.Text,
                Title = RequestTitle.Text,
                Description = Description.Text,
                BusinessUnitId = Guid.TryParse(BranchList.SelectedValue, out branch) ? branch : (Guid?)null,
                PeriodFrom = FormFields.OptionalDate(PeriodFrom.Text),
                PeriodTo = FormFields.OptionalDate(PeriodTo.Text),
                DueDate = FormFields.OptionalDate(DueDate.Text),
                AssignedClientUserId = string.IsNullOrEmpty(ClientList.SelectedValue) ? null : ClientList.SelectedValue,
                Confidentiality = int.TryParse(ConfidentialityList.SelectedValue, out confidentiality)
                    ? (ConfidentialityClass)confidentiality : 0
            };
        }
    }
}
