using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>
    /// External pages opened in the browser, in one place.
    /// TODO(Loyadham): fill in when counsel publishes the pages (contract: privacy-policy and consent wording come
    /// from Loyadham's counsel). Until then the links show "This page will be available soon".
    /// </summary>
    public static class AppLinks
    {
        public const string PrivacyPolicy = "";   // TODO: https://… privacy policy
        public const string Terms = "";           // TODO: https://… terms of use

        /// <summary>Opens the page; returns false if the address is not set yet.</summary>
        public static bool Open(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Application.OpenURL(url);
            return true;
        }
    }
}
