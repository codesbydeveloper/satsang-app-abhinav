using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Path selection, client change of 16 Nov 2026 (references "SANATAN CARD" / "SATSANG CARD"): two large stacked
    /// cards built in UI Toolkit (Om glyph, Tilak Chandlo drawn in code), new texts in en + gu (gu: needs client
    /// review), "Start" greyed until a path is chosen; the same cards on every screen with a path choice.
    /// </summary>
    public class PathCards16NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        static readonly string[] ScreensWithPathCards = { "Mode", "ProfileSetup", "ExploreSetup", "AddChild", "EditChild" };

        [TestCaseSource(nameof(ScreensWithPathCards))]
        public void EveryScreen_SamePathCards(string screen)
        {
            var tree = Resources.Load<VisualTreeAsset>("Screens/" + screen);
            Assert.IsNotNull(tree, screen);
            var root = tree.Instantiate();
            var list = root.Q(className: "path-list");
            Assert.IsNotNull(list, screen + ": stacked path list (never side-by-side tiles)");
            Assert.IsTrue(root.Query(className: "choice-list").ToList().All(l => l.Q<Button>("choice-sanatan") == null),
                screen + ": no old choice-list path cards left");
            foreach (var path in new[] { UserSettings.Sanatan, UserSettings.Satsang })
            {
                var card = list.Q<Button>("choice-" + path);
                Assert.IsNotNull(card, $"{screen}: {path}");
                Assert.IsTrue(card.ClassListContains("choice-card"), "selection glow + tick like the other choice cards");
                Assert.IsTrue(card.ClassListContains(PathArt.CardModifier(path)));
                Assert.IsNotNull(card.Q(className: PathArt.IconModifier(path)), "icon slot");
                var texts = card.Query<Label>().ToList().Select(l => l.text).ToList();
                CollectionAssert.AreEqual(new[] { "#" + PathTexts.TitleKey(path), "#" + PathTexts.Line2Key(path), "#" + PathTexts.Line3Key(path) }, texts);
                Assert.IsTrue(card.Children().Last().ClassListContains("choice-card__radio"), "the tick is the last child");
            }
        }

        [Test]
        public void Decorations_DrawTheIcons_OmAndTilakChandlo()
        {
            // The drawn card is the fallback when the client's picture is missing (20 Nov 2026: PathCardImage).
            var load = PathCardImage.Load;
            PathCardImage.Load = _ => null;
            try { DrawnFallback(); }
            finally { PathCardImage.Load = load; }
        }

        static void DrawnFallback()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/Mode").Instantiate();
            PathArt.Apply(root);
            var sanatan = root.Q<Button>("choice-sanatan");
            var satsang = root.Q<Button>("choice-satsang");
            Assert.IsNotNull(sanatan.Q<OmIcon>(), "Sanatan: Om");
            Assert.IsNull(sanatan.Q<TilakChandloIcon>());
            Assert.IsNotNull(satsang.Q<TilakChandloIcon>(), "Satsang: Tilak Chandlo");
            Assert.IsNull(satsang.Q<OmIcon>());
            Assert.AreEqual("ૐ", sanatan.Q<OmIcon>().GlyphLabel.text, "ૐ (U+0AD0)");
            Assert.AreSame(PathArt.SanatanFill, sanatan.style.backgroundImage.value.texture, "gradient fill, not a picture");
            Assert.AreSame(PathArt.SatsangFill, satsang.style.backgroundImage.value.texture);
            Assert.IsNotNull(sanatan.Q<PathCardWaves>());
            Assert.IsFalse(sanatan.ClassListContains(PathCardImage.ImageClass), "no picture: the drawn content shows");

            PathArt.Apply(root);   // applied twice (screen re-decorated): still one icon each
            Assert.AreEqual(1, sanatan.Query<PathIcon>().ToList().Count);
        }

        [Test]
        public void Icons_AreReusableElements()
        {
            Assert.AreEqual(UserSettings.Satsang, new PathIcon(UserSettings.Satsang).Path);
            Assert.AreEqual(UserSettings.Sanatan, new PathIcon("anything else").Path);
            Assert.IsNotNull(new PathIcon(UserSettings.Sanatan).Q<OmIcon>());
            StringAssert.Contains("NotoSansGujarati-Bold", Rule(Source("UI/Styles/Theme.uss"), ".om-icon__glyph"), "Noto Sans Gujarati");
        }

        [TestCase(96f)]
        [TestCase(48f)]
        public void TilakChandlo_U_WithTheDotBetweenItsArms(float size)
        {
            var c = new Vector2(size / 2f, size / 2f);
            var (left, right, top, arms, stroke) = TilakChandloIcon.Shape(c, size);
            Assert.Less(left, c.x);
            Assert.Greater(right, c.x);
            Assert.Greater(arms, top, "straight arms, then the round bottom");
            float gap = (right - left) - stroke;   // between the inner edges of the arms
            Assert.Greater(gap, 0f);
            float radius = gap * 0.36f;
            Assert.Less(radius * 2f, gap, "the chandlo fits between the arms");
            float bottom = arms + (right - left) / 2f + stroke / 2f;
            Assert.LessOrEqual(bottom, size, "inside the icon");
            Assert.GreaterOrEqual(top, 0f);
        }

        [Test]
        public void Texts_EnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("Sanatan", en["mode.sanatan"]);
            Assert.AreEqual("Hinduism", en["mode.sanatan_line2"]);
            Assert.AreEqual("Games • Puzzles • Quizzes & More", en["mode.sanatan_line3"]);
            Assert.AreEqual("Satsang", en["mode.satsang"]);
            Assert.AreEqual("Swaminarayan", en["mode.satsang_line2"]);
            Assert.AreEqual("Sabhas • Games • Puzzles & More", en["mode.satsang_line3"]);
            Assert.AreEqual("સનાતન", gu["mode.sanatan"]);
            Assert.AreEqual("હિન્દુ ધર્મ", gu["mode.sanatan_line2"]);
            Assert.AreEqual("રમતો • પઝલ • ક્વિઝ અને વધુ", gu["mode.sanatan_line3"]);
            Assert.AreEqual("સત્સંગ", gu["mode.satsang"]);
            Assert.AreEqual("સ્વામિનારાયણ", gu["mode.satsang_line2"]);
            Assert.AreEqual("સભાઓ • રમતો • પઝલ અને વધુ", gu["mode.satsang_line3"]);
            Assert.AreEqual("You can change this later in Settings.", en["mode.subtitle"]);
            Assert.AreEqual("Start", en["mode.start"]);
            Assert.IsTrue(gu.ContainsKey("mode.start"));
            Assert.IsFalse(en.ContainsKey("mode.sanatan_desc") || gu.ContainsKey("mode.satsang_desc"), "old texts removed");

            foreach (var key in PathTexts.NeedsClientReview)
                Assert.IsTrue(en.ContainsKey(key) && gu.ContainsKey(key), key + ": listed as needing client review");
            CollectionAssert.IsSubsetOf(new[] { "mode.sanatan_line2", "mode.satsang_line3" }, PathTexts.NeedsClientReview);
        }

        [Test]
        public void Gujarati_NeverCut_CardsGrow()
        {
            var theme = Source("UI/Styles/Theme.uss");
            var card = Rule(theme, ".path-list > .unity-button.choice-card.path-card");
            StringAssert.Contains("min-height: 140px", card, "a minimum, never a fixed height");
            StringAssert.DoesNotContain("max-height", card);
            foreach (var selector in new[] { ".path-list .path-card__title", ".path-list .path-card__line2", ".path-list .path-card__line3" })
            {
                var rule = Rule(theme, selector);
                StringAssert.Contains("white-space: normal", rule, selector);
                StringAssert.DoesNotContain("overflow: hidden", rule, selector);
                StringAssert.DoesNotContain("ellipsis", rule, selector);
            }
        }

        [Test]
        public void Selected_OrangeBorderGlowAndTick()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("border-color: var(--color-brand-orange)",
                Rule(theme, ".path-list > .unity-button.choice-card.path-card.choice-card--selected"));
            StringAssert.Contains("background-color: var(--color-brand-orange)", Rule(theme, ".path-list .path-card.choice-card--selected .path-card__tick"));
            StringAssert.Contains("PathArt.Apply(root);", Source("Scripts/UI/Art/Decorations.cs"));
        }

        [Test]
        public void PathScreen_StartAtTheBottom_GreyUntilChosen()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/Mode").Instantiate();
            var start = root.Q<Button>("continue-button");
            Assert.AreEqual("#mode.start", start.text);
            Assert.IsTrue(start.ClassListContains("btn--start"));
            Assert.IsNull(start.GetFirstAncestorOfType<ScrollView>(), "outside the scroll view: always at the bottom");
            var disabled = Rule(Source("UI/Styles/Theme.uss"), ".unity-button.btn.btn--start:disabled");
            StringAssert.Contains("background-color: #8A93A8", disabled, "grey until a path is chosen");
            StringAssert.Contains("opacity: 1", disabled);
            var code = Source("Scripts/UI/Screens/ModeScreen.cs");
            StringAssert.Contains("continueButton.SetEnabled(choices.Selected != null);", code);
            StringAssert.Contains("choices.Changed += _ => continueButton.SetEnabled(true);", code);
        }
    }
}
