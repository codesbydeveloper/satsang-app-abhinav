using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI.Screens;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client decision 23 Dec 2026: Shangar Backgrounds stay LOCKED (opened later, after launch). The local Thakorji
    /// Shangar had opened them for everyone. Since part 3 (24 Dec 2026) the lock is the server's: the Thakorji Shangar
    /// catalogue (GET …/thakorji-shangar, lockedCategories / categories[].locked; <see cref="ShangarBackgrounds.IsOpen"/>,
    /// <see cref="ShangarBackgrounds.LocalOpens"/>); no catalogue = locked. While locked:
    /// the category keeps its lock, a tap says "Backgrounds are coming soon." (en + gu), no scene is worn, shown, in Full
    /// view or downloaded, and presets keep everything except their scene. Krishna and server items are unchanged.
    /// </summary>
    public class ShangarBackgroundsLocked23DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");

        const string English = "Backgrounds are coming soon.";
        const string Gujarati = "પૃષ્ઠભૂમિ ટૂંક સમયમાં આવશે.";

        static DressUpCategory Cat(string key, int layer, int items = 0)
        {
            var c = new DressUpCategory { key = key, layerOrder = layer, items = new List<DressUpItem>() };
            for (int i = 1; i <= items; i++) c.items.Add(new DressUpItem { id = layer * 100 + i, sortOrder = i, placeholder = true });
            return c;
        }

        /// <summary>The server's Thakorji with placeholder items (the local Shangar's case); extra categories appended.</summary>
        static DressUpIdol Thakorji(params DressUpCategory[] more) => new DressUpIdol
        {
            key = "thakorji",
            categories = new List<DressUpCategory>
            {
                Cat("lower_wear", 1, 1), Cat("upper_wear", 2, 1), Cat("shoes", 3, 1), Cat("bracelets", 4, 1),
                Cat("earrings", 5, 1), Cat("accessories", 6, 1), Cat("headwear", 7, 1),
            }.Concat(more).ToList(),
        };

        /// <summary>The server's Thakorji Shangar catalogue (no items needed for the locks).</summary>
        static ThakorjiShangarState ServerState(bool backgroundsLocked) => new ThakorjiShangarState
        {
            categories = new List<ShangarServerCategory>
            {
                new ShangarServerCategory { key = "backgrounds", locked = backgroundsLocked },
                new ShangarServerCategory { key = "accessories", locked = false },
            },
            lockedCategories = backgroundsLocked ? new List<string> { "backgrounds" } : new List<string>(),
            items = new List<ShangarServerItem>(),
        };

        static IEnumerable<int> SceneIndexes => ThakorjiShangarCatalog.Groups["scene"].Parts.Where(p => !p.IsNone).Select(p => p.Index);

        // ---- Locked unless the server unlocks them ----

        [Test]
        public void Backgrounds_LockedWhileTheServerHasNoBackgroundItems()
        {
            Assert.IsFalse(ShangarBackgrounds.IsOpen(ServerState(backgroundsLocked: true)), "the server locks Backgrounds");
            Assert.IsFalse(ShangarBackgrounds.IsOpen(null), "no catalogue (loading, error): locked");
            var onlyList = ServerState(backgroundsLocked: false);
            onlyList.categories[0].locked = false;
            onlyList.lockedCategories = new List<string> { "backgrounds" };
            Assert.IsFalse(ShangarBackgrounds.IsOpen(onlyList), "lockedCategories alone locks it");
            var entry = DressUpDesign.Rail(Thakorji(), pictures: true).Single(e => e.Key == ShangarBackgrounds.Key);
            Assert.IsTrue(entry.Locked, "the rail keeps Backgrounds locked");
        }

        [Test]
        public void Backgrounds_LocalShangar_StayLocked_OtherLocalCategoriesOpen()
        {
            Assert.IsFalse(ShangarBackgrounds.LocalUnlocks(ShangarBackgrounds.Key, backgroundsOpen: false), "locked in local mode");
            Assert.IsTrue(ShangarBackgrounds.LocalUnlocks("accessories", backgroundsOpen: false), "the other local categories open");
            Assert.IsFalse(ShangarBackgrounds.LocalUnlocks("special_effects", backgroundsOpen: false), "no local items: stays locked");
            Assert.IsFalse(ShangarBackgrounds.CanWear(ShangarBackgrounds.SceneGroup, backgroundsOpen: false), "no background item worn");
            Assert.IsTrue(ShangarBackgrounds.CanWear("top", backgroundsOpen: false));

            var locked = ServerState(backgroundsLocked: true);
            Assert.IsFalse(ShangarBackgrounds.LocalOpens(ShangarBackgrounds.Key, locked), "the server's lock");
            Assert.IsTrue(ShangarBackgrounds.LocalOpens("accessories", locked));
            Assert.IsFalse(ShangarBackgrounds.LocalOpens("special_effects", locked), "no local items");
            Assert.IsFalse(ShangarBackgrounds.LocalOpens(ShangarBackgrounds.Key, null), "no catalogue: locked");

            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("backgroundsOpen = ShangarBackgrounds.IsOpen(shangarState);", code, "decided by the server's catalogue on every render");
            StringAssert.Contains("entry.Locked = !ShangarBackgrounds.LocalOpens(entry.Key, shangarState);", code);
            StringAssert.Contains("|| (localShangar && ShangarBackgrounds.LocalOpens(category, shangarState)));", code,
                "an open Backgrounds category from before falls back to the first category");
            StringAssert.Contains("case ThakorjiShangarRules.TapAction.Locked:", code, "a background item only says coming soon");
            StringAssert.DoesNotContain("ShangarBackgrounds.IsOpen(idol)", code, "the local rule is gone");
        }

        [Test]
        public void Backgrounds_UnlockWhenTheServerUnlocksTheCategory()
        {
            var open = ServerState(backgroundsLocked: false);
            Assert.IsTrue(ShangarBackgrounds.IsOpen(open), "the admin unlocked Backgrounds");
            Assert.IsTrue(ShangarBackgrounds.LocalOpens(ShangarBackgrounds.Key, open));
            var idol = Thakorji(Cat("backgrounds", 8, 2));
            Assert.IsFalse(DressUpDesign.Rail(idol, pictures: true).Single(e => e.Key == ShangarBackgrounds.Key).Locked, "Krishna / server rail unchanged");
            Assert.IsTrue(ShangarBackgrounds.LocalUnlocks(ShangarBackgrounds.Key, backgroundsOpen: true));
            Assert.IsTrue(ShangarBackgrounds.CanWear(ShangarBackgrounds.SceneGroup, backgroundsOpen: true));
            var look = ThakorjiShangarCatalog.Presets[0].Outfit.Clone();
            look.Scene = SceneIndexes.First();
            Assert.IsFalse(ShangarBackgrounds.Enforce(look, backgroundsOpen: true), "an open scene stays");
            Assert.IsTrue(ShangarBackgrounds.IncludesScene(look, backgroundsOpen: true), "Full view / Download show it");
        }

        [Test]
        public void LockedCategory_ShowsTheLock()
        {
            // The client's Backgrounds picture has its lock drawn in it; the round button adds the lock icon.
            Assert.IsTrue(File.Exists(Path.Combine(Project, "UI/Resources/Art/dressup/thakorji_cat_backgrounds.png")));
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("button.EnableInClassList(\"dressing-cat--locked\", entry.Locked);", code);
            StringAssert.Contains("var lockIcon = new ArtElement(\"lock\", 0)", code);
            int opened = 0, soon = 0;
            var entry = DressUpDesign.Rail(Thakorji(), pictures: true).Single(e => e.Key == ShangarBackgrounds.Key);
            DressingScreen.TapOf(entry, () => opened++, () => soon++)();
            Assert.AreEqual(0, opened, "never opens");
            Assert.AreEqual(1, soon, "only the toast");
        }

        // ---- The toast, en + gu ----

        [Test]
        public void Toast_BackgroundsAreComingSoon_EnglishAndGujarati()
        {
            Assert.AreEqual(ShangarBackgrounds.SoonKey, DressingScreen.LockedToastKey(ShangarBackgrounds.Key, localShangar: true));
            Assert.AreEqual("home.coming_soon_toast", DressingScreen.LockedToastKey("special_effects", localShangar: true));
            Assert.AreEqual("home.coming_soon_toast", DressingScreen.LockedToastKey(ShangarBackgrounds.Key, localShangar: false),
                "Krishna / server items keep their toast");

            var en = JObject.Parse(Source("Localization/en.json"));
            var gu = JObject.Parse(Source("Localization/gu.json"));
            Assert.AreEqual(English, (string)en[ShangarBackgrounds.SoonKey]);
            Assert.AreEqual(Gujarati, (string)gu[ShangarBackgrounds.SoonKey]);
            var language = Loc.Language;
            try
            {
                Loc.Load(Loc.English, Source("Localization/en.json"));
                Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
                Loc.SetLanguage(Loc.English);
                Assert.AreEqual(English, Loc.Get(DressingScreen.LockedToastKey(ShangarBackgrounds.Key, localShangar: true)));
                Loc.SetLanguage(Loc.Gujarati);
                Assert.AreEqual(Gujarati, Loc.Get(DressingScreen.LockedToastKey(ShangarBackgrounds.Key, localShangar: true)));
            }
            finally { Loc.SetLanguage(language); }
        }

        // ---- No scene while locked ----

        [Test]
        public void Preview_NoScene_OldSceneCleared_DefaultHasNone()
        {
            foreach (int scene in SceneIndexes)
            {
                var look = ThakorjiShangarCatalog.Presets[0].Outfit.Clone();
                look.Scene = scene;
                Assert.IsTrue(ShangarBackgrounds.Enforce(look, backgroundsOpen: false), "scene " + scene + " is taken off");
                Assert.AreEqual(-1, look.Scene, "scene " + scene);
                Assert.IsNull(ThakorjiShangarStage.ScenePart(look), "nothing to draw behind Thakorji");
            }
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("localOutfit = ShangarBackgrounds.FromPreset(ThakorjiShangarCatalog.Presets[0], backgroundsOpen: false);", code,
                "the default look has no Background");
            StringAssert.Contains("ShangarBackgrounds.Enforce(localOutfit, backgroundsOpen);", code, "an old scene is cleared");
            int enforce = code.IndexOf("ShangarBackgrounds.Enforce(localOutfit, backgroundsOpen);", System.StringComparison.Ordinal);
            int drawn = code.IndexOf("localSceneTexture = localAtlas.RenderScene(localOutfit, localSceneTexture);", System.StringComparison.Ordinal);
            Assert.Less(enforce, drawn, "cleared before the scene layers are drawn");
        }

        [Test]
        public void FullViewAndDownload_NoSceneWhileLocked()
        {
            var look = ThakorjiShangarCatalog.Presets[0].Outfit.Clone();
            look.Scene = SceneIndexes.First();
            Assert.IsFalse(ShangarBackgrounds.IncludesScene(look, backgroundsOpen: false), "even a scene left in the outfit");
            Assert.IsFalse(ShangarBackgrounds.IncludesScene(null, backgroundsOpen: true));
            look.Scene = -1;
            Assert.IsFalse(ShangarBackgrounds.IncludesScene(look, backgroundsOpen: true));

            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("RenderFullAsync(localOutfit, includeScene: ShangarBackgrounds.IncludesScene(localOutfit, backgroundsOpen), fullTexture)", code);
            StringAssert.Contains("RenderExportPngAsync(localOutfit, includeScene: ShangarBackgrounds.IncludesScene(localOutfit, backgroundsOpen));", code);
        }

        [Test]
        public void Presets_ApplyEverythingExceptTheScene()
        {
            var withScene = ThakorjiShangarCatalog.Presets.Where(p => p.Outfit.Scene >= 0).ToList();
            Assert.IsNotEmpty(withScene, "the catalog has presets with a scene");
            foreach (var preset in withScene)
            {
                var locked = ShangarBackgrounds.FromPreset(preset, backgroundsOpen: false);
                Assert.AreEqual(-1, locked.Scene, preset.NameEn + ": no scene");
                foreach (var group in ThakorjiShangarCatalog.Groups.Keys.Where(g => g != ShangarBackgrounds.SceneGroup))
                    Assert.AreEqual(preset.Outfit.Get(group), locked.Get(group), preset.NameEn + ": " + group);
                Assert.AreEqual(preset.Outfit.Scene, ShangarBackgrounds.FromPreset(preset, backgroundsOpen: true).Scene,
                    preset.NameEn + ": the scene once unlocked");
                Assert.GreaterOrEqual(preset.Outfit.Scene, 0, "the catalog's preset itself is untouched");
            }
            Assert.IsNull(ShangarBackgrounds.FromPreset(null, backgroundsOpen: false));
        }

        [Test]
        public void KrishnaAndCompositor_Untouched()
        {
            var krishna = new DressUpIdol { key = "krishna", categories = new List<DressUpCategory> { Cat("upper_wear", 1, 1) } };
            Assert.IsFalse(DressingScreen.UseLocalShangar(krishna), "never the local Shangar");
            StringAssert.DoesNotContain("ShangarBackgrounds", Source("Scripts/Core/ThakorjiShangarCompositor.cs"));
        }
    }
}
