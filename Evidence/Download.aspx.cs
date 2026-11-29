using System;
using System.Linq;
using System.Web;
using System.Web.UI;
using Regtech.Application.Common;
using Regtech.Application.Evidence;
using Regtech.Code;

namespace Regtech.Evidence
{
    /// <summary>
    /// Authorised download of an evidence original: always an attachment, content type from the detected type,
    /// never sniffed or rendered inline. Access, quarantine and integrity are checked (and audited) by the service.
    /// </summary>
    public partial class Download : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            EvidenceDownload file;
            try
            {
                file = App.Evidence.OpenDownload(QueryId("id")); // 404 if not visible
            }
            catch (ValidationFailedException ex)
            {
                Response.Clear();
                Response.StatusCode = 409;
                Response.TrySkipIisCustomErrors = true;
                Response.ContentType = "text/html";
                Response.Write("<!DOCTYPE html><html><head><title>Download blocked</title></head><body><h1>Download blocked</h1><p>" +
                    HttpUtility.HtmlEncode(string.Join(" ", ex.Errors)) + "</p><p><a href=\"javascript:history.back()\">Back</a></p></body></html>");
                Context.ApplicationInstance.CompleteRequest();
                return;
            }

            using (file)
            {
                var ascii = new string(file.FileName.Select(ch => ch < 128 && (char.IsLetterOrDigit(ch) || ch == '.' || ch == '-' || ch == '_') ? ch : '_').ToArray());
                Response.Clear();
                Response.BufferOutput = false;
                Response.ContentType = file.ContentType;
                Response.AddHeader("Content-Disposition", "attachment; filename=\"" + ascii + "\"; filename*=UTF-8''" + Uri.EscapeDataString(file.FileName));
                Response.AddHeader("Content-Length", file.SizeBytes.ToString());
                Response.AddHeader("X-Content-Type-Options", "nosniff");
                Response.AddHeader("Cache-Control", "no-store");
                file.Content.CopyTo(Response.OutputStream);
                Response.Flush();
            }
            Context.ApplicationInstance.CompleteRequest();
        }

        protected override void Render(HtmlTextWriter writer)
        {
            // The response body is the file; nothing else is rendered.
        }
    }
}
