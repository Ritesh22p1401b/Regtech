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
    }
}
