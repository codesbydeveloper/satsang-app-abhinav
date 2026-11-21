using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>Phone test 5 Nov 2026: UI fixes (branch m1/fixes-5nov), one region per part.</summary>
    public class PhoneFixes5NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        // ---- Part 1: optional referral code on Sign Up step 4 ----

        [TestCase("k7p2qx", "K7P2QX")]
        [TestCase("k7-p2 qx", "K7P2QX")]
        [TestCase("ab!c@1", "ABC1")]
        [TestCase("abcdefghijk", "ABCDEFGH")]   // at most 8
        [TestCase("કખ12", "12")]               // letters and digits A–Z / 0–9 only
        [TestCase("", "")]
        [TestCase(null, "")]
        public void ReferralField_UpperCaseLettersDigits_Max8(string typed, string expected)
        {
            Assert.AreEqual(expected, ReferralRules.CleanTyped(typed, typed?.Length ?? 0, out int caret));
            Assert.AreEqual(expected.Length, caret, "typing at the end keeps the cursor at the end");
        }

        [Test]
        public void ReferralField_CaretFollowsRemovedCharacters()
        {
            // "ab-|cd" (cursor after the dash) → "AB|CD"
            Assert.AreEqual("ABCD", ReferralRules.CleanTyped("ab-cd", 3, out int caret));
            Assert.AreEqual(2, caret);
        }

        [TestCase("", null)]
        [TestCase("   ", null)]
        [TestCase("K7P2QX", null)]
        [TestCase("K7P", "referral.error.format")]
        [TestCase("K7P2QXAB", "referral.error.format")]
        public void ReferralField_EmptyIsFine_TypedMustBeACode(string typed, string error) =>
            Assert.AreEqual(error, ReferralRules.OptionalFieldError(typed));

        [Test]
        public void ReferralField_AlwaysOpen_AppliedOnFinish()
        {
            var uxml = Source("UI/Resources/Screens/ProfileSetup.uxml");
            StringAssert.Contains("name=\"referral-code\" label=\"#signup.referral_optional\"", uxml);
            StringAssert.Contains("name=\"referral-code-error\"", uxml, "a refusal shows under the field");
            StringAssert.DoesNotContain("referral-toggle", uxml, "no collapsed toggle any more");
            StringAssert.DoesNotContain("referral-apply", uxml);
            StringAssert.DoesNotContain("referral-skip", uxml);
            int field = uxml.IndexOf("name=\"referral-code\"");
            Assert.Greater(field, uxml.IndexOf("name=\"username-section\""), "under the other fields");
            Assert.Less(field, uxml.IndexOf("name=\"finish-button\""));

            var code = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.Contains("new FormField(Root, \"referral-code\", FieldKind.Text, ReferralRules.OptionalFieldError)", code);
            StringAssert.Contains("maxLength = ReferralRules.FieldMaxLength", code);
            StringAssert.Contains("bool withCode = ReferralPending;", code, "empty: Finish does not wait");
            StringAssert.Contains("referralCode.ShowServerError(ReferralRules.ErrorKey(e));", code);
            // POST /auth/register has no referral field (backend routes/auth.js): the code goes to /me/referral/apply.
            StringAssert.Contains("await App.Auth.ApplyReferral(ReferralRules.Normalize(referralCode.Value), App.InstallId)", code);
        }

        [Test]
        public void ReferralField_Texts()
        {
            Assert.AreEqual("Referral code (optional)", LocFile("en")["signup.referral_optional"]);
            Assert.AreEqual("રેફરલ કોડ (વૈકલ્પિક)", LocFile("gu")["signup.referral_optional"]);
            Assert.AreEqual(8, ReferralRules.FieldMaxLength);
        }

        // ---- Part 2: Settings rows never wrap ----

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf("\n" + selector + " {");
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        [Test]
        public void SettingsRows_OneLine_ValueNeverWrapsOrShrinks()
        {
            var theme = Source("UI/Styles/Theme.uss").Replace("\r\n", "\n");
            var value = Rule(theme, ".settings-row__value");
            StringAssert.Contains("white-space: nowrap;", value);
            StringAssert.Contains("flex-shrink: 0;", value);
            StringAssert.Contains("min-width: var(--settings-value-min-width);", value);
            foreach (var selector in new[] { ".settings-row__title", ".settings-row__hint" })
            {
                var rule = Rule(theme, selector);
                StringAssert.Contains("white-space: nowrap;", rule, selector);
                StringAssert.Contains("text-overflow: ellipsis;", rule, selector);
                StringAssert.Contains("overflow: hidden;", rule, selector);
            }
        }

        [Test]
        public void SettingsRows_ChildContentLanguage_NameInTheHint()
        {
            var uxml = Source("UI/Resources/Screens/Settings.uxml");
            StringAssert.Contains("name=\"content-language-title\" text=\"#settings.content_language\"", uxml);
            StringAssert.Contains("name=\"content-language-hint\" class=\"settings-row__hint\"", uxml);
            var code = Source("Scripts/UI/Screens/SettingsScreen.cs");
            StringAssert.Contains("SetText(hint, \"settings.content_language_for\", child.username)", code);
            StringAssert.DoesNotContain("settings.child_content_language", code);
            Assert.AreEqual("For {0}", LocFile("en")["settings.content_language_for"]);
            Assert.AreEqual("{0} માટે", LocFile("gu")["settings.content_language_for"]);
        }

        // ---- Part 3: a child's content language saves to the child's profile ----

        static AuthResponse ParentSession() => new AuthResponse
        {
            account = new AccountView { accountType = "parent" },
            activeProfileId = null,   // Settings runs in the parent area after the PIN
            profiles = new List<ProfileView>
            {
                new ProfileView { id = 7, isChild = true, language = "en", contentLanguage = "en" },
                new ProfileView { id = 8, isChild = true, language = "en", contentLanguage = "en" },
            },
        };

        [Test]
        public void ChildContentLanguage_CachedChildUpdated_ParentAreaShowsIt()
        {
            var session = ParentSession();
            var fromServer = new ProfileView { id = 7, isChild = true, language = "en", contentLanguage = "gu" };
            Assert.IsTrue(ParentService.ApplyChildContentLanguage(session, 7, fromServer, "gu"));
            var child = ParentService.Children(session).First(p => p.id == 7);
            Assert.AreEqual("gu", UserSettings.ContentLanguageOf(child), "the parent area's Content chip");
            Assert.AreEqual("en", UserSettings.ContentLanguageOf(session.profiles.First(p => p.id == 8)), "the other child is untouched");
            Assert.IsNull(session.activeProfileId, "the parent area stays; nobody is switched");
        }

        [Test]
        public void ChildContentLanguage_ResponseWithoutTheField_StillCached()
        {
            var session = ParentSession();
            Assert.IsTrue(ParentService.ApplyChildContentLanguage(session, 7, new ProfileView { id = 7, isChild = true }, "gu"));
            Assert.AreEqual("gu", session.profiles.First(p => p.id == 7).contentLanguage);
        }

        [Test]
        public void ChildContentLanguage_ServerKeptAnotherValue_NotSaved()
        {
            var session = ParentSession();
            var fromServer = new ProfileView { id = 7, isChild = true, contentLanguage = "en" };
            Assert.IsFalse(ParentService.ApplyChildContentLanguage(session, 7, fromServer, "gu"), "no \"saved\" toast");
        }

        [Test]
        public void ChildContentLanguage_Screen_SavesToTheChild_NeverClaimsSavedWithoutAProfile()
        {
            var code = Source("Scripts/UI/Screens/ContentLanguageScreen.cs");
            StringAssert.Contains("App.Parent.EditChild(childId.Value, new EditChildRequest { contentLanguage = language })", code);
            StringAssert.Contains("ParentService.ApplyChildContentLanguage(App.Auth.Current, childId.Value, updated, language)", code);
            StringAssert.Contains("result == SaveResult.NoProfile", code);
            StringAssert.Contains("\"content_language.not_saved\"", code);
            StringAssert.Contains("new ContentLanguageScreen(PlayingChild.id)", Source("Scripts/UI/Screens/SettingsScreen.cs"));
            // Cards rebuild on every show (Build() first, unconditionally: the new content language at once), then the
            // server refresh (21 Nov 2026) rebuilds them again when a child changed.
            var area = Source("Scripts/UI/Screens/ParentAreaScreen.cs");
            StringAssert.IsMatch(@"protected override void OnShow\(\)\s*\{\s*Build\(\);\s*_ = App\.RefreshProfiles\(\);", area, "cards rebuild on show");
            StringAssert.IsMatch(@"!= shown\) Build\(\);", area, "and again after the refresh when a child changed");
            foreach (var lang in new[] { "en", "gu" }) Assert.IsTrue(LocFile(lang).ContainsKey("content_language.not_saved"), lang);
        }

        // ---- Part 4: every character of every text has a glyph; "Open Parent area" is an orange text button ----

        /// <summary>The code points a TrueType font maps to a glyph (cmap formats 4 and 12).</summary>
        internal static HashSet<int> FontCharacters(string file)
        {
            var b = File.ReadAllBytes(Path.Combine(Project, "Fonts", file));
            int U16(int o) => (b[o] << 8) | b[o + 1];
            short S16(int o) => (short)U16(o);
            long U32(int o) => ((long)U16(o) << 16) | (uint)U16(o + 2);
            var set = new HashSet<int>();
            int cmap = -1;
            for (int i = 0, n = U16(4); i < n; i++)
            {
                int rec = 12 + i * 16;
                if (b[rec] == 'c' && b[rec + 1] == 'm' && b[rec + 2] == 'a' && b[rec + 3] == 'p') cmap = (int)U32(rec + 8);
            }
            Assert.GreaterOrEqual(cmap, 0, file + " has no cmap");
            for (int t = 0, tables = U16(cmap + 2); t < tables; t++)
            {
                int st = cmap + (int)U32(cmap + 4 + t * 8 + 4);
                int format = U16(st);
                if (format == 4)
                {
                    int segX2 = U16(st + 6), ends = st + 14, starts = ends + segX2 + 2, deltas = starts + segX2, offsets = deltas + segX2;
                    for (int s = 0; s < segX2 / 2; s++)
                    {
                        int end = U16(ends + s * 2), start = U16(starts + s * 2), delta = S16(deltas + s * 2), ro = U16(offsets + s * 2);
                        for (int c = start; c <= end && c != 0xFFFF; c++)
                        {
                            int glyph = ro == 0 ? (c + delta) & 0xFFFF : U16(offsets + s * 2 + ro + (c - start) * 2);
                            if (ro != 0 && glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                            if (glyph != 0) set.Add(c);
                        }
                    }
                }
                else if (format == 12)
                {
                    for (long g = 0, groups = U32(st + 12); g < groups; g++)
                    {
                        int at = st + 16 + (int)g * 12;
                        for (long c = U32(at); c <= U32(at + 4); c++) set.Add((int)c);
                    }
                }
            }
            return set;
        }

        [Test]
        public void EveryText_HasGlyphsInNotoSansOrNotoSansGujarati()
        {
            var regular = FontCharacters("NotoSans-Regular.ttf");
            regular.UnionWith(FontCharacters("NotoSansGujarati-Regular.ttf"));
            var bold = FontCharacters("NotoSans-Bold.ttf");
            bold.UnionWith(FontCharacters("NotoSansGujarati-Bold.ttf"));
            Assert.IsTrue(regular.Contains('A') && regular.Contains('ક'), "the cmap was read");
            var missing = new List<string>();
            foreach (var lang in new[] { "en", "gu" })
                foreach (var pair in LocFile(lang))
                    for (int i = 0; i < pair.Value.Length; i += char.IsSurrogatePair(pair.Value, i) ? 2 : 1)
                    {
                        int c = char.ConvertToUtf32(pair.Value, i);
                        if (c < 0x20) continue;
                        if (!regular.Contains(c) || !bold.Contains(c)) missing.Add($"{lang}.{pair.Key}: U+{c:X4}");
                    }
            CollectionAssert.IsEmpty(missing, "a missing glyph shows as a box / \"�\" (no fallback has it)");
        }

        // ---- Part 5: the header back arrow has its own row ----

        [Test]
        public void HeaderBackArrow_OwnRow_TitleNeverUnderIt()
        {
            var theme = Source("UI/Styles/Theme.uss").Replace("\r\n", "\n");
            StringAssert.Contains("padding-top: var(--header-back-row);", Rule(theme, ".brand-header.brand-header--has-back"));
            StringAssert.Contains("margin-top: 0;", Rule(theme, ".brand-header.brand-header--has-back > .step-progress"));
            int row = int.Parse(System.Text.RegularExpressions.Regex.Match(theme, @"--header-back-row:\s*(\d+)px").Groups[1].Value);
            Assert.GreaterOrEqual(row, 4 + 44 + 8, "arrow top inset + 44 dp tap area + air");
            var arrow = Rule(theme, ".unity-button.back-arrow:hover:focus");
            StringAssert.Contains("width: 44px", arrow);
            StringAssert.Contains("height: 44px", arrow);

            var screen = new UnityEngine.UIElements.VisualElement();
            var header = new UnityEngine.UIElements.VisualElement();
            header.AddToClassList("brand-header");
            screen.Add(header);
            UI.BackArrow.AttachTo(screen, () => { });
            Assert.IsTrue(header.ClassListContains(UI.BackArrow.HeaderClass));
        }

        // ---- Part 6: the Parent PIN title is white on the navy header (every PIN state uses the same label) ----

        [Test]
        public void ParentPinTitle_WhiteOnNavy()
        {
            var uxml = Source("UI/Resources/Screens/ParentPin.uxml");
            int header = uxml.IndexOf("class=\"brand-header");
            int title = uxml.IndexOf("name=\"title\" class=\"heading");
            Assert.That(header >= 0 && title > header, "the title is a .heading in the navy header");
            var theme = Source("UI/Styles/Theme.uss").Replace("\r\n", "\n");
            int light = theme.IndexOf("\n.screen--light .heading,");
            int rule = theme.IndexOf("\n.brand-header .heading,\n.screen--light .brand-header .heading {");
            Assert.Greater(rule, light, "after the light look's navy headings, so it wins");
            StringAssert.Contains("color: var(--color-on-navy);", theme.Substring(rule, theme.IndexOf('}', rule) - rule));
            StringAssert.DoesNotContain("title.style.color", Source("Scripts/UI/Screens/ParentPinScreen.cs"), "no state recolours it");
        }

        // ---- Part 7: no scroll bars; touch scrolling stays ----

        [Test]
        public void ScrollViews_NoBars_TouchScrollingStays()
        {
            var scroll = new UnityEngine.UIElements.ScrollView();
            UI.ScrollStyle.Apply(scroll);
            Assert.AreEqual(UnityEngine.UIElements.ScrollerVisibility.Hidden, scroll.verticalScrollerVisibility);
            Assert.AreEqual(UnityEngine.UIElements.ScrollerVisibility.Hidden, scroll.horizontalScrollerVisibility);
            Assert.AreNotEqual(UnityEngine.UIElements.ScrollView.TouchScrollBehavior.Unrestricted, scroll.touchScrollBehavior);
            var theme = Source("UI/Styles/Theme.uss").Replace("\r\n", "\n");
            StringAssert.Contains(".app-scroll .unity-scroll-view__vertical-scroller,\n.app-scroll .unity-scroll-view__horizontal-scroller {\n    display: none;", theme);
            foreach (var file in Directory.GetFiles(Path.Combine(Project, "UI"), "*.uxml", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("scroller-visibility=\"Auto", File.ReadAllText(file), file);
        }

        [Test]
        public void ChildLanguageNote_PlainText_LinkIsAnOrangeTextButton()
        {
            Assert.AreEqual("Each child's content language is set in Parent area > Edit child.", LocFile("en")["settings.child_language_note"]);
            StringAssert.Contains("વાલી વિભાગ > ફેરફાર કરો", LocFile("gu")["settings.child_language_note"]);
            var uxml = Source("UI/Resources/Screens/Settings.uxml");
            StringAssert.Contains("name=\"child-language-link\" text=\"#settings.child_language_link\" class=\"btn btn--text settings__link\"", uxml);
        }

        // ---- Part 8: every switch row (Login Remember me, Register policy, About You 18+, Add child consent, UI preview):
        //      label left-aligned with the fields, switch on the right. Shared rules in Theme.uss only. ----

        [Test]
        public void SwitchRows_LabelLeftLikeTheFields_SwitchRight()
        {
            var theme = Source("UI/Styles/Theme.uss").Replace("\r\n", "\n");
            var label = Rule(theme, ".switch-row > .switch-row__label");
            StringAssert.Contains("-unity-text-align: middle-left;", label, "never the Button's centred text");
            StringAssert.Contains("margin: 0 var(--space-m) 0 var(--space-xs);", label, "same left inset as the field labels");
            var row = theme.Substring(theme.IndexOf(".unity-button.switch-row:hover:active {"));
            row = row.Substring(0, row.IndexOf('}'));
            StringAssert.Contains("margin: var(--space-s) 0;", row, "flush with the input boxes left and right");
            StringAssert.Contains("justify-content: space-between;", row);
            StringAssert.Contains("margin: 0;", Rule(theme, ".switch"));

            StringAssert.DoesNotContain("switch-row__label", Source("UI/Resources/Screens/Login.uss"), "no per-screen copy");
            foreach (var screen in new[] { "Login", "Register", "AboutYou", "AddChild", "UiPreview" })
            {
                var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
                int at = uxml.IndexOf("class=\"switch-row");
                Assert.GreaterOrEqual(at, 0, screen);
                Assert.Less(uxml.IndexOf("switch-row__label", at), uxml.IndexOf("class=\"switch\"", at), screen + ": label first, switch last (right)");
            }
        }
    }
}
