using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Editor;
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
    /// Tablets and foldables in portrait (30 Dec 2026): the screens of <see cref="ScreenSizes"/>, the scale rule for large
    /// tablets, Home on one screen (7 icons, and the 5 of a child's own login), folding / unfolding with the app open, and
    /// the page layouts that are planned from the page size.
    /// </summary>
    public class TabletsFoldables30DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        /// <summary>The layout size (USS px) of a screen in dp, as the Game view shows it.</summary>
        static Vector2 LayoutOf(ScreenSizes.Size size)
        {
            float scale = UiScale.For(size.Width, size.Height, 96f, isEditor: true);
            return new Vector2(size.Width / scale, size.Height / scale);
        }

        // ---- The editor's sizes and the scale ----

        [Test]
        public void ScreenSizes_AllTheClientsScreens_EachWithAMenuItem()
        {
            var wanted = new[] { (360, 640), (412, 915), (768, 1024), (800, 1280), (834, 1194), (1024, 1366), (344, 882), (673, 841), (841, 673), (412, 1004) };
            CollectionAssert.AreEquivalent(wanted, ScreenSizes.All.Select(s => (s.Width, s.Height)));
            Assert.AreEqual(ScreenSizes.All.Count, ScreenSizes.All.Select(s => s.Label).Distinct().Count(), "one label each");
            var menus = typeof(ScreenSizes).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
                .SelectMany(m => m.GetCustomAttributes(typeof(MenuItem), false).Cast<MenuItem>()).Select(m => m.menuItem).ToList();
            foreach (var size in ScreenSizes.All)
                Assert.AreEqual(1, menus.Count(m => m.StartsWith("Satsang Spark/Dev/Screen Size/") && m.EndsWith($" {size.Width} x {size.Height}")), size.Label);
        }

        [Test]
        public void Editor_UsesTheRealGameViewSize()
        {
            foreach (var size in ScreenSizes.All)
                Assert.AreEqual(Math.Min(size.Width, size.Height), UiScale.EditorShortDp(size.Width, size.Height), 0.01f, size.Label);
            Assert.AreEqual(412f, UiScale.EditorShortDp(1080, 2400), 0.01f, "device pixels of a phone");
            Assert.AreEqual(1024f, UiScale.EditorShortDp(2048, 2732), 0.01f, "device pixels of an iPad");
            Assert.AreEqual(600f, LayoutOf(ScreenSizes.FoldOpen).x, 0.5f, "an open Fold: a small tablet, not a wide phone");
            Assert.AreEqual(360f, LayoutOf(ScreenSizes.FoldCover).x, 0.5f);
            Assert.AreEqual(412f, LayoutOf(ScreenSizes.ZFlip).x, 0.5f);
        }

        [TestCase(2048, 2732, 264f, 850f)]   // iPad 12.9"
        [TestCase(1668, 2388, 264f, 700f)]   // iPad 11"
        [TestCase(1600, 2560, 320f, 600f)]   // 800 dp Android tablet
        [TestCase(1488, 2266, 326f, 600f)]   // iPad mini
        [TestCase(1812, 2176, 374f, 600f)]   // Galaxy Fold, open
        public void Tablets_NothingIsDrawnOversized_AndTheLayoutHasRoom(int width, int height, float dpi, float leastLayout)
        {
            float scale = UiScale.For(width, height, dpi, isEditor: false), magnification = scale / (dpi / 160f);
            Assert.LessOrEqual(magnification, UiScale.MaxMagnification + 0.001f);
            Assert.GreaterOrEqual(magnification, 1f, "never smaller than on a phone");
            Assert.GreaterOrEqual(width / scale, leastLayout - 0.5f);
            Assert.LessOrEqual(width / scale, UiScale.LargestShortSide + 0.5f);
            Assert.AreEqual(scale, UiScale.For(height, width, dpi, isEditor: false), 0.0001f, "turning the device keeps the scale");
        }

        [Test]
        public void LayoutShortSide_NeverJumpsOrShrinks_AsTheScreenGrows()
        {
            float last = UiScale.LayoutShortSide(300f);
            Assert.AreEqual(UiScale.MinShortSide, last, 0.01f);
            for (float dp = 301f; dp <= 1600f; dp++)
            {
                float now = UiScale.LayoutShortSide(dp);
                Assert.GreaterOrEqual(now, last, dp + " dp");
                Assert.LessOrEqual(now - last, 1.01f, dp + " dp");
                last = now;
            }
            Assert.AreEqual(UiScale.LargestShortSide, last, 0.01f);
        }

        // ---- Home ----

        /// <summary>360 dp and 16:9: one line at full size, or a long name on two lines at the smallest one-line size.</summary>
        static float SlimLines(int lines) => lines == 1 ? HomeLayout.SlimGreetingFont : lines * HomeLayout.SlimGreetingMinFont;

        /// <summary>Home's scene for a layout size, planned like HomeScreen.LayoutPass (inside the ring: the smaller font).</summary>
        static HomeRing.Scene Home(Vector2 size, bool child, int greetingLines, out HomeRing.Input input)
        {
            float w = size.x, h = size.y, column = Math.Min(w, HomeRing.Input.DefaultMaxWidth);
            bool compact = HomeRing.CompactTopBar(w, h), slim = HomeLayout.SlimGreeting(w, h);
            float name = (compact ? HomeLayout.NameFontCompact : HomeLayout.NameFont) * HomeLayout.LineHeight;
            input = new HomeRing.Input
            {
                Width = w, Height = h, TopBottom = HomeLayout.TopBarHeight(compact, name) + HomeRing.LineBlock(w),
                BarClear = HomeScreen.BarHeightFor(Math.Min(w - 2f * HomeLayout.SidePadding, HomeRing.Input.DefaultMaxWidth)),
                GreetingHeight = (slim ? SlimLines(greetingLines) : greetingLines * 22f) * HomeLayout.LineHeight, StatusHeight = 22f, EvenlySpaced = child,
            };
            Assert.LessOrEqual(input.BarClear, h * 0.25f, "the bottom bar stays a bar");
            input.StatusWidth[(int)HomeRing.Spot.TopLeft] = 112f;
            input.StatusWidth[(int)HomeRing.Spot.TopRight] = 44f;
            if (child) input.Shown[(int)HomeRing.Spot.LowerLeft] = input.Shown[(int)HomeRing.Spot.Bottom] = false;
            var scene = HomeRing.For(input);
            if (scene.HeroAbove) return scene;
            input.GreetingHeight = (slim ? SlimLines(greetingLines) : greetingLines * 18f) * HomeLayout.LineHeight;
            return HomeRing.For(input);
        }

        static void AssertHome(HomeRing.Scene scene, HomeRing.Input input, string what)
        {
            float w = input.Width, h = input.Height;
            Assert.IsTrue(scene.Fits, what);
            Assert.AreEqual(h, scene.ContentHeight, 0.5f, what + ": one screen, no scrolling");
            Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), what + ": no overlaps, below the top bar");
            Assert.IsEmpty(HomeRing.OutsideScreen(scene, w), what + ": icons and pills inside the screen");
            Assert.IsFalse(HomeRing.CoversFlag(scene), what + ": the Mandir's flag stays visible");
            Assert.GreaterOrEqual(scene.IconSize, HomeRing.MinIconSize - 0.01f, what + ": readable icons");
            AssertFeatured(scene, what);
            Assert.AreEqual(HomeRing.ImageAspect, scene.Image.Width / scene.Image.Height, 0.0001f, what + ": never stretched");
            Assert.AreEqual(w / 2f, scene.Image.CenterX, 0.01f, what + ": centred");
            Assert.LessOrEqual(scene.Image.Width, w + 0.01f, what);
            Assert.GreaterOrEqual(scene.Image.X + 208f / 2160f * scene.Image.Width, 8f, what + ": the gold ring whole (left)");
            Assert.LessOrEqual(scene.Image.X + 1940f / 2160f * scene.Image.Width, w - 8f, what + ": the gold ring whole (right)");
            foreach (var spot in HomeRing.Spots)
            {
                var icon = scene.Icons[(int)spot];
                if (input.Shown[(int)spot]) Assert.LessOrEqual(icon.Bottom, h - input.BarClear + 0.5f, $"{what}: {spot} above the bottom bar");
                else Assert.IsTrue(icon.IsEmpty, $"{what}: {spot} hidden");
            }
        }

        /// <summary>Featured Today: the title and the Coming Soon chip each on one line inside the gold border (0.58 em per letter).</summary>
        static void AssertFeatured(HomeRing.Scene scene, string what)
        {
            const float perLetter = 0.58f;
            const string title = "Featured Today", soon = "Coming Soon";
            var card = scene.Card;
            Assert.GreaterOrEqual(card.Width, HomeRing.CardMinWidth - 0.01f, what + ": the box is wide enough");
            Assert.LessOrEqual(card.Width / card.Height, HomeRing.CardMaxAspect + 0.01f, what + ": not a flat strip");
            Assert.AreEqual(scene.Image.X + HomeRing.RingCenterX * scene.Image.Width, card.CenterX, 0.01f, what + ": centred in the ring");
            float titleFont = HomeLayout.FeaturedTitleFont(card, title.Length * perLetter), soonFont = HomeLayout.FeaturedSoonFontFor(card, soon.Length * perLetter);
            Assert.GreaterOrEqual(titleFont, 11f, what + ": the title is readable");
            Assert.GreaterOrEqual(soonFont, 10f, what + ": the chip is readable");
            Assert.LessOrEqual(title.Length * perLetter * titleFont, HomeRing.CardTextWidth(card), what + ": the title on one line");
            Assert.LessOrEqual(soon.Length * perLetter * soonFont + HomeLayout.FeaturedSoonPadding, HomeRing.CardTextWidth(card), what + ": the chip clear of the border");
            Assert.LessOrEqual(titleFont * HomeLayout.LineHeight + HomeLayout.FeaturedGap + HomeLayout.FeaturedSoonHeight, HomeRing.CardTextHeight(card) + 0.5f, what + ": both inside the height");
        }

        [Test]
        public void Home_FoldCoverAndZFlip_LargeIcons_LogoAboveTheRing([Values] bool child, [Values(1, 2)] int greetingLines)
        {
            // The labels are part of the pictures: as large as on a 412 dp phone, or larger, they read as well as there.
            float phone = HomeRing.IconForWidth(412f, 412f);
            foreach (var size in new[] { ScreenSizes.FoldCover, ScreenSizes.ZFlip })
            {
                var layout = LayoutOf(size);
                var scene = Home(layout, child, greetingLines, out _);
                Assert.GreaterOrEqual(scene.IconSize, phone - 1f, size.Label);
                Assert.GreaterOrEqual(scene.IconSize * size.Width / layout.x, 56f, size.Label + ": at least 56 dp on the real screen");
                Assert.IsTrue(scene.HeroAbove, size.Label + ": the logo and the greeting above the ring");
                Assert.AreEqual(layout.x, scene.Image.Width, 0.01f, size.Label + ": the ring uses the whole width");
            }
            foreach (var spot in HomeRing.Spots)
            {
                var small = Home(LayoutOf(ScreenSizes.SmallPhone), child, greetingLines, out var input);
                if (input.Shown[(int)spot]) Assert.GreaterOrEqual(small.Icons[(int)spot].Width, 56f, "360 x 640: " + spot);
            }
        }

        [Test]
        public void SideMargin_SmallerOnlyOnNarrowScreens()
        {
            Assert.AreEqual(HomeRing.NarrowSideMargin, HomeRing.SideMarginFor(360f), 0.01f);
            Assert.AreEqual(HomeRing.NarrowSideMargin, HomeRing.SideMarginFor(320f), 0.01f);
            Assert.AreEqual(HomeRing.SideMargin, HomeRing.SideMarginFor(412f), 0.01f);
            Assert.AreEqual(HomeRing.SideMargin, HomeRing.SideMarginFor(800f), 0.01f);
        }

        // ---- The greeting: two lines at most, clear of Featured Today ----

        const float LetterEm = 0.58f;   // an estimate of Noto Sans Bold

        static readonly string[] Greetings = { "Good Morning, Om", "Good Afternoon, Child_Two", "Good Afternoon, abcdefghijklmnopqrst" };

        /// <summary>The lines a text takes when it wraps at spaces, as UI Toolkit does it.</summary>
        static int Lines(string text, float letter, float width)
        {
            int lines = 1;
            string line = null;
            foreach (var word in text.Split(' '))
            {
                var longer = line == null ? word : line + " " + word;
                if (line != null && longer.Length * letter > width) { lines++; line = word; }
                else line = longer;
            }
            return lines;
        }

        [Test]
        public void Greeting_EverySize_TwoLinesAtMost_ClearOfFeaturedToday([Values] bool child, [Values(0, 1, 2)] int text)
        {
            var greeting = Greetings[text];
            foreach (var size in ScreenSizes.All)
            {
                var layout = LayoutOf(size);
                float column = Math.Min(layout.x, HomeRing.Input.DefaultMaxWidth);
                bool slim = HomeLayout.SlimGreeting(layout.x, layout.y);
                HomeGreetingFit.Plan For(float row, float font) => HomeGreetingFit.For(greeting, t => t.Length * LetterEm, row, font, slim);

                Home(layout, child, 1, out var input);   // the page; its greeting is planned here, like HomeScreen.LayoutPass
                var plan = For(column - 2f * HomeRing.SideMargin, 22f);
                input.GreetingHeight = plan.Height;
                var scene = HomeRing.For(input);
                if (!scene.HeroAbove) scene = HomeGreetingFit.Settle(input, scene, row => For(row, 18f), _ => 0f, out plan, out _);

                string what = $"{size.Label}, {greeting}, {(child ? 5 : 7)} icons";
                AssertHome(scene, input, what);
                float room = scene.GreetingWidth - (plan.Decorated ? HomeLayout.GreetingDecoration : HomeLayout.SlimGreetingMargins);
                int lines = Lines(greeting, LetterEm * plan.Size, room);
                Assert.LessOrEqual(lines, HomeGreetingFit.MaxLines, what);
                Assert.LessOrEqual(plan.TextWidth, room + 0.01f, what + ": the label inside its row");
                Assert.LessOrEqual(Lines(greeting, LetterEm * plan.Size, plan.TextWidth - 1f), HomeGreetingFit.MaxLines, what + ": the label's own width, a pixel lost to rounding");
                Assert.LessOrEqual(lines * plan.Size * HomeLayout.LineHeight, plan.Height + 0.1f, what + ": the row is as high as its text");
                Assert.LessOrEqual(plan.Height, scene.Greeting.Height + 0.1f, what + ": the scene kept room for it");
                Assert.GreaterOrEqual(plan.Size, 11f, what + ": readable");
                foreach (var word in greeting.Split(' ')) Assert.LessOrEqual(word.Length * LetterEm * plan.Size, room, what + ": no broken word");
                if (scene.HeroAbove || scene.HeroBeside) continue;
                Assert.GreaterOrEqual(scene.Card.Y - scene.Greeting.Bottom, HomeRing.GreetingCardGap(layout.x) - 0.1f, what + ": clear space above Featured Today");
            }
            Assert.GreaterOrEqual(HomeRing.GreetingCardGap(600f), 12f, "tablets");
        }

        [Test]
        public void Greeting_BreaksWhereItIsNarrowest_TheGoldLinesGiveWayFirst()
        {
            Assert.AreEqual(15f, HomeGreetingFit.TwoLineWidth("Good Afternoon, Child_Two", t => t.Length), 0.01f, "Good Afternoon, / Child_Two");
            Assert.AreEqual(3f, HomeGreetingFit.TwoLineWidth("Ram", t => t.Length), 0.01f, "one word: its own line");
            HomeGreetingFit.Plan For(float row) => HomeGreetingFit.For("Good Afternoon, Child_Two", t => t.Length * LetterEm, row, 18f, slim: false);
            Assert.IsTrue(For(260f).Decorated);
            Assert.AreEqual(18f, For(260f).Size, 0.01f);
            Assert.IsFalse(For(215f).Decorated, "a narrow ring: the text keeps its size, the gold lines go");
            Assert.AreEqual(18f, For(215f).Size, 0.01f);
            Assert.Less(For(150f).Size, 18f);
            Assert.AreEqual(0f, HomeGreetingFit.For(null, t => 1f, 200f, 18f, false).Height, 0.01f, "no greeting");
        }

        /// <summary>The real line breaks decide: gold lines first, then a smaller font, always an end.</summary>
        [Test]
        public void Greeting_CheckedWithItsRealLines_WiderFirst_ThenSmaller()
        {
            const float row = 221.6f, whole = row - HomeLayout.SlimGreetingMargins;   // an iPad's row inside the ring
            var narrow = new HomeGreetingFit.Plan { Size = 18f, Height = 48.6f, TextWidth = 137f, Decorated = true };
            Func<float, float, int> Real(float letter) => (size, width) => Lines(Greetings[1], letter * size, width);

            var plan = HomeGreetingFit.Checked(narrow, row, Real(0.6f));
            Assert.IsFalse(plan.Decorated, "the gold lines give way");
            Assert.AreEqual(whole, plan.TextWidth, 0.01f);
            Assert.AreEqual(18f, plan.Size, 0.01f, "the text keeps its size");
            Assert.AreEqual(2f * 18f * HomeLayout.LineHeight, plan.Height, 0.01f);

            plan = HomeGreetingFit.Checked(narrow, row, Real(0.9f));   // a much wider font than planned
            Assert.Less(plan.Size, 18f);
            Assert.AreEqual(2, Lines(Greetings[1], 0.9f * plan.Size, plan.TextWidth));

            Assert.AreEqual(137f, HomeGreetingFit.Checked(narrow, row, (_, __) => 0).TextWidth, 0.01f, "not measurable yet: unchanged");
            Assert.GreaterOrEqual(HomeGreetingFit.Checked(narrow, row, (_, __) => 3).Size, 18f * HomeGreetingFit.MinScale - 0.01f, "it always ends");
        }

        /// <summary>The real Home with the real font on the iPads.</summary>
        [UnityTest]
        public IEnumerator RealHome_IPads_GreetingOnTwoLines_AboveFeaturedToday()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati }) Loc.Load(language, Source("Localization/" + language + ".json"));
            var auth = new AuthService(new ApiClient(new MemoryTokenStore()));
            var settings = new UserSettings(new MemoryStore(), new SignedIn());
            var app = new AppServices(new ApiClient(new MemoryTokenStore()), auth, null, settings, null, null);
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                window.Show();
                var host = new VisualElement();
                host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Styles/Theme.uss"));
                host.style.position = Position.Absolute;
                window.rootVisualElement.Add(host);
                var screens = new ScreenManager(host, app);
                var home = new HomeScreen();
                Label greeting = null;
                foreach (var size in new[] { ScreenSizes.FoldCover, ScreenSizes.Tablet, ScreenSizes.IPad11, ScreenSizes.AndroidTablet, ScreenSizes.FoldOpen })
                {
                    var layout = LayoutOf(size);
                    if (greeting == null)
                    {
                        screens.Push(home);
                        greeting = home.Root.Q<Label>("greeting");
                    }
                    greeting.text = Greetings[1];   // the longest greeting, whatever the time is
                    host.style.width = layout.x;
                    host.style.height = layout.y;
                    double until = EditorApplication.timeSinceStartup + 0.8;
                    for (int i = 0; i < 10 || EditorApplication.timeSinceStartup < until; i++) { window.Repaint(); yield return null; }

                    float line = greeting.MeasureTextSize("Good", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
                    float all = greeting.MeasureTextSize(greeting.text, greeting.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                    Assert.LessOrEqual(all, line * HomeGreetingFit.MaxLines + 2f, size.Label + ": two lines at most");
                    var card = home.Root.Q("featured-card").worldBound;
                    if (card.yMin > greeting.worldBound.center.y)
                        Assert.GreaterOrEqual(card.yMin - greeting.worldBound.yMax, 4f, size.Label + ": clear of Featured Today");
                }
            }
            finally
            {
                window.Close();
                Loc.Reset();
            }
        }

        // ---- The top pills on a narrow screen ----

        [Test]
        public void Pills_NarrowScreen_AllReadable_TheSparksNumberStays()
        {
            float column = LayoutOf(ScreenSizes.FoldCover).x;
            Assert.IsTrue(HomeLayout.Narrow(column));
            Assert.IsTrue(HomeLayout.Narrow(LayoutOf(ScreenSizes.SmallPhone).x));
            Assert.IsFalse(HomeLayout.Narrow(LayoutOf(ScreenSizes.ZFlip).x), "412 dp: equal thirds as before");
            float Text(string text) => text.Length * 0.58f * HomeLayout.NarrowPillFont + HomeLayout.PillIconGap;
            float soon = 4 * 0.58f * 11f + 14f + HomeLayout.PillIconGap;
            foreach (var streak in new[] { "3 Day Streak", "12 Day Streak" })
            {
                float[] needFull = { Text("1,250") + Text("Sparks"), Text("Rank") + soon, Text(streak) };
                float[] needShort = { Text("1,250"), Text("Rank"), Text(streak) };
                var full = new bool[3];
                float room = HomeLayout.NarrowPillsRoom(column, 3), scale = HomePillRow.Share(room, needFull, needShort, full);
                Assert.IsFalse(full[0], "the word Sparks hides, the number stays");
                Assert.IsTrue(full[1], "Rank with its Soon chip");
                Assert.IsTrue(full[2], streak);
                Assert.GreaterOrEqual(scale * HomeLayout.NarrowPillFont, 11.5f, streak + ": readable");
                float all = needShort[0] + needFull[1] + needFull[2], sum = 0f;
                for (int i = 0; i < 3; i++) sum += HomePillRow.Width(full[i] ? needFull[i] : needShort[i], scale, room, all, 3) + 2f * HomeLayout.NarrowPillMargin;
                Assert.AreEqual(column - 2f * HomeLayout.SidePadding, sum, 0.1f, "the row exactly, nothing cut off");
            }
            var two = new bool[2];
            Assert.AreEqual(1f, HomePillRow.Share(HomeLayout.NarrowPillsRoom(column, 2), new[] { 80f, 80f }, new[] { 40f, 35f }, two), 0.01f);
            Assert.IsTrue(two[0] && two[1], "Explore, two pills: everything fits");
            var uss = Source("UI/Resources/Screens/HomeHub.uss").Replace("\r\n", "\n");
            var rule = uss.Substring(uss.IndexOf(".home--narrow .unity-button.chip.home-pill:hover:focus {", StringComparison.Ordinal));
            rule = rule.Substring(0, rule.IndexOf('}'));
            StringAssert.Contains($"margin: 0 {HomeLayout.NarrowPillMargin}px;", rule);
            StringAssert.Contains($"padding: 0 {HomeLayout.NarrowPillPadding}px;", rule);
            StringAssert.Contains("min-width: 0;", rule);
        }

        [Test]
        public void SlimGreeting_OneLine_OrTwoWhenTheNameIsLong()
        {
            Assert.IsTrue(HomeLayout.SlimGreeting(360f, 640f));
            Assert.IsFalse(HomeLayout.SlimGreeting(360f, 800f), "tall phones: as before");
            Assert.IsFalse(HomeLayout.SlimGreeting(412f, 732f));
            Assert.AreEqual(HomeLayout.SlimGreetingFont, HomeLayout.SlimGreetingSize(150f, 186f), 0.01f);
            float shrunk = HomeLayout.SlimGreetingSize(200f, 186f);
            Assert.LessOrEqual(200f * shrunk / HomeLayout.SlimGreetingFont, 186f - HomeLayout.SlimGreetingMargins);
            Assert.GreaterOrEqual(shrunk, HomeLayout.SlimGreetingMinFont);
            Assert.AreEqual(0f, HomeLayout.SlimGreetingSize(400f, 186f), "too long for one line");
        }

        // ---- Thakorji Shangar: the three buttons at the bottom ----

        [Test]
        public void WrappedText_TheLongestWordReallyFits()
        {
            var code = Source("Scripts/UI/Art/Decorations.cs");
            StringAssert.Contains("longest * state.BaseSize / current + FitTolerance, available);", code, "no tolerance for a word in a wrapped text");
        }

        /// <summary>The real buttons laid out: every word of every text fits its line, so none breaks in the middle.</summary>
        [UnityTest]
        public IEnumerator DressingButtons_NoWordIsBroken([Values("en", "gu")] string language, [Values(360f, 412f, 520f)] float width)
        {
            Loc.Reset();
            foreach (var l in new[] { Loc.English, Loc.Gujarati }) Loc.Load(l, Source("Localization/" + l + ".json"));
            Loc.SetLanguage(language);
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                window.Show();
                var host = new VisualElement();
                host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Styles/Theme.uss"));
                host.style.position = Position.Absolute;
                host.style.width = width;
                host.style.height = 900f;
                window.rootVisualElement.Add(host);
                var page = Resources.Load<VisualTreeAsset>("Screens/Dressing").Instantiate();
                page.style.flexGrow = 1f;
                foreach (var label in page.Query<Label>().ToList())
                    if (LocBinder.IsKey(label.text)) label.text = Loc.Get(label.text.Substring(1));
                Decorations.Apply(page);
                host.Add(page);
                for (int i = 0; i < 15; i++) { window.Repaint(); yield return null; }

                foreach (var name in new[] { "previous-button", "download-button", "shorts-button" })
                {
                    var button = page.Q<Button>(name);
                    var texts = button.Query<Label>().ToList();
                    Assert.IsNotEmpty(texts, name);
                    Assert.LessOrEqual(button.worldBound.xMax, host.worldBound.xMax + 0.5f, name + ": on the screen");
                    foreach (var text in texts)
                    {
                        string what = $"{language}, {width} dp, {name}";
                        Assert.Greater(text.contentRect.width, 0f, what);
                        foreach (var word in text.text.Split(' '))
                        {
                            float needed = text.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                            Assert.LessOrEqual(needed, text.contentRect.width + 0.5f, $"{what}: \"{word}\" on one line");
                        }
                        Assert.GreaterOrEqual(text.resolvedStyle.fontSize, 8.5f, what + ": readable");
                        Assert.LessOrEqual(text.worldBound.yMax, button.worldBound.yMax + 1f, what + ": inside the button");
                    }
                }
            }
            finally
            {
                window.Close();
                Loc.Reset();
            }
        }

        [Test]
        public void Home_EverySize_OneScreen_NoOverlaps_FlagFree([Values] bool child, [Values(1, 2)] int greetingLines)
        {
            foreach (var size in ScreenSizes.All)
            {
                var scene = Home(LayoutOf(size), child, greetingLines, out var input);
                AssertHome(scene, input, $"{size.Label}, {(child ? 5 : 7)} icons, greeting {greetingLines}");
            }
        }

        [Test]
        public void Home_IPad13_AtItsRealScale_OneScreen([Values] bool child)
        {
            float scale = UiScale.For(2048, 2732, 264f, isEditor: false);
            AssertHome(Home(new Vector2(2048f / scale, 2732f / scale), child, 1, out var input), input, "iPad 12.9 inch, device");
        }

        [Test]
        public void Home_PhonesKeepTheFullWidthPicture_TabletsGetANarrowerOne()
        {
            foreach (var size in new[] { ScreenSizes.Phone, ScreenSizes.ZFlip, ScreenSizes.FoldCover, ScreenSizes.SmallPhone })
                Assert.AreEqual(LayoutOf(size).x, Home(LayoutOf(size), false, 1, out _).Image.Width, 0.01f, size.Label);
            foreach (var size in new[] { ScreenSizes.Tablet, ScreenSizes.FoldOpen, ScreenSizes.FoldOpenTurned, ScreenSizes.IPad13 })
                Assert.Less(Home(LayoutOf(size), false, 1, out _).Image.Width, LayoutOf(size).x, size.Label);
            Assert.IsTrue(Home(LayoutOf(ScreenSizes.FoldOpenTurned), false, 1, out _).HeroBeside, "wider than tall: the logo beside the ring");
            Assert.IsFalse(Home(LayoutOf(ScreenSizes.FoldOpen), false, 1, out _).HeroBeside, "portrait: centred");
        }

        [Test]
        public void HomeBackground_FillsTheSides_OnlyBesideANarrowerPicture()
        {
            var background = new HomeBackground();
            background.Place(HomeRing.Fit(600f, 800f, 420f), HomeRing.HeaderFor(600f, 150f));
            foreach (var name in new[] { "sides", "mirror" })
                Assert.AreEqual(DisplayStyle.Flex, background.Q(name).style.display.value, name + " on a tablet");
            background.Place(HomeRing.Fit(412f, 915f), HomeRing.HeaderFor(412f, 150f));
            foreach (var name in new[] { "sides", "mirror" })
                Assert.AreEqual(DisplayStyle.None, background.Q(name).style.display.value, name + " on a phone");
        }

        [Test]
        public void Explore_SignUpBanner_ShrinksOnlyInANarrowRow()
        {
            Assert.AreEqual(HomeLayout.BannerFont, HomeLayout.BannerFontFor(430f, 392f), 0.01f, "phones: as before");
            float narrow = HomeLayout.BannerFontFor(430f, 200f);
            Assert.Less(narrow, HomeLayout.BannerFont);
            Assert.GreaterOrEqual(narrow, HomeLayout.BannerMinFont);
        }

        // ---- Folding and unfolding with the app open ----

        [Test]
        public void Bootstrap_ANewScreenSize_OnlyRescales()
        {
            var code = Source("Scripts/Core/AppBootstrap.cs");
            StringAssert.Contains("&& screen == lastScreen && Screen.dpi == lastDpi) return;", code, "size and dpi: the Fold's two screens differ");
            StringAssert.Contains("if (runtimePanel != null) runtimePanel.scale = CurrentScale();", code);
        }

        [Test]
        public void Text_ShrunkOnTheCover_IsFullSizeAgainWhenThereIsRoom()
        {
            Assert.IsTrue(TextFit.HasMoreRoom(120f, 200f));
            Assert.IsFalse(TextFit.HasMoreRoom(120f, 120f), "the same box: no loop");
            Assert.IsFalse(TextFit.HasMoreRoom(120f, 90f));
            Assert.IsFalse(TextFit.HasMoreRoom(-1f, 200f), "never shrunk");
        }

        /// <summary>
        /// Texts in boxes that are as wide as the text itself (the Dressing page's buttons): the font settles, whatever the
        /// width. A layout loop would log an error, which fails the test.
        /// </summary>
        [UnityTest]
        public IEnumerator TextFit_ABoxAsWideAsItsText_Settles_AndGrowsAgain()
        {
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                window.Show();
                var screen = new VisualElement();
                screen.AddToClassList("screen");
                screen.style.position = Position.Absolute;
                window.rootVisualElement.Add(screen);
                var labels = new List<Label>();
                foreach (var text in new[] { "Download Image", "Previous Shangars", "ડાઉનલોડ કરો", "Coming soon" })
                for (float width = 40f; width <= 100f; width += 7f)
                {
                    var box = new VisualElement();
                    box.style.flexDirection = FlexDirection.Row;
                    box.style.justifyContent = Justify.Center;
                    box.style.width = Length.Percent(width / 4f);   // of 400
                    var label = new Label(text);
                    label.style.flexShrink = 1f;
                    label.style.whiteSpace = WhiteSpace.Normal;
                    label.style.marginLeft = label.style.marginRight = label.style.paddingLeft = label.style.paddingRight = 0f;
                    box.Add(label);
                    screen.Add(box);
                    labels.Add(label);
                    TextFit.Attach(label);
                }
                var full = -1f;
                foreach (float width in new[] { 400f, 330f, 2400f })
                {
                    screen.style.width = width;
                    for (int part = 0; part < 2; part++)
                    {
                        double until = EditorApplication.timeSinceStartup + 0.4;
                        for (int i = 0; i < 10 || EditorApplication.timeSinceStartup < until; i++) { window.Repaint(); yield return null; }
                        if (part == 1) break;
                        foreach (var label in labels) label.userData = label.resolvedStyle.fontSize;
                    }
                    foreach (var label in labels)
                    {
                        float now = label.resolvedStyle.fontSize;
                        full = Mathf.Max(full, now);
                        Assert.AreEqual((float)label.userData, now, 0.01f, $"{label.text}, {width}: the font no longer changes");
                    }
                }
                foreach (var label in labels) Assert.AreEqual(full, label.resolvedStyle.fontSize, 0.01f, label.text + ": full size again on a wide screen");
            }
            finally { window.Close(); }
        }

        /// <summary>The larger icons of narrow phones never make Featured Today narrower.</summary>
        [Test]
        public void Featured_KeepsItsWidth_OnNarrowPhones()
        {
            foreach (var size in new[] { new Vector2(360f, 800f), new Vector2(375f, 812f), new Vector2(393f, 873f), new Vector2(412f, 915f), LayoutOf(ScreenSizes.FoldCover) })
            {
                var scene = Home(size, child: false, greetingLines: 2, out _);
                float ring = 2f * HomeRing.RingRadiusX * scene.Image.Width;
                Assert.GreaterOrEqual(scene.Card.Width, 0.57f * ring, size.ToString());
                Assert.LessOrEqual(scene.Card.Width / scene.Card.Height, HomeRing.CardMaxAspect + 0.01f, size.ToString());
            }
        }

        /// <summary>The real Home in a panel: cover → open → turned → cover; the same screen, laid out again each time.</summary>
        [UnityTest]
        public IEnumerator RealHome_FoldAndUnfold_KeepsTheScreen_AndFitsEachTime()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati }) Loc.Load(language, Source("Localization/" + language + ".json"));
            var auth = new AuthService(new ApiClient(new MemoryTokenStore()));
            var settings = new UserSettings(new MemoryStore(), new SignedIn());
            var app = new AppServices(new ApiClient(new MemoryTokenStore()), auth, null, settings, null, null);
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                window.Show();
                var host = new VisualElement();
                host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Styles/Theme.uss"));
                host.style.position = Position.Absolute;
                window.rootVisualElement.Add(host);
                var screens = new ScreenManager(host, app);
                var home = new HomeScreen();
                var root = (VisualElement)null;
                var covers = new List<Rect>();
                foreach (var size in new[] { ScreenSizes.FoldCover, ScreenSizes.FoldOpen, ScreenSizes.FoldOpenTurned, ScreenSizes.FoldCover })
                {
                    var layout = LayoutOf(size);
                    host.style.width = layout.x;
                    host.style.height = layout.y;
                    if (root == null)
                    {
                        screens.Push(home);
                        root = home.Root;
                    }
                    double until = EditorApplication.timeSinceStartup + 0.8;   // the first fade and the layout passes
                    for (int i = 0; i < 10 || EditorApplication.timeSinceStartup < until; i++) { window.Repaint(); yield return null; }

                    Assert.AreSame(home, screens.Current, size.Label + ": the same screen");
                    Assert.AreSame(root, home.Root, size.Label + ": not built again");
                    Assert.AreEqual(1, screens.Count, size.Label);
                    var page = root.worldBound;
                    Assert.AreEqual(layout.x, page.width, 1f, size.Label);
                    var scroll = root.Q<ScrollView>("scroll");
                    Assert.LessOrEqual(scroll.contentContainer.layout.height, scroll.contentViewport.layout.height + 1f, size.Label + ": nothing scrolls");
                    foreach (var icon in HomeIcons.Ring.Where(i => ChildSession.ShowsHomeIcon(i.Name, childSession: true)))
                    {
                        var box = root.Q<Button>(icon.Name).worldBound;
                        Assert.GreaterOrEqual(box.width, HomeRing.MinIconSize - 1f, $"{size.Label}: {icon.Name} readable");
                        Assert.IsTrue(box.xMin >= page.xMin - 1f && box.xMax <= page.xMax + 1f && box.yMin >= page.yMin - 1f && box.yMax <= page.yMax + 1f,
                            $"{size.Label}: {icon.Name} at {box} on the page {page}");
                    }
                    foreach (var pill in new[] { "sparks-chip", "rank-pill", "streak-pill" }.Select(n => root.Q<Button>(n)))
                    {
                        Assert.IsTrue(pill.worldBound.xMin >= page.xMin - 1f && pill.worldBound.xMax <= page.xMax + 1f, $"{size.Label}: {pill.name} on the screen");
                        foreach (var text in pill.Query<Label>().ToList().Where(l => l.resolvedStyle.display == DisplayStyle.Flex))
                            Assert.IsTrue(text.worldBound.xMin >= pill.worldBound.xMin - 1f && text.worldBound.xMax <= pill.worldBound.xMax + 1f,
                                $"{size.Label}: the text of {pill.name} fits ({text.worldBound} in {pill.worldBound})");
                    }
                    var card = root.Q("featured-card").worldBound;
                    foreach (var text in new[] { "featured-title", "featured-status" }.Select(n => root.Q<Label>(n).worldBound))
                        Assert.IsTrue(text.xMin >= card.xMin && text.xMax <= card.xMax && text.yMin >= card.yMin && text.yMax <= card.yMax,
                            $"{size.Label}: Featured Today's text {text} inside its box {card}");
                    var tab = root.Q<Button>("nav-home").worldBound;
                    Assert.LessOrEqual(tab.yMax, page.yMax + 1f, size.Label + ": the bottom bar in place");
                    if (size.Label == ScreenSizes.FoldCover.Label) covers.Add(root.Q<Button>(HomeIcons.QuizzesName).worldBound);
                }
                Assert.AreEqual(covers[0].center.x, covers[1].center.x, 1f, "closed again: exactly as before");
                Assert.AreEqual(covers[0].center.y, covers[1].center.y, 1f);
                Assert.AreEqual(covers[0].width, covers[1].width, 1f);
            }
            finally
            {
                window.Close();
                Loc.Reset();
            }
        }

        /// <summary>A child's own session (nothing is sent to change settings).</summary>
        sealed class SignedIn : IAccountApi
        {
            public AuthResponse Current { get; } = new AuthResponse
            {
                account = new AccountView { accountType = "child" },
                profiles = new List<ProfileView> { new ProfileView { id = 12, username = "little_ram", avatarId = 3, isChild = true, mode = "satsang" } },
                activeProfileId = 12,
            };

            public System.Threading.Tasks.Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch) =>
                System.Threading.Tasks.Task.FromResult<ProfileView>(null);

            public System.Threading.Tasks.Task<AccountView> UpdateAccount(AccountPatch patch) =>
                System.Threading.Tasks.Task.FromResult(Current.account);
        }

        // ---- The other pages that are planned from the page size ----

        [Test]
        public void PuzzleGames_FitEverySize()
        {
            foreach (var size in ScreenSizes.All)
            {
                var page = LayoutOf(size);
                var words = WordSearchLayout.For(page.x, page.y);
                Assert.LessOrEqual(words.GridSide, Math.Min(page.x, WordSearchLayout.MaxGrid), size.Label);
                Assert.GreaterOrEqual(words.GridSide, 240f, size.Label + ": letters big enough to drag over");
                Assert.LessOrEqual(WordSearchLayout.Fixed + WordSearchLayout.PanelMin + words.GridSide, page.y + 1f, size.Label + ": Word Search on one page");
                foreach (var aspect in new[] { 0.75f, 1f, 1.5f })
                {
                    string what = $"{size.Label}, picture {aspect}";
                    var difference = DifferenceLayout.For(page.x, page.y, aspect);
                    Assert.LessOrEqual(DifferenceLayout.Height(difference), page.y + 1f, what + ": Guess the Difference on one page");
                    Assert.LessOrEqual(difference.PictureW, page.x, what);
                    var jigsaw = JigsawLayout.For(page.x, page.y, aspect, 4, 4);
                    Assert.LessOrEqual(JigsawLayout.Fixed + jigsaw.FieldH, page.y + 1f, what + ": Jigsaw on one page");
                    Assert.LessOrEqual(Math.Max(jigsaw.Board.W, jigsaw.Board.H), JigsawLayout.MaxBoard + 1f, what);
                    Assert.GreaterOrEqual(jigsaw.Board.X, -0.01f, what);
                    Assert.LessOrEqual(jigsaw.Board.X + jigsaw.Board.W, jigsaw.FieldW + 0.5f, what);
                }
            }
        }

        [Test]
        public void ShangarFirstPage_CardsAndTilesFitTheColumn()
        {
            foreach (var size in ScreenSizes.All)
            {
                var page = LayoutOf(size);
                float column = Math.Min(page.x, 520f) - 2f * ShringarPage.PagePad;
                Assert.LessOrEqual(2f * ShringarPage.CardSize(page.x, column) + ShringarPage.CardGap, column + 0.5f, size.Label);
                Assert.LessOrEqual(ShringarPage.SoonKeys.Length * ShringarPage.SoonTileSize(column), column + 2f * ShringarPage.PagePad + 0.5f, size.Label);
                Assert.LessOrEqual(ShringarPage.TitleWidth(page.x, page.y, column), column, size.Label);
            }
        }
    }
}
