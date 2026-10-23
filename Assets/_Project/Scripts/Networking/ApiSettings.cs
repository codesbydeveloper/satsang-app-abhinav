using System;
using UnityEngine;

namespace SatsangSpark.Networking
{
    public enum ApiEnvironment { Development, Staging, Production }

    /// <summary>
    /// Server addresses per environment. The asset lives in Assets/_Project/Settings/Resources so it can be loaded at
    /// runtime. Release builds must select Production (https).
    /// </summary>
    [CreateAssetMenu(fileName = "ApiSettings", menuName = "Satsang Spark/API Settings")]
    public class ApiSettings : ScriptableObject
    {
        public const string ResourcePath = "ApiSettings";

        public ApiEnvironment environment = ApiEnvironment.Development;

        [Tooltip("Android emulator: http://10.0.2.2:3000/api/v1")]
        public string developmentUrl = "http://localhost:3000/api/v1";
        public string stagingUrl = "";
        public string productionUrl = "";

        public string BaseUrl
        {
            get
            {
                var url = environment switch
                {
                    ApiEnvironment.Staging => stagingUrl,
                    ApiEnvironment.Production => productionUrl,
                    _ => developmentUrl,
                };
                if (string.IsNullOrWhiteSpace(url))
                    throw new InvalidOperationException($"ApiSettings: no URL set for {environment}.");
                return url.TrimEnd('/');
            }
        }

        void OnValidate()
        {
            if (!string.IsNullOrEmpty(stagingUrl) && !stagingUrl.StartsWith("https://")) Debug.LogWarning("ApiSettings: Staging URL should use https.", this);
            if (!string.IsNullOrEmpty(productionUrl) && !productionUrl.StartsWith("https://")) Debug.LogWarning("ApiSettings: Production URL must use https.", this);
        }
    }
}
