using System.Web;
using System.Web.UI;

namespace Regtech.Code
{
    /// <summary>What the navigation bar shows. Advisory only: every page and service re-checks access.</summary>
    public sealed class NavigationModel
    {
        public bool SignedIn { get; private set; }
        public bool PlatformAdministrator { get; private set; }
        public string DisplayName { get; private set; }

        /// <summary>Up to two initials for the avatar.</summary>
        public string Initials
        {
            get
            {
                var parts = (DisplayName ?? "").Split(new[] { ' ', '.', '@' }, System.StringSplitOptions.RemoveEmptyEntries);
                var s = new string(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Take(parts, 2), p => char.ToUpperInvariant(p[0]))));
                return s.Length == 0 ? "?" : s;
            }
        }

        public static NavigationModel For(Page page)
        {
            var model = new NavigationModel();
            var reguPage = page as ReguAuditPage;
            if (reguPage == null || reguPage.CurrentUserId == null) return model;

            model.SignedIn = true;
            model.DisplayName = reguPage.App.Account.GetDisplayName();
            model.PlatformAdministrator = reguPage.App.Platform.IsPlatformAdministrator();
            return model;
        }

        public static string Status(Page page)
        {
            var reguPage = page as ReguAuditPage;
            return reguPage == null ? null : reguPage.StatusText;
        }

        public static string Encode(string value)
        {
            return HttpUtility.HtmlEncode(value);
        }
    }
}
