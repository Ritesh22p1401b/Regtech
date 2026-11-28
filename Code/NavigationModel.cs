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
