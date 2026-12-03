using System;
using System.Web.UI;
using Regtech.Code;

namespace Regtech
{
    public partial class Site_Mobile : MasterPage
    {
        private NavigationModel _nav;

        /// <summary>Navigation state for the current user (advisory display only).</summary>
        protected NavigationModel Nav
        {
            get { return _nav ?? (_nav = NavigationModel.For(Page)); }
        }

        /// <summary>Same as Site.Master: narrow card for sign-in steps, wide otherwise.</summary>
        protected string AuthCardClass
        {
            get
            {
                var path = Request.Path ?? "";
                return path.IndexOf("/Account/Login", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("/Account/Verify", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "auth-card" : "auth-card wide";
            }
        }
    }
}
