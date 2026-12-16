using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;   // UnityEngine also has a Motion class

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client feedback of 16 Dec 2026 (UI only): the missing space in Gujarati counts and the Guess the Difference
    /// instruction; per-icon scales of the Gujarati Home pictures; the bigger avatar that fills its frame, the one-line
    /// username and the pills that leave the divider line free; the Daily Spin result box. The Word Search letters are in
    /// Puzzles10DecTests, the one-screen Shangar page in DressUpShringarArt14DecTests.
    /// </summary>
    public class ClientFeedback16DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();
        static Dictionary<string, string> Strings(string lang) =>
            JsonConvert.DeserializeObject<Dictionary<string, string>>(Source("Localization/" + lang + ".json"));

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf("\n" + selector + " {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        // ---- 1. Texts ----

        [Test]
        public void GujaratiCounts_HaveASpaceAfterTheNumber()
        {
            var gu = Strings("gu");
            foreach (var pair in gu)
                Assert.IsFalse(Regex.IsMatch(pair.Value, @"\{\d\}માંથી"), pair.Key + ": a space between the number and the word");
            Assert.AreEqual("5 માંથી 0 તફાવત મળ્યા", string.Format(gu["puzzle.gd_found"], 0, 5));
            Assert.AreEqual("8 માંથી 3 શબ્દ મળ્યા", string.Format(gu["puzzle.found"], 3, 8));
        }

        [Test]
        public void GuessDifference_InstructionUnderTheTitle_OneLine()
        {
            Assert.AreEqual("Tap on the bottom picture where you see a difference", Strings("en")["puzzle.gd_instruction"]);
            Assert.AreEqual("નીચેના ચિત્રમાં જ્યાં તફાવત દેખાય ત્યાં ટેપ કરો", Strings("gu")["puzzle.gd_instruction"]);
            var block = Load("Screens/GuessDifference").Q("progress-block");
            Assert.AreEqual(block.IndexOf(block.Q("panel-title")) + 1, block.IndexOf(block.Q("instruction")), "right under the title");
            StringAssert.Contains("white-space: nowrap;", Rule(Source("UI/Resources/Screens/Puzzles.uss").Replace("\r\n", "\n"), ".gd__instruction"));
        }

        // ---- 3. Gujarati Home pictures ----

        [Test]
        public void GujaratiPictures_ScaledPerIcon_GujaratiOnly()
        {
            CollectionAssert.AreEquivalent(new[] { HomeIcons.NewsName, HomeIcons.PuzzlesName, HomeIcons.DonateName, HomeIcons.DressUpTab },
                HomeIcons.GujaratiScales.Keys);
            foreach (var icon in HomeIcons.Ring.Concat(HomeIcons.Nav))
            {
                bool scaled = HomeIcons.GujaratiScales.ContainsKey(icon.Name);
                float gu = icon.ScaleIn(Loc.Gujarati, false, null);
                if (scaled) Assert.That(gu, Is.InRange(0.88f, 0.92f), icon.Name);
                else Assert.AreEqual(1f, gu, icon.Name);
                Assert.AreEqual(1f, icon.ScaleIn(Loc.English, false, null), icon.Name + ": English unchanged");
                Assert.AreEqual(1f, icon.ScaleIn(Loc.Gujarati, false, _ => false), icon.Name + ": the English picture as fallback keeps its size");
            }
            var news = HomeIcons.Ring.Single(i => i.Name == HomeIcons.NewsName);
            var picture = new VisualElement();
            HomeScreen.ShowIconPicture(picture, news, Loc.Gujarati, false);
            Assert.AreEqual(HomeIcons.GujaratiScales[HomeIcons.NewsName], picture.style.scale.value.value.x, 1e-4f);
            HomeScreen.ShowIconPicture(picture, news, Loc.English, false);
            Assert.AreEqual(StyleKeyword.Null, picture.style.scale.keyword, "back to English: full size again");
            StringAssert.Contains("Motion.TapBounce(item.Picture, item.Icon.ScaleIn(", Source("Scripts/UI/Screens/HomeScreen.cs"), "a tap never loses the scale");
        }

        // ---- 4. Home top bar ----

        [Test]
        public void Avatar_Bigger_FillsTheFrame()
        {
            Assert.AreEqual(76f * 1.2f, HomeLayout.AvatarFrame, 0.5f, "20 % bigger");
            Assert.That(HomeLayout.AvatarFrameCompact / 60f, Is.InRange(1.15f, 1.21f), "16:9: about 20 %");
            foreach (var (art, frame) in new[] { (HomeLayout.AvatarArt, HomeLayout.AvatarFrame), (HomeLayout.AvatarArtCompact, HomeLayout.AvatarFrameCompact) })
                Assert.That(art / frame, Is.InRange(0.90f, 0.93f), "over the frame's inner disc (81 %), inside its gold ring's outer edge");
            Assert.AreEqual(83f, AvatarImage.ArtSize(83f, 83f, 0f), 0.01f, "no inset on Home");
            Assert.AreEqual(90f, AvatarImage.ArtSize(100f, 100f), 0.01f, "everywhere else as before");
            StringAssert.Contains("new AvatarImage { Inset = 0f }", Source("Scripts/UI/Screens/HomeScreen.cs"));
            var uss = Source("UI/Resources/Screens/HomeHub.uss").Replace("\r\n", "\n");
            StringAssert.Contains($"width: {HomeLayout.AvatarArt}px;", Rule(uss, ".home__avatar.home-top__avatar > .avatar"));
            StringAssert.Contains($"width: {HomeLayout.AvatarArtCompact}px;", Rule(uss, ".home--compact .home__avatar.home-top__avatar > .avatar"));
        }

        [Test]
        public void Username_Bigger_OneLine_ShrinksWhenLong()
        {
            Assert.Greater(HomeLayout.NameFont, 17f, "bigger than before");
            Assert.AreEqual(HomeLayout.NameFont, HomeLayout.NameSize(false, 100f, 197f), "a short name: full size");
            float size = HomeLayout.NameSize(false, 260f, 197f);
            Assert.Less(size, HomeLayout.NameFont);
            Assert.LessOrEqual(260f * size / HomeLayout.NameFont, 197f, "a long name fits its line");
            Assert.AreEqual(HomeLayout.NameMinFont, HomeLayout.NameSize(false, 2000f, 197f), "never tiny");
            Assert.AreEqual(HomeLayout.NameFontCompact, HomeLayout.NameSize(true, 0f, 197f));
            var uss = Source("UI/Resources/Screens/HomeHub.uss").Replace("\r\n", "\n");
            var name = Rule(uss, ".home-top__name");
            StringAssert.Contains("white-space: nowrap;", name);
            StringAssert.Contains($"font-size: {HomeLayout.NameFont}px;", name);
            StringAssert.Contains($"font-size: {HomeLayout.NameFontCompact}px;", Rule(uss, ".home--compact .home-top__name"));
        }

        [Test]
        public void Pills_NeverCoverTheDividerLine_NothingElseMoves()
        {
            for (float h = 640f; h <= 960f; h += 4f)
            foreach (var w in new[] { 360f, 393f, 412f })
            {
                if (h / w < 16f / 9f - 0.001f) continue;
                string what = $"{w} x {h}";
                bool compact = HomeRing.CompactTopBar(w, h);
                float pill = compact ? HomeLayout.PillHeightCompact : HomeLayout.PillHeight;
                float natural = HomeLayout.TopBarHeight(compact, HomeLayout.NameFont * HomeLayout.LineHeight) - pill;
                float shift = HomeLayout.PillsShift(w, h, natural, pill);
                float top = natural + shift, bottom = top + pill;
                var image = HomeRing.Fit(w, h);
                float lineTop = image.Y + HomeLayout.LineTopV * image.Height, lineBottom = image.Y + HomeLayout.LineBottomV * image.Height;
                Assert.GreaterOrEqual(shift, 0f, what);
                Assert.IsTrue(bottom <= lineTop + 0.01f || top >= lineBottom - 0.01f, what + $": pills {top}–{bottom}, line {lineTop}–{lineBottom}");
                Assert.LessOrEqual(bottom + HomeRing.Gap, HomeRing.TopIconsY(w, h) + 0.01f, what + ": the ring's icons stay where they are");
            }
            Assert.AreEqual(0f, HomeLayout.PillsShift(360f, 640f, 78f, 36f), "360 x 640: already below the line");
        }

        [Test]
        public void Home_360x640_StillOneScreen()
        {
            float top = HomeLayout.TopBarHeight(true, HomeLayout.NameFontCompact * HomeLayout.LineHeight);
            foreach (var greeting in new[] { 22f * 1.35f, 2f * 22f * 1.35f })
            {
                var input = new HomeRing.Input
                {
                    Width = 360f, Height = 640f, BarClear = HomeScreen.BarHeightFor(344f), TopBottom = top, GreetingHeight = greeting, StatusHeight = 22f,
                };
                input.StatusWidth[(int)HomeRing.Spot.TopLeft] = 112f;
                var scene = HomeRing.For(input);
                Assert.IsTrue(scene.Fits);
                Assert.AreEqual(640f, scene.ContentHeight, 0.01f, "no scrolling");
                Assert.IsEmpty(HomeRing.Overlaps(scene, top));
            }
        }

        // ---- 6. Daily Spin result ----

        [Test]
        public void SpinResult_PanelTitlePill_BurstBehind()
        {
            var result = Load("Screens/DailySpin").Q("result");
            var burst = SpinWin.Dress(result);
            Assert.IsNotNull(burst);
            Assert.Less(result.IndexOf(result.Q("result-burst")), result.IndexOf(result.Q("result-panel")), "the sparkles are behind the panel");
            Assert.Less(result.IndexOf(result.Q("result-glow")), result.IndexOf(result.Q("result-panel")));
            foreach (var name in new[] { "result-panel", "result-pill", "result-title-glow" })
                Assert.IsNotNull(result.Q(name).style.backgroundImage.value.texture, name);
            Assert.IsNotNull(result.Q("result-pill").Q<Label>("result-sparks"), "the Sparks text in the gold pill");
            Assert.AreEqual(PickingMode.Ignore, burst.pickingMode);

            var uss = Source("UI/Resources/Screens/DailySpin.uss").Replace("\r\n", "\n");
            StringAssert.Contains("border-color: var(--color-festive-gold);", Rule(uss, ".spin__result-panel"));
            StringAssert.Contains($"left: -{SpinWin.GlowReach}px;", Rule(uss, ".spin__result-glow"));
            StringAssert.Contains($"left: -{SpinWin.BurstReach}px;", Rule(uss, ".spin__result-burst"));
            StringAssert.Contains($"border-radius: {SpinWin.PanelRadius}px;", Rule(uss, ".spin__result-panel"));
            StringAssert.Contains("font-size: 36px;", Rule(uss, ".spin__result-title"), "bigger than a heading (24)");
            StringAssert.Contains("--color-spin-win-title: #" + ColorUtility.ToHtmlStringRGB(AnimationConfig.SpinGoldLight), Source("UI/Styles/Theme.uss"));
        }

        [Test]
        public void SpinResult_PopsIn_SparklesStayInTheirBox()
        {
            Assert.AreEqual(0f, Motion.BackOut(0f), 1e-4f);
            Assert.AreEqual(1f, Motion.BackOut(1f), 1e-4f);
            Assert.That(Motion.BackOut(0.6f), Is.InRange(1.01f, 1.12f), "a small overshoot");
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("Motion.PopWin(result);", screen);
            StringAssert.Contains("winBurst.Play();", screen);
            var motion = Source("Scripts/UI/Motion/Motion.cs");
            var pop = motion.Substring(motion.IndexOf("public static void PopWin", StringComparison.Ordinal));
            StringAssert.Contains("if (AnimationConfig.ReduceMotion) { FadeIn(el); return; }", pop.Substring(0, 400));

            const float w = 250f + 2f * SpinWin.BurstReach, h = 140f + 2f * SpinWin.BurstReach;
            var panel = new Rect(SpinWin.BurstReach, SpinWin.BurstReach, 250f, 140f);
            for (int i = 0; i < SpinWinBurst.Count; i++)
            {
                var p = SpinWinBurst.PointAt(i, w, h);
                float s = SpinWinBurst.SizeAt(i);
                Assert.IsFalse(panel.Contains(p), i + ": beside the panel");
                Assert.IsTrue(p.x - s >= 0f && p.x + s <= w && p.y - s >= 0f && p.y + s <= h, i + ": inside the burst's box");
            }
        }
    }
}
