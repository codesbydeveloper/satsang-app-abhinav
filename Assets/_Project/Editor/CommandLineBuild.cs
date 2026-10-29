using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Android builds from the command line (Unity closed), with the same checks as the Build window (BuildChecks):
    ///   Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod SatsangSpark.Editor.CommandLineBuild.AndroidDevelopment -logFile -
    ///   ... -executeMethod SatsangSpark.Editor.CommandLineBuild.AndroidRelease
    /// Output: Builds/Android/SatsangSpark-development.apk / SatsangSpark-release.apk (git-ignored). Exit code 1 on failure.
    /// A release build needs the https Production URL (ReleaseChecks) and is unsigned unless a keystore is set up locally.
    /// </summary>
    public static class CommandLineBuild
    {
        public const string OutputFolder = "Builds/Android";

        public static void AndroidDevelopment() => BuildAndroid(development: true);

        public static void AndroidRelease() => BuildAndroid(development: false);

        static void BuildAndroid(bool development)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Directory.CreateDirectory(OutputFolder);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                locationPathName = Path.Combine(OutputFolder, development ? "SatsangSpark-development.apk" : "SatsangSpark-release.apk"),
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            EditorUserBuildSettings.buildAppBundle = false;   // an .apk to install on the test phone
            BuildReport report;
            try { report = BuildPipeline.BuildPlayer(options); }
            catch (Exception e)
            {
                Debug.LogError("CommandLineBuild: " + e.Message);
                Exit(1);
                return;
            }
            var s = report.summary;
            Debug.Log($"CommandLineBuild: {(development ? "Development" : "Release")} {s.result}, {s.totalErrors} errors, " +
                      $"{s.totalSize / (1024 * 1024)} MB, {s.totalTime:mm\\:ss} -> {s.outputPath}");
            Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        static void Exit(int code)
        {
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
