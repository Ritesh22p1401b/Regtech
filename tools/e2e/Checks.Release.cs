using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

/// <summary>
/// Phase 12: checks against a PUBLISHED Release build served over HTTPS (`dotnet run -- release`). Run after the main checks on the
/// same E2E database (they reset the outsider's MFA, so the outsider has none). REGUAUDIT_E2E_BASE is the HTTPS site and
/// REGUAUDIT_E2E_RELEASE_SITE the publish folder (its Web.config is changed briefly to prove the posture enforcement, then restored).
/// </summary>
static partial class Checks
{
    public static int RunRelease()
    {
        var s = State.Load();
        var pw = s.Password;
        var site = Environment.GetEnvironmentVariable("REGUAUDIT_E2E_RELEASE_SITE");

        // ------------------------------------------------ transport and headers
        var anon = new Browser("rel-anon");
        anon.Get("/Account/Login");
        Check("release: site answers over HTTPS", anon.Status == 200 && Browser.Base.StartsWith("https://"), Why(anon));
        Check("release: HSTS header", (anon.Header("Strict-Transport-Security") ?? "").Contains("max-age=31536000"), anon.Header("Strict-Transport-Security"));
        Check("release: no Server header", anon.Header("Server") == null, anon.Header("Server"));
        var xsrf = anon.SetCookies.FirstOrDefault(c => c.StartsWith("__ReguAuditAntiXsrf=")) ?? "";
        Check("release: anti-forgery cookie is Secure", Regex.IsMatch(xsrf, ";\\s*secure", RegexOptions.IgnoreCase), xsrf);

        anon.Get("/Setup");
        Check("release: first-run setup is off (404)", NotFound(anon), "HTTP " + anon.Status);
        anon.Get("/Health.ashx");
        Check("release: health 200", anon.Status == 200, anon.Body);

        // ------------------------------------------------ errors are hidden
        var tamper = new Browser("rel-tamper");
        tamper.Get("/Account/Login");
        var viewState = Regex.Match(tamper.Body, "id=\"__VIEWSTATE\" value=\"([^\"]*)\"").Groups[1].Value;
        var forged = viewState.Length > 10 ? viewState.Substring(0, viewState.Length - 6) + "AAAAAA" : "AAAA";
        tamper.Post("SignInButton", new() { ["__VIEWSTATE"] = forged, ["Email"] = "x@e2e.test", ["Password"] = "x" });
        Check("release: a server error shows the generic page, no details",
            tamper.Status == 500 && tamper.Text().Contains("Something went wrong") && !Regex.IsMatch(tamper.Body, "Stack Trace|Exception|\\.cs:line|Version Information", RegexOptions.IgnoreCase),
            "HTTP " + tamper.Status + " " + tamper.Text().Substring(0, Math.Min(300, tamper.Text().Length)));

        // ------------------------------------------------ MFA is required
        var outsider = Browser.Login("outsider@e2e.test", pw, "rel-outsider");
        var auth = outsider.SetCookies.FirstOrDefault(c => c.StartsWith("ReguAudit.Auth=")) ?? "";
        Check("release: auth cookie is Secure, HttpOnly, SameSite=Lax",
            Regex.IsMatch(auth, ";\\s*secure", RegexOptions.IgnoreCase) && auth.IndexOf("httponly", StringComparison.OrdinalIgnoreCase) >= 0 && auth.IndexOf("samesite=lax", StringComparison.OrdinalIgnoreCase) >= 0, auth);
        outsider.Get("/Engagements/List", follow: false);
        Check("release: a user without MFA is sent to enrolment from any page", outsider.Status == 302 && (outsider.Location ?? "").Contains("/Account/Mfa"), "HTTP " + outsider.Status + " " + outsider.Location);
        outsider.Get("/Admin/Security", follow: false);
        Check("release: ... including pages they could not open anyway", outsider.Status == 302 && (outsider.Location ?? "").Contains("/Account/Mfa"));
        outsider.Get("/Account/Mfa");
        Check("release: enrolment page says MFA is required", outsider.Status == 200 && outsider.Text().Contains("requires an authenticator app"), Why(outsider));
        outsider.Get("/Account/Logout");
        Check("release: sign-out stays reachable without MFA", outsider.Status == 200 && outsider.HasButton("SignOutButton"), Why(outsider));

        // ------------------------------------------------ posture enforcement (publish folder Web.config, restored afterwards)
        if (string.IsNullOrEmpty(site) || !File.Exists(Path.Combine(site, "Web.config")))
        {
            Check("release: posture enforcement (set REGUAUDIT_E2E_RELEASE_SITE to the publish folder)", false);
        }
        else
        {
            var config = Path.Combine(site, "Web.config");
            var original = File.ReadAllText(config);
            const string on = "key=\"ReguAudit.RequireMfa\" value=\"true\"";
            Check("release: published Web.config has RequireMfa=true", original.Contains(on));
            try
            {
                File.WriteAllText(config, original.Replace(on, "key=\"ReguAudit.RequireMfa\" value=\"false\""));
                var refused = WaitFor(() => { var b = new Browser("rel-refused"); b.Get("/Account/Login"); return b; }, b => b.Status == 503);
                Check("release: a critical posture item makes every request 503", refused.Status == 503 && refused.Body.Contains("failed its security check"), "HTTP " + refused.Status);
                Check("release: the 503 names nothing about the configuration", !refused.Body.Contains("RequireMfa") && !refused.Body.Contains("Multi-factor"));
                var health = new Browser("rel-refused-health");
                health.Get("/Health.ashx");
                Check("release: health also reports 503 while refused", health.Status == 503);
            }
            finally
            {
                File.WriteAllText(config, original);
            }
            var back = WaitFor(() => { var b = new Browser("rel-back"); b.Get("/Account/Login"); return b; }, b => b.Status == 200);
            Check("release: restoring the setting brings the site back", back.Status == 200, "HTTP " + back.Status);
        }

        Console.WriteLine($"\n{_pass} passed, {_fail} failed");
        return _fail == 0 ? 0 : 1;
    }

    /// <summary>The site restarts after a Web.config change; poll briefly for the expected state.</summary>
    static Browser WaitFor(Func<Browser> probe, Func<Browser, bool> done)
    {
        Browser last = null;
        for (var i = 0; i < 20; i++)
        {
            last = probe();
            if (done(last)) return last;
            Thread.Sleep(1000);
        }
        return last;
    }
}
