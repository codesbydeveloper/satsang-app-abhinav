using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Text and layout fixes (24 Dec 2026): one plural helper for English and Gujarati counts (1 = singular, 0 and 2+ =
    /// plural: "1 પ્રશ્ન" / "2 પ્રશ્નો"); the Dress Up tile names (the current pictures have them drawn in, so the client is
    /// asked for copies without the name, TileLabel.Plain: then our own label, 14 dp on the coming-soon tiles, 11 dp on the
    /// Thakorji category tiles, one or two lines, inside the tile); the Gujarati Shringar subtitle wraps onto two lines with
    /// side margins, the font unchanged.
    /// </summary>
    public class TextAndTiles24DecTests
    {
        const string Json = ".json", Uss = ".uss", Cs = ".cs";
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");
        static string AssetPath(string relative) => "Assets/_Project/" + relative;

        static readonly Dictionary<string, JObject> Files = new Dictionary<string, JObject>();
        static JObject Strings(string language) =>
            Files.TryGetValue(language, out var f) ? f : Files[language] = JObject.Parse(Source("Localization/" + language + Json));

        [SetUp]
        public void SetUp()
        {
            foreach (var language in new[] { Loc.English, Loc.Gujarati }) Loc.Load(language, Source("Localization/" + language + Json));
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- 1. The plural helper ----

        [TestCase("en", "quiz.questions", "0 questions", "1 question", "2 questions")]
        [TestCase("gu", "quiz.questions", "0 પ્રશ્નો", "1 પ્રશ્ન", "2 પ્રશ્નો")]
        [TestCase("en", "learn.pages", "0 pages", "1 page", "2 pages")]
        [TestCase("gu", "learn.pages", "0 પાનાં", "1 પાનું", "2 પાનાં")]
        [TestCase("en", "sparks.count", "0 Sparks", "1 Spark", "2 Sparks")]
        [TestCase("gu", "sparks.count", "0 સ્પાર્ક્સ", "1 સ્પાર્ક", "2 સ્પાર્ક્સ")]
        [TestCase("en", "missed.removed", "0 questions removed from your list", "1 question removed from your list", "2 questions removed from your list")]
        [TestCase("gu", "missed.removed", "0 પ્રશ્નો તમારી યાદીમાંથી દૂર થયા", "1 પ્રશ્ન તમારી યાદીમાંથી દૂર થયો", "2 પ્રશ્નો તમારી યાદીમાંથી દૂર થયા")]
        [TestCase("en", "streak.milestone_left", "0 days to go", "1 day to go", "2 days to go")]
        [TestCase("gu", "pin.locked", "ઘણા પ્રયાસ થયા. 0 મિનિટ પછી ફરી પ્રયાસ કરો.", "ઘણા પ્રયાસ થયા. 1 મિનિટ પછી ફરી પ્રયાસ કરો.", "ઘણા પ્રયાસ થયા. 2 મિનિટ પછી ફરી પ્રયાસ કરો.")]
        public void Plural_ZeroOneTwo(string language, string key, string zero, string one, string two)
        {
            Loc.SetLanguage(language);
            Assert.AreEqual(zero, Loc.Count(key, 0));
            Assert.AreEqual(one, Loc.Count(key, 1));
            Assert.AreEqual(two, Loc.Count(key, 2));
            Assert.AreEqual(two.Replace("2", "1,000"), Loc.Count(key, 1000, "1,000"), "formatted numbers are passed as their own argument");
        }

        [Test]
        public void Plural_SameRuleInBothLanguages_OnlyForKeysWithASingular()
        {
            Assert.AreEqual("quiz.questions_one", Plural.Key("quiz.questions", 1));
            Assert.AreEqual("quiz.questions", Plural.Key("quiz.questions", 0), "0 takes the plural");
            Assert.AreEqual("quiz.questions", Plural.Key("quiz.questions", 2));
            Assert.AreEqual("quiz.questions", Plural.Key("quiz.questions", -1));
            Assert.AreEqual("quiz.reason_low_score", Plural.Key("quiz.reason_low_score", 1), "a key without a singular is unchanged");
            Assert.IsNull(Plural.Key(null, 1));
            Assert.IsTrue(Plural.IsOne(1));
            Assert.IsFalse(Plural.IsOne(0));
            Assert.IsFalse(Plural.IsOne(2));
        }

        [Test]
        public void Plural_EveryKey_HasItsSingular_InEnglishAndGujarati()
        {
            Assert.GreaterOrEqual(Plural.Keys.Count, 20);
            foreach (var language in new[] { "en", "gu" })
            {
                var strings = Strings(language);
                foreach (var key in Plural.Keys)
                {
                    var many = (string)strings[key];
                    var one = (string)strings[key + Plural.OneSuffix];
                    Assert.IsNotNull(many, language + ": " + key);
                    Assert.IsNotNull(one, language + ": " + key + Plural.OneSuffix);
                    Assert.AreNotEqual(many, one, language + ": the singular differs: " + key);
                    foreach (var placeholder in new[] { "{1}", "{2}" })
                        Assert.AreEqual(many.Contains(placeholder), one.Contains(placeholder), language + ": same placeholders: " + key);
                    StringAssert.Contains("1", string.Format(one, "1", "1", "1"), language + ": " + key);
                }
            }
            var en = Strings("en");
            Assert.IsNull(en["learn.page_one"], "renamed to the helper's name");
            Assert.IsNull(en["pin.wrong_one_left"], "renamed to the helper's name");
        }

        [Test]
        public void Plural_GujaratiSparksAndQuestions()
        {
            var gu = Strings("gu");
            foreach (var key in Plural.Keys)
            {
                var one = (string)gu[key + Plural.OneSuffix];
                StringAssert.DoesNotContain("પ્રશ્નો", one, key + ": 1 પ્રશ્ન");
                StringAssert.DoesNotContain("સ્પાર્ક્સમાં", one, key);
            }
            Assert.AreEqual("+1 સ્પાર્ક", string.Format((string)gu["congrats.sparks_one"], 1));
            Assert.AreEqual("{0} {1} સ્પાર્કમાં ખરીદવું છે?", (string)gu["dressup.buy_message_one"]);
        }

        [Test]
        public void Plural_UsedAtTheCountTexts_NoHandMadeOnes()
        {
            StringAssert.Contains("Loc.Count(\"quiz.questions\", item.questionCount)", Source("Scripts/UI/Screens/QuizzesScreen" + Cs));
            StringAssert.Contains("Loc.Count(MissedRules.CountKey, total)", Source("Scripts/UI/Screens/MissedQuestionsScreen" + Cs));
            var result = Source("Scripts/UI/Screens/QuizResultScreen" + Cs);
            StringAssert.Contains("Plural.Key(reward.SparksKey, result.sparksEarned)", result);
            StringAssert.Contains("Plural.Key(view.RemovedKey, view.Removed)", result);
            StringAssert.Contains("Plural.Key(\"puzzle.sparks_earned\", result.sparksEarned)", Source("Scripts/UI/Screens/PuzzleResultScreen" + Cs));
            StringAssert.Contains("Loc.Count(\"dressup.buy_message\", item.price,", Source("Scripts/UI/Screens/DressingScreen" + Cs));
            var home = Source("Scripts/UI/Screens/HomeScreen" + Cs);
            StringAssert.Contains("Plural.Key(\"home.streak_unclaimed\", s.unclaimed)", home);
            StringAssert.Contains("Plural.Key(\"streak.milestone_next\", next.sparks)", home);
            StringAssert.Contains("Plural.Key(\"learn.pages\", pageCount)", Source("Scripts/Core/Learn" + Cs));
            foreach (var file in new[] { "Scripts/Core/ParentRules" + Cs, "Scripts/Core/Home" + Cs, "Scripts/Core/Learn" + Cs })
                Assert.IsFalse(Regex.IsMatch(Source(file), "== 1 \\? \"[a-z_.]+_one\""), file + ": the helper, not a hand-made singular");
            Assert.AreEqual("streak.milestone_left_one", StreakRules.DaysLeftKey(1));
            Assert.AreEqual("learn.pages_one", LearnRules.PagesKey(1));
        }

        // ---- 2 + 4. Tile names (shown only with the client's pictures without a drawn name) ----

        [Test]
        public void TileLabels_Sizes()
        {
            float small = float.Parse(Regex.Match(Source("UI/Styles/Theme" + Uss), @"--font-small: (\d+)px;").Groups[1].Value);
            Assert.GreaterOrEqual(TileLabel.Soon.Font, small, "coming-soon tiles: at least the app's small labels");
            Assert.GreaterOrEqual(TileLabel.Soon.MinFont, small, "never shrunk below them");
            Assert.AreEqual(2, TileLabel.Soon.MaxLines);
            const float drawnCategoryName = 7f;   // the name drawn in thakorji_cat pictures on a 74 dp tile
            Assert.GreaterOrEqual(TileLabel.Category.Font, drawnCategoryName * 1.5f, "the category names: clearly bigger");
            Assert.Greater(TileLabel.Category.MinFont, drawnCategoryName);
            Assert.AreEqual(2, TileLabel.Category.MaxLines);
            Assert.AreEqual(74f, DressingPage.Tile, "the category tiles keep their size");
            Assert.AreEqual(66f, DressingPage.SmallTile);
            Assert.AreEqual("thakorji_cat_headwear_plain", TileLabel.Plain("thakorji_cat_headwear"));

            var uss = Source("UI/Resources/Screens/DressUp" + Uss);
            StringAssert.Contains("white-space: normal;", Rule(uss, ".tile-label"), "wraps at spaces");
            StringAssert.Contains("var(--color-shringar-title)", Rule(uss, ".tile-label--soon"));
            StringAssert.Contains("var(--color-dressup-maroon)", Rule(uss, ".tile-label--category"));
            var request = File.ReadAllText(Path.Combine(Application.dataPath, "..", "docs", "client-art-request-tile-names" + ".md"));
            foreach (var key in ShringarPage.SoonKeys) StringAssert.Contains("shringar_soon_" + key + "_plain", request);
            StringAssert.Contains("45 %", request);
            StringAssert.Contains("38 %", request);
        }

        [Test]
        public void TileLabels_FitFont_Rules()
        {
            // A fake text 100 dp wide on one line at 14, widest word 60, line 19 dp: wrapped height = lines × 19.
            Func<float, float> wrapped = w => (float)Math.Ceiling(100f / Math.Max(w, 60f) - 0.001f) * 19f;
            Assert.AreEqual(14f, TileLabel.FitFont(TileLabel.Soon, 72f, 40f, 14f, 60f, 19f, wrapped), "two lines of 19 fit 40");
            Assert.AreEqual(2, TileLabel.Lines(14f, 72f, 14f, 19f, wrapped));
            Assert.AreEqual(14f, TileLabel.FitFont(TileLabel.Soon, 40f, 40f, 14f, 60f, 19f, wrapped), "never below 14: the smallest font");
            // One long word, 66 dp at 11, in a 60 dp box: the font goes down in 0.5 steps until it fits (10 → 60 dp).
            Assert.AreEqual(10f, TileLabel.FitFont(TileLabel.Category, 60f, 26f, 11f, 66f, 15f, w => 15f), "a long name: a little smaller");
            Assert.AreEqual(11f, TileLabel.FitFont(TileLabel.Category, 60f, 26f, 11f, 40f, 15f, w => 15f), "a short name keeps 11");
            Assert.AreEqual(TileLabel.Category.MinFont, TileLabel.FitFont(TileLabel.Category, 20f, 26f, 11f, 66f, 15f, w => 15f),
                "nothing fits: the smallest font, never smaller");
        }

        [Test]
        public void TileLabels_Place_StartsInTheStrip_EvenAfterPixelSnapping_StaysInsideTheTile()
        {
            foreach (var spec in new[] { TileLabel.Soon, TileLabel.Category })
                foreach (var tile in new[] { 66f, 72f, 74f, 80f, 90f, 93f, 112f })
                {
                    var place = spec.Place(tile);
                    Assert.AreEqual(Mathf.Round(place.Top), place.Top, "whole dp: " + tile);
                    Assert.GreaterOrEqual(place.Top, spec.StripTop(tile) + TileLabel.SnapRoom - 0.001f,
                        $"{tile}: at or below the strip's top, also when snapped half a dp up");
                    Assert.GreaterOrEqual(place.Side, tile * spec.SideShare - 0.001f, tile + ": sides inside the frame");
                    Assert.GreaterOrEqual(place.Bottom, tile * spec.BottomShare - 0.001f, tile + ": bottom inside the frame");
                    Assert.Greater(tile - place.Top - place.Bottom, spec.Font, tile + ": still room for a line");
                }
            Assert.AreEqual(39f, TileLabel.Category.Place(66f).Top, "66 dp: the strip starts at 38.28");
            Assert.AreEqual(44f, TileLabel.Category.Place(74f).Top, "74 dp: the strip starts at 42.92");
            var code = Source("Scripts/UI/DressUp/TileLabels" + Cs);
            StringAssert.Contains("var place = spec.Place(tile);", code, "the label is placed by the rule, not in %");
            StringAssert.DoesNotContain("schedule.Execute", code);
        }

        static readonly string[] CategoryNamesEn =
            { "Upper Wear", "Lower Wear", "Headwear", "Shoes", "Earrings", "Bracelets", "Accessories", "Backgrounds", "Special Effects" };

        /// <summary>The server's Gujarati names (backend migration 025) and the app's own locked ones.</summary>
        static readonly string[] CategoryNamesGu = { "વાઘા", "નીચેના વાઘા", "મુગટ / પાઘ", "મોજડી", "કુંડળ", "કડાં", "આભૂષણ", "પૃષ્ઠભૂમિ", "ખાસ અસરો" };

        static Texture2D PlainPicture()
        {
            var t = new Texture2D(8, 8);
            t.SetPixels(Enumerable.Repeat(new Color(0.12f, 0.17f, 0.24f), 64).ToArray());
            t.Apply();
            return t;
        }

        /// <summary>18:9 and 16:9 phones of 360 dp (the narrowest: the smallest tiles) and wider ones.</summary>
        static readonly float[] PhoneWidths = { 360f, 393f, 412f };

        [UnityTest]
        public IEnumerator SoonTiles_OurLabel_14dp_OneOrTwoLines_InsideTheTile([Values("en", "gu")] string language, [Values(0, 1, 2)] int phone)
        {
            Loc.SetLanguage(language);
            float tile = ShringarPage.SoonTileSize(PhoneWidths[phone] - 2f * ShringarPage.PagePad);
            Assert.GreaterOrEqual(tile, ShringarPage.SoonTileMin);
            var plain = PlainPicture();
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                var host = Host(window);
                var tiles = new List<Button>();
                foreach (var key in ShringarPage.SoonKeys)
                {
                    var button = new Button { name = ShringarPage.SoonButton(key) };
                    button.AddToClassList("shringar-soon");
                    button.style.width = tile;
                    button.style.height = tile;
                    DressUpScreen.ShowSoonTile(button, key, null, plain);
                    host.Add(button);
                    tiles.Add(button);
                }
                yield return Settle(window, tiles[0].Q<Label>(className: TileLabels.LabelClass));
                for (int i = 0; i < tiles.Count; i++)
                {
                    var label = tiles[i].Q<Label>(className: TileLabels.LabelClass);
                    var name = Loc.Get(ShringarPage.SoonLabelKey(ShringarPage.SoonKeys[i]));
                    Assert.IsNotNull(label, name);
                    Assert.AreEqual(name, label.text, "the app language");
                    Assert.AreSame(plain, tiles[i].style.backgroundImage.value.texture, "the copy without the drawn name");
                    AssertFits(label, tiles[i], TileLabel.Soon, $"{language} {PhoneWidths[phone]}: {name}");
                }
            }
            finally
            {
                window.Close();
                UnityEngine.Object.DestroyImmediate(plain);
            }
        }

        [UnityTest]
        public IEnumerator CategoryTiles_OurLabel_Bigger_SameTiles_PictureNotCovered([Values("en", "gu")] string language, [Values(66f, 74f, 80f)] float tile)
        {
            Loc.SetLanguage(language);
            var plain = PlainPicture();
            var names = language == Loc.Gujarati ? CategoryNamesGu : CategoryNamesEn;
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                var host = Host(window);
                var tiles = new List<Button>();
                foreach (var name in names)
                {
                    var button = DressingScreen.PictureButton(new RailEntry { Key = name }, plain, name, false, false, null, null);
                    DressingScreen.ShowCategoryLabel(button, name);
                    button.style.width = tile;
                    button.style.height = tile;
                    host.Add(button);
                    tiles.Add(button);
                }
                yield return Settle(window, tiles[0].Q<Label>(className: TileLabels.LabelClass));
                foreach (var button in tiles)
                {
                    Assert.AreEqual(tile, button.layout.width, 0.5f, "the tile keeps its size");
                    Assert.AreEqual(tile, button.layout.height, 0.5f);
                    var label = button.Q<Label>(className: TileLabels.LabelClass);
                    AssertFits(label, button, TileLabel.Category, $"{language} {tile}: {label.text}");
                    float stripTop = button.worldBound.yMin + tile * (1f - TileLabel.Category.StripShare - TileLabel.Category.BottomShare);
                    Assert.GreaterOrEqual(label.worldBound.yMin, stripTop - 0.5f, "only the blank strip, never over the picture: " + label.text);
                    Assert.AreEqual(1, button.Query<Label>().ToList().Count, "one name");
                }
            }
            finally
            {
                window.Close();
                UnityEngine.Object.DestroyImmediate(plain);
            }
        }

        [Test]
        public void CurrentPictures_Unchanged_UntilTheClientsCopiesArrive()
        {
            foreach (var key in ShringarPage.SoonKeys)
            {
                var tile = new Button();
                DressUpScreen.ShowSoonTile(tile, key);
                if (DressUpArt.Picture(TileLabel.Plain(ShringarPage.SoonImage(key))) != null) continue;   // the client's copy is in
                Assert.IsNull(tile.Q<Label>(className: TileLabels.LabelClass), key + ": the drawn picture, no label of ours");
                Assert.AreSame(DressUpArt.Picture(ShringarPage.SoonImage(key)), tile.style.backgroundImage.value.texture, key);
            }
            var code = Source("Scripts/UI/Screens/DressingScreen" + Cs);
            StringAssert.Contains("var plain = pictures ? DressUpArt.Picture(TileLabel.Plain(DressingPage.CategoryImage(idolKey, entry.Key))) : null;", code);
            StringAssert.Contains("if (plain != null) ShowCategoryLabel(pictureButton, name);", code);
        }

        // ---- 3. The Gujarati subtitle wraps ----

        [Test]
        public void Subtitle_Rule_TwoBalancedLines_WithMargins_FontNeverChanged()
        {
            const float column = 344f;   // a 360 dp phone minus the page padding
            float box = column - 2f * ShringarPage.SubtitleSide;
            float room = box - 2f * ShringarPage.SubtitlePad;
            Assert.AreEqual(box, ShringarPage.SubtitleWidth(column, 100f), "a short text: one line, the full band");
            float nearEdges = room * 0.97f;   // the Gujarati line that touched both edges
            float split = ShringarPage.SubtitleWidth(column, nearEdges);
            Assert.Less(split - 2f * ShringarPage.SubtitlePad, nearEdges, "too narrow for one line: it wraps");
            Assert.GreaterOrEqual((split - 2f * ShringarPage.SubtitlePad) * 2f, nearEdges, "two lines are enough");
            Assert.LessOrEqual(ShringarPage.SubtitleWidth(column, room * 1.6f), box, "a longer one wraps inside the margins");
            Assert.GreaterOrEqual((ShringarPage.SubtitleWidth(column, room * 1.6f) - 2f * ShringarPage.SubtitlePad) * 2f, room * 1.6f);
            Assert.GreaterOrEqual(ShringarPage.SubtitleSide, 16f, "comfortable side margins");
            Assert.AreEqual(0f, ShringarPage.SubtitleWidth(0f, 100f));
            StringAssert.Contains("padding: 0 " + ShringarPage.SubtitlePad.ToString("0") + "px;",
                Rule(Source("UI/Resources/Screens/DressUp" + Uss), ".shringar-screen .dressup-hero__subtitle"), "the rule knows the band's padding");
            var code = Source("Scripts/UI/Screens/DressUpScreen" + Cs);
            StringAssert.Contains("float width = ShringarPage.SubtitleWidth(idolGrid.layout.width, oneLine);", code);
            StringAssert.DoesNotContain("subtitle.style.fontSize", code, "the font is never shrunk");
        }

        [UnityTest]
        public IEnumerator Subtitle_RealScreen_TwoLines_InBothLanguages([Values("en", "gu")] string language, [Values(640f, 720f)] float height)
        {
            Loc.SetLanguage(language);
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                var client = new ApiClient(new MemoryTokenStore());
                var auth = new AuthService(client);
                var app = new AppServices(client, auth, null, new UserSettings(new MemoryStore(), auth), null, null);
                var host = Host(window, new Vector2(360f, height));
                var screen = new DressUpScreen();
                new ScreenManager(host, app).Push(screen);
                var subtitle = screen.Root.Q<Label>("subtitle");
                yield return Settle(window, subtitle);
                for (int i = 0; i < 5; i++) { window.Repaint(); yield return null; }   // the width from the column, then its layout

                Assert.AreEqual(Loc.Get("dressup.shringar_subtitle"), subtitle.text);
                Assert.AreEqual(14f, subtitle.resolvedStyle.fontSize, 0.01f, "the font is not shrunk");
                float lineHeight = subtitle.MeasureTextSize(subtitle.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
                int lines = Mathf.RoundToInt(subtitle.contentRect.height / lineHeight);
                Assert.AreEqual(2, lines, language + ": two lines");
                var column = screen.Root.Q("idol-grid").worldBound;
                Assert.GreaterOrEqual(subtitle.worldBound.xMin - column.xMin, ShringarPage.SubtitleSide - 1f, "a margin on the left");
                Assert.GreaterOrEqual(column.xMax - subtitle.worldBound.xMax, ShringarPage.SubtitleSide - 1f, "a margin on the right");
            }
            finally { window.Close(); }
        }

        // ---- Helpers ----

        static VisualElement Host(EditorWindow window, Vector2? size = null)
        {
            window.Show();
            var host = new VisualElement();
            host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetPath("UI/Styles/Theme" + Uss)));
            host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetPath("UI/Resources/Screens/DressUp" + Uss)));
            host.style.position = Position.Absolute;
            host.style.width = size?.x ?? 412f;
            host.style.height = size?.y ?? 915f;
            if (size == null)
            {
                host.style.flexDirection = FlexDirection.Row;
                host.style.flexWrap = Wrap.Wrap;
                host.style.alignItems = Align.FlexStart;
            }
            window.rootVisualElement.Add(host);
            return host;
        }

        static IEnumerator Settle(EditorWindow window, VisualElement part)
        {
            Assert.IsNotNull(part, "the part this test waits for");
            for (int i = 0; i < 60 && !(part.layout.width > 0f); i++)
            {
                window.Repaint();
                yield return null;
            }
            for (int i = 0; i < 4; i++) { window.Repaint(); yield return null; }   // the font fit after the first layout
        }

        static void AssertFits(Label label, VisualElement tile, TileLabel.Spec spec, string what)
        {
            Assert.IsNotNull(label, what);
            float font = label.resolvedStyle.fontSize;
            Assert.GreaterOrEqual(font, spec.MinFont - 0.01f, what + ": font");
            Assert.LessOrEqual(font, spec.Font + 0.01f, what + ": font");
            var box = label.contentRect;
            Assert.LessOrEqual(TileLabels.WidestWord(label), box.width + 1f, what + ": no word is cut");
            float wrapped = TileLabels.WrappedHeight(label, box.width);
            int lines = Mathf.RoundToInt(wrapped / TileLabels.LineHeight(label));
            Assert.LessOrEqual(lines, spec.MaxLines, what + ": one or two lines");
            Assert.GreaterOrEqual(lines, 1, what);
            Assert.LessOrEqual(wrapped, box.height + 1f, what + ": every line has its room");
            var t = tile.worldBound;
            var l = label.worldBound;
            Assert.GreaterOrEqual(l.xMin, t.xMin - 0.5f, what + ": inside the tile");
            Assert.LessOrEqual(l.xMax, t.xMax + 0.5f, what + ": inside the tile");
            Assert.GreaterOrEqual(l.yMin, t.yMin - 0.5f, what + ": inside the tile");
            Assert.LessOrEqual(l.yMax, t.yMax + 0.5f, what + ": inside the tile");
        }

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf("\n" + selector + " {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }
    }
}
