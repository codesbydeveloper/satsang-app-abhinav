using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client changes of 3 Nov 2026: named avatars (a), the avatar grid (b), App vs Content language (c), the mascot
    /// Congratulations (d), Sign Up in 4 steps (e); texts in en + gu and nothing personal in logs (f).
    /// </summary>
    public class ClientChanges3NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        // ---- (a) Avatars: 1–10 named animals, 11–16 people, names in en + gu ----

        [Test]
        public void Avatars_NamedById_AnimalsThenPeople()
        {
            Assert.AreEqual(16, AvatarImage.Keys.Length);
            Assert.AreEqual("shadow", AvatarImage.Keys[0]);
            Assert.AreEqual("coco", AvatarImage.Keys[9]);
            Assert.AreEqual("young_boy", AvatarImage.Keys[10]);
            Assert.AreEqual("lady", AvatarImage.Keys[15]);
            for (int id = 1; id <= 16; id++) Assert.AreEqual(id <= 10 ? "animal" : "human", AvatarImage.KindOf(id), id.ToString());
        }

        [Test]
        public void Avatars_EveryName_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            var expected = new[] { "Shadow", "Frosty", "Waddles", "Turbo", "Blaze", "Zippy", "Bamboo", "Ace", "Mango", "Coco",
                "Young Boy", "Young Man", "Gentleman", "Young Girl", "Young Woman", "Lady" };
            for (int id = 1; id <= 16; id++)
            {
                var key = AvatarImage.NameKey(id);
                Assert.AreEqual(expected[id - 1], en[key], key);
                Assert.IsTrue(gu.TryGetValue(key, out var g) && g.Any(c => c >= '઀' && c <= '૿'), key + ": Gujarati script");
            }
        }

        // ---- (b) Avatar grid: cream card, round picture + navy name pill, orange glow + check, Continue → ----

        static AvatarPicker Grid(out VisualElement grid)
        {
            grid = new VisualElement();
            var picker = new AvatarPicker(grid);
            picker.SetAvatars(Enumerable.Range(1, 16).Select(id => new AvatarView { id = id, kind = AvatarImage.KindOf(id) }).ToList());
            return picker;
        }

        [Test]
        public void AvatarGrid_EveryTile_PictureThenNamePill()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.SetLanguage(Loc.English);
            var picker = Grid(out var grid);
            var tiles = grid.Query<Button>(className: AvatarPicker.TileClass).ToList();
            Assert.AreEqual(16, tiles.Count);
            for (int i = 0; i < 16; i++)
            {
                var children = tiles[i].Children().ToList();
                Assert.IsTrue(children[0].ClassListContains(AvatarPicker.RingClass), "the round picture first");
                Assert.IsNotNull(children[0].Q<AvatarImage>());
                Assert.IsNotNull(children[0].Q(className: "avatar-tile__check"));
                var name = (Label)children[1];
                Assert.IsTrue(name.ClassListContains(AvatarPicker.NameClass), "then the name pill");
                Assert.AreEqual(Loc.Get(AvatarImage.NameKey(i + 1)), name.text);
            }
            Assert.AreEqual("Shadow", picker.NameShown(1));
            Assert.AreEqual("Lady", picker.NameShown(16));
            Assert.AreEqual(4, AvatarPicker.Columns(340), "4 per row on phones");
        }

        [Test]
        public void AvatarGrid_Selection_OrangeRingGlowAndCheck_InUss()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("--color-cream: #FFF6E5", theme);
            StringAssert.Contains("background-color: var(--color-cream)", Rule(theme, ".card.avatar-card"));
            var pill = Rule(theme, ".avatar-tile__name");
            StringAssert.Contains("background-color: var(--color-navy)", pill);
            StringAssert.Contains("color: var(--color-on-navy)", pill);
            StringAssert.Contains("border-color: var(--color-gold)", Rule(theme, ".avatar-tile--selected .avatar-tile__ring"));
            StringAssert.Contains("opacity: 1", Rule(theme, ".avatar-tile--selected .avatar-tile__check"));
            StringAssert.Contains("opacity: 1", Rule(theme, ".avatar-tile--selected .avatar-tile__ring > .shadow-layer--glow"));

            var picker = Grid(out var grid);
            picker.Select(5);
            Assert.AreEqual(1, grid.Query(className: AvatarPicker.SelectedClass).ToList().Count);
            Assert.IsTrue(picker.IsSelected(5));
        }

        [TestCase("ProfileSetup")]
        [TestCase("ExploreSetup")]
        [TestCase("AddChild")]
        [TestCase("EditChild")]
        public void AvatarGrid_SameCreamCard_OnEveryScreen(string screen)
        {
            var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
            StringAssert.IsMatch(@"class=""card [^""]*avatar-card[^""]*"">\s*<ui:VisualElement name=""avatar-grid""", uxml);
        }

        [Test]
        public void ContinueArrow_DrawnRightOfTheCentredLabel()
        {
            CollectionAssert.Contains(ArtLibrary.Keys, "arrow");
            // content 300 wide from x = 24, label 80 wide → label ends at 24 + 190 = 214, arrow 8 dp later
            Assert.AreEqual(24 + 190 + ButtonArrow.Gap, ButtonArrow.ArrowLeft(24, 300, 80), 0.01f);
            Assert.AreEqual(24 + 300 + ButtonArrow.Gap, ButtonArrow.ArrowLeft(24, 300, 999), 0.01f, "a too-wide label is clamped");
            var button = new Button { text = "Continue" };
            button.AddToClassList("btn");
            button.AddToClassList(ButtonArrow.ClassName);
            ButtonArrow.Attach(button);
            ButtonArrow.Attach(button);
            Assert.AreEqual(1, button.Query(className: ButtonArrow.ArrowClass).ToList().Count, "attached once");
            Assert.AreEqual("Continue", button.text, "the label stays a normal localized text");
            StringAssert.Contains("btn--arrow", Source("UI/Resources/Screens/ExploreSetup.uxml"));
        }

        // ---- (c) Two languages: App language (menus) vs Content language (questions, games, PDFs, learning) ----

        /// <summary>One independent account with one profile; records PATCH /profiles calls; can fail like the network.</summary>
        sealed class FakeAccount : IAccountApi
        {
            public AuthResponse Current { get; } = new AuthResponse
            {
                account = new AccountView { id = 1, accountType = "adult", language = "en" },
                profiles = new List<ProfileView> { new ProfileView { id = 9, username = "radha_7", language = "en", contentLanguage = "en" } },
                activeProfileId = 9,
            };
            public readonly List<ProfilePatch> Patches = new List<ProfilePatch>();
            public ApiException Fail;

            public Task<ProfileView> UpdateProfile(long id, ProfilePatch patch)
            {
                Patches.Add(patch);
                if (Fail != null) return Task.FromException<ProfileView>(Fail);
                var p = Current.profiles.Single(x => x.id == id);
                return Task.FromResult(new ProfileView { id = id, language = p.language, contentLanguage = patch.contentLanguage ?? p.contentLanguage });
            }

            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult(Current.account);
        }

        static T Wait<T>(Task<T> task)
        {
            Assert.IsTrue(task.Wait(2000), "finished");
            return task.Result;
        }

        [Test]
        public void ContentLanguage_SavedToTheProfile_TheMenusStay()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
            Loc.SetLanguage(Loc.English);
            var api = new FakeAccount();
            var settings = new UserSettings(new MemoryStore(), api);
            int changed = 0;
            settings.ContentLanguageChanged += () => changed++;

            Assert.AreEqual(SaveResult.Saved, Wait(settings.SetContentLanguage(Loc.Gujarati)));
            Assert.AreEqual(Loc.English, Loc.Language, "the app / menu language never changes");
            Assert.AreEqual("gu", api.Patches.Single().contentLanguage);
            Assert.IsNull(api.Patches.Single().language, "PATCH /profiles sends only the content language");
            Assert.AreEqual("gu", settings.ContentLanguage);
            Assert.AreEqual("gu", api.Current.profiles[0].contentLanguage, "the session follows");
            Assert.AreEqual(1, changed);
            Assert.Throws<System.ArgumentException>(() => settings.SetContentLanguage("hi"));
        }

        [Test]
        public void ContentLanguage_Offline_KeptOnTheDevice_SentLater()
        {
            var api = new FakeAccount { Fail = new ApiException(0, "NETWORK", "offline") };
            var store = new MemoryStore();
            var settings = new UserSettings(store, api);
            Assert.AreEqual(SaveResult.SavedOnDevice, Wait(settings.SetContentLanguage("gu")));
            Assert.AreEqual("gu", settings.ContentLanguage, "the device choice wins until it is sent");
            Assert.AreEqual("gu", store.Get(UserSettings.PendingContentLanguagePrefix + 9));

            api.Fail = null;
            Assert.IsTrue(settings.SyncPending().Wait(2000));
            Assert.IsNull(store.Get(UserSettings.PendingContentLanguagePrefix + 9), "sent at the next start");
            Assert.AreEqual("gu", api.Patches.Last().contentLanguage);
        }

        [Test]
        public void ContentLanguage_FallsBackToTheAppLanguage()
        {
            Assert.AreEqual("gu", UserSettings.ContentLanguageOf(new ProfileView { language = "gu", contentLanguage = "gu" }));
            Assert.AreEqual("en", UserSettings.ContentLanguageOf(new ProfileView { language = "gu", contentLanguage = "en" }), "its own wins");
            Assert.AreEqual("gu", UserSettings.ContentLanguageOf(new ProfileView { language = "gu" }), "older server: the app language");
            Assert.AreEqual("en", UserSettings.ContentLanguageOf(null));
            var json = JObject.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(new CreateProfileRequest { username = "radha_7", avatarId = 3, contentLanguage = "gu" }));
            Assert.AreEqual("gu", (string)json["contentLanguage"], "POST /me/profile");
        }

        [Test]
        public void EditChild_ContentLanguage_OnlyWhenChanged()
        {
            var child = new ProfileView { id = 5, username = "kid_aaa", avatarId = 3, mode = "satsang", language = "en", contentLanguage = "en", isChild = true };
            Assert.IsNull(ChildEdits.Diff(child, "kid_aaa", 3, "satsang", "en", null, "en"), "nothing changed");
            var r = ChildEdits.Diff(child, "kid_aaa", 3, "satsang", "en", null, "gu");
            Assert.AreEqual("gu", r.contentLanguage);
            Assert.IsNull(r.language, "the child's app language is a separate choice");
            var uxml = Source("UI/Resources/Screens/EditChild.uxml");
            Assert.Less(uxml.IndexOf("#edit_child.language"), uxml.IndexOf("#edit_child.content_language"), "App language, then Content language");
            StringAssert.Contains("name=\"content-en\"", uxml);
            StringAssert.Contains("name=\"content-gu\"", uxml);
        }

        [Test]
        public void Settings_TwoSeparateRows_AppLanguageAndContentLanguage()
        {
            var uxml = Source("UI/Resources/Screens/Settings.uxml");
            Assert.Less(uxml.IndexOf("name=\"language-row\""), uxml.IndexOf("name=\"content-language-row\""));
            var code = Source("Scripts/UI/Screens/SettingsScreen.cs");
            StringAssert.Contains("new ContentLanguageScreen()", code);
            StringAssert.Contains("contentLanguage.style.display = DisplayStyle.None", code, "a parent sets each child's in Edit child");
            StringAssert.DoesNotContain("Loc.SetLanguage", Source("Scripts/UI/Screens/ContentLanguageScreen.cs"));
            StringAssert.DoesNotContain("Settings.SetLanguage", Source("Scripts/UI/Screens/ContentLanguageScreen.cs"));
        }

        [Test]
        public void LanguageTexts_AppLanguageFirst_ContentLanguageInSetup()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("App Language", en["language.title"]);
            Assert.AreEqual("એપ ભાષા", gu["language.title"]);
            Assert.AreEqual("Content Language", en["profile_setup.language_title"]);
            Assert.AreEqual("સામગ્રી ભાષા", gu["profile_setup.language_title"]);
            foreach (var key in new[] { "settings.language", "settings.content_language", "edit_child.content_language", "content_language.title",
                         "content_language.hint", "content_language.menus_stay", "content_language.save", "content_language.saved" })
                Assert.IsTrue(en.ContainsKey(key) && gu.ContainsKey(key) && gu[key] != en[key], key);
        }

        // ---- (d) Mascot Congratulations ----

        [Test]
        public void Mascot_ArtIsA2DTextureInTheArtFolder()
        {
            var file = Path.Combine(Project, "UI/Resources/Art/mascot.png");
            Assert.IsTrue(File.Exists(file), "Art/mascot.png");
            Assert.IsFalse(File.Exists(Path.Combine(Project, "UI/Resources/Art/avatars/mascot.png")), "not one of the 16 avatars");
            StringAssert.Contains("textureShape: 1", File.ReadAllText(file + ".meta"), "2D, never a Cubemap");
            CollectionAssert.Contains(ArtLibrary.Keys, "mascot");
            var texture = Resources.Load<Texture2D>("Art/mascot");
            Assert.IsNotNull(texture, "loads (run `git lfs pull` if this fails)");
            Assert.AreEqual(texture.width, texture.height);
        }

        [Test]
        public void Congratulations_BubbleMascotRingSparksAndStart_InOrder()
        {
            var uxml = Source("UI/Resources/Screens/Congratulations.uxml");
            var order = new[] { "congrats__bubble", "#congrats.greeting", "name=\"congrats-name\"", "congrats__ring", "art--mascot",
                "name=\"congrats-sparks\"", "#congrats.subtitle", "btn btn--arrow congrats__start" }.Select(s => uxml.IndexOf(s)).ToArray();
            Assert.IsTrue(order.All(i => i >= 0), string.Join(",", order));
            CollectionAssert.IsOrdered(order, "bubble (name) → mascot on its ring → +100 Sparks → subtitle → Let's start →");

            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            StringAssert.Contains("background-color: var(--color-cream)", Rule(uss, ".congrats__bubble"), "cream bubble");
            StringAssert.Contains("color: var(--color-brand-orange)", Rule(uss, ".congrats__name"), "the name in orange");
            StringAssert.Contains("rotate: 45deg", Rule(uss, ".congrats__bubble-tail"));
            StringAssert.Contains("border-radius: var(--radius-circle)", Rule(uss, ".congrats__ring"), "a soft ellipse under its feet");

            var code = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("ScreenLook.Navy", code);
            StringAssert.Contains("Motion.Bounce(Q<VisualElement>(\"congrats-mascot\"))", code);
            StringAssert.Contains("SignupBonus.Sparks", code);
        }

        [Test]
        public void Congratulations_Texts_AndSparksOnlyForAReservedBonus()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
            Assert.AreEqual("Congratulations,", Loc.GetIn(Loc.English, "congrats.greeting"));
            Assert.AreEqual("અભિનંદન,", Loc.GetIn(Loc.Gujarati, "congrats.greeting"));
            Loc.SetLanguage(Loc.English);
            Assert.AreEqual("Karan!", Loc.Get("congrats.name_line", "Karan"));
            Assert.AreEqual("+100 Sparks", Loc.Get("congrats.sparks", 100));
            Assert.AreEqual(100, Congratulations.SparksFor(new SignupBonusView { sparks = 100, status = "pending" }));
            Assert.AreEqual(0, Congratulations.SparksFor(new SignupBonusView { sparks = 100, status = "credited" }));
            Assert.AreEqual(0, Congratulations.SparksFor(null), "offline / unknown: no Sparks line");
        }

        [Test]
        public void MascotBounce_ReduceMotion_StandsStill()
        {
            Assert.Greater(AnimationConfig.MascotBounce, 1500, "gentle, never bouncy");
            Assert.LessOrEqual(AnimationConfig.MascotHop, 10f);
            Assert.LessOrEqual(AnimationConfig.MascotTilt, 4f);
            var motion = Source("Scripts/UI/Motion/Motion.cs");
            var bounce = motion.Substring(motion.IndexOf("public static IDisposable Bounce("));
            bounce = bounce.Substring(0, bounce.IndexOf("sealed class Handle"));
            StringAssert.Contains("if (AnimationConfig.ReduceMotion || !IsDisplayed(el))", bounce, "reduce motion: no hop, no sway");
            StringAssert.Contains("ClearTransform(el)", bounce);
            var el = new VisualElement();
            using (Motion.Bounce(el)) { }
            Assert.AreEqual(StyleKeyword.Null, el.style.rotate.keyword, "stopping leaves it upright");
        }

        /// <summary>The body of the USS rule that starts with <paramref name="selector"/> (possibly one of a selector list).</summary>
        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;
    }
}
