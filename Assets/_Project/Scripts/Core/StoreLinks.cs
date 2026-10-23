using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>Store pages for the "Please update" button.</summary>
    public static class StoreLinks
    {
        /// <param name="appStoreId">Numeric Apple ID from App Store Connect; empty until the app is created there.</param>
        public static string For(RuntimePlatform platform, string bundleId, string appStoreId)
        {
            if (platform == RuntimePlatform.IPhonePlayer)
                return string.IsNullOrWhiteSpace(appStoreId) ? null : $"https://apps.apple.com/app/id{appStoreId.Trim()}";
            return string.IsNullOrWhiteSpace(bundleId) ? null : $"https://play.google.com/store/apps/details?id={bundleId}";
        }
    }
}
