using System;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;
using Microsoft.Owin;
using Microsoft.Owin.Extensions;
using Microsoft.Owin.Host.SystemWeb;
using Microsoft.Owin.Security.Cookies;
using Owin;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.WebHost
{
    /// <summary>
    /// OWIN startup, selected by the owin:appStartup appSetting in Web.config.
    /// Cookie authentication only; there is no external login, no registration and no password reset in Phase 2.
    /// </summary>
    public sealed class Startup
    {
        public void Configuration(IAppBuilder app)
        {
            var connectionString = ReguAuditWeb.ConnectionString;

            // Used only by the security-stamp validator; application services create their own context per request.
            app.CreatePerOwinContext(() => new ReguAuditDbContext(connectionString));
            app.CreatePerOwinContext<ReguAuditUserManager>((options, context) =>
                new ReguAuditUserManager(context.Get<ReguAuditDbContext>()));

            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,
                LoginPath = new PathString("/Account/Login"),
                CookieName = "ReguAudit.Auth",
                CookieHttpOnly = true,
                CookieSecure = ReguAuditWeb.RequireSecureCookies ? CookieSecureOption.Always : CookieSecureOption.SameAsRequest,
                CookieSameSite = SameSiteMode.Lax,
                CookieManager = new SystemWebChunkingCookieManager(),
                ExpireTimeSpan = TimeSpan.FromHours(8),
                SlidingExpiration = true,
                Provider = new CookieAuthenticationProvider
                {
                    // Re-reads the security stamp every 5 minutes: a password change or deactivation ends other sessions.
                    OnValidateIdentity = SecurityStampValidator.OnValidateIdentity<ReguAuditUserManager, ApplicationUser>(
                        TimeSpan.FromMinutes(5),
                        (manager, user) => manager.CreateIdentityAsync(user, DefaultAuthenticationTypes.ApplicationCookie))
                }
            });

            // Authenticate before ASP.NET URL authorisation runs, so <authorization> rules see the user.
            app.UseStageMarker(PipelineStage.Authenticate);
        }
    }
}
