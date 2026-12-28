using System;
using System.Text.RegularExpressions;

namespace SatsangSpark.Networking
{
    /// <summary>
    /// The video sites a Sabha video link may point to (the server allows only YouTube and Vimeo). Host names are not UI
    /// text, so they live here in Networking, next to the other server addresses, and never in screen code. Detection
    /// compares <see cref="Uri.Host"/>: the domain itself or one of its subdomains (www., m., player.), never a substring
    /// of the whole link (so a path or query that mentions a site does not count).
    /// </summary>
    public static class VideoHosts
    {
        public static readonly string[] YouTube = { "youtube.com", "youtu.be", "youtube-nocookie.com" };
        public static readonly string[] Vimeo = { "vimeo.com" };

        public static bool IsYouTube(string url) => HostIn(url, YouTube);
        public static bool IsVimeo(string url) => HostIn(url, Vimeo);

        /// <summary>
        /// The link to open so a YouTube video starts at its start time (28 Dec 2026). The watch page and the YouTube app
        /// read only <c>t</c>; <c>start</c> (embed links) and a <c>#t=</c> are therefore also added as <c>t</c>. Everything
        /// in the link stays; a link without a valid start time, or of another site, is returned unchanged.
        /// </summary>
        public static string WithStartTime(string url)
        {
            if (!IsYouTube(url)) return url;
            int hash = url.IndexOf('#');
            var link = hash < 0 ? url : url.Substring(0, hash);
            var fragment = hash < 0 ? string.Empty : url.Substring(hash);
            int query = link.IndexOf('?');
            var parameters = query < 0 ? string.Empty : link.Substring(query + 1);
            if (IsTime(Parameter(parameters, "t"))) return url;
            var time = Parameter(parameters, "start");
            if (!IsTime(time)) time = Parameter(fragment.TrimStart('#'), "t");
            if (!IsTime(time)) return url;
            var separator = query < 0 ? "?" : parameters.Length == 0 || parameters.EndsWith("&") ? string.Empty : "&";
            return link + separator + "t=" + time + fragment;
        }

        static string Parameter(string query, string name)
        {
            foreach (var pair in query.Split('&'))
                if (pair.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase)) return pair.Substring(name.Length + 1);
            return null;
        }

        /// <summary>"90", "90s" or "1h2m3s".</summary>
        static bool IsTime(string value) =>
            !string.IsNullOrEmpty(value) && Regex.IsMatch(value, "^([0-9]+|(?=[0-9])([0-9]+h)?([0-9]+m)?([0-9]+s)?)$");

        /// <summary>True when the link's host is one of the domains or a subdomain of one.</summary>
        public static bool HostIn(string url, string[] domains)
        {
            if (string.IsNullOrWhiteSpace(url) || domains == null) return false;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
            var host = uri.Host;
            if (string.IsNullOrEmpty(host)) return false;
            foreach (var domain in domains)
            {
                if (string.IsNullOrEmpty(domain)) continue;
                if (string.Equals(host, domain, StringComparison.OrdinalIgnoreCase)) return true;
                if (host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
