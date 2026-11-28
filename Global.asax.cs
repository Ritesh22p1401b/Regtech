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
            // Structured logs go to App_Data\logs (App_Data is never served). No secrets or customer data are logged.
            AppLog.Initialize(Server.MapPath("~/App_Data/logs"));
            AppLog.Information("ReguAudit web application starting");

            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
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
