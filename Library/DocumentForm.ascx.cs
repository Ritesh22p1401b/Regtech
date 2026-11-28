using System;
using System.Globalization;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application.Library;
using Regtech.Code;
using Regtech.Domain.Regulatory;

namespace Regtech.Library
{
    public partial class DocumentForm : UserControl
    {
        public void Initialise()
        {
            Bind<Issuer>(IssuerList);
            Bind<RegulatoryDocumentType>(TypeList);
        }

        public void Fill(DocumentDetail detail)
        {
            IssuerList.SelectedValue = ((int)detail.Issuer).ToString();
            TypeList.SelectedValue = ((int)detail.DocumentType).ToString();
            TitleBox.Text = detail.Title;
            ReferenceNumber.Text = detail.ReferenceNumber;
            Jurisdiction.Text = detail.JurisdictionCode;
            IssuedOn.Text = FormFields.DateText(detail.IssuedOn);
            Notes.Text = detail.Notes;
        }

        public DocumentRequest Read()
        {
            return new DocumentRequest
            {
                Issuer = (Issuer)int.Parse(IssuerList.SelectedValue, CultureInfo.InvariantCulture),
                DocumentType = (RegulatoryDocumentType)int.Parse(TypeList.SelectedValue, CultureInfo.InvariantCulture),
                Title = TitleBox.Text,
                ReferenceNumber = ReferenceNumber.Text,
                JurisdictionCode = Jurisdiction.Text,
                IssuedOn = FormFields.OptionalDate(IssuedOn.Text),
                Notes = Notes.Text
            };
        }

        private static void Bind<TEnum>(ListControl list) where TEnum : struct
        {
            list.Items.Clear();
            foreach (TEnum value in Enum.GetValues(typeof(TEnum)))
            {
                list.Items.Add(new ListItem(Display.Name(value), Convert.ToInt32(value).ToString(CultureInfo.InvariantCulture)));
            }
        }
    }
}
