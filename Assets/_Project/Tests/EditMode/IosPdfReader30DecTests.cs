using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The in-app PDF reader on iPhone and iPad (30 Dec 2026): it is chosen there, with the same cache, last page, progress
    /// and rotation rules as on Android; only the page renderer differs (Apple's PDFKit, Plugins/iOS). These tests cover the
    /// C# side and the plugin's settings. THE NATIVE PART CAN ONLY BE TESTED ON A MAC WITH XCODE and an iPhone / iPad: it is
    /// not compiled on Windows (the checklist is in MILESTONES).
    /// </summary>
    public class IosPdfReader30DecTests
    {
        const string Cs = ".cs", Mm = ".mm";
        const RuntimePlatform IPhone = RuntimePlatform.IPhonePlayer;
        const string PluginPath = "Assets/Plugins/iOS/SatsangPdfPages" + Mm;

        static string Source(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative)).Replace("\r\n", "\n");

        static string Plugin => File.ReadAllText(Path.Combine(Application.dataPath, "Plugins", "iOS", "SatsangPdfPages" + Mm)).Replace("\r\n", "\n");

        /// <summary>The plugin without its comments.</summary>
        static string PluginCode => Regex.Replace(Plugin, @"//[^\n]*", "");

        string folder;

        [SetUp]
        public void SetUp() => folder = Path.Combine(Application.temporaryCachePath, "ios-pdf-tests-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            LearnScreen.UrlOpener = Application.OpenURL;
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception) { /* temp folder */ }
        }

        static PdfFile Pdf(string language = "en") => new PdfFile
        {
            id = 1, language = language, url = "https://example.test/media/learn/pdfs/1", version = language + "1", size = 10, pageCount = 12,
        };

        // ---- Our reader on iOS, the browser only in the Editor ----

        [Test]
        public void IPhoneAndIPad_OpenInOurReader_OnlyTheEditorOpensTheUrl()
        {
            Assert.AreEqual(PdfOpenMode.InApp, LearnRules.OpenMode(IPhone));
            Assert.AreEqual(PdfOpenMode.InApp, LearnRules.OpenMode(RuntimePlatform.Android));
            foreach (var editor in new[] { RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor })
                Assert.AreEqual(PdfOpenMode.External, LearnRules.OpenMode(editor), editor.ToString());
            Assert.AreEqual(PdfOpenMode.External, LearnRules.OpenModeHere, "here: the Editor, whatever the build target");

            var opened = new List<string>();
            LearnScreen.UrlOpener = opened.Add;
            Assert.IsFalse(LearnScreen.OpenOutside(Pdf(), LearnRules.OpenMode(IPhone)));
            CollectionAssert.IsEmpty(opened, "the browser never opens on an iPhone");
        }

        [Test]
        public void Renderer_PdfKitInAnIosPlayer_NoneInTheEditor()
        {
            Assert.IsNull(PdfPages.ForThisDevice());
            var code = Source("Scripts/UI/Learn/PdfPages" + Cs);
            StringAssert.Contains("#elif UNITY_IOS && !UNITY_EDITOR\n            return new IosPdfPages();", code);
            StringAssert.Contains("sealed class IosPdfPages : IPdfPages", code, "the interface of the Android renderer");
        }

        // ---- The same rules as on Android ----

        sealed class Downloader : IPdfDownloader
        {
            public int Calls;
            public bool Online = true;

            public Task<bool> Download(string url, string path, Action<float> progress)
            {
                Calls++;
                if (Online) File.WriteAllBytes(path, new byte[10]);
                return Task.FromResult(Online);
            }
        }

        [Test]
        public void Cache_DownloadedOnce_ThenOpensOffline()
        {
            var mode = LearnRules.OpenMode(IPhone);
            var downloader = new Downloader();
            var library = new PdfLibrary(folder, downloader);
            Assert.AreEqual("learn.needs_internet", LearnScreen.OpenProblem(library, Pdf(), mode, online: false), "the first time");
            Assert.IsNull(LearnScreen.OpenProblem(library, Pdf(), mode, online: true));

            var path = library.Ensure(Pdf()).GetAwaiter().GetResult();
            Assert.IsNotNull(path);
            downloader.Online = false;
            var restarted = new PdfLibrary(folder, downloader);
            Assert.IsNull(LearnScreen.OpenProblem(restarted, Pdf(), mode, online: false), "on the device: opens offline");
            Assert.AreEqual(path, restarted.Ensure(Pdf()).GetAwaiter().GetResult());
            Assert.AreEqual(1, downloader.Calls);
            Assert.AreEqual("learn.needs_internet", LearnScreen.OpenProblem(restarted, Pdf("gu"), mode, online: false), "the Gujarati file is its own download");
        }

        [Test]
        public void LastPage_PerProfileAndLanguage()
        {
            long viewer = 7;
            var positions = new ReadingPositions(new MemoryStore()) { Viewer = () => viewer };
            positions.Set(Pdf(), 5, 12);
            positions.Set(Pdf("gu"), 2, 12);
            Assert.AreEqual(5, positions.Get(Pdf(), 12));
            Assert.AreEqual(2, positions.Get(Pdf("gu"), 12));
            viewer = 8;
            Assert.AreEqual(0, positions.Get(Pdf(), 12), "a brother or sister starts at the first page");
        }

        /// <summary>One reader for both systems: cache, last page, progress, Sparks and quiz lock cannot differ between them.</summary>
        [Test]
        public void ReaderAndProgress_KnowNoPlatform()
        {
            foreach (var file in new[] { "Scripts/UI/Screens/PdfReaderScreen", "Scripts/UI/Screens/SabhaDetailScreen", "Scripts/Core/LearnProgress", "Scripts/Core/PdfPageFit" })
            {
                var code = Source(file + Cs);
                foreach (var word in new[] { "UNITY_ANDROID", "UNITY_IOS", "RuntimePlatform", "Application.platform" })
                    StringAssert.DoesNotContain(word, code, file);
            }
            var reader = Source("Scripts/UI/Screens/PdfReaderScreen" + Cs);
            StringAssert.Contains("App.LearnProgress?.PdfPage(pdf, current, pageCount);", reader, "every page shown is reported");
            StringAssert.Contains("App?.LearnProgress?.Flush();", reader, "and at once when the reader closes");
            StringAssert.Contains("App.Learn.TurnHint.Take(", reader, "the hint, once");
        }

        // ---- Rotation ----

        [Test]
        public void Rotation_OnAndroidAndIos_OnlyWhileTheReaderIsOpen()
        {
            Assert.IsTrue(ScreenRotation.TurnsOn(IPhone));
            Assert.IsTrue(ScreenRotation.TurnsOn(RuntimePlatform.Android));
            Assert.IsFalse(ScreenRotation.TurnsOn(RuntimePlatform.WindowsEditor));
            Assert.IsTrue(new PdfReaderScreen(Pdf(), "PDF").AllowsRotation);
            Assert.AreEqual(UIOrientation.Portrait, PlayerSettings.defaultInterfaceOrientation, "the rest of the app: portrait");
        }

        // ---- The size of a page picture ----

        [Test]
        public void WholePage_KeepsTheRatio_AndTheTextureLimit()
        {
            var slide = PdfPageFit.WholePage(new Vector2(960f, 540f), 1236);
            Assert.AreEqual(1236, slide.Width);
            Assert.AreEqual(695, slide.Height);
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), slide.OnPage, "the whole page");

            var tall = PdfPageFit.WholePage(new Vector2(100f, 1000f), 1000);
            Assert.AreEqual(LearnConfig.MaxTextureSide, tall.Height);
            Assert.AreEqual(410, tall.Width, "narrower instead of too high");

            Assert.IsTrue(PdfPageFit.WholePage(Vector2.zero, 1000).IsEmpty, "unknown page");
            Assert.IsTrue(PdfPageFit.WholePage(new Vector2(960f, 540f), 0).IsEmpty, "not laid out yet");
        }

        // ---- The plugin (read only: it is compiled by Xcode) ----

        [Test]
        public void Plugin_ApplesPdfKit_LocalFilesOnly()
        {
            var code = PluginCode;
            StringAssert.Contains("#import <PDFKit/PDFKit.h>", code);
            StringAssert.Contains("fileURLWithPath:", code);
            foreach (var word in new[] { "NSURLSession", "NSURLConnection", "URLWithString", "writeToFile", "UIPasteboard", "NSUserDefaults" })
                StringAssert.DoesNotContain(word, code, "no network, nothing stored");
            StringAssert.Contains("isLocked", code, "a PDF with a password: an error, no crash");
        }

        [Test]
        public void Plugin_AndCSharp_HaveTheSameFunctions()
        {
            const string name = @"_SatsangSpark_Pdf\w+";
            var native = Regex.Matches(PluginCode, "extern \"C\" [\\w *]+(" + name + @")\(([^)]*)\)").Cast<Match>()
                .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Split(',').Length);
            var managed = Regex.Matches(Source("Scripts/UI/Learn/PdfPages" + Cs), @"static extern \w+ (" + name + @")\(([^)]*)\)").Cast<Match>()
                .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Replace("[In, Out]", "").Split(',').Length);
            Assert.AreEqual(5, native.Count);
            CollectionAssert.AreEquivalent(native, managed, "names and number of parameters");
        }

        [Test]
        public void Plugin_ImportSettings_IosOnly()
        {
            var importer = AssetImporter.GetAtPath(PluginPath) as PluginImporter;
            Assert.IsNotNull(importer, PluginPath);
            Assert.IsTrue(importer.GetCompatibleWithPlatform(BuildTarget.iOS));
            Assert.IsFalse(importer.GetCompatibleWithAnyPlatform());
            Assert.IsFalse(importer.GetCompatibleWithEditor());
            foreach (var other in new[] { BuildTarget.Android, BuildTarget.StandaloneWindows64, BuildTarget.StandaloneOSX })
                Assert.IsFalse(importer.GetCompatibleWithPlatform(other), other.ToString());
        }

        [Test]
        public void Build_LinksPdfKit_AndNeedsIos15()
        {
            var script = Source("Editor/IosPdfKit" + Cs);
            StringAssert.Contains("[PostProcessBuild(", script);
            StringAssert.Contains("GetUnityFrameworkTargetGuid()", script, "the target the plugins are compiled in");
            StringAssert.Contains("AddFrameworkToProject(unityFramework, Framework, weak: false);", script);
            Assert.GreaterOrEqual(new Version(PlayerSettings.iOS.targetOSVersionString), new Version(15, 0));
        }
    }
}
