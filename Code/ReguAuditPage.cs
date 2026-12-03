using System;
using System.Collections.Generic;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using Regtech.Application;
using Regtech.Application.Common;
using Regtech.Infrastructure.Logging;
using Regtech.WebHost;

namespace Regtech.Code
{
    /// <summary>
    /// Base class for every ReguAudit page: authentication gate, anti-XSRF, a per-request application
    /// instance, and mapping of application exceptions to responses. Authorisation itself is enforced
    /// by the application services; anything a page hides is a convenience, not a control.
    /// </summary>
    public abstract class ReguAuditPage : Page
    {
        private const string AntiXsrfTokenKey = ReguAuditWeb.AntiXsrfCookieName;
        private const string AntiXsrfUserKey = "__ReguAuditAntiXsrfUser";
        private ReguAuditApplication _app;

        /// <summary>Pages that anonymous users may open (sign-in, first-run setup).</summary>
        protected virtual bool AllowAnonymous { get { return false; } }

        /// <summary>Pages a signed-in user without MFA may open when ReguAudit.RequireMfa is on (enrolment, sign-out).</summary>
        protected virtual bool AllowWithoutMfa { get { return false; } }

        public ReguAuditApplication App
        {
            get { return _app ?? (_app = ReguAuditWeb.CreateApplication(Context)); }
        }

        public string CurrentUserId { get { return ReguAuditWeb.CurrentUserId(Context); } }

        /// <summary>Fixed success text chosen by a code in the query string (never echoes the query value).</summary>
        public string StatusText
        {
            get
            {
                switch (Request.QueryString["msg"])
                {
                    case "saved": return "Changes saved.";
                    case "created": return "Created.";
                    case "checked": return "Health check finished; see the result below.";
                    case "secret": return "Credential updated. The value is not shown again.";
                    case "signedout": return "You have signed out.";
                    case "password": return "Password changed. Sign in again with your new password.";
                    case "setup": return "Platform administrator created. Sign in to continue.";
                    case "mfa": return "Multi-factor authentication is on.";
                    case "mfaoff": return "Multi-factor authentication is off.";
                    case "mfareset": return "Multi-factor authentication was reset. The user enrols again at the next sign-in.";
                    default: return null;
                }
            }
        }

        protected override void OnPreInit(EventArgs e)
        {
            // Bank data must not stay in the browser cache or come back with the back button after sign-out.
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();

            if (!AllowAnonymous && CurrentUserId == null)
            {
                Response.Redirect("~/Account/Login?ReturnUrl=" + HttpUtility.UrlEncode(Request.RawUrl), true);
            }
            if (CurrentUserId != null && !AllowWithoutMfa && ReguAuditWeb.RequireMfa && !App.Account.HasMfa())
            {
                Response.Redirect("~/Account/Mfa", true);
            }
            base.OnPreInit(e);
        }

        protected override void OnInit(EventArgs e)
        {
            // Anti-XSRF: a random token cookie bound into ViewState (ViewState MAC is always on).
            var cookie = Request.Cookies[AntiXsrfTokenKey];
            Guid parsed;
            string token;
            if (cookie != null && Guid.TryParseExact(cookie.Value, "N", out parsed))
            {
                token = cookie.Value;
            }
            else
            {
                token = Guid.NewGuid().ToString("N");
                Response.Cookies.Set(new HttpCookie(AntiXsrfTokenKey, token)
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = ReguAuditWeb.RequireSecureCookies || Request.IsSecureConnection
                });
            }
            ViewStateUserKey = token;
            base.OnInit(e);
        }

        protected override void OnPreLoad(EventArgs e)
        {
            var user = CurrentUserId ?? string.Empty;
            if (!IsPostBack)
            {
                ViewState[AntiXsrfTokenKey] = ViewStateUserKey;
                ViewState[AntiXsrfUserKey] = user;
            }
            else if ((string)ViewState[AntiXsrfTokenKey] != ViewStateUserKey || (string)ViewState[AntiXsrfUserKey] != user)
            {
                throw new HttpException(400, "Validation of the anti-forgery token failed. Reload the page and try again.");
            }
            base.OnPreLoad(e);
        }

        protected override void OnError(EventArgs e)
        {
            var error = Server.GetLastError();
            var root = error is HttpUnhandledException && error.InnerException != null ? error.InnerException : error;
            if (root is AccessDeniedException)
            {
                Server.ClearError();
                Response.Clear();
                Response.StatusCode = 404;
                Response.TrySkipIisCustomErrors = true;
                Response.ContentType = "text/html";
                Response.Write("<!DOCTYPE html><html><head><title>Not found</title></head><body><h1>Not found</h1><p>" +
                    HttpUtility.HtmlEncode(AccessDeniedException.GenericMessage) + "</p><p><a href=\"/\">Home</a></p></body></html>");
                _denied = true;
                Context.ApplicationInstance.CompleteRequest();
                return;
            }
            AppLog.Error(root, "Unhandled error on {Path}", Request.Path);
            base.OnError(e);
        }

        /// <summary>
        /// Async pages (Async="true") continue to the render phase after <see cref="OnError"/> clears an access denial;
        /// the not-found response has already been written, so the page must not render.
        /// </summary>
        private bool _denied;

        protected override void Render(System.Web.UI.HtmlTextWriter writer)
        {
            if (_denied) return;
            base.Render(writer);
        }

        protected override void OnUnload(EventArgs e)
        {
            if (_app != null) _app.Dispose();
            base.OnUnload(e);
        }

        /// <summary>
        /// Runs a command, showing validation and concurrency failures on the page.
        /// Access denials propagate to <see cref="OnError"/> and become a 404.
        /// </summary>
        protected bool Execute(Action command)
        {
            try
            {
                command();
                return true;
            }
            catch (ValidationFailedException ex)
            {
                foreach (var message in ex.Errors) AddError(message);
            }
            catch (ConcurrencyConflictException ex)
            {
                AddError(ex.Message);
            }
            return false;
        }

        /// <summary>Async form of <see cref="Execute"/>, for use inside <c>RegisterAsyncTask</c> on pages marked Async="true".</summary>
        protected async System.Threading.Tasks.Task<bool> ExecuteAsync(Func<System.Threading.Tasks.Task> command)
        {
            try
            {
                await command();
                return true;
            }
            catch (ValidationFailedException ex)
            {
                foreach (var message in ex.Errors) AddError(message);
            }
            catch (ConcurrencyConflictException ex)
            {
                AddError(ex.Message);
            }
            return false;
        }

        protected void AddError(string message)
        {
            // ValidationSummary does not encode, and some messages contain user input.
            Validators.Add(new CustomValidator
            {
                IsValid = false,
                ErrorMessage = HttpUtility.HtmlEncode(message),
                Display = ValidatorDisplay.None
            });
        }

        /// <summary>Post/redirect/get: avoids resubmission and shows a fixed status message.</summary>
        protected void RedirectWithStatus(string url, string statusCode)
        {
            var separator = url.Contains("?") ? "&" : "?";
            Response.Redirect(url + separator + "msg=" + statusCode, false);
            Context.ApplicationInstance.CompleteRequest();
        }

        /// <summary>A required GUID query parameter; malformed values are treated as not found.</summary>
        protected Guid QueryId(string name)
        {
            Guid id;
            if (!Guid.TryParse(Request.QueryString[name], out id)) throw new AccessDeniedException();
            return id;
        }

        protected static Guid? ParseOptionalGuid(string value)
        {
            Guid id;
            return Guid.TryParse(value, out id) ? id : (Guid?)null;
        }

        protected static DateTime ParseDate(string value)
        {
            DateTime date;
            return DateTime.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out date) ? date : default(DateTime);
        }

        protected static void BindEnum<TEnum>(ListControl list, IEnumerable<TEnum> values = null) where TEnum : struct
        {
            list.Items.Clear();
            foreach (TEnum value in values ?? (TEnum[])Enum.GetValues(typeof(TEnum)))
            {
                list.Items.Add(new ListItem(Display.Name(value), Convert.ToInt32(value).ToString()));
            }
        }

        protected static TEnum SelectedEnum<TEnum>(ListControl list) where TEnum : struct
        {
            int value;
            return int.TryParse(list.SelectedValue, out value) ? (TEnum)Enum.ToObject(typeof(TEnum), value) : default(TEnum);
        }

        protected static string RowVersionToString(byte[] rowVersion)
        {
            return rowVersion == null ? null : Convert.ToBase64String(rowVersion);
        }

        protected static byte[] RowVersionFromString(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            try { return Convert.FromBase64String(value); }
            catch (FormatException) { return null; }
        }
    }
}
