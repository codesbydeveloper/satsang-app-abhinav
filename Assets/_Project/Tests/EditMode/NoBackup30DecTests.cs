using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using SatsangSpark.Core;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Downloads that can be downloaded again stay out of the iCloud backup (30 Dec 2026): the cache marks its folder and
    /// every finished file, on iOS only. The mark itself (Unity's Device.SetNoBackupFlag) can only be checked on a device.
    /// </summary>
    public class NoBackup30DecTests
    {
        const string Cs = ".cs";
        static string Scripts => Path.Combine(Application.dataPath, "_Project", "Scripts");

        readonly List<string> marked = new List<string>();
        Action<string> before;
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Application.temporaryCachePath, "no-backup-tests-" + Guid.NewGuid().ToString("N"));
            marked.Clear();
            before = NoBackup.Flag;
            NoBackup.Flag = path =>
            {
                Assert.IsTrue(File.Exists(path) || Directory.Exists(path), "marked only once it exists");
                marked.Add(path);
            };
        }

        [TearDown]
        public void TearDown()
        {
            NoBackup.Flag = before;
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception) { /* temp folder */ }
        }

        sealed class FakeDownloader : IPdfDownloader
        {
            public Task<bool> Download(string url, string path, Action<float> progress)
            {
                File.WriteAllBytes(path, new byte[10]);
                return Task.FromResult(true);
            }
        }

        [Test]
        public void Cache_MarksItsFolder_AndEveryFinishedFile()
        {
            var cache = new AudioFileCache(folder);
            CollectionAssert.IsEmpty(marked, "nothing there yet");
            cache.EnsureFolder();
            CollectionAssert.AreEqual(new[] { folder }, marked, "the folder as soon as it is made");

            foreach (var name in new[] { "one", "two" })
            {
                File.WriteAllBytes(cache.PartPathFor(name), new byte[5]);
                Assert.IsTrue(cache.Commit(name, 5));
            }
            CollectionAssert.AreEqual(new[] { folder, cache.PathFor("one"), cache.PathFor("two") }, marked);

            File.WriteAllBytes(cache.PartPathFor("one"), new byte[6]);
            Assert.IsTrue(cache.Commit("one", 6));
            Assert.AreEqual(2, marked.Count(p => p == cache.PathFor("one")), "a replaced file is a new file: marked again");

            int count = marked.Count;
            File.WriteAllBytes(cache.PartPathFor("half"), new byte[2]);
            Assert.IsFalse(cache.Commit("half", 5));
            Assert.AreEqual(count, marked.Count, "a half file is deleted, not marked");
        }

        [Test]
        public void Cache_FolderFromAnOlderVersion_MarkedAtTheNextStart()
        {
            Directory.CreateDirectory(folder);
            _ = new AudioFileCache(folder);
            CollectionAssert.AreEqual(new[] { folder }, marked);
        }

        [Test]
        public void DownloadedPdf_IsMarked()
        {
            var pdf = new PdfFile { id = 7, language = "en", url = "https://example.test/7", version = "v1", size = 10 };
            var path = new PdfLibrary(folder, new FakeDownloader()).Ensure(pdf).Result;
            Assert.IsNotNull(path);
            CollectionAssert.AreEqual(new[] { folder, path }, marked);
        }

        [Test]
        public void MarkFails_TheDownloadStays()
        {
            NoBackup.Flag = null;   // Android, the Editor
            var cache = new AudioFileCache(folder);
            Assert.DoesNotThrow(cache.EnsureFolder);
            File.WriteAllBytes(cache.PartPathFor("one"), new byte[5]);
            Assert.IsTrue(cache.Commit("one", 5));

            NoBackup.Flag = _ => throw new IOException();
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "NoBackup: not marked (IOException)");
            File.WriteAllBytes(cache.PartPathFor("two"), new byte[5]);
            Assert.IsTrue(cache.Commit("two", 5));
            Assert.IsTrue(cache.Has("two"));
        }

        [Test]
        public void OnlyIosHasTheCall_AndOnlyTheCacheUsesIt()
        {
            Assert.IsNull(before, "nothing in the Editor");
            var code = File.ReadAllText(Path.Combine(Scripts, "Core", "NoBackup" + Cs)).Replace("\r\n", "\n");
            StringAssert.Contains("#if UNITY_IOS && !UNITY_EDITOR\n            UnityEngine.iOS.Device.SetNoBackupFlag;\n#else\n            null;", code);
            var users = Directory.GetFiles(Scripts, "*" + Cs, SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("NoBackup.Mark(")).Select(Path.GetFileNameWithoutExtension);
            CollectionAssert.AreEqual(new[] { "Audio" }, users, "AudioFileCache only: never login data or settings");
        }

        [Test]
        public void EveryDownloadToAFile_GoesThroughTheCache()
        {
            foreach (var file in Directory.GetFiles(Scripts, "*" + Cs, SearchOption.AllDirectories))
            {
                var code = File.ReadAllText(file);
                for (int i = code.IndexOf("new DownloadHandlerFile(", StringComparison.Ordinal); i >= 0; i = code.IndexOf("new DownloadHandlerFile(", i + 1, StringComparison.Ordinal))
                {
                    var target = code.Substring(i, code.IndexOf('\n', i) - i);
                    bool pdf = Path.GetFileNameWithoutExtension(file) == "UnityPdfDownloader";   // PdfLibrary hands it the cache's path
                    Assert.IsTrue(pdf || target.Contains(".PartPathFor(name)"), Path.GetFileName(file) + ": " + target);
                }
            }
        }
    }
}
