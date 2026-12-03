using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Regtech.Application.Platform
{
    public enum PostureSeverity
    {
        Ok = 0,
        Warning = 1,
        Critical = 2
    }

    public sealed class PostureItem
    {
        public PostureItem(string name, PostureSeverity severity, string detail)
        {
            Name = name;
            Severity = severity;
            Detail = detail;
        }

        public string Name { get; }
        public PostureSeverity Severity { get; }
        public string Detail { get; }
    }

    /// <summary>The effective configuration, gathered by the web host. Nothing here is secret.</summary>
    public sealed class PostureInputs
    {
        public bool DebugCompilation { get; set; }
        public bool CustomErrorsOff { get; set; }
        public bool TraceEnabled { get; set; }
        public bool RequireSecureCookies { get; set; }
        public bool RequireMfa { get; set; }
        public bool FirstRunSetupEnabled { get; set; }
        public bool RequireMalwareScan { get; set; }
        public string MalwareScanner { get; set; }
        public bool MalwareScannerFound { get; set; }
        public string SitePath { get; set; }
        public string EvidenceStorePath { get; set; }
        public string SecretStorePath { get; set; }
        public string LibraryStorePath { get; set; }
        public string LogPath { get; set; }
        public int SessionIdleMinutes { get; set; }
        public int SessionMaxHours { get; set; }
    }

    /// <summary>
    /// Production security posture (Phase 12, decision H4). Pure: the same inputs always give the same items. Critical items stop
    /// the application starting when <c>ReguAudit.EnforceProductionPosture</c> is on (Release); warnings are reported only.
    /// </summary>
    public static class SecurityPosture
    {
        public const int MaxIdleMinutes = 60;
        public const int MaxSessionHours = 12;

        public static IReadOnlyList<PostureItem> Evaluate(PostureInputs i)
        {
            if (i == null) throw new ArgumentNullException(nameof(i));
            var items = new List<PostureItem>
            {
                Check("Debug compilation", !i.DebugCompilation, PostureSeverity.Critical,
                    "compilation debug is off", "compilation debug=\"true\" exposes detail and slows the site; publish a Release build"),
                Check("Custom errors", !i.CustomErrorsOff, PostureSeverity.Critical,
                    "error details are hidden from remote users", "customErrors mode=\"Off\" shows stack traces to remote users"),
                Check("Tracing", !i.TraceEnabled, PostureSeverity.Warning, "trace is off", "trace is enabled"),
                Check("Secure cookies", i.RequireSecureCookies, PostureSeverity.Critical,
                    "authentication and anti-forgery cookies are HTTPS-only", "ReguAudit.RequireSecureCookies is false: cookies can travel over HTTP"),
                Check("Multi-factor authentication", i.RequireMfa, PostureSeverity.Critical,
                    "every user must use an authenticator app", "ReguAudit.RequireMfa is false: password-only sign-in is allowed"),
                Check("First-run setup", !i.FirstRunSetupEnabled, PostureSeverity.Critical,
                    "the /Setup page is off", "ReguAudit.FirstRunSetupEnabled is true; turn it off once the first administrator exists"),
                Check("Malware scanning", i.RequireMalwareScan && i.MalwareScannerFound, PostureSeverity.Critical,
                    "uploads are refused unless " + (i.MalwareScanner ?? "the scanner") + " scans them",
                    !i.RequireMalwareScan ? "ReguAudit.RequireMalwareScan is false: uploads are accepted unscanned when no scanner runs"
                        : "the configured scanner (" + (i.MalwareScanner ?? "none") + ") was not found, so every upload will be refused"),
                Check("Session idle timeout", i.SessionIdleMinutes > 0 && i.SessionIdleMinutes <= MaxIdleMinutes, PostureSeverity.Warning,
                    i.SessionIdleMinutes + " minutes", i.SessionIdleMinutes + " minutes; keep it at " + MaxIdleMinutes + " or less"),
                Check("Session maximum", i.SessionMaxHours > 0 && i.SessionMaxHours <= MaxSessionHours, PostureSeverity.Warning,
                    i.SessionMaxHours + " hours", i.SessionMaxHours + " hours; keep it at " + MaxSessionHours + " or less")
            };

            items.Add(StoreOutsideSite("Evidence store", i.EvidenceStorePath, i.SitePath, PostureSeverity.Critical));
            items.Add(StoreOutsideSite("Secret store", i.SecretStorePath, i.SitePath, PostureSeverity.Critical));
            items.Add(StoreOutsideSite("Library store", i.LibraryStorePath, i.SitePath, PostureSeverity.Warning));
            items.Add(StoreOutsideSite("Log folder", i.LogPath, i.SitePath, PostureSeverity.Warning));

            var stores = new[] { i.EvidenceStorePath, i.SecretStorePath, i.LibraryStorePath, i.LogPath }
                .Where(p => !string.IsNullOrWhiteSpace(p)).Select(Full).ToList();
            var overlap = stores.SelectMany((a, x) => stores.Where((b, y) => x != y && IsInsideOrSame(a, b))).Any();
            items.Add(new PostureItem("Separate stores", overlap ? PostureSeverity.Warning : PostureSeverity.Ok,
                overlap ? "two stores share a folder; give evidence, secrets, library and logs their own folders and permissions"
                    : "evidence, secrets, library and logs are in separate folders"));
            return items;
        }

        public static bool HasCritical(IEnumerable<PostureItem> items) => items.Any(x => x.Severity == PostureSeverity.Critical);

        private static PostureItem Check(string name, bool ok, PostureSeverity failSeverity, string okDetail, string failDetail) =>
            new PostureItem(name, ok ? PostureSeverity.Ok : failSeverity, ok ? okDetail : failDetail);

        private static PostureItem StoreOutsideSite(string name, string path, string site, PostureSeverity failSeverity)
        {
            if (string.IsNullOrWhiteSpace(path)) return new PostureItem(name, failSeverity, "not configured");
            if (!string.IsNullOrWhiteSpace(site) && IsInsideOrSame(Full(path), Full(site)))
            {
                return new PostureItem(name, failSeverity, "inside the site folder; move it outside and grant only the app pool identity");
            }
            return new PostureItem(name, PostureSeverity.Ok, "outside the site folder");
        }

        private static string Full(string path) =>
            Path.GetFullPath(path.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        private static bool IsInsideOrSame(string child, string parent) => child.StartsWith(parent, StringComparison.OrdinalIgnoreCase);
    }
}
