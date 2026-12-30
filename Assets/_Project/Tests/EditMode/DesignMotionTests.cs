using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;   // UnityEngine also has a Motion class

namespace SatsangSpark.Tests
{
    public class DesignMotionTests
    {
        [TearDown]
        public void TearDown()
        {
            AnimationConfig.ResetForTests();
            Loc.Reset();
        }

        // ---- Theme.uss and AnimationConfig stay in step (one source of truth per side) ----

        static Dictionary<string, string> RootVariables()
        {
            var uss = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Styles/Theme.uss"));
            var root = Regex.Match(uss, @":root\s*\{(.*?)\n\}", RegexOptions.Singleline).Groups[1].Value;
            return Regex.Matches(root, @"--([a-z0-9-]+)\s*:\s*([^;]+);")
                .Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());
        }

        [TestCase("color-bg", "Background")]
        [TestCase("color-surface", "Surface")]
        [TestCase("color-peach", "Peach")]
        [TestCase("color-primary", "Primary")]
        [TestCase("color-primary-pressed", "PrimaryPressed")]
        [TestCase("color-gold", "Gold")]
        [TestCase("color-gold-glow", "GoldGlow")]
        [TestCase("color-text", "Text")]
        [TestCase("color-text-secondary", "TextSecondary")]
        [TestCase("color-success", "Success")]
        [TestCase("color-error", "Error")]
        [TestCase("color-navy-deep", "NavyDeep")]
        [TestCase("color-navy", "Navy")]
        [TestCase("color-navy-card", "NavyCard")]
        [TestCase("color-brand-orange", "BrandOrange")]
        [TestCase("color-orange-light", "OrangeLight")]
        [TestCase("color-orange-glow", "OrangeGlow")]
        [TestCase("color-on-navy", "OnNavy")]
        [TestCase("color-on-navy-secondary", "OnNavySecondary")]
        [TestCase("color-content-bg", "ContentBackground")]
        [TestCase("color-tab-learn", "TabLearn")]
        [TestCase("color-tab-play", "TabPlay")]
        [TestCase("color-tab-puzzles", "TabPuzzles")]
        [TestCase("color-tab-quizzes", "TabQuizzes")]
        public void ThemeColours_MatchAnimationConfig(string variable, string field)
        {
            var css = RootVariables()[variable];
            var expected = (Color)typeof(AnimationConfig).GetField(field).GetValue(null);
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(expected), css.TrimStart('#').ToUpperInvariant(), variable);
        }

        [TestCase("motion-press", AnimationConfig.Press)]
        [TestCase("motion-select", AnimationConfig.Select)]
        [TestCase("motion-fade", AnimationConfig.Fade)]
        public void ThemeTimings_MatchAnimationConfig(string variable, int ms)
        {
            Assert.AreEqual(ms + "ms", RootVariables()[variable]);
        }

        [Test]
        public void ThemeValues_FollowTheSpec()
        {
            var v = RootVariables();
            Assert.AreEqual("32px", v["font-title"]);
            Assert.AreEqual("24px", v["font-heading"]);
            Assert.AreEqual("18px", v["font-body"]);
            Assert.AreEqual("14px", v["font-small"]);
            Assert.AreEqual("56px", v["button-height"]);
            Assert.AreEqual("20px", v["radius-card"]);
            Assert.AreEqual("14px", v["radius-input"]);
            Assert.AreEqual("20px", v["card-padding"]);
            // Pill buttons: radius = half the height. A huge radius (999px) makes UI Toolkit draw an ellipse.
            Assert.AreEqual(float.Parse(v["button-height"].Replace("px", "")) / 2f, float.Parse(v["radius-button"].Replace("px", "")));
            Assert.AreEqual(AnimationConfig.PressScale.ToString(System.Globalization.CultureInfo.InvariantCulture), v["motion-press-scale"]);
        }

        [Test]
        public void Glow_IsASoftGradient_NeverASolidDisc()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var v = RootVariables();
            Assert.AreEqual((AnimationConfig.LogoGlowSize * 100f).ToString(inv) + "%", v["glow-logo-size"]);
            Assert.IsFalse(v.ContainsKey("glow-logo-opacity"), "the alpha lives in the gradient itself");
            Assert.IsFalse(v.ContainsKey("color-icon-halo"), "icons get no halo disc");

            // Peak ≤ 0.30 in the centre, falling smoothly to exactly 0 at the edge, with no flat (solid) part.
            Assert.LessOrEqual(AnimationConfig.LogoHaloAlpha(0f), 0.30f);
            Assert.Greater(AnimationConfig.LogoHaloAlpha(0f), 0f);
            Assert.AreEqual(0f, AnimationConfig.LogoHaloAlpha(1f), 0.0001f);
            float previous = AnimationConfig.LogoHaloAlpha(0f);
            for (int i = 1; i <= 20; i++)
            {
                float a = AnimationConfig.LogoHaloAlpha(i / 20f);
                Assert.Less(a, previous, "strictly fading at " + (i / 20f).ToString(inv));
                Assert.Less(previous - a, 0.05f, "no visible edge (a big jump between neighbours)");
                previous = a;
            }
            Assert.Less(AnimationConfig.LogoHaloAlpha(0.95f), 0.002f, "the outer rim is fully transparent");

            var theme = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Styles/Theme.uss"));
            var glowRule = Regex.Match(theme, @"\n\.brand-glow \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("width: var(--glow-logo-size)", glowRule);
            StringAssert.DoesNotContain("background-color", glowRule, "never a solid fill");
            StringAssert.DoesNotContain("opacity", glowRule);
            var icon = Regex.Match(theme, @"\.explore-benefit__icon \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("background-color: var(--color-transparent)", icon);
            // On navy, chips are navy with a thin orange outline: a translucent orange fill blends to brown.
            StringAssert.Contains("var(--color-navy-card)", Regex.Match(theme, @"\.screen--navy \.chip\.chip--sparks \{([^}]*)\}").Groups[1].Value);
            StringAssert.Contains("var(--color-navy-card)", Regex.Match(theme, @"\.chip--explore \{([^}]*)\}").Groups[1].Value);
            StringAssert.Contains("LogoHaloAlpha", File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/UI/Art/BrandArt.cs")));
            StringAssert.DoesNotContain("IconHalo", File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/UI/Art/ShadowLayer.cs")));

            var screens = Path.Combine(Application.dataPath, "_Project/UI/Resources/Screens");
            StringAssert.DoesNotContain("icon-halo-card", File.ReadAllText(Path.Combine(screens, "Home.uxml")), "Explore Home = Home.uxml since 3 Dec 2026");
            StringAssert.DoesNotContain("brand-glow", File.ReadAllText(Path.Combine(screens, "ExploreInfo.uxml")), "no disc behind the compass");
            StringAssert.Contains("brand-glow-card", File.ReadAllText(Path.Combine(screens, "Welcome.uxml")), "the Sign Up card keeps its selection glow");
        }

        [Test]
        public void EverySparkSlot_ShowsTheLayeredLogo_FromASharpCopy()
        {
            Assert.AreEqual("logo-48", ArtLibrary.LogoArtFor(14, 14), "sparkles, tiny icons");
            Assert.AreEqual("logo-48", ArtLibrary.LogoArtFor(16, 16));
            Assert.AreEqual("logo-64", ArtLibrary.LogoArtFor(18, 18), "chips");
            Assert.AreEqual("logo-128", ArtLibrary.LogoArtFor(22, 22), "busy button badge");
            Assert.AreEqual("logo-128", ArtLibrary.LogoArtFor(28, 28), "Sign Up badge");
            Assert.AreEqual("logo-128", ArtLibrary.LogoArtFor(40, 40), "the Sparks tile on Explore Home");
            Assert.AreEqual("logo-256", ArtLibrary.LogoArtFor(64, 64), "the breathing loader");
            Assert.AreEqual("logo", ArtLibrary.LogoArtFor(128, 128), "Splash / Welcome");
            foreach (var px in ArtLibrary.LogoCopies)
            {
                float dp = px / ArtLibrary.PxPerDp - 0.01f;   // just inside the boundary (float rounding)
                Assert.AreEqual("logo-" + px, ArtLibrary.LogoArtFor(dp, dp), "never blurry: at least PxPerDp pixels per dp");
            }
            var art = Path.Combine(Application.dataPath, "_Project/UI/Resources/Art");
            foreach (var px in ArtLibrary.LogoCopies)
                StringAssert.Contains("textureShape: 1", File.ReadAllText(Path.Combine(art, $"logo-{px}.png.meta")), "2D, never a Cubemap");
            var library = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/UI/Art/ArtLibrary.cs"));
            StringAssert.Contains("if (key == SparkKey) key = LogoKey;", library, "a spark slot loads the logo");
            StringAssert.DoesNotContain("case \"spark\"", File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/UI/Art/PlaceholderArt.cs")),
                "no simple-Spark placeholder either");
        }

        [Test]
        public void Hex_ParsesRgbAndRgba()
        {
            var c = AnimationConfig.Hex("#FF8000");
            Assert.AreEqual(1f, c.r, 0.001f);
            Assert.AreEqual(128 / 255f, c.g, 0.001f);
            Assert.AreEqual(0f, c.b, 0.001f);
            Assert.AreEqual(1f, c.a, 0.001f);
            Assert.AreEqual(0f, AnimationConfig.Hex("#00000000").a);
        }

        // ---- UI scale: 1 USS px ≈ 1 dp ----

        [Test]
        public void UiScale_PhoneGetsAbout412DpWide()
        {
            float scale = UiScale.For(1080, 2408, 420f, isEditor: false);
            Assert.AreEqual(411.4f, 1080 / scale, 0.5f);
        }

        [Test]
        public void UiScale_TabletGetsMoreRoom_NotABlownUpPhone()
        {
            float scale = UiScale.For(1600, 2560, 320f, isEditor: false);   // 800 dp short side: 600, drawn 1.33 times as large
            Assert.AreEqual(UiScale.TabletShortSide, 1600 / scale, 0.5f);
            float landscape = UiScale.For(2560, 1600, 320f, isEditor: false);
            Assert.AreEqual(scale, landscape, 0.0001f, "rotation does not change the scale");
        }

        [Test]
        public void UiScale_EditorIsAPhone_AndZeroSizeIsSafe()
        {
            Assert.AreEqual(UiScale.PhoneShortSide, 1080 / UiScale.For(1080, 1920, 96f, isEditor: true), 0.5f);
            Assert.AreEqual(1f, UiScale.For(0, 0, 0f, false));
            Assert.AreEqual(UiScale.MinShortSide, 720 / UiScale.For(720, 1280, 400f, false), 0.5f, "small phones keep at least 360");
        }

        // ---- Motion: without a panel (and with reduce motion) helpers land on the end state and clean up ----

        [Test]
        public void SlideUp_And_Stagger_EndVisible_WithInlineStylesCleared()
        {
            var parent = new VisualElement();
            var items = Enumerable.Range(0, 5).Select(_ => new VisualElement()).ToList();
            items.ForEach(parent.Add);

            Motion.Stagger(items);
            foreach (var el in items)
            {
                Assert.AreEqual(StyleKeyword.Null, el.style.opacity.keyword, "USS (e.g. :disabled) must win again afterwards");
                Assert.AreEqual(StyleKeyword.Null, el.style.translate.keyword);
            }
        }

        [Test]
        public void StaggerTargets_ExpandsGroups_AndSkipsOptOuts()
        {
            var root = new VisualElement();
            var content = new VisualElement();
            content.AddToClassList("screen__content");
            root.Add(content);
            var a = new VisualElement();
            var group = new VisualElement();
            group.AddToClassList("stagger-group");
            var g1 = new VisualElement();
            var g2 = new VisualElement();
            group.Add(g1);
            group.Add(g2);
            var skipped = new VisualElement();
            skipped.AddToClassList("no-stagger");
            content.Add(a);
            content.Add(group);
            content.Add(skipped);

            CollectionAssert.AreEqual(new[] { a, g1, g2 }, Motion.StaggerTargets(root).ToList());
        }

        [Test]
        public void CountUp_ShowsFinalValue()
        {
            var label = new Label();
            Motion.CountUp(label, 0, 1250);
            Assert.AreEqual(1250.ToString("N0"), label.text);
        }

        [Test]
        public void FadeOut_EndsTransparent_FadeIn_RestoresUss()
        {
            var el = new VisualElement();
            Motion.FadeOut(el);
            Assert.AreEqual(0f, el.style.opacity.value);
            Motion.FadeIn(el);
            Assert.AreEqual(StyleKeyword.Null, el.style.opacity.keyword);
        }

        [Test]
        public void UiFade_WithReduceMotion_DropsSlideAndScale()
        {
            AnimationConfig.SimulateReduceMotion = true;
            var el = new VisualElement();
            UiFade.In(el, AnimationConfig.Screen, from: new Vector2(0, 16), fromScale: 0.95f);
            Assert.AreEqual(DisplayStyle.Flex, el.style.display.value);
            Assert.AreEqual(0f, el.style.translate.value.y.value);
            Assert.AreEqual(1f, el.style.scale.value.value.x);
            Assert.AreEqual(AnimationConfig.Fade, AnimationConfig.FadeMs(AnimationConfig.Screen), "reduced: fades only, ≤ 180 ms");
        }

        [Test]
        public void SimulateReduceMotion_RaisesChanged_AndTurnsReduceOn()
        {
            int changed = 0;
            AnimationConfig.ReduceMotionChanged += () => changed++;
            Assert.IsFalse(AnimationConfig.ReduceMotion);
            AnimationConfig.SimulateReduceMotion = true;
            AnimationConfig.SimulateReduceMotion = true;
            Assert.IsTrue(AnimationConfig.ReduceMotion);
            Assert.AreEqual(1, changed);
        }

        // ---- Decorations: the design system is applied by class name ----

        [Test]
        public void Decorations_AddShadowsGlowAndArt_ByClassName()
        {
            var root = new VisualElement();
            var card = new VisualElement();
            card.AddToClassList("card");
            var primary = new Button();
            primary.AddToClassList("btn");
            var link = new Button();
            link.AddToClassList("btn");
            link.AddToClassList("btn--link");
            var choice = new Button();
            choice.AddToClassList("choice-card");
            var art = new VisualElement();
            art.AddToClassList("art");
            art.AddToClassList("art--no-such-image");
            foreach (var e in new VisualElement[] { card, primary, link, choice, art }) root.Add(e);

            Decorations.Apply(root);
            Decorations.Apply(root);   // twice: nothing is added twice

            Assert.AreEqual(1, card.Query<ShadowLayer>().ToList().Count);
            Assert.AreEqual(1, primary.Query<ShadowLayer>().ToList().Count);
            Assert.AreEqual(0, link.Query<ShadowLayer>().ToList().Count, "text links have no shadow");
            Assert.AreEqual(2, choice.Query<ShadowLayer>().ToList().Count, "shadow + gold glow");
            Assert.IsTrue(choice.Q(className: ShadowLayer.GlowClassName) != null);
            Assert.IsTrue(art.ClassListContains("art--placeholder"), "no PNG yet → vector placeholder");
            Assert.AreEqual(PickingMode.Ignore, art.pickingMode, "art never blocks taps");
        }

        [Test]
        public void Decorations_MakeEveryScrollViewMobileStyle()
        {
            var root = new VisualElement();
            var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            root.Add(scroll);

            Decorations.Apply(root);

            Assert.AreEqual(ScrollViewMode.Vertical, scroll.mode, "no horizontal scrolling");
            Assert.AreEqual(ScrollerVisibility.Hidden, scroll.horizontalScrollerVisibility);
            Assert.AreEqual(ScrollerVisibility.Hidden, scroll.verticalScrollerVisibility, "no scroll bars (phone test 5 Nov 2026)");
            Assert.AreEqual(ScrollView.TouchScrollBehavior.Elastic, scroll.touchScrollBehavior);
            Assert.IsTrue(scroll.ClassListContains(ScrollStyle.ClassName), "Theme.uss hides the scrollers via this class");
        }

        [Test]
        public void ScrollStyle_WithReduceMotion_DoesNotBounce()
        {
            AnimationConfig.SimulateReduceMotion = true;
            var scroll = new ScrollView();
            ScrollStyle.Apply(scroll);
            Assert.AreEqual(ScrollView.TouchScrollBehavior.Clamped, scroll.touchScrollBehavior);
        }

        // ---- Text and choice-card layout ----

        [TestCase(364f, false)]   // 412 px phone: content minus padding
        [TestCase(382f, false)]   // widest phones (430 px)
        [TestCase(472f, true)]    // tablet: 520 px content column
        public void ChoiceCards_StackOnPhones_TilesOnlyWhenWide(float width, bool tiles)
        {
            Assert.AreEqual(tiles, ChoiceLayout.UseTiles(width));
        }

        [Test]
        public void TextFit_ShrinksOnlyWhenAWordDoesNotFit()
        {
            Assert.AreEqual(24f, TextFit.TargetSize(24f, 100f, 200f), "fits: keep the theme size");
            float shrunk = TextFit.TargetSize(24f, 120f, 100f);
            Assert.Less(shrunk, 24f);
            Assert.LessOrEqual(120f * shrunk / 24f, 100f, "the word fits after shrinking");
            Assert.AreEqual(24f * TextFit.MinScale, TextFit.TargetSize(24f, 1000f, 100f), 0.5f, "never smaller than 72 %");
        }

        static IEnumerable<string> AppUxml() =>
            Directory.GetFiles(Path.Combine(Application.dataPath, "_Project/UI"), "*.uxml", SearchOption.AllDirectories);

        [Test]
        public void ChoiceCards_HaveTheCheckCircleAfterTheText_OnEveryScreen()
        {
            foreach (var file in AppUxml())
            foreach (Match card in Regex.Matches(File.ReadAllText(file), @"class=""choice-card[^""]*"">(.*?)</ui:Button>", RegexOptions.Singleline))
            {
                var body = card.Groups[1].Value;
                int text = body.IndexOf("choice-card__text", System.StringComparison.Ordinal);
                int radio = body.IndexOf("choice-card__radio", System.StringComparison.Ordinal);
                Assert.IsTrue(text >= 0 && radio > text, $"{Path.GetFileName(file)}: put .choice-card__radio after .choice-card__text");
            }
        }

        [Test]
        public void NoUnityToggle_UseTheThemedSwitch()
        {
            foreach (var file in AppUxml())
                StringAssert.DoesNotContain("<ui:Toggle", File.ReadAllText(file), Path.GetFileName(file) + ": use class=\"switch-row\" (Theme.uss)");
        }

        [Test]
        public void NoUnityDropdownField_UseTheDatePickerOrChoiceCards()
        {
            foreach (var file in AppUxml())
                StringAssert.DoesNotContain("DropdownField", File.ReadAllText(file), Path.GetFileName(file) + ": no DropdownField (desktop look)");
            foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "_Project/Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                var code = Regex.Replace(File.ReadAllText(file), @"//.*", "");   // comments may name it
                StringAssert.DoesNotContain("DropdownField", code, Path.GetFileName(file) + ": use App.Shell.PickDate / ChoiceGroup");
            }
        }

        // ---- Date picker ----

        static VisualElement PickerRoot()
        {
            var root = new VisualElement();
            var scrim = new VisualElement { name = "sheet-scrim" };
            var sheet = new VisualElement { name = "sheet" };
            scrim.Add(sheet);
            sheet.Add(new Label { name = "sheet-title" });
            sheet.Add(new VisualElement { name = "date-wheels" });
            sheet.Add(new Button { name = "sheet-done" });
            sheet.Add(new Button { name = "sheet-cancel" });
            root.Add(scrim);
            return root;
        }

        static DatePickerOptions Options(DateTime? value) => new DatePickerOptions
        {
            TitleKey = "birthday.label", Value = value, FirstYear = 1926, LastYear = 2026, NeutralStart = new DateTime(1976, 1, 1),
        };

        [Test]
        public void DatePicker_DayWheelFollowsMonthAndLeapYears()
        {
            Loc.Load("en", "{}");
            var picker = new DatePicker(PickerRoot());
            picker.Open(Options(new DateTime(2001, 1, 31)), 0);
            Assert.AreEqual(31, picker.Days.Count);

            picker.Months.Select(1, animate: false);   // February 2001
            Assert.AreEqual(28, picker.Days.Count, "no 31 February");
            Assert.AreEqual(27, picker.Days.Selected, "the 31st becomes the 28th");

            picker.Years.Select(2000 - 1926, animate: false);   // leap year
            Assert.AreEqual(29, picker.Days.Count);
            Assert.AreEqual(new DateTime(2000, 2, 28), picker.Current);
        }

        [Test]
        public void DatePicker_DoneReturnsTheDate_CancelReturnsNull()
        {
            Loc.Load("en", "{}");
            var root = PickerRoot();
            var picker = new DatePicker(root);
            var done = picker.Open(Options(new DateTime(2001, 5, 5)), 0);
            picker.Close(true);
            Assert.AreEqual(new DateTime(2001, 5, 5), done.Result);
            Assert.IsFalse(picker.IsOpen);

            var cancelled = picker.Open(Options(null), 0);
            Assert.AreEqual(new DateTime(1976, 1, 1), picker.Current, "starts at the neutral date");
            picker.Close(false);
            Assert.IsNull(cancelled.Result);
        }

        [Test]
        public void DatePicker_FormatsTheFullDate_InTheCurrentLanguage()
        {
            Loc.Load("en", "{\"month.5\":\"May\",\"month.9\":\"September\"}");
            Loc.Load("gu", "{\"month.5\":\"મે\",\"month.9\":\"સપ્ટેમ્બર\"}");
            Assert.AreEqual("5 May 2001", DatePicker.Format(new DateTime(2001, 5, 5)));
            Loc.SetLanguage("gu");
            Assert.AreEqual("30 સપ્ટેમ્બર 1999", DatePicker.Format(new DateTime(1999, 9, 30)));
        }

        [Test]
        public void BirthdayWheel_Covers100Years_AndStartsAtANeutralMiddleYear()
        {
            var today = new DateTime(2026, 10, 23);
            var o = SatsangSpark.UI.Screens.AboutYouScreen.BirthdayOptions(today, null);
            Assert.AreEqual(2026, o.LastYear);
            Assert.AreEqual(1926, o.FirstYear);
            Assert.AreEqual(1976, o.NeutralStart.Year, "the middle, not this year");
            Assert.Greater(today.Year - o.NeutralStart.Year, 18, "nowhere near the consent age: no hint of a cut-off");
        }

        [Test]
        public void WheelColumn_ClampsSelection()
        {
            var wheel = new WheelColumn();
            wheel.SetItems(new[] { "a", "b", "c" }, 5);
            Assert.AreEqual(2, wheel.Selected);
            wheel.Select(-3, animate: false);
            Assert.AreEqual(0, wheel.Selected);
        }

        [Test]
        public void ChoiceGroup_SelectsExactlyOne()
        {
            var group = new ChoiceGroup();
            var a = new Button();
            var b = new Button();
            group.Add("a", a);
            group.Add("b", b);
            string changed = null;
            group.Changed += v => changed = v;

            group.Select("b");
            Assert.IsTrue(b.ClassListContains(ChoiceGroup.SelectedClass));
            Assert.IsFalse(a.ClassListContains(ChoiceGroup.SelectedClass));
            Assert.AreEqual("b", changed);

            group.Select("a", notify: false);
            Assert.IsTrue(a.ClassListContains(ChoiceGroup.SelectedClass));
            Assert.AreEqual("b", changed, "pre-selection does not notify");
        }

        [Test]
        public void ArtLibrary_KnowsEverySlotUsedInUxml()
        {
            var used = Directory.GetFiles(Path.Combine(Application.dataPath, "_Project/UI"), "*.uxml", SearchOption.AllDirectories)
                .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"art--([a-z0-9-]+)").Cast<Match>().Select(m => m.Groups[1].Value))
                .Where(k => k != "placeholder" && k != "hero" && k != "hero-small" && k != "illustration")
                .Distinct();
            CollectionAssert.IsSubsetOf(used, ArtLibrary.Keys);
        }
    }
}
