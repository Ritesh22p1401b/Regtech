using System;
using System.Linq;
using System.Web.UI;
using Regtech.Code;

namespace Regtech.Library
{
    /// <summary>Downloads a version's stored source file (always as an attachment, never rendered inline).</summary>
    public partial class Source : ReguAuditPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            var file = App.Library.GetSourceFile(QueryId("id")); // 404 if not visible
            var safeName = new string((file.FileName ?? "source").Select(ch => char.IsLetterOrDigit(ch) || ch == '.' || ch == '-' || ch == '_' ? ch : '_').ToArray());
            if (safeName.Any(ch => ch > 127)) safeName = "source" + System.IO.Path.GetExtension(safeName);

            Response.Clear();
            Response.ContentType = file.ContentType == "application/pdf" ? "application/pdf" : "text/plain; charset=utf-8";
            Response.AddHeader("Content-Disposition", "attachment; filename=\"" + safeName + "\"");
            Response.AddHeader("X-Content-SHA256", file.Sha256 ?? "");
            Response.BinaryWrite(file.Content);
            Response.Flush();
            Context.ApplicationInstance.CompleteRequest();
        }

        protected override void Render(HtmlTextWriter writer)
        {
            // The response body is the file; nothing else is rendered.
        }
    }
}
