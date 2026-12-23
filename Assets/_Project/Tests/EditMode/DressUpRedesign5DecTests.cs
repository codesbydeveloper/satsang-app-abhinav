using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Dress Up redesign (5 Dec 2026) after the contract mockups docs/dressup-mockup-select.png, -krishna.png and
    /// -thakorji-gallery.png. Shringar: "Shringar" + ornament + subtitle, one big card per idol (Thakorji warm cream /
    /// gold, Krishna soft blue; picture left, title, text, ornament, Open), the future-themes note, small locked tiles.
    /// Dressing: top bar (back, idol title in Baloo with an ornament, Sparks), the idol LARGE on a temple arch
    /// (Art/dressup/stage_bg.png or drawn), a vertical column of round category buttons on the right (locked
    /// Backgrounds / Special Effects), a bottom panel with the category title + View all, a sideways strip of item cards
    /// and Previous Shangars / Download Image / 10-Second Shorts (locked). Previous Shangars: rows with a round picture,
    /// the name (optional at Save, kept on the device), date + time, green Download and red Delete; the footer quote.
    /// All existing logic (buy, wear, save, gallery, download, offline) is unchanged (DressUp25BTests).
    /// </summary>
    public class DressUpRedesign5DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        /// <summary>Gujarati texts of the redesign: written by us, marked for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "dressup.shringar_title", "dressup.shringar_subtitle", "dressup.card_thakorji", "dressup.card_krishna",
            "dressup.card_other", "dressup.open", "dressup.future_note", "dressup.rail_backgrounds", "dressup.rail_effects",
            "dressup.view_all", "dressup.show_less", "dressup.download_image", "dressup.save_name_label",
            "dressup.save_name_hint", "dressup.save_name_note", "dressup.save_confirm", "dressup.gallery_quote",
            "dressup.soon_aarti",   // the Aarti tile's name (tooltip / fallback, 14 Dec 2026)
        };

        static DressUpCategory Cat(string key, int order) =>
            new DressUpCategory { key = key, layerOrder = order, name = new DressUpName { en = key }, items = new List<DressUpItem>() };

        static DressUpIdol Krishna() => new DressUpIdol
        {
            key = "krishna",
            categories = new List<DressUpCategory>
            {
                Cat("headwear", 7), Cat("lower_wear", 1), Cat("flute", 8), Cat("garland", 3), Cat("upper_wear", 2),
            },
        };

        // ---- Rules ----

        [Test]
        public void Rail_MockupOrder_ThenUnknownByLayer_ThenLockedFutureEntries()
        {
            var rail = DressUpDesign.Rail(Krishna());
            CollectionAssert.AreEqual(new[] { "upper_wear", "lower_wear", "headwear", "flute", "garland", "backgrounds", "special_effects" },
                rail.Select(e => e.Key).ToArray());
            Assert.IsTrue(rail.Take(5).All(e => !e.Locked && e.Category != null), "the server's categories open their items");
            Assert.IsTrue(rail.Skip(5).All(e => e.Locked && e.Category == null), "Backgrounds / Special Effects: locked, Coming Soon");
            Assert.AreEqual("dressup.rail_effects", rail.Last().LabelKey);
            Assert.AreEqual("upper_wear", DressUpDesign.FirstCategory(Krishna()), "the first open entry");
            Assert.IsNull(DressUpDesign.FirstCategory(new DressUpIdol { key = "thakorji" }), "no categories yet: nothing to open");
            CollectionAssert.AreEqual(new[] { "backgrounds", "special_effects" }, DressUpDesign.Rail(null).Select(e => e.Key).ToArray());
            CollectionAssert.AreEqual(new[] { "upper_wear", "lower_wear", "shoes", "earrings", "bracelets", "headwear", "accessories", "flute" },
                DressUpDesign.RailOrder, "the mockup's column, top to bottom");
        }

        [Test]
        public void Cards_ThakorjiWarm_KrishnaBlue_TextsPerIdol()
        {
            Assert.AreEqual(IdolTheme.Blue, DressUpDesign.ThemeOf("krishna"));
            Assert.AreEqual(IdolTheme.Blue, DressUpDesign.ThemeOf("Krishna"));
            Assert.AreEqual(IdolTheme.Warm, DressUpDesign.ThemeOf("thakorji"));
            Assert.AreEqual(IdolTheme.Warm, DressUpDesign.ThemeOf(null), "an idol added later: warm");
            Assert.AreEqual("dressup-card--blue", DressUpDesign.ThemeClass("krishna"));
            Assert.AreEqual("dressup-card--warm", DressUpDesign.ThemeClass("thakorji"));
            Assert.AreEqual("dressup.card_thakorji", DressUpDesign.DescriptionKey("thakorji"));
            Assert.AreEqual("dressup.card_krishna", DressUpDesign.DescriptionKey("krishna"));
            Assert.AreEqual("dressup.card_other", DressUpDesign.DescriptionKey("radha"));
        }

        [Test]
        public void ClientPictures_OptionalPaths_ReplaceTheDrawnPlaceholders()
        {
            Assert.AreEqual("Art/dressup/stage_bg", DressUpDesign.StageImage);
            // Since 14 Dec 2026 the client's whole-card pictures (ShringarPage; DressUpShringarArt14DecTests).
            Assert.AreEqual(ShringarPage.CardPrefix + "thakorji", DressUpDesign.CardImage("thakorji"));
            Assert.AreEqual(ShringarPage.CardPrefix + "krishna", DressUpDesign.CardImage("Krishna"));
            Assert.AreEqual("Art/dressup/icons/upper_wear", DressUpDesign.CategoryIcon("upper_wear"));
            var art = Source("Scripts/UI/DressUp/DressUpArt.cs");
            StringAssert.Contains("Picture(DressUpDesign.StageImage)", art);
            StringAssert.Contains("Picture(DressUpDesign.CategoryIcon(key))", art);
            StringAssert.Contains("DressUpArt.Picture(DressUpDesign.CardImage(idol.key))", Source("Scripts/UI/Screens/DressUpScreen.cs"));
            foreach (var key in DressUpDesign.RailOrder.Concat(DressUpDesign.LockedRail))
                Assert.AreNotEqual(DressUpGlyph.Kind.Generic, DressUpGlyph.KindOf(key), key + " has a drawn icon");
            Assert.AreEqual(DressUpGlyph.Kind.Generic, DressUpGlyph.KindOf("garland"), "a later category: a generic garment");
        }

        [Test]
        public void Stage_DrawnArch_LitInside_OpaqueEverywhere()
        {
            const int w = 192, h = 320;
            var inside = DressUpArt.StagePixel(0.5f, 0.45f, w, h);
            var corner = DressUpArt.StagePixel(0.02f, 0.04f, w, h);
            Assert.Greater(inside.grayscale, corner.grayscale, "soft light inside the arch");
            foreach (var (u, v) in new[] { (0f, 0f), (0.5f, 0.86f), (1f, 1f), (0.1f, 0.5f) })
                Assert.AreEqual(1f, DressUpArt.StagePixel(u, v, w, h).a, 0.0001f, "no see-through gaps");
            var edge = DressUpArt.StagePixel(0.5f, 0.36f - 0.30f * w / h - 0.01f, w, h);
            Assert.Greater(edge.r, edge.b + 0.2f, "a warm gold edge on the arch");
        }

        [Test]
        public void Compact_Below720dp_ForShortPhones()
        {
            Assert.IsTrue(DressUpDesign.Compact(640f), "16:9 phone");
            Assert.IsFalse(DressUpDesign.Compact(800f), "20:9 phone");
            Assert.IsFalse(DressUpDesign.Compact(0f), "not laid out yet");
            StringAssert.Contains("DressUpDesign.Compact(Root.resolvedStyle.height)", Source("Scripts/UI/Screens/DressingScreen.cs"));
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.Contains(".dressing--compact .dressing__strip", uss);
            StringAssert.Contains(".dressing--compact .dressing-cat__circle", uss);
        }

        [Test]
        public void ShangarName_Cleaned_OneLine_AtMost40()
        {
            Assert.AreEqual("Janmashtami Special", ShangarNames.Clean("  Janmashtami \n  Special\t"));
            Assert.IsNull(ShangarNames.Clean("   "));
            Assert.IsNull(ShangarNames.Clean(null));
            Assert.AreEqual("જન્માષ્ટમી વિશેષ", ShangarNames.Clean("જન્માષ્ટમી  વિશેષ"), "Gujarati kept");
            Assert.AreEqual(ShangarNames.MaxLength, ShangarNames.Clean(new string('a', 80)).Length);
        }

        [Test]
        public void LookDownload_FileName_NoPersonalData()
        {
            var at = new DateTime(2026, 12, 5, 19, 30, 5);
            Assert.AreEqual("SatsangSpark_Shangar_krishna_20261205_193005.png", DressUpDesign.LookFileName("krishna", at));
            Assert.AreEqual("SatsangSpark_Shangar_look_20261205_193005.png", DressUpDesign.LookFileName("../ક", at), "only safe characters");
        }

        // ---- The optional name: device only ----

        sealed class Api : IDressUpApi
        {
            public readonly List<ShangarRequest> Saved = new List<ShangarRequest>();
            long next = 20;
            public Task<DressUpCatalog> GetDressUpCatalog() => Task.FromResult(new DressUpCatalog { idols = new List<DressUpIdol>() });
            public Task<DressUpState> GetDressUp(long profileId) => Task.FromResult(new DressUpState { profileId = profileId });
            public Task<DressUpBuyResult> BuyDressUpItem(long profileId, long itemId, string transactionId) => throw new NotSupportedException();
            public Task<ShangarResponse> SaveShangar(long profileId, ShangarRequest request)
            {
                Saved.Add(request);
                return Task.FromResult(new ShangarResponse { shangar = new Shangar { id = ++next, idol = request.idol, items = request.items, createdAt = "2026-12-05T10:00:00.000Z" } });
            }
            public Task<ShangarDeleted> DeleteShangar(long profileId, long shangarId) => Task.FromResult(new ShangarDeleted { deleted = true, id = shangarId });
        }

        [Test]
        public void SaveWithName_DeviceFallback_RemovedWithTheShangar()
        {
            var api = new Api();
            var secure = new MemoryStore();
            var dress = new DressUpService(api, new MemoryStore(), new DressUpCache(secure), new RewardAttempts(secure));
            var items = new Dictionary<string, long> { ["headwear"] = 30 };

            var named = dress.Save(7, "krishna", items, "  Diwali   Look ").Result;
            var plain = dress.Save(7, "krishna", items).Result;
            Assert.AreEqual("Diwali Look", dress.ShangarName(7, named.id));
            Assert.IsNull(dress.ShangarName(7, plain.id), "no name: the row says \"{Idol} Shangar\"");
            Assert.IsNull(dress.ShangarName(8, named.id), "per profile");
            Assert.AreEqual("Diwali Look", api.Saved[0].name, "sent to the server, cleaned (ShangarNameServer5DecTests)");
            Assert.AreEqual(new DressUpCache(secure).Name(7, named.id), "Diwali Look", "the server answered without a name: device fallback kept (restart)");

            dress.Delete(7, named.id).Wait();
            Assert.IsNull(dress.ShangarName(7, named.id), "deleted with the Shangar");
            dress.Cache.PutName(7, plain.id, "Holi");
            dress.Clear();
            Assert.IsNull(dress.ShangarName(7, plain.id), "log out / account deletion: gone");

            StringAssert.Contains("App.DressUp.Save(profileId, idol.key, DressUpRules.SaveItems(idol, look), name)", Source("Scripts/UI/Screens/DressingScreen.cs"));
            StringAssert.Contains("ShangarNames.Shown(s, App.DressUp?.ShangarName(profileId, s.id))", Source("Scripts/UI/Screens/ShangarGalleryScreen.cs"));
        }

        // ---- Screens ----

        [Test]
        public void Shringar_TitleOrnamentCards_FutureNote_LockedTiles()
        {
            var page = Load("Screens/DressUp");
            Assert.IsNotNull(page.Q<VisualElement>("top-bar"));
            Assert.IsNotNull(page.Q<VisualElement>("title-ornament"));
            Assert.IsNotNull(page.Q<VisualElement>("idol-grid"));
            Assert.IsNotNull(page.Q<Button>("previous-button"));
            // Since 14 Dec 2026: client picture tiles (four since 15 Dec 2026), the lock is in each picture (DressUpShringarArt14DecTests).
            Assert.AreEqual(ShringarPage.SoonKeys.Length, page.Query<Button>(className: "shringar-soon").ToList().Count);
            var uxml = Source("UI/Resources/Screens/DressUp.uxml");
            StringAssert.Contains("#dressup.shringar_title", uxml);
            StringAssert.Contains("#dressup.future_note", uxml);
            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.Contains("card.AddToClassList(DressUpDesign.ThemeClass(idol.key));", code);
            StringAssert.Contains("SetText(openText, \"dressup.open\");", code);
            StringAssert.Contains("new DressingScreen(ProfileId, key)", code, "the whole card opens the idol");
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.Contains("background-color: var(--color-dressup-blue);", uss, "Krishna's Open button is blue");
            StringAssert.Contains("background-color: var(--color-dressup-button-warm);", uss, "Thakorji's is gold-orange");
        }

        [Test]
        public void Dressing_LargeStage_RightColumn_BottomStrip_ThreeButtons()
        {
            var page = Load("Screens/Dressing");
            foreach (var name in new[] { "top-bar", "title-ornament", "stage", "preview-slot", "rail", "panel", "strip", "all-items", "view-all", "category-title" })
                Assert.IsNotNull(page.Q(name), name);
            foreach (var name in new[] { "save-button", "previous-button", "download-button", "shorts-button", "save-confirm", "save-cancel" })
                Assert.IsNotNull(page.Q<Button>(name), name);
            Assert.IsNotNull(page.Q<TextField>("shangar-name"), "the optional name at Save");

            Decorations.Apply(page);
            Assert.AreEqual(ScrollViewMode.Horizontal, page.Q<ScrollView>("strip").mode, "the items: one sideways strip");
            Assert.AreEqual(ScrollViewMode.Vertical, page.Q<ScrollView>("rail").mode, "the categories: top to bottom");
            Assert.AreEqual(ScrollerVisibility.Hidden, page.Q<ScrollView>("strip").horizontalScrollerVisibility, "no bars");
            Assert.IsNull(page.Q<ScrollView>("scroll"), "the screen itself does not scroll: the stage takes the free height");

            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.dressing__stage \{[^}]*flex-grow: 1;", uss, "the idol gets most of the screen");
            StringAssert.IsMatch(@"\.dressing__rail \{[^}]*position: absolute;[^}]*right: 4px;", uss, "the column over the stage, on the right");
            StringAssert.IsMatch(@"\.unity-button\.dressup-item\.dressup-item--worn[^{]*\{[^}]*border-color: var\(--color-brand-orange\);", uss, "worn = orange border");

            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("else DressUpArt.ApplyStage(stageBox);", code, "the arch, unless the client drew the page (Thakorji, 15 Dec 2026)");
            StringAssert.Contains("preview.Area = new FigureArea", code, "the idol as tall as the stage (FigureFit since 14 Dec 2026)");
            // The client's Shangar port (PR #1, 22 Dec 2026) copies each entry to unlock its local categories.
            StringAssert.Contains("foreach (var rawEntry in DressUpDesign.Rail(idol, pictures))", code);
            // Locked toast: "Coming soon!", or "Backgrounds are coming soon." on the local Thakorji Shangar (23 Dec 2026).
            StringAssert.Contains("var lockedToast = Loc.Get(LockedToastKey(entry.Key, localShangar));", code);
            StringAssert.Contains("if (entry.Locked) button.clicked += () => App.Shell.Toast(lockedToast);", code);
            Assert.AreEqual("home.coming_soon_toast", DressingScreen.LockedToastKey("backgrounds", localShangar: false), "Krishna / server items unchanged");
            StringAssert.Contains("OnClick(\"shorts-button\", () => App.Shell.Toast(Loc.Get(\"home.coming_soon_toast\")));", code);
            // Since the client's Shangar port the PNG comes from ShangarRenderer or, in local Thakorji mode, the atlas compositor.
            StringAssert.Contains("png = result.Png;", code, "server look: ShangarRenderer, full canvas size");
            StringAssert.Contains("png = await localAtlas.RenderExportPngAsync(", code, "local Thakorji Shangar: full stage size");
            StringAssert.Contains("PhotoGallery.Save(png, DressUpDesign.LookFileName(idol.key, DateTime.Now), Loc.Get(\"dressup.share_title\"))", code,
                "Download Image: the look being dressed");
            StringAssert.Contains("SparksText.Number(item.price)", code, "price with the Spark icon");
            StringAssert.Contains("DressUpRules.IsFree(item) ? \"dressup.free\" : \"dressup.owned\"", code);
        }

        [Test]
        public void Gallery_Rows_RoundPicture_NameDate_GreenDownload_RedDelete_Quote()
        {
            var page = Load("Screens/ShangarGallery");
            Assert.IsNotNull(page.Q<VisualElement>("list"));
            Assert.IsNotNull(page.Q<VisualElement>("footer-lotus"));
            StringAssert.Contains("#dressup.gallery_quote", Source("UI/Resources/Screens/ShangarGallery.uxml"));
            var code = Source("Scripts/UI/Screens/ShangarGalleryScreen.cs");
            StringAssert.Contains("IconButton(\"download\", DressUpGlyph.Kind.Download, \"dressup.download\")", code);
            StringAssert.Contains("IconButton(\"delete\", DressUpGlyph.Kind.Trash, \"dressup.delete\")", code);
            StringAssert.Contains("SparksText.ShortDate(s.createdAt)", code, "date + time on one line (DressUpSymmetry5DecTests)");
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.shangar-row__pic \{[^}]*border-radius: 32px;", uss, "round picture (64 dp)");
            StringAssert.Contains("border-color: var(--color-dressup-green);", uss);
            StringAssert.Contains("border-color: var(--color-dressup-red);", uss);
        }

        [Test]
        public void TopBars_HostTheBackArrow_InTheRow()
        {
            foreach (var s in new[] { "DressUp", "Dressing", "ShangarGallery" })
                StringAssert.Contains("protected override VisualElement BackArrowHost => topBar;", Source($"Scripts/UI/Screens/{s}Screen.cs"), s);
            var root = new VisualElement();
            var host = new VisualElement();
            host.Add(new Label("title"));
            root.Add(host);
            BackArrow.AttachTo(root, () => { }, "common.back", host);
            Assert.IsTrue(host[0].ClassListContains(BackArrow.ArrowClass), "first in the top bar");
            Assert.IsTrue(host[0].ClassListContains(BackArrow.InlineClass));
            StringAssert.Contains("BackArrow.AttachTo(Root, GoBack, BackArrowLabelKey, BackArrowHost);", Source("Scripts/UI/AppScreen.cs"));
        }

        [Test]
        public void ScrollStyle_HorizontalOnlyByClass()
        {
            var strip = new ScrollView();
            strip.AddToClassList(ScrollStyle.HorizontalClass);
            ScrollStyle.Apply(strip);
            Assert.AreEqual(ScrollViewMode.Horizontal, strip.mode);
            var normal = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            ScrollStyle.Apply(normal);
            Assert.AreEqual(ScrollViewMode.Vertical, normal.mode, "every other ScrollView stays vertical only");
            var uxml = Directory.GetFiles(Path.Combine(Project, "UI"), "*.uxml", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains(ScrollStyle.HorizontalClass)).Select(Path.GetFileName).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Dressing.uxml" }, uxml,
                "only the Dress Up item strip scrolls sideways (the Shringar coming-soon row fits the screen since 16 Dec 2026)");
        }

        [Test]
        public void Palette_ThemeVariables_MatchAnimationConfig()
        {
            var theme = Source("UI/Styles/Theme.uss");
            foreach (var (variable, color) in new[]
                     {
                         ("--color-dressup-gold", AnimationConfig.DressUpGold), ("--color-dressup-gold-light", AnimationConfig.DressUpGoldLight),
                         ("--color-dressup-maroon", AnimationConfig.DressUpMaroon), ("--color-dressup-blue", AnimationConfig.DressUpBlue),
                         ("--color-dressup-cream", AnimationConfig.DressUpCream),
                     })
            {
                var m = Regex.Match(theme, Regex.Escape(variable) + @":\s*(#[0-9A-Fa-f]{6});");
                Assert.IsTrue(m.Success, variable);
                Assert.AreEqual(m.Groups[1].Value.ToUpperInvariant(), "#" + ColorUtility.ToHtmlStringRGB(color), variable);
            }
            var uss = Regex.Replace(Source("UI/Resources/Screens/DressUp.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            Assert.IsFalse(Regex.IsMatch(uss, @"#[0-9A-Fa-f]{3,8}\b|rgba?\("), "colours only from Theme.uss variables");
        }

        [Test]
        public void Titles_InBaloo_HaveEveryCharacter_EnglishAndGujarati()
        {
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            foreach (var selector in new[] { ".dressup-hero__title {", ".dressup-card__title {", ".dressing__title {", ".gallery__title {" })
            {
                int at = uss.IndexOf(selector, StringComparison.Ordinal);
                Assert.GreaterOrEqual(at, 0, selector);
                StringAssert.Contains("BalooBhai2-ExtraBold", uss.Substring(at, uss.IndexOf('}', at) - at), selector + ": the decorative title font");
            }
            var baloo = PhoneFixes5NovTests.FontCharacters("BalooBhai2-ExtraBold.ttf");
            foreach (var lang in new[] { "en", "gu" })
            {
                var loc = LocFile(lang);
                foreach (var key in new[] { "dressup.shringar_title", "dressup.idol_title", "dressup.gallery_title", "dressup.save" })
                {
                    var text = loc[key].Replace("{0}", "") + "Thakorji Krishna ઠાકોરજી કૃષ્ણ";
                    var missing = text.Where(c => !char.IsWhiteSpace(c) && !baloo.Contains(c)).ToArray();
                    Assert.IsEmpty(missing, $"{lang}.{key}");
                }
            }
        }

        [Test]
        public void ReduceMotion_NoNewLoops_OnlyTheSharedHelpers()
        {
            foreach (var file in new[] { "Scripts/UI/Screens/DressingScreen.cs", "Scripts/UI/Screens/DressUpScreen.cs",
                         "Scripts/UI/Screens/ShangarGalleryScreen.cs", "Scripts/UI/DressUp/DressUpArt.cs" })
            {
                var code = Source(file);
                StringAssert.DoesNotContain("schedule.Execute", code, file + ": no own animation loop");
                StringAssert.DoesNotContain("experimental.animation", code, file + ": Motion helpers only (they respect reduce motion)");
            }
        }

        [Test]
        public void Texts_InEnglishAndGujarati_GujaratiMarkedForReview()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsTrue(en.ContainsKey(key), "en: " + key);
                Assert.IsTrue(gu.ContainsKey(key), "gu: " + key);
                Assert.AreNotEqual(en[key], gu[key], key + ": translated");
            }
            // The client's word in English is "Shangar" (14 Dec 2026: their card art, Gujarati શણગાર); key names unchanged.
            Assert.AreEqual("Shangar", en["dressup.shringar_title"]);
            StringAssert.StartsWith("Choose a Shangar experience", en["dressup.shringar_subtitle"]);
            Assert.AreEqual("More Shangar themes coming in future updates.", en["dressup.future_note"]);
            foreach (var pair in en)
                StringAssert.DoesNotContain("Shringar", pair.Value, pair.Key);
            Assert.AreEqual("Every Shangar is a memory of your love.", en["dressup.gallery_quote"]);
            Assert.AreEqual("Download Image", en["dressup.download_image"]);
            Assert.AreEqual("Special Effects", en["dressup.rail_effects"]);

            // The client's spelling (their Dressup tab picture, 14 Dec 2026): "શણગાર" everywhere, never "શૃંગાર".
            Assert.AreEqual("શણગાર", gu["dressup.shringar_title"]);
            StringAssert.StartsWith("શણગાર ", gu["dressup.shringar_subtitle"]);
            StringAssert.Contains("શણગાર", gu["dressup.future_note"]);
            StringAssert.Contains("શણગાર", gu["dressup.idol_title"], "the dressing screen's title, the same word");
            foreach (var pair in gu)
                StringAssert.DoesNotContain("શૃંગાર", pair.Value, pair.Key);
        }
    }
}
