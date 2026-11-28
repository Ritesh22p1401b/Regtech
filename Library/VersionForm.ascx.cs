using System;
using System.Collections.Generic;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application.Library;
using Regtech.Code;

namespace Regtech.Library
{
    public partial class VersionForm : UserControl
    {
        /// <summary>Offers the document's other versions as the superseded version.</summary>
        public void Initialise(IEnumerable<VersionSummary> versions, Guid? excludeVersionId)
        {
            SupersedesList.Items.Clear();
            SupersedesList.Items.Add(new ListItem("(none)", ""));
            foreach (var v in versions)
            {
                if (v.Id == excludeVersionId) continue;
                SupersedesList.Items.Add(new ListItem(v.VersionLabel, v.Id.ToString()));
            }
        }

        public void Fill(VersionDetail detail)
        {
            VersionLabel.Text = detail.VersionLabel;
            PublicationDate.Text = FormFields.DateText(detail.PublicationDate);
            EffectiveFrom.Text = FormFields.DateText(detail.EffectiveFrom);
            EffectiveTo.Text = FormFields.DateText(detail.EffectiveTo);
            SourceUrl.Text = detail.SourceUrl;
            AmendmentReference.Text = detail.AmendmentReference;
            VerificationNote.Text = detail.VerificationNote;
            var supersedes = detail.SupersedesVersionId.HasValue ? detail.SupersedesVersionId.Value.ToString() : "";
            if (SupersedesList.Items.FindByValue(supersedes) != null) SupersedesList.SelectedValue = supersedes;
        }

        public VersionRequest Read()
        {
            Guid supersedes;
            return new VersionRequest
            {
                VersionLabel = VersionLabel.Text,
                PublicationDate = FormFields.OptionalDate(PublicationDate.Text),
                EffectiveFrom = FormFields.OptionalDate(EffectiveFrom.Text),
                EffectiveTo = FormFields.OptionalDate(EffectiveTo.Text),
                SourceUrl = SourceUrl.Text,
                AmendmentReference = AmendmentReference.Text,
                SupersedesVersionId = Guid.TryParse(SupersedesList.SelectedValue, out supersedes) ? supersedes : (Guid?)null,
                VerificationNote = VerificationNote.Text
            };
        }
    }
}
