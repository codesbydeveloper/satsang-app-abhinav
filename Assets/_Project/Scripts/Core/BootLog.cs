using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Start-up and navigation trace ("[Boot] ..." in the Console). Steps are logged in the editor and in development
    /// builds only; problems are always logged as warnings.
    /// </summary>
    public static class BootLog
    {
        public static bool Verbose { get; set; } = true;

        public static void Step(string message)
        {
            if (Verbose && Debug.isDebugBuild) Debug.Log("[Boot] " + message);
        }

        public static void Problem(string message) => Debug.LogWarning("[Boot] " + message);
    }
}
