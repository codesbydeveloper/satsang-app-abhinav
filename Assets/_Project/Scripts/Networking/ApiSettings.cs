using System;
using SatsangSpark.Core;
using UnityEngine;

namespace SatsangSpark.Networking
{
    public enum ApiEnvironment { Development, Staging, Production }

    /// <summary>
    /// Server addresses per environment. The asset lives in Assets/_Project/Settings/Resources so it can be loaded at
    /// runtime. The selected environment applies to the editor and development builds; release builds always use
    /// Production, and only over https (no cleartext). BuildChecks stops a release build without an https Production URL.
    /// </summary>
    [CreateAssetMenu(fileName = "ApiSettings", menuName = "Satsang Spark/API Settings")]
    public class ApiSettings : ScriptableObject
    {
        public const string ResourcePath = "ApiSettings";

        [Tooltip("Editor and development builds only. Release builds always use Production.")]
        public ApiEnvironment environment = ApiEnvironment.Development;

        [Tooltip("Android emulator: http://10.0.2.2:3000/api/v1")]
        public string developmentUrl = "http://localhost:3000/api/v1";
        public string stagingUrl = "";
        public string productionUrl = "";

        public string BaseUrl => UrlFor(BuildMode.IsRelease);

        /// <summary>The environment a build talks to: release builds always Production.</summary>
        public static ApiEnvironment EnvironmentFor(ApiEnvironment selected, bool releaseBuild) =>
            releaseBuild ? ApiEnvironment.Production : selected;

        public static bool IsHttps(string url) =>
            !string.IsNullOrWhiteSpace(url) && url.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        public string UrlFor(bool releaseBuild)
        {
            var env = EnvironmentFor(environment, releaseBuild);
            var url = env switch
            {
                ApiEnvironment.Staging => stagingUrl,
                ApiEnvironment.Production => productionUrl,
                _ => developmentUrl,
            };
            if (string.IsNullOrWhiteSpace(url))
                throw new InvalidOperationException($"ApiSettings: no URL set for {env}.");
            if (releaseBuild && !IsHttps(url))
                throw new InvalidOperationException("ApiSettings: release builds need an https Production URL.");
            return url.Trim().TrimEnd('/');
        }

        void OnValidate()
        {
            if (!string.IsNullOrEmpty(stagingUrl) && !IsHttps(stagingUrl)) Debug.LogWarning("ApiSettings: Staging URL should use https.", this);
            if (!string.IsNullOrEmpty(productionUrl) && !IsHttps(productionUrl)) Debug.LogWarning("ApiSettings: Production URL must use https.", this);
        }
    }
}
