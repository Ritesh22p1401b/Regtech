using System;
using System.Web;
using System.Web.Optimization;
using System.Web.Routing;
using Regtech.Infrastructure.Logging;

namespace Regtech
{
    public class Global : HttpApplication
    {
        void Application_Start(object sender, EventArgs e)
        {
            // Structured logs: ReguAudit.LogPath (default App_Data\logs, never served; outside the site in production).
            // No secrets or customer data are logged.
            AppLog.Initialize(Regtech.WebHost.ReguAuditWeb.LogPath, Regtech.WebHost.ReguAuditWeb.LogRetentionDays);
            AppLog.Information("ReguAudit web application starting");

            // Phase 12 (H4): log the security posture; in Release a critical item makes every request fail with 503.
            _refusedReason = Regtech.WebHost.ReguAuditWeb.CheckPostureAtStartup();

            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
        }

        private static string _refusedReason;

        void Application_BeginRequest(object sender, EventArgs e)
        {
            if (_refusedReason == null) return;
            // The reason is in the log; the response names nothing about the configuration.
            Response.Clear();
            Response.StatusCode = 503;
            Response.TrySkipIisCustomErrors = true;
            Response.ContentType = "text/plain";
            Response.Write("ReguAudit is not available: the server configuration failed its security check. Administrators: see the application log.");
            CompleteRequest();
        }

        void Application_Error(object sender, EventArgs e)
        {
            var error = Server.GetLastError();
            var http = error as HttpException;
            if (http != null && http.GetHttpCode() == 404) return; // routine; not an application fault
            AppLog.Error(error, "Unhandled application error on {Path}", Request.Path);
        }

        void Application_End(object sender, EventArgs e)
        {
            AppLog.Shutdown();
        }
    }
}
