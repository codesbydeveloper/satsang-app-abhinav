using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Start-up and navigation trace ("[Boot] ..." in the Console): steps and problems are logged in the editor and in
    /// development builds only; release builds log nothing from here. Never pass personal data or secrets (SecurityTests).
    /// </summary>
    public static class BootLog
    {
        public static bool Verbose { get; set; } = true;

        public static bool Enabled => Debug.isDebugBuild;

        public static void Step(string message)
        {
            if (Verbose && Enabled) Debug.Log("[Boot] " + message);
        }

        public static void Problem(string message)
        {
            if (Enabled) Debug.LogWarning("[Boot] " + message);
        }
    }
}
