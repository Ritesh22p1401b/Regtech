using System;
using System.Configuration;
using System.Security.Claims;
using System.Web;
using Microsoft.AspNet.Identity;
using Microsoft.Owin.Security;
using Regtech.Application;
using Regtech.Application.Ai;
using Regtech.Application.Common;
using Regtech.Application.Evidence;

namespace Regtech.WebHost
{
    /// <summary>Web-tier entry points that keep OWIN and Identity types out of the Web Forms project.</summary>
    public static class ReguAuditWeb
    {
        public const string ConnectionStringName = "ReguAudit";
        public const string AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie;

        public static string ConnectionString =>
            ConfigurationManager.ConnectionStrings[ConnectionStringName]?.ConnectionString
            ?? throw new ConfigurationErrorsException("Connection string '" + ConnectionStringName + "' is missing. See README.md.");

        public static bool RequireSecureCookies => Flag("ReguAudit.RequireSecureCookies");

        public static bool FirstRunSetupEnabled => Flag("ReguAudit.FirstRunSetupEnabled");

        /// <summary>A per-request application instance bound to the signed-in user. Dispose it at the end of the request.</summary>
        public static ReguAuditApplication CreateApplication(HttpContext context) =>
            new ReguAuditApplication(ConnectionString, new HttpUserContext(context), LibraryStorePath(context), Evidence, Ai);

        private static readonly Lazy<EvidenceSettings> EvidenceSettingsValue = new Lazy<EvidenceSettings>(ReadEvidenceSettings);

        /// <summary>Evidence settings from appSettings (ReguAudit.Evidence*); validated once per application start.</summary>
        public static EvidenceSettings Evidence => EvidenceSettingsValue.Value;

        private static EvidenceSettings ReadEvidenceSettings()
        {
            var path = ConfigurationManager.AppSettings["ReguAudit.EvidenceStorePath"];
            var settings = new EvidenceSettings
            {
                StorePath = string.IsNullOrWhiteSpace(path) ? EvidenceSettings.DefaultStorePath : Environment.ExpandEnvironmentVariables(path.Trim()),
                MalwareScanner = ConfigurationManager.AppSettings["ReguAudit.MalwareScanner"],
                DefenderPath = ConfigurationManager.AppSettings["ReguAudit.DefenderPath"],
                RequireMalwareScan = Flag("ReguAudit.RequireMalwareScan")
            };
            if (long.TryParse(ConfigurationManager.AppSettings["ReguAudit.EvidenceMaxUploadMB"], out var mb) && mb > 0 && mb <= 1024)
            {
                settings.MaxUploadBytes = mb * 1024 * 1024;
            }
            try
            {
                EvidenceSettings.EnsureOutsideWebRoot(settings.StorePath, System.Web.Hosting.HostingEnvironment.ApplicationPhysicalPath);
            }
            catch (InvalidOperationException ex)
            {
                throw new ConfigurationErrorsException(ex.Message + " (ReguAudit.EvidenceStorePath)");
            }
            return settings;
        }

        private static readonly Lazy<AiSettings> AiSettingsValue = new Lazy<AiSettings>(ReadAiSettings);

        /// <summary>AI gateway settings from appSettings (ReguAudit.SecretStorePath); validated once per application start.</summary>
        public static AiSettings Ai => AiSettingsValue.Value;

        private static AiSettings ReadAiSettings()
        {
            var path = ConfigurationManager.AppSettings["ReguAudit.SecretStorePath"];
            var settings = new AiSettings
            {
                SecretStorePath = string.IsNullOrWhiteSpace(path) ? AiSettings.DefaultSecretStorePath : Environment.ExpandEnvironmentVariables(path.Trim())
            };
            try
            {
                AiSettings.EnsureOutsideWebRoot(settings.SecretStorePath, System.Web.Hosting.HostingEnvironment.ApplicationPhysicalPath);
            }
            catch (InvalidOperationException ex)
            {
                throw new ConfigurationErrorsException(ex.Message + " (ReguAudit.SecretStorePath)");
            }
            return settings;
        }

        /// <summary>Folder for uploaded library sources: appSetting ReguAudit.LibraryStorePath, default ~/App_Data/library (never web-served).</summary>
        public static string LibraryStorePath(HttpContext context)
        {
            var configured = ConfigurationManager.AppSettings["ReguAudit.LibraryStorePath"];
            return string.IsNullOrWhiteSpace(configured) ? context.Server.MapPath("~/App_Data/library") : configured;
        }

        public static string CurrentUserId(HttpContext context) => new HttpUserContext(context).UserId;

        public static void SignIn(HttpContext context, ClaimsIdentity identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            var authentication = context.GetOwinContext().Authentication;
            authentication.SignOut(DefaultAuthenticationTypes.ExternalCookie);
            authentication.SignIn(new AuthenticationProperties { IsPersistent = false }, identity);
        }

        public static void SignOut(HttpContext context) =>
            context.GetOwinContext().Authentication.SignOut(DefaultAuthenticationTypes.ApplicationCookie);

        private static bool Flag(string key) =>
            bool.TryParse(ConfigurationManager.AppSettings[key], out var value) && value;
    }

    /// <summary>The signed-in user's id from the authentication cookie. Roles are never taken from the cookie.</summary>
    internal sealed class HttpUserContext : IUserContext
    {
        private readonly HttpContext _context;

        public HttpUserContext(HttpContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public string UserId
        {
            get
            {
                var identity = _context.User?.Identity as ClaimsIdentity;
                if (identity == null || !identity.IsAuthenticated) return null;
                var id = identity.GetUserId();
                return string.IsNullOrEmpty(id) ? null : id;
            }
        }
    }
}
