using System.IO;
using System.Linq;
using SatsangSpark.Networking;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Keeps the project's input setup correct, when the editor loads and before every player build:
    /// - Active Input Handling = "Input System Package (New)" only ("Both" is not supported on Android);
    /// - the project-wide Input Actions asset exists (without it Input System 1.20.1 fails builds with
    ///   "Destroy may not be called from edit mode");
    /// - release builds (no "Development Build"): https Production URL, no debug options, Boot scene only, and no
    ///   analytics / ads / diagnostics service or package (ReleaseChecks). Development builds only get a warning for those.
    /// </summary>
    [InitializeOnLoad]
    public class BuildChecks : IPreprocessBuildWithReport
    {
        static BuildChecks()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                AppSetup.EnsureProjectWideInputActions();
                if (!AppSetup.UsesInputSystemOnly()) AppSetup.UseInputSystemOnly();   // asks to restart Unity
            };
        }

        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!AppSetup.UsesInputSystemOnly())
                throw new BuildFailedException(
                    "Active Input Handling must be 'Input System Package (New)' (the project's single input choice; 'Both' is not " +
                    "supported on Android). Run Satsang Spark > Setup > Use Input System Only, restart Unity, then build again.");
            if (AppSetup.EnsureProjectWideInputActions() || AppSetup.AssignedThisSession)
                throw new BuildFailedException(
                    "Project-wide Input Actions were just set up (Assets/_Project/Settings/InputSystem_Actions.inputactions) and Unity is " +
                    "reloading scripts. Wait for the reload to finish, then build again.");
            if (!AppSetup.HasProjectWideUiActions())
                throw new BuildFailedException(
                    "No project-wide Input Actions with a 'UI' map. Run Satsang Spark > Setup > Create Project-wide Input Actions, then build again.");
            CheckReleaseSafety(report.summary.options);
        }

        static void CheckReleaseSafety(BuildOptions options)
        {
            var api = AssetDatabase.LoadAssetAtPath<ApiSettings>(ReleaseChecks.ApiSettingsPath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path);
            var problems = ReleaseChecks.ReleaseProblems(options, api, PlayerSettings.insecureHttpOption, scenes);
            var tracking = ReleaseChecks.TrackingProblems(ReadProjectFile("ProjectSettings/UnityConnectSettings.asset"));
            tracking.AddRange(ReleaseChecks.TrackingPackages(ReadProjectFile("Packages/manifest.json")).Select(p => "Tracking package: " + p));
            bool release = (options & BuildOptions.Development) == 0;
            if (release) problems.AddRange(tracking);
            else foreach (var t in tracking) Debug.LogWarning("Satsang Spark build: " + t + " (a release build would stop here).");
            if (ReadProjectFile("ProjectSettings/ProjectSettings.asset").Contains("submitAnalytics: 1"))
                Debug.LogWarning("Satsang Spark build: Unity hardware statistics (PlayerSettings submitAnalytics) is on; switch it off if the licence allows.");
            if (problems.Count > 0)
                throw new BuildFailedException("Release build stopped (see README > Release build):\n- " + string.Join("\n- ", problems));
        }

        static string ReadProjectFile(string path) => File.Exists(path) ? File.ReadAllText(path) : "";
    }
}
