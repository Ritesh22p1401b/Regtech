using System;
using System.Linq;
using System.Text.RegularExpressions;
using Regtech.Domain.Security;

/// <summary>
/// Phase 12: response headers and cookies, MFA enrolment and the two-step sign-in (replay, recovery codes, expiry), platform
/// administration of users and the security posture, audit-chain verification, and sign-out clean-up. Runs against the Debug
/// site (RequireMfa off); `dotnet run -- release` checks a published Release site (see ReleaseChecks).
/// </summary>
static partial class Checks
{
    static readonly Regex KeyPattern = new Regex("\\b([A-Z2-7]{4}(?:-[A-Z2-7]{4}){7})\\b");
    static readonly Regex RecoveryPattern = new Regex("\\b([A-Z2-7]{4}-[A-Z2-7]{4}-[A-Z2-7]{4}-[A-Z2-7])\\b");

    static long Step() => Totp.TimeStep(DateTime.UtcNow);

    static void Phase12(State s, Browser auditor, Browser outsider)
    {
        var pw = s.Password;

        // ------------------------------------------------ headers and cookies
        auditor.Get("/Engagements/Detail?id=" + s.EngagementId);
        var csp = auditor.Header("Content-Security-Policy") ?? "";
        Check("p12 headers: CSP restricts framing, plugins, base and form targets",
            csp.Contains("frame-ancestors 'none'") && csp.Contains("object-src 'none'") && csp.Contains("base-uri 'self'") && csp.Contains("form-action 'self'") && csp.Contains("default-src 'self'"), csp);
        Check("p12 headers: Permissions-Policy and COOP", (auditor.Header("Permissions-Policy") ?? "").Contains("camera=()") && auditor.Header("Cross-Origin-Opener-Policy") == "same-origin");
        Check("p12 headers: nosniff, frame DENY, referrer", auditor.Header("X-Content-Type-Options") == "nosniff" && auditor.Header("X-Frame-Options") == "DENY" && auditor.Header("Referrer-Policy") == "same-origin");
        var cache = auditor.Header("Cache-Control") ?? "";
        Check("p12 headers: authenticated page is no-store", cache.Contains("no-store"), cache);
        Check("p12 headers: no X-Powered-By or X-AspNet-Version", auditor.Header("X-Powered-By") == null && auditor.Header("X-AspNet-Version") == null);
        Check("p12 cookies: no ASP.NET session cookie anywhere", !auditor.SetCookies.Concat(outsider.SetCookies).Any(c => c.StartsWith("ASP.NET_SessionId", StringComparison.OrdinalIgnoreCase)));

        var fresh = new Browser("p12-fresh");
        fresh.Get("/Account/Login");
        var xsrf = fresh.SetCookies.FirstOrDefault(c => c.StartsWith("__ReguAuditAntiXsrf=")) ?? "";
        Check("p12 cookies: anti-forgery cookie is HttpOnly and SameSite=Lax",
            xsrf.IndexOf("httponly", StringComparison.OrdinalIgnoreCase) >= 0 && xsrf.IndexOf("samesite=lax", StringComparison.OrdinalIgnoreCase) >= 0, xsrf);
        var login = Browser.Login("auditor@e2e.test", pw, "p12-cookie");
        var auth = login.SetCookies.FirstOrDefault(c => c.StartsWith("ReguAudit.Auth=")) ?? "";
        Check("p12 cookies: auth cookie is HttpOnly and SameSite=Lax",
            auth.IndexOf("httponly", StringComparison.OrdinalIgnoreCase) >= 0 && auth.IndexOf("samesite=lax", StringComparison.OrdinalIgnoreCase) >= 0, auth);

        // ------------------------------------------------ MFA enrolment (outsider)
        outsider.Get("/Account/Mfa");
        var keyMatch = KeyPattern.Match(outsider.Text());
        Check("p12 mfa: enrolment page shows a Base32 key and an otpauth link", outsider.Status == 200 && keyMatch.Success && outsider.Body.Contains("otpauth://totp/"), Why(outsider));
        var key = Base32.Decode(keyMatch.Groups[1].Value.Replace("-", ""));
        outsider.Get("/Account/Mfa");
        Check("p12 mfa: the pending key is stable across visits", KeyPattern.Match(outsider.Text()).Groups[1].Value == keyMatch.Groups[1].Value);

        outsider.Post("ConfirmButton", new() { ["ConfirmCode"] = "000000" });
        Check("p12 mfa: a wrong code does not turn MFA on", outsider.Text().Contains("The code is not valid") && outsider.HasButton("ConfirmButton"), Why(outsider));

        var confirmStep = Step();
        outsider.Post("ConfirmButton", new() { ["ConfirmCode"] = Totp.Code(key, confirmStep) });
        var codes = RecoveryPattern.Matches(outsider.Text()).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
        Check("p12 mfa: confirming shows ten recovery codes once", outsider.Text().Contains("Multi-factor authentication is on") && codes.Count == 10, Why(outsider) + " codes " + codes.Count);
        outsider.Get("/");
        Check("p12 mfa: this session continues after enrolment (cookie re-issued)", outsider.Status == 200 && !outsider.Url.Contains("/Account/Login"), Why(outsider));
        outsider.Get("/Account/Mfa");
        Check("p12 mfa: status page says on, codes not shown again", outsider.Text().Contains("Recovery codes left: 10") && RecoveryPattern.Matches(outsider.Text()).Count == 0);

        // ------------------------------------------------ two-step sign-in
        var b = new Browser("p12-mfa");
        b.Get("/Account/Login?ReturnUrl=%2FAccount%2FMfa");
        b.Post("SignInButton", new() { ["Email"] = "outsider@e2e.test", ["Password"] = pw });
        Check("p12 sign-in: password leads to the verify step, not into the site", b.Url.Contains("/Account/Verify"), Why(b));
        Check("p12 sign-in: no auth cookie after the password alone", !b.SetCookies.Any(c => c.StartsWith("ReguAudit.Auth=") && !c.StartsWith("ReguAudit.Auth=;")));
        var pending = new Browser("p12-pending-only");
        pending.Get("/Engagements/List", follow: false);
        Check("p12 sign-in: site still redirects to sign-in during the second step", pending.Status == 302 && (pending.Location ?? "").Contains("/Account/Login"));

        b.Post("VerifyButton", new() { ["Code"] = Totp.Code(key, confirmStep) });
        Check("p12 sign-in: the code used to enrol is refused (replay)", b.Text().Contains("not valid or has already been used"), Why(b));
        b.Post("VerifyButton", new() { ["Code"] = codes[0].ToLowerInvariant() });
        Check("p12 sign-in: a recovery code signs in and honours ReturnUrl", b.Status == 200 && b.Url.EndsWith("/Account/Mfa"), Why(b));

        var again = new Browser("p12-mfa-again");
        again.Get("/Account/Login");
        again.Post("SignInButton", new() { ["Email"] = "outsider@e2e.test", ["Password"] = pw });
        again.Post("VerifyButton", new() { ["Code"] = codes[0] });
        Check("p12 sign-in: a used recovery code is refused", again.Text().Contains("not valid or has already been used"), Why(again));
        again.Post("VerifyButton", new() { ["Code"] = Totp.Code(key, Math.Max(confirmStep + 1, Step())) });
        Check("p12 sign-in: a fresh authenticator code signs in", again.Status == 200 && !again.Url.Contains("/Account/"), Why(again));

        var noPending = new Browser("p12-no-pending");
        noPending.Get("/Account/Verify", follow: false);
        Check("p12 sign-in: /Account/Verify without the pending cookie goes back to sign-in", noPending.Status == 302 && (noPending.Location ?? "").Contains("/Account/Login"));

        // ------------------------------------------------ platform administration
        var admin = Browser.Login("admin@e2e.test", pw, "p12-admin");
        admin.Get("/Admin/Users");
        Check("p12 admin: users page shows MFA on for the outsider", admin.Status == 200 && Regex.IsMatch(admin.Text(), "outsider@e2e\\.test On"), Why(admin));
        admin.Get("/Admin/Security");
        Check("p12 admin: posture page reports the Debug site's critical items",
            admin.Status == 200 && Regex.IsMatch(admin.Text(), "Debug compilation Critical") && Regex.IsMatch(admin.Text(), "Multi-factor authentication Critical") && Regex.IsMatch(admin.Text(), "Evidence store Ok"), Why(admin));
        admin.Post("VerifyButton");
        Check("p12 admin: audit chain verified intact on demand", admin.Text().Contains("Intact:") && admin.Text().Contains("events checked"), Why(admin));
        auditor.Get("/Admin/Users");
        Check("p12 admin: users page is 404 for an auditor", NotFound(auditor), "HTTP " + auditor.Status);
        auditor.Get("/Admin/Security");
        Check("p12 admin: security page is 404 for an auditor", NotFound(auditor), "HTTP " + auditor.Status);

        admin.Get("/Admin/Users");
        Check("p12 admin: reset button present only for users with MFA", admin.Buttons().Count(x => x.EndsWith("=Reset MFA")) == 1, string.Join(", ", admin.Buttons()));
        admin.Post("re:UsersGrid.*=Reset MFA");
        Check("p12 admin: MFA reset", Saved(admin) && admin.Text().Contains("was reset"), Why(admin));
        var afterReset = Browser.Login("outsider@e2e.test", pw, "p12-after-reset");
        afterReset.Get("/");
        Check("p12 admin: after reset the outsider signs in with the password alone", afterReset.Status == 200 && !afterReset.Url.Contains("/Account/"), Why(afterReset));

        // ------------------------------------------------ health and sign-out
        var anon = new Browser("p12-anon");
        anon.Get("/Health.ashx");
        Check("p12 health: local caller sees check details", anon.Body.Contains("\"detail\""), anon.Body);

        login.Get("/Account/Logout");
        login.Post("SignOutButton");
        Check("p12 sign-out: anti-forgery cookie expired", login.SetCookies.Any(c => c.StartsWith("__ReguAuditAntiXsrf=") && Regex.IsMatch(c, "expires=[^;]*(1999|2000)", RegexOptions.IgnoreCase)),
            string.Join(" || ", login.SetCookies.Where(c => c.StartsWith("__ReguAudit"))));
        login.Get("/Engagements/List", follow: false);
        Check("p12 sign-out: the old session cannot open pages", login.Status == 302 && (login.Location ?? "").Contains("/Account/Login"));
    }
}
