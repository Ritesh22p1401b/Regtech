using System;
using Regtech.Code;

namespace Regtech.Library
{
    public partial class Document : ReguAuditPage
    {
        private Guid DocumentId { get { return QueryId("id"); } }

        protected void Page_Load(object sender, EventArgs e)
        {
            var detail = App.Library.GetDocument(DocumentId); // 404 if not visible

            Title = detail.Title;
            Heading.Text = detail.Title;
            IssuerText.Text = Display.Name(detail.Issuer);
            TypeText.Text = Display.Name(detail.DocumentType);
            ReferenceText.Text = detail.ReferenceNumber ?? "Not recorded";
            JurisdictionText.Text = detail.JurisdictionCode;
            IssuedText.Text = detail.IssuedOn.HasValue ? Display.Date(detail.IssuedOn) : "Not recorded";
            RepealText.Text = detail.RepealedOn.HasValue
                ? "Repealed with effect from " + Display.Date(detail.RepealedOn) + " by " + detail.RepealReference + " (" + detail.RepealSourceUrl + ")"
                : "No repeal recorded";
            NotesText.Text = detail.Notes;

            VersionsGrid.DataSource = detail.Versions;
            VersionsGrid.DataBind();

            if (!IsPostBack)
            {
                RowVersionField.Value = RowVersionToString(detail.RowVersion);
                NewVersionFields.Initialise(detail.Versions, null);
                DocumentFields.Initialise();
                DocumentFields.Fill(detail);
            }

            AddVersionPanel.Visible = detail.Permissions.CanEdit;
            EditPanel.Visible = detail.Permissions.CanEdit;
            RepealPanel.Visible = detail.Permissions.CanReview && !detail.RepealedOn.HasValue;
        }

        protected void AddVersion_Click(object sender, EventArgs e)
        {
            Guid id = Guid.Empty;
            if (Execute(() => id = App.Library.CreateVersion(DocumentId, NewVersionFields.Read())))
            {
                RedirectWithStatus("/Library/Version?id=" + id, "created");
            }
        }

        protected void Save_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.UpdateDocument(DocumentId, RowVersionFromString(RowVersionField.Value), DocumentFields.Read())))
            {
                RedirectWithStatus("/Library/Document?id=" + DocumentId, "saved");
            }
        }

        protected void Repeal_Click(object sender, EventArgs e)
        {
            if (Execute(() => App.Library.RecordRepeal(DocumentId, RowVersionFromString(RowVersionField.Value),
                    ParseDate(RepealedOn.Text), RepealReference.Text, RepealSourceUrl.Text)))
            {
                RedirectWithStatus("/Library/Document?id=" + DocumentId, "saved");
            }
        }
    }
}
