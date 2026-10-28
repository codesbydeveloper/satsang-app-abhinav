using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SatsangSpark.Networking;
using UnityEditor;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// What a release build (no "Development Build") must satisfy, and the tracking services that stay off in every
    /// build (contract Section 4: no analytics, ads or tracking). Pure functions: BuildChecks runs them before each
    /// player build and SecurityTests runs them on the project.
    /// </summary>
    public static class ReleaseChecks
    {
        public const string ApiSettingsPath = "Assets/_Project/Settings/Resources/ApiSettings.asset";
        public const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";

        const BuildOptions DebugOptions = BuildOptions.AllowDebugging | BuildOptions.ConnectWithProfiler |
                                          BuildOptions.EnableDeepProfilingSupport | BuildOptions.ConnectToHost |
                                          BuildOptions.WaitForPlayerConnection;

        /// <summary>Problems that stop a release build (empty for development builds: they keep today's behaviour).</summary>
        public static List<string> ReleaseProblems(BuildOptions options, ApiSettings api, InsecureHttpOption http, IEnumerable<string> enabledScenes)
        {
            var problems = new List<string>();
            if ((options & BuildOptions.Development) != 0) return problems;

            if ((options & DebugOptions) != 0)
                problems.Add($"Debug options without Development Build: {options & DebugOptions}. Untick Script Debugging / Autoconnect Profiler / Deep Profiling.");
            if (http == InsecureHttpOption.AlwaysAllowed)
                problems.Add("Player Settings > Allow downloads over HTTP is 'Always allowed'. Set it to 'Allowed in development builds' (release builds: https only).");
            if (api == null)
                problems.Add($"{ApiSettingsPath} not found.");
            else if (!ApiSettings.IsHttps(api.productionUrl))
                problems.Add($"The Production URL in {ApiSettingsPath} is empty or not https. Release builds always use Production over https.");
            var scenes = enabledScenes?.ToList() ?? new List<string>();
            if (scenes.Count != 1 || scenes[0] != BootScenePath)
                problems.Add($"Release builds contain {BootScenePath} only (GujaratiTest and other test scenes unticked); now: {string.Join(", ", scenes)}.");
            return problems;
        }

        /// <summary>Unity services that collect data. Each must be 0 in ProjectSettings/UnityConnectSettings.asset.</summary>
        static readonly (string Section, string Key, string Name)[] TrackingSettings =
        {
            ("UnityConnectSettings", "m_Enabled", "Unity Services"),
            ("UnityAnalyticsSettings", "m_Enabled", "Unity Analytics"),
            ("UnityAdsSettings", "m_Enabled", "Unity Ads"),
            ("PerformanceReportingSettings", "m_Enabled", "Performance Reporting"),
            ("CrashReportingSettings", "m_EnableCloudDiagnosticsReporting", "Cloud Diagnostics"),
            ("InsightsSettings", "m_Enabled", "Unity Insights"),
            ("InsightsSettings", "m_EngineDiagnosticsEnabled", "Engine Diagnostics"),
        };

        /// <summary>The tracking services switched on in UnityConnectSettings.asset (empty = all off).</summary>
        public static List<string> TrackingProblems(string unityConnectSettingsYaml)
        {
            var on = new List<string>();
            string section = null;
            foreach (var raw in (unityConnectSettingsYaml ?? "").Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                var m = Regex.Match(line, @"^( *)(\w+):\s*(.*)$");
                if (!m.Success) continue;
                int indent = m.Groups[1].Value.Length;
                string key = m.Groups[2].Value, value = m.Groups[3].Value.Trim();
                if (indent == 0) { section = key; continue; }
                if (indent == 2 && value.Length == 0) { section = key; continue; }
                var owner = indent == 2 ? "UnityConnectSettings" : section;
                foreach (var t in TrackingSettings)
                    if (t.Section == owner && t.Key == key && value != "0") on.Add($"{t.Name} is on ({owner}.{key}: {value})");
            }
            return on;
        }

        /// <summary>Packages that collect analytics, show ads or report crashes to a third party: never in this app.</summary>
        static readonly string[] TrackingPackagePrefixes =
        {
            "com.unity.analytics", "com.unity.services.analytics", "com.unity.modules.unityanalytics", "com.unity.ads",
            "com.unity.services.levelplay", "com.unity.services.cloud-diagnostics",
            "com.unity.services.mediation", "com.google.firebase", "com.google.ads",
            "com.facebook", "com.appsflyer", "com.adjust", "com.gameanalytics", "com.onesignal", "io.sentry",
        };

        /// <summary>Tracking packages named in Packages/manifest.json or packages-lock.json (empty = none).</summary>
        public static List<string> TrackingPackages(string packagesJson)
        {
            var found = new List<string>();
            foreach (Match m in Regex.Matches(packagesJson ?? "", "\"([a-z0-9][a-z0-9._-]+)\"\\s*:"))
            {
                var name = m.Groups[1].Value;
                if (TrackingPackagePrefixes.Any(p => name == p || name.StartsWith(p + ".") || name.StartsWith(p + "-")) && !found.Contains(name))
                    found.Add(name);
            }
            return found;
        }
    }
}
