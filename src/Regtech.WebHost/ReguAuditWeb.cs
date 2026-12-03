using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Configuration;
using System.Web.Hosting;
using System.Web.Security;
using System.Security.Claims;
using System.Web;
using Microsoft.AspNet.Identity;
using Microsoft.Owin.Security;
using Regtech.Application;
using Regtech.Application.Ai;
using Regtech.Application.Common;
using Regtech.Application.Evidence;
using Regtech.Application.Platform;
using Regtech.Infrastructure.Evidence;
using Regtech.Infrastructure.Logging;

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

        /// <summary>Signed-in users without an authenticator can open only the enrolment page (Release: true).</summary>
        public static bool RequireMfa => Flag("ReguAudit.RequireMfa");

        /// <summary>Refuse to start while the security posture has a Critical item (Release: true).</summary>
        public static bool EnforceProductionPosture => Flag("ReguAudit.EnforceProductionPosture");

        public static int SessionIdleMinutes => Number("ReguAudit.SessionIdleMinutes", 30, 5, 480);

        public static int SessionMaxHours => Number("ReguAudit.SessionMaxHours", 10, 1, 24);

        public static int LogRetentionDays => Number("ReguAudit.LogRetentionDays", 90, 1, 3650);

        /// <summary>Diagnostic log folder: ReguAudit.LogPath (environment variables expanded), default ~/App_Data/logs.</summary>
        public static string LogPath
        {
            get
            {
                var configured = ConfigurationManager.AppSettings["ReguAudit.LogPath"];
                return string.IsNullOrWhiteSpace(configured)
                    ? HostingEnvironment.MapPath("~/App_Data/logs")
                    : Environment.ExpandEnvironmentVariables(configured.Trim());
            }
        }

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
            return string.IsNullOrWhiteSpace(configured) ? HostingEnvironment.MapPath("~/App_Data/library") : configured;
        }

        public static string CurrentUserId(HttpContext context) => new HttpUserContext(context).UserId;

        /// <summary>Name of the anti-forgery token cookie (set by ReguAuditPage, cleared at sign-out).</summary>
        public const string AntiXsrfCookieName = "__ReguAuditAntiXsrf";

        private const string SignInTimeKey = "reguaudit.signin";
        private const string MfaPendingCookieName = "ReguAudit.Mfa";
        private const string MfaPendingPurpose = "ReguAudit.MfaPending.v1";
        private static readonly TimeSpan MfaPendingLifetime = TimeSpan.FromMinutes(5);

        public static void SignIn(HttpContext context, ClaimsIdentity identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            var authentication = context.GetOwinContext().Authentication;
            authentication.SignOut(DefaultAuthenticationTypes.ExternalCookie);
            var properties = new AuthenticationProperties { IsPersistent = false };
            properties.Dictionary[SignInTimeKey] = DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            authentication.SignIn(properties, identity);
            ExpireCookie(context, MfaPendingCookieName, "/Account");
        }

        /// <summary>
        /// Re-issues the auth cookie after the security stamp changed (MFA turned on or off), keeping the original sign-in time,
        /// so the absolute session limit still counts from the first sign-in.
        /// </summary>
        public static void RefreshSignIn(HttpContext context, ClaimsIdentity identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));
            var authentication = context.GetOwinContext().Authentication;
            var current = authentication.AuthenticateAsync(AuthenticationType).GetAwaiter().GetResult();
            var properties = new AuthenticationProperties { IsPersistent = false };
            string signedIn = null;
            if (current?.Properties != null && current.Properties.Dictionary.TryGetValue(SignInTimeKey, out signedIn) && signedIn != null)
            {
                properties.Dictionary[SignInTimeKey] = signedIn;
            }
            else
            {
                properties.Dictionary[SignInTimeKey] = DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            }
            authentication.SignIn(properties, identity);
        }

        /// <summary>Whether a session that started at the recorded sign-in time is still within the absolute limit.</summary>
        public static bool WithinSessionLimit(AuthenticationProperties properties, DateTimeOffset now, TimeSpan maximum)
        {
            if (properties == null || !properties.Dictionary.TryGetValue(SignInTimeKey, out var text)) return false;
            if (!DateTimeOffset.TryParseExact(text, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var signedIn)) return false;
            return Regtech.Application.Account.SessionPolicy.WithinLimit(signedIn, now, maximum);
        }

        public static void SignOut(HttpContext context)
        {
            context.GetOwinContext().Authentication.SignOut(DefaultAuthenticationTypes.ApplicationCookie);
            ExpireCookie(context, AntiXsrfCookieName, "/");
            ExpireCookie(context, MfaPendingCookieName, "/Account");
        }

        /// <summary>
        /// After a correct password for an account with MFA: a short-lived cookie naming the user, encrypted and signed with the
        /// machine key. It grants nothing except the right to try a code at /Account/Verify.
        /// </summary>
        public static void BeginMfaSignIn(HttpContext context, string userId)
        {
            if (string.IsNullOrEmpty(userId)) throw new ArgumentNullException(nameof(userId));
            var payload = Encoding.UTF8.GetBytes(DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + userId);
            context.Response.Cookies.Set(new HttpCookie(MfaPendingCookieName, HttpServerUtility.UrlTokenEncode(MachineKey.Protect(payload, MfaPendingPurpose)))
            {
                HttpOnly = true,
                Secure = RequireSecureCookies || context.Request.IsSecureConnection,
                SameSite = System.Web.SameSiteMode.Lax,
                Path = "/Account"
            });
        }

        /// <summary>The user id from a valid, unexpired pending-MFA cookie, or null.</summary>
        public static string PendingMfaUserId(HttpContext context)
        {
            var value = context.Request.Cookies[MfaPendingCookieName]?.Value;
            if (string.IsNullOrEmpty(value)) return null;
            try
            {
                var bytes = HttpServerUtility.UrlTokenDecode(value);
                if (bytes == null) return null;
                var text = Encoding.UTF8.GetString(MachineKey.Unprotect(bytes, MfaPendingPurpose));
                var bar = text.IndexOf('|');
                if (bar <= 0 || !long.TryParse(text.Substring(0, bar), NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)) return null;
                var age = DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc);
                return age >= TimeSpan.FromMinutes(-1) && age <= MfaPendingLifetime ? text.Substring(bar + 1) : null;
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException || ex is ArgumentException)
            {
                return null;
            }
        }

        public static void EndMfaSignIn(HttpContext context) => ExpireCookie(context, MfaPendingCookieName, "/Account");

        private static void ExpireCookie(HttpContext context, string name, string path)
        {
            context.Response.Cookies.Set(new HttpCookie(name, string.Empty)
            {
                Expires = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                HttpOnly = true,
                Secure = RequireSecureCookies || context.Request.IsSecureConnection,
                Path = path
            });
        }

        /// <summary>The effective configuration for <see cref="SecurityPosture"/>. Nothing secret is read.</summary>
        public static PostureInputs PostureInputs()
        {
            var compilation = WebConfigurationManager.GetSection("system.web/compilation") as CompilationSection;
            var customErrors = WebConfigurationManager.GetSection("system.web/customErrors") as CustomErrorsSection;
            var trace = WebConfigurationManager.GetSection("system.web/trace") as TraceSection;
            var evidence = Evidence;
            var scanner = (evidence.MalwareScanner ?? "").Trim();
            var scannerFound = scanner.Equals("Defender", StringComparison.OrdinalIgnoreCase) && new MicrosoftDefenderScanner(evidence.DefenderPath).IsConfigured;
            return new PostureInputs
            {
                DebugCompilation = compilation != null && compilation.Debug,
                CustomErrorsOff = customErrors != null && customErrors.Mode == CustomErrorsMode.Off,
                TraceEnabled = trace != null && trace.Enabled,
                RequireSecureCookies = RequireSecureCookies,
                RequireMfa = RequireMfa,
                FirstRunSetupEnabled = FirstRunSetupEnabled,
                RequireMalwareScan = evidence.RequireMalwareScan,
                MalwareScanner = scanner.Length == 0 ? "None" : scanner,
                MalwareScannerFound = scannerFound,
                SitePath = HostingEnvironment.ApplicationPhysicalPath,
                EvidenceStorePath = evidence.StorePath,
                SecretStorePath = Ai.SecretStorePath,
                LibraryStorePath = LibraryStorePath(null),
                LogPath = LogPath,
                SessionIdleMinutes = SessionIdleMinutes,
                SessionMaxHours = SessionMaxHours
            };
        }

        /// <summary>
        /// Logs the posture at start-up and returns why the application must refuse requests: null when it may run. With
        /// ReguAudit.EnforceProductionPosture on, any Critical item is a reason (Global.asax then answers 503 to every request;
        /// an exception in Application_Start would fail only the first request, after which ASP.NET carries on).
        /// </summary>
        public static string CheckPostureAtStartup()
        {
            var items = SecurityPosture.Evaluate(PostureInputs());
            foreach (var item in items.Where(i => i.Severity != PostureSeverity.Ok))
            {
                AppLog.Warning("Security posture {Severity}: {Name}: {Detail}", item.Severity, item.Name, item.Detail);
            }
            var critical = items.Where(i => i.Severity == PostureSeverity.Critical).Select(i => i.Name).ToList();
            if (!EnforceProductionPosture || critical.Count == 0) return null;
            var reason = "ReguAudit refused to start: critical security posture items (" + string.Join(", ", critical) + ").";
            AppLog.Error(null, reason);
            return reason;
        }

        private static bool Flag(string key) =>
            bool.TryParse(ConfigurationManager.AppSettings[key], out var value) && value;

        private static int Number(string key, int fallback, int min, int max) =>
            int.TryParse(ConfigurationManager.AppSettings[key], NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max
                ? value : fallback;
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
