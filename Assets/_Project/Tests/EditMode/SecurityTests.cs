using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Editor;
using SatsangSpark.Networking;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace SatsangSpark.Tests
{
    /// <summary>Part 9: secure token storage, privacy audit (logs, tracking, plugins) and release-build safety.</summary>
    public class SecurityTests
    {
        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        static string Scripts => Path.Combine(Application.dataPath, "_Project/Scripts");
        static string EditorScripts => Path.Combine(Application.dataPath, "_Project/Editor");

        // ---- TokenStore with a fake secure store ----

        [Test]
        public void TokenStore_SavesAndLoadsTheRefreshToken_InSecureStorage()
        {
            var secure = new MemorySecureStore();
            var tokens = new SecureTokenStore(secure) { AccessToken = "access-1", RefreshToken = "refresh-1" };
            Assert.AreEqual("refresh-1", secure.Get(SecureTokenStore.RefreshKey));

            var restarted = new SecureTokenStore(secure);
            Assert.AreEqual("refresh-1", restarted.RefreshToken, "the session survives a restart");
            Assert.IsNull(restarted.AccessToken, "the access token is kept in memory only");
            Assert.IsFalse(secure.Values.ContainsValue("access-1"), "the access token is never stored");
        }

        [Test]
        public void TokenStore_ClearRemovesEverything()
        {
            var secure = new MemorySecureStore();
            var tokens = new SecureTokenStore(secure) { AccessToken = "a", RefreshToken = "r" };
            tokens.Clear();
            Assert.IsNull(tokens.AccessToken);
            Assert.IsNull(tokens.RefreshToken);
            Assert.AreEqual(0, secure.Values.Count);
            Assert.IsNull(new SecureTokenStore(secure).RefreshToken);
        }

        [Test]
        public void TokenStore_MovesAnOldPlayerPrefsToken_OnceAndDeletesIt()
        {
            var plain = new MemoryStore();
            plain.Set(SecureTokenStore.RefreshKey, "old-refresh");
            var secure = new MemorySecureStore();

            var tokens = new SecureTokenStore(secure, plain);
            Assert.AreEqual("old-refresh", tokens.RefreshToken);
            Assert.AreEqual("old-refresh", secure.Get(SecureTokenStore.RefreshKey));
            Assert.IsNull(plain.Get(SecureTokenStore.RefreshKey), "the plain copy is deleted");

            tokens.RefreshToken = "rotated";
            Assert.AreEqual("rotated", new SecureTokenStore(secure, plain).RefreshToken, "migration runs once: a rotated token is not overwritten");
        }

        [Test]
        public void TokenStore_Migration_NeverOverwritesANewerSecureToken()
        {
            var plain = new MemoryStore();
            plain.Set(SecureTokenStore.RefreshKey, "stale");
            var secure = new MemorySecureStore();
            secure.Set(SecureTokenStore.RefreshKey, "current");
            Assert.AreEqual("current", new SecureTokenStore(secure, plain).RefreshToken);
            Assert.IsNull(plain.Get(SecureTokenStore.RefreshKey));
        }

        [Test]
        public void TokenStore_WhenSecureStorageFails_NothingStaysInPlainText()
        {
            var plain = new MemoryStore();
            plain.Set(SecureTokenStore.RefreshKey, "old-refresh");
            var secure = new MemorySecureStore { Fails = true };
            var tokens = new SecureTokenStore(secure, plain);
            Assert.IsNull(plain.Get(SecureTokenStore.RefreshKey), "dropped rather than left in PlayerPrefs");
            Assert.IsNull(tokens.RefreshToken, "the user simply logs in again");

            tokens.RefreshToken = "new";
            Assert.AreEqual("new", tokens.RefreshToken, "kept in memory for this session");
            Assert.AreEqual(0, secure.Values.Count);
            Assert.AreEqual(0, plain.Values.Count);
        }

        [Test]
        public void NewInstall_WipesALeftOverKeychainSession_Once()
        {
            var plain = new MemoryStore();
            var secure = new MemorySecureStore();
            secure.Set(SecureTokenStore.RefreshKey, "from-a-deleted-install");   // iOS keeps Keychain items after uninstall
            SecureStorage.ResetIfNewInstall(secure, plain);
            Assert.AreEqual(0, secure.Values.Count);
            Assert.IsNotNull(plain.Get(SecureStorage.InstallMarkerKey));

            secure.Set(SecureTokenStore.RefreshKey, "this-install");
            SecureStorage.ResetIfNewInstall(secure, plain);
            Assert.AreEqual("this-install", secure.Get(SecureTokenStore.RefreshKey), "only the first start of an install wipes");
        }

        [Test]
        public void UpgradeFromAnOlderBuild_KeepsTheSession()
        {
            // An install from before Part 9: no marker yet, token in plain PlayerPrefs. Reset runs first, then migration.
            var plain = new MemoryStore();
            plain.Set(SecureTokenStore.RefreshKey, "old-refresh");
            var secure = new MemorySecureStore();
            SecureStorage.ResetIfNewInstall(secure, plain);
            Assert.AreEqual("old-refresh", new SecureTokenStore(secure, plain).RefreshToken);
            Assert.IsNull(plain.Get(SecureTokenStore.RefreshKey));
        }

        [Test]
        public void QueuedDailyTime_MovesToSecureStorage_AndIsClearedWithTheSession()
        {
            var plain = new MemoryStore();
            plain.Set(ActivityTracker.StoreKey, "[{\"profileId\":5,\"at\":\"2026-10-28T12:00:00Z\",\"seconds\":60}]");
            var secure = new MemorySecureStore();
            SecureStorage.MoveFromPlain(secure, plain, ActivityTracker.StoreKey);
            Assert.IsNull(plain.Get(ActivityTracker.StoreKey));

            var tracker = new ActivityTracker(new SecureKeyValueStore(secure), _ => System.Threading.Tasks.Task.CompletedTask);
            Assert.AreEqual(1, tracker.PendingFor(5), "queued beats survive the move");

            var tokens = new SecureTokenStore(secure) { AccessToken = "a", RefreshToken = "r" };
            var auth = new AuthService(new ApiClient(tokens));
            auth.SessionForgotten += tracker.Clear;   // as AppServices does
            auth.ForgetSession();                     // log out, account deleted, "already deleted"
            Assert.AreEqual(0, secure.Values.Count, "nothing of the session stays in secure storage");
            Assert.IsNull(tokens.AccessToken);
        }

        [Test]
        public void SecureStorage_KnowsEveryKeyItHolds()
        {
            CollectionAssert.AreEquivalent(new[] { SecureTokenStore.RefreshKey, ActivityTracker.StoreKey, InstallId.Key, LoginMemory.EmailKey }, SecureStorage.Keys);
        }

        [Test]
        public void PlayerPrefs_UsedOnlyByThePlainStoreAndTheDevFallback()
        {
            var allowed = new[] { "KeyValueStore.cs", "SecureStore.cs" };
            foreach (var file in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            {
                if (allowed.Contains(Path.GetFileName(file))) continue;
                var use = PlayerPrefsAccess.Match(WithoutCommentsAndStrings(File.ReadAllText(file)));
                Assert.IsFalse(use.Success, $"{Path.GetFileName(file)} uses '{use.Value}': use IKeyValueStore (device choices) or ISecureStore (secrets)");
            }
            StringAssert.DoesNotContain("PlayerPrefsTokenStore", File.ReadAllText(Path.Combine(Scripts, "Core/AppBootstrap.cs")));

            // The scan sees real calls (also fully qualified or spaced), not the word in comments or messages.
            Assert.IsTrue(PlayerPrefsAccess.IsMatch(WithoutCommentsAndStrings("var t = UnityEngine.PlayerPrefs .GetString(\"ss_refresh\");")));
            Assert.IsFalse(PlayerPrefsAccess.IsMatch(WithoutCommentsAndStrings(
                "/// never in plain PlayerPrefs.\n// PlayerPrefs.SetString\n/* PlayerPrefs.Save */ Log(\"not in PlayerPrefs.\"); var s = new PlayerPrefsStore();")));
        }

        /// <summary>Any access to Unity's PlayerPrefs API (PlayerPrefsStore, the plain store's class name, is not one).</summary>
        static readonly Regex PlayerPrefsAccess = new Regex(@"\bPlayerPrefs\s*\.\s*\w+");

        static string WithoutCommentsAndStrings(string source)
        {
            var code = Regex.Replace(source, @"@?\$?""(?:[^""\\]|\\.)*""", "\"\"");    // string text is not code
            code = Regex.Replace(code, @"/\*[\s\S]*?\*/", " ");
            return Regex.Replace(code, @"//[^\n]*", "");
        }

        [Test]
        public void PlainDeviceStorage_NeverHoldsSecretsOrPersonalData()
        {
            var risky = new Regex(@"(PlayerPrefs\.Set\w*|\bstore\.Set|\bplain\.Set|\bprefs\.Set)\(.*(token|refresh|dob|birth|email|password|pin|code|account|username)", RegexOptions.IgnoreCase);
            foreach (var file in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            foreach (var line in File.ReadAllLines(file))
                Assert.IsFalse(risky.IsMatch(line), $"{Path.GetFileName(file)} may keep personal data in plain storage: {line.Trim()}");
        }

        // ---- Privacy audit: logs ----

        static readonly Regex LogCall = new Regex(@"(Debug\.Log\w*|Debug\.unityLogger\.Log\w*|BootLog\.(Step|Problem)|(?<![\w.])print|Console\.Write\w*)\s*\(");

        /// <summary>Values that must never reach a log (identifiers inside a log call, not the fixed words of its message).</summary>
        static readonly Regex Sensitive = new Regex(
            @"password|\bpin\w*|\w*Pin\b|\bdob\w*|birth|e-?mail|token|refresh|secret|verif|otp|(?<![.\w])code\w*|\.Value\b|\.text\b|\brequest\b|\bbody\b|\bvalue\b|credential|\bphone|nickname",
            RegexOptions.IgnoreCase);

        [Test]
        public void NoLogCall_PrintsDobPinPasswordCodeEmailOrToken()
        {
            var files = Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(EditorScripts, "*.cs", SearchOption.AllDirectories));
            int calls = 0;
            foreach (var file in files)
            foreach (var call in LogCalls(File.ReadAllLines(file)))
            {
                calls++;
                var code = CodeOnly(call);
                var hit = Sensitive.Match(code);
                Assert.IsFalse(hit.Success, $"{Path.GetFileName(file)} may log '{hit.Value}': {call.Trim()}");
            }
            Assert.Greater(calls, 20, "the scan found the log calls");
        }

        [Test]
        public void LogScan_CatchesARiskyCall()
        {
            var lines = new[] { "BootLog.Step($\"Signed in as {account.email} \" +", "    $\"with {tokens.RefreshToken}\");" };
            var call = LogCalls(lines).Single();
            Assert.IsTrue(Sensitive.IsMatch(CodeOnly(call)));
            Assert.IsFalse(Sensitive.IsMatch(CodeOnly("Debug.LogWarning($\"Wrong password ({e.Status} {e.Code})\");")),
                "fixed message words and error codes are fine");
        }

        [Test]
        public void NativePlugins_DoNotLog()
        {
            foreach (var file in NativePluginFiles())
            {
                var text = File.ReadAllText(file);
                foreach (var log in new[] { "Log.", "NSLog", "printf", "System.out" })
                    StringAssert.DoesNotContain(log, text, Path.GetFileName(file));
            }
        }

        /// <summary>Each log statement, joined across lines (it ends at a line ending in ';', '{' or '}').</summary>
        static IEnumerable<string> LogCalls(string[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                var m = LogCall.Match(lines[i]);
                if (!m.Success || lines[i].TrimStart().StartsWith("//") || lines[i].TrimStart().StartsWith("///")) continue;
                var call = lines[i].Substring(m.Index);
                int j = i;
                while (!EndsStatement(lines[j]) && j + 1 < lines.Length) call += "\n" + lines[++j];
                yield return call;
            }
        }

        static bool EndsStatement(string line)
        {
            var t = Regex.Replace(line, @"//.*$", "").TrimEnd();
            return t.EndsWith(";") || t.EndsWith("{") || t.EndsWith("}");
        }

        /// <summary>The call with string literals removed; the holes of interpolated strings are kept (they are values).</summary>
        static string CodeOnly(string call)
        {
            var code = Regex.Replace(call, @"(\$?)""((?:[^""\\]|\\.)*)""", m =>
                m.Groups[1].Value == "$"
                    ? " " + string.Join(" ", Regex.Matches(m.Groups[2].Value, @"\{([^{}]*)\}").Cast<Match>().Select(x => x.Groups[1].Value)) + " "
                    : " ");
            return Regex.Replace(code, @"//[^\n]*", "");
        }

        // ---- Privacy audit: no analytics, ads or tracking ----

        [Test]
        public void UnityServices_AnalyticsDiagnosticsAndAds_AreOff()
        {
            var yaml = File.ReadAllText(Path.Combine(ProjectRoot, "ProjectSettings/UnityConnectSettings.asset"));
            CollectionAssert.IsEmpty(ReleaseChecks.TrackingProblems(yaml));
        }

        [Test]
        public void TrackingCheck_FlagsAServiceSwitchedOn()
        {
            const string yaml = "UnityConnectSettings:\n  m_Enabled: 0\n  CrashReportingSettings:\n    m_EnableCloudDiagnosticsReporting: 1\n" +
                                "  UnityAnalyticsSettings:\n    m_Enabled: 1\n  UnityPurchasingSettings:\n    m_Enabled: 1\n";
            var problems = ReleaseChecks.TrackingProblems(yaml);
            Assert.AreEqual(2, problems.Count, string.Join("; ", problems));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Cloud Diagnostics")));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Unity Analytics")));
        }

        [Test]
        public void Packages_IncludeNoAnalyticsAdsOrTracking()
        {
            foreach (var file in new[] { "Packages/manifest.json", "Packages/packages-lock.json" })
            {
                var path = Path.Combine(ProjectRoot, file);
                if (File.Exists(path)) CollectionAssert.IsEmpty(ReleaseChecks.TrackingPackages(File.ReadAllText(path)), file);
            }
            CollectionAssert.AreEqual(new[] { "com.unity.services.analytics", "com.google.firebase.analytics" },
                ReleaseChecks.TrackingPackages("{ \"com.unity.inputsystem\": \"1.20.1\", \"com.unity.services.analytics\": \"6.0.0\", " +
                                               "\"com.google.firebase.analytics\": \"12.0.0\", \"com.unity.modules.adaptiveperformance\": \"1.0.0\" }"));
        }

        /// <summary>Every native plugin in the project (reviewed in Part 9). A new one must be reviewed and listed here.</summary>
        static readonly string[] KnownNativePlugins =
        {
            "Assets/Plugins/Android/SatsangSecureStore.java",   // Android Keystore (our code)
            "Assets/Plugins/Android/SatsangPdfRenderer.java",   // Learn: Android's built-in PdfRenderer for the in-app PDF reader (our code)
            "Assets/Plugins/iOS/ReduceMotion.mm",               // iOS Reduce Motion (our code)
            "Assets/Plugins/iOS/SecureStore.mm",                // iOS Keychain (our code)
            "Assets/Plugins/iOS/PhotoSaver.mm",                 // iOS: save a downloaded Shangar to Photos (our code, Dress Up 2.5B)
            "Assets/Plugins/iOS/SatsangPdfPages.mm",            // iOS: Apple's PDFKit for the in-app PDF reader; local files only (our code)
            // Android 8–9: FileProvider (androidx.core) for cache/shangars only, to share a downloaded Shangar (our code)
            "Assets/Plugins/Android/SatsangShare.androidlib/src/org/loyadham/satsangspark/share/SatsangShareProvider.java",
        };

        static IEnumerable<string> NativePluginFiles()
        {
            var native = new Regex(@"\.(java|kt|m|mm|c|cpp|h|swift|aar|jar|so|a|dll|framework|xcframework|bundle|androidlib)$", RegexOptions.IgnoreCase);
            return Directory.GetFiles(Application.dataPath, "*", SearchOption.AllDirectories)
                .Where(f => native.IsMatch(f) && !f.Replace('\\', '/').Contains("/_Recovery/"));
        }

        [Test]
        public void NativePlugins_AreOnlyTheReviewedOnes()
        {
            var found = NativePluginFiles().Select(f => "Assets" + f.Substring(Application.dataPath.Length).Replace('\\', '/')).ToList();
            CollectionAssert.AreEquivalent(KnownNativePlugins, found);
        }

        // ---- Release-build safety ----

        [Test]
        public void ReleaseBuilds_AlwaysUseProductionOverHttps()
        {
            var s = ScriptableObject.CreateInstance<ApiSettings>();
            try
            {
                s.environment = ApiEnvironment.Development;
                s.developmentUrl = "http://127.0.0.1:3000/api/v1";
                s.productionUrl = "https://api.example/api/v1/";
                Assert.AreEqual("http://127.0.0.1:3000/api/v1", s.UrlFor(releaseBuild: false), "development builds keep the selected environment");
                Assert.AreEqual("https://api.example/api/v1", s.UrlFor(releaseBuild: true));
                Assert.AreEqual(ApiEnvironment.Production, ApiSettings.EnvironmentFor(ApiEnvironment.Staging, releaseBuild: true));

                s.productionUrl = "http://api.example/api/v1";
                Assert.Throws<InvalidOperationException>(() => s.UrlFor(releaseBuild: true), "no cleartext in release builds");
            }
            finally { Object.DestroyImmediate(s); }
        }

        [Test]
        public void ApiSettingsAsset_HasNoHttpStagingOrProductionUrl()
        {
            var s = AssetDatabase.LoadAssetAtPath<ApiSettings>(ReleaseChecks.ApiSettingsPath);
            Assert.IsNotNull(s);
            foreach (var url in new[] { s.stagingUrl, s.productionUrl })
                Assert.IsTrue(string.IsNullOrWhiteSpace(url) || ApiSettings.IsHttps(url), $"must be https: {url}");
        }

        [Test]
        public void PlayerSettings_AllowHttpInDevelopmentBuildsOnly()
        {
            Assert.AreEqual(InsecureHttpOption.DevelopmentOnly, PlayerSettings.insecureHttpOption);
        }

        [Test]
        public void ReleaseChecks_StopUnsafeReleaseBuilds()
        {
            var s = ScriptableObject.CreateInstance<ApiSettings>();
            try
            {
                var boot = new[] { ReleaseChecks.BootScenePath };
                s.productionUrl = "https://api.example/api/v1";
                CollectionAssert.IsEmpty(ReleaseChecks.ReleaseProblems(BuildOptions.None, s, InsecureHttpOption.DevelopmentOnly, boot));

                Assert.AreEqual(1, ReleaseChecks.ReleaseProblems(BuildOptions.AllowDebugging, s, InsecureHttpOption.DevelopmentOnly, boot).Count);
                Assert.AreEqual(1, ReleaseChecks.ReleaseProblems(BuildOptions.None, s, InsecureHttpOption.AlwaysAllowed, boot).Count);
                Assert.AreEqual(1, ReleaseChecks.ReleaseProblems(BuildOptions.None, s, InsecureHttpOption.DevelopmentOnly,
                    new[] { ReleaseChecks.BootScenePath, "Assets/_Project/Scenes/GujaratiTest.unity" }).Count);

                s.productionUrl = "http://api.example/api/v1";
                Assert.AreEqual(1, ReleaseChecks.ReleaseProblems(BuildOptions.None, s, InsecureHttpOption.DevelopmentOnly, boot).Count);
                s.productionUrl = "";
                Assert.AreEqual(1, ReleaseChecks.ReleaseProblems(BuildOptions.None, s, InsecureHttpOption.DevelopmentOnly, boot).Count);

                CollectionAssert.IsEmpty(ReleaseChecks.ReleaseProblems(BuildOptions.Development | BuildOptions.AllowDebugging, s,
                    InsecureHttpOption.DevelopmentOnly, new[] { "x.unity" }), "development builds keep today's behaviour");
            }
            finally { Object.DestroyImmediate(s); }
        }

        [Test]
        public void DevOnlyElements_AreRemovedInReleaseBuilds()
        {
            var parent = new VisualElement();
            var preview = new Button();
            parent.Add(preview);
            BuildMode.DevOnly(preview, releaseBuild: false);
            Assert.AreEqual(parent, preview.parent);
            BuildMode.DevOnly(preview, releaseBuild: true);
            Assert.IsNull(preview.parent, "not just hidden: it cannot be tapped");
        }

        [Test]
        public void DeveloperScreens_AreReachableOnlyThroughDevOnly()
        {
            foreach (var file in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file) == "UiPreviewScreen.cs") continue;   // its own "push another" button
                foreach (var line in File.ReadAllLines(file))
                    if (line.Contains("new UiPreviewScreen("))
                        StringAssert.Contains("BuildMode.DevOnly(", line, $"{Path.GetFileName(file)}: the UI preview must be removed in release builds");
                StringAssert.DoesNotContain("GujaratiTextTest", File.ReadAllText(file).Replace("class GujaratiTextTest", ""),
                    $"{Path.GetFileName(file)}: the Gujarati test stays out of the app");
            }
        }

        [Test]
        public void BootLog_IsSilentOutsideDevelopmentBuilds()
        {
            var text = File.ReadAllText(Path.Combine(Scripts, "Core/BootLog.cs"));
            StringAssert.Contains("Enabled => Debug.isDebugBuild", text);
            StringAssert.Contains("if (Verbose && Enabled)", text);
            StringAssert.Contains("if (Enabled) Debug.LogWarning", text);
            StringAssert.Contains("BuildMode.ApplyLogging();", File.ReadAllText(Path.Combine(Scripts, "Core/AppBootstrap.cs")));
        }
    }
}
