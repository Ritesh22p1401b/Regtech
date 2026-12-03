using System;
using System.Linq;
using System.Web.UI;
using Regtech.Code;

namespace Regtech.Controls
{
    /// <summary>The application sidebar. Display only; access is enforced by each page and service.</summary>
    public partial class AppSidebar : UserControl
    {
        private NavigationModel _nav;

        protected NavigationModel Nav => _nav ?? (_nav = NavigationModel.For(Page));

        /// <summary>"active" when the request path starts with one of the prefixes; a prefix starting with '=' must match exactly.</summary>
        protected string Active(params string[] prefixes)
        {
            var path = Normalise(Request.Path);
            return prefixes.Any(p => p.StartsWith("=", StringComparison.Ordinal)
                ? string.Equals(path, Normalise(p.Substring(1)), StringComparison.OrdinalIgnoreCase)
                : path.StartsWith(p.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) ? "active" : "";
        }

        private static string Normalise(string path)
        {
            path = (path ?? "/").TrimEnd('/');
            if (path.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase)) path = path.Substring(0, path.Length - 5);
            return path.Length == 0 ? "/" : path;
        }
    }
}
