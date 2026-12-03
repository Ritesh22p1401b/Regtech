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
    /// Cookie authentication only; there is no external login, no registration and no password reset.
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

            var validateStamp = SecurityStampValidator.OnValidateIdentity<ReguAuditUserManager, ApplicationUser>(
                TimeSpan.FromMinutes(5),
                (manager, user) => manager.CreateIdentityAsync(user, DefaultAuthenticationTypes.ApplicationCookie));
            var maxSession = TimeSpan.FromHours(ReguAuditWeb.SessionMaxHours);

            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,
                LoginPath = new PathString("/Account/Login"),
                CookieName = "ReguAudit.Auth",
                CookieHttpOnly = true,
                CookieSecure = ReguAuditWeb.RequireSecureCookies ? CookieSecureOption.Always : CookieSecureOption.SameAsRequest,
                CookieSameSite = SameSiteMode.Lax,
                CookieManager = new SystemWebChunkingCookieManager(),
                // Idle timeout (Phase 12, H2). Katana renews a sliding cookie only after half the window has passed, so the
                // effective idle limit lies between half and all of it.
                ExpireTimeSpan = TimeSpan.FromMinutes(ReguAuditWeb.SessionIdleMinutes),
                SlidingExpiration = true,
                Provider = new CookieAuthenticationProvider
                {
                    OnValidateIdentity = async context =>
                    {
                        // Absolute limit: the sign-in time travels in the cookie's properties, which survive sliding renewal and
                        // the security-stamp regeneration below. A cookie without it (issued before Phase 12) is rejected too.
                        if (!ReguAuditWeb.WithinSessionLimit(context.Properties, DateTimeOffset.UtcNow, maxSession))
                        {
                            context.RejectIdentity();
                            context.OwinContext.Authentication.SignOut(context.Options.AuthenticationType);
                            return;
                        }
                        // Re-reads the security stamp every 5 minutes: a password change, MFA change or deactivation ends other sessions.
                        await validateStamp(context);
                    }
                }
            });

            // Authenticate before ASP.NET URL authorisation runs, so <authorization> rules see the user.
            app.UseStageMarker(PipelineStage.Authenticate);
        }
    }
}
