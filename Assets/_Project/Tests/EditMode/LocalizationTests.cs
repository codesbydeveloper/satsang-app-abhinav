using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    public class LocalizationTests
    {
        static string ProjectDir => Path.Combine(Application.dataPath, "_Project");
        static Dictionary<string, string> ReadTable(string lang) =>
            Loc.Parse(File.ReadAllText(Path.Combine(ProjectDir, "Localization", lang + ".json")));

        static readonly Regex Placeholder = new Regex(@"\{(\d+)\}");
        static readonly Regex UxmlTextAttribute = new Regex(@"\s(text|label|placeholder-text|tooltip)=""([^""]*)""");
        static readonly Regex KeyLiteral = new Regex(@"""([a-z][a-z0-9_]*(?:\.[a-z0-9_]+)+)""");
        static readonly Regex HardCodedText = new Regex(@"(\.text\s*=\s*""|new (Label|Button)\("")");

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- The string files ----

        [Test]
        public void EveryKeyExistsInEnglishAndGujarati()
        {
            var en = ReadTable(Loc.English);
            var gu = ReadTable(Loc.Gujarati);
            var missingInGu = en.Keys.Except(gu.Keys).ToArray();
            var missingInEn = gu.Keys.Except(en.Keys).ToArray();
            Assert.IsEmpty(missingInGu, "Missing in gu.json: " + string.Join(", ", missingInGu));
            Assert.IsEmpty(missingInEn, "Missing in en.json: " + string.Join(", ", missingInEn));
        }

        [TestCase("en")]
        [TestCase("gu")]
        public void NoEmptyValues(string lang)
        {
            var empty = ReadTable(lang).Where(p => string.IsNullOrWhiteSpace(p.Value)).Select(p => p.Key).ToArray();
            Assert.IsEmpty(empty, $"Empty in {lang}.json: " + string.Join(", ", empty));
        }

        [Test]
        public void PlaceholdersMatchBetweenLanguages()
        {
            var en = ReadTable(Loc.English);
            var gu = ReadTable(Loc.Gujarati);
            foreach (var key in en.Keys.Intersect(gu.Keys))
            {
                var a = Placeholder.Matches(en[key]).Select(m => m.Value).OrderBy(x => x);
                var b = Placeholder.Matches(gu[key]).Select(m => m.Value).OrderBy(x => x);
                CollectionAssert.AreEquivalent(a, b, key);
            }
        }

        [Test]
        public void GujaratiFileContainsGujaratiText()
        {
            var gu = ReadTable(Loc.Gujarati);
            Assert.IsTrue(gu["app.name"].Any(c => c >= '઀' && c <= '૿'), "app.name in gu.json should be Gujarati");
            Assert.IsFalse(gu.Values.Any(v => v.Contains('�')), "gu.json contains replacement characters (wrong encoding?)");
        }

        // ---- Every key used by the UI exists ----

        [Test]
        public void UxmlTextsAreKeysThatExist()
        {
            var en = ReadTable(Loc.English);
            var gu = ReadTable(Loc.Gujarati);
            var problems = new List<string>();
            foreach (var file in Directory.GetFiles(Path.Combine(ProjectDir, "UI"), "*.uxml", SearchOption.AllDirectories))
            foreach (Match m in UxmlTextAttribute.Matches(File.ReadAllText(file)))
            {
                var value = m.Groups[2].Value;
                if (value.Length == 0) continue;
                if (!LocBinder.IsKey(value)) problems.Add($"{Path.GetFileName(file)}: hard-coded {m.Groups[1].Value}=\"{value}\"");
                else if (!en.ContainsKey(value.Substring(1))) problems.Add($"{Path.GetFileName(file)}: unknown key {value}");
                else if (!gu.ContainsKey(value.Substring(1))) problems.Add($"{Path.GetFileName(file)}: {value} missing in gu.json");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void KeysInCodeExist_AndNoHardCodedText()
        {
            var en = ReadTable(Loc.English);
            var gu = ReadTable(Loc.Gujarati);
            var problems = new List<string>();
            foreach (var dir in new[] { "Scripts/UI", "Scripts/Core" })
            foreach (var file in Directory.GetFiles(Path.Combine(ProjectDir, dir), "*.cs", SearchOption.AllDirectories))
            {
                var code = File.ReadAllText(file);
                foreach (Match m in KeyLiteral.Matches(code))
                {
                    if (!en.ContainsKey(m.Groups[1].Value)) problems.Add($"{Path.GetFileName(file)}: unknown key \"{m.Groups[1].Value}\"");
                    else if (!gu.ContainsKey(m.Groups[1].Value)) problems.Add($"{Path.GetFileName(file)}: \"{m.Groups[1].Value}\" missing in gu.json");
                }
                if (HardCodedText.IsMatch(code)) problems.Add($"{Path.GetFileName(file)}: text set from a string literal; use Loc / SetText");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>The keys reported missing at runtime (10 Dec 2026) exist in both files: the warning came from tests
        /// that load empty tables on purpose, which no longer warn.</summary>
        [TestCase("birthday.label")]
        [TestCase("mode.satsang_line3")]
        public void ReportedKeys_ExistInBothFiles(string key)
        {
            Assert.IsTrue(ReadTable(Loc.English).ContainsKey(key), key + " in en.json");
            Assert.IsTrue(ReadTable(Loc.Gujarati).ContainsKey(key), key + " in gu.json");
        }

        [Test]
        public void Get_EmptyTables_NoMissingKeyWarning_RealTables_Warn()
        {
            Loc.Load("en", "{}");
            Loc.Load("gu", "{}");
            Assert.AreEqual("birthday.label", Loc.Get("birthday.label"), "the key itself");
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
            Loc.Load("en", "{\"a\":\"Hello\"}");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "Loc: missing key 'really.missing'.");
            Assert.AreEqual("really.missing", Loc.Get("really.missing"), "a real missing key still warns");
        }

        // ---- Loc behaviour ----

        [Test]
        public void Get_UsesCurrentLanguage_FallsBackToEnglish_ThenKey()
        {
            Loc.Load("en", "{\"a\":\"Hello\",\"b\":\"Only English\"}");
            Loc.Load("gu", "{\"a\":\"નમસ્તે\"}");
            Loc.SetLanguage("gu");
            Assert.AreEqual("નમસ્તે", Loc.Get("a"));
            Assert.AreEqual("Only English", Loc.Get("b"));
            Assert.AreEqual("missing.key", Loc.Get("missing.key"));
        }

        [Test]
        public void Get_FormatsArguments()
        {
            Loc.Load("en", "{\"v\":\"Your version: {0} Required: {1}\",\"brace\":\"a {b}\"}");
            Assert.AreEqual("Your version: 1.0 Required: 2.0", Loc.Get("v", "1.0", "2.0"));
            Assert.AreEqual("a {b}", Loc.Get("brace", 1), "bad format strings return the text unchanged");
        }

        [Test]
        public void SetLanguage_RaisesEvent_OnlyOnChange_AndIgnoresUnknown()
        {
            Loc.Load("en", "{}");
            Loc.Load("gu", "{}");
            int raised = 0;
            Loc.LanguageChanged += () => raised++;
            Loc.SetLanguage("gu");
            Loc.SetLanguage("gu");
            Loc.SetLanguage("fr");
            Assert.AreEqual(1, raised);
            Assert.AreEqual("gu", Loc.Language);
        }

        [Test]
        public void Binder_FillsKeys_AndUpdatesOnLanguageSwitch()
        {
            Loc.Load("en", "{\"t\":\"Title\",\"n\":\"Hi {0}\"}");
            Loc.Load("gu", "{\"t\":\"શીર્ષક\",\"n\":\"{0} નમસ્તે\"}");
            var root = new VisualElement();
            var title = new Label("#t");
            var plain = new Label("Satsang Spark");
            var named = new Label();
            root.Add(title);
            root.Add(plain);
            root.Add(named);

            using (var binder = new LocBinder(root))
            {
                binder.Set(named, "n", "Asha");
                Assert.AreEqual("Title", title.text);
                Assert.AreEqual("Hi Asha", named.text);
                Assert.AreEqual("Satsang Spark", plain.text, "text without # is left alone");

                Loc.SetLanguage("gu");
                Assert.AreEqual("શીર્ષક", title.text);
                Assert.AreEqual("Asha નમસ્તે", named.text);
            }

            Loc.SetLanguage("en");
            Assert.AreEqual("શીર્ષક", title.text, "a disposed binder stops listening");
        }
    }
}
