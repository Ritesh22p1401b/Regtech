using System;
using System.Collections.Concurrent;
using System.IO;
using System.Web;
using System.Web.Hosting;

namespace Regtech.Code
{
    /// <summary>
    /// Cache-busting URLs for static files: "/Content/Site.css?v=&lt;last write time&gt;". A changed file gets a new URL, so
    /// browsers never keep a stale stylesheet or script after a deployment.
    /// </summary>
    public static class Assets
    {
        private static readonly ConcurrentDictionary<string, Tuple<DateTime, string>> Cache =
            new ConcurrentDictionary<string, Tuple<DateTime, string>>(StringComparer.OrdinalIgnoreCase);

        public static string Url(string virtualPath)
        {
            var url = VirtualPathUtility.ToAbsolute(virtualPath);
            var physical = HostingEnvironment.MapPath(virtualPath);
            if (physical == null || !File.Exists(physical)) return url;

            var written = File.GetLastWriteTimeUtc(physical);
            var cached = Cache.GetOrAdd(virtualPath, _ => Tuple.Create(written, Versioned(url, written)));
            if (cached.Item1 != written)
            {
                cached = Tuple.Create(written, Versioned(url, written));
                Cache[virtualPath] = cached;
            }
            return cached.Item2;
        }

        private static string Versioned(string url, DateTime written) => url + "?v=" + written.Ticks.ToString("x");
    }
}
