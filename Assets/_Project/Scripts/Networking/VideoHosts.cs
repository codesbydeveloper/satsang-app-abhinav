using System;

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
