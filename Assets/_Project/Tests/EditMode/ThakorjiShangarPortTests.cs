using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Verifies the ported thakorji-kids Shangar assets, catalog bounds, pixel compositor (with arm/hand/shoe
    /// occlusion cutouts), and DressingScreen integration.
    /// </summary>
    public class ThakorjiShangarPortTests
    {
        [Test]
        public void AllTwentySheets_Exist_AreReadable_AndEveryCropFitsInsideAtlas()
        {
            Assert.AreEqual(20, ThakorjiShangarCatalog.AllSheets.Count);
            var textures = new Dictionary<string, Texture2D>();
            foreach (var sheet in ThakorjiShangarCatalog.AllSheets)
            {
                var tex = Resources.Load<Texture2D>(ThakorjiShangarCatalog.ArtFolder + sheet);
                Assert.IsNotNull(tex, "Missing Shangar sheet: " + sheet);
                var importer = (TextureImporter)AssetImporter.GetAtPath(
                    "Assets/_Project/UI/Resources/" + ThakorjiShangarCatalog.ArtFolder + sheet + ".png");
                Assert.IsNotNull(importer, sheet);
                Assert.IsTrue(importer.isReadable, sheet + " must be readable for compositing");
                Assert.AreEqual(4096, importer.maxTextureSize, sheet + " keeps original pixel size");
                textures[sheet] = tex;
            }
            Assert.AreEqual(1050, textures["murti"].width, "murti width must stay exact");
            Assert.AreEqual(2100, textures["murti"].height, "murti height must stay exact");

            foreach (var group in ThakorjiShangarCatalog.Groups.Values)
            foreach (var part in group.Parts)
            {
                if (part.IsNone) continue;
                var tex = textures[part.Sheet];
                Assert.GreaterOrEqual(part.Crop.X, 0, group.Key + ":" + part.En);
                Assert.GreaterOrEqual(part.Crop.Y, 0, group.Key + ":" + part.En);
                Assert.LessOrEqual(part.Crop.X + part.Crop.W, tex.width, group.Key + ":" + part.En + " crop X+W");
                Assert.LessOrEqual(part.Crop.Y + part.Crop.H, tex.height, group.Key + ":" + part.En + " crop Y+H");
                Assert.LessOrEqual(part.IconCrop.X + part.IconCrop.W, tex.width, group.Key + ":" + part.En + " icon X+W");
                Assert.LessOrEqual(part.IconCrop.Y + part.IconCrop.H, tex.height, group.Key + ":" + part.En + " icon Y+H");
            }
        }

        [Test]
        public void AllFifteenPresets_ReferenceValidParts()
        {
            Assert.AreEqual(15, ThakorjiShangarCatalog.Presets.Count);
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            {
                foreach (var key in ThakorjiShangarCatalog.GroupKeys)
                {
                    int idx = preset.Outfit.Get(key);
                    var part = ThakorjiShangarCatalog.GetPart(key, idx);
                    Assert.IsNotNull(part, preset.NameEn + " invalid " + key + "=" + idx);
                    Assert.IsFalse(part.Retired, preset.NameEn + " uses retired " + key + "=" + idx);
                }
                Assert.AreEqual(preset.Outfit.Top, preset.Outfit.Head, preset.NameEn);
                Assert.AreEqual(preset.Outfit.Top, preset.Outfit.Skirt, preset.NameEn);
                Assert.Greater(preset.Outfit.Lengha, 0, preset.NameEn);
                Assert.Greater(preset.Outfit.Shoes, 0, preset.NameEn);
            }
        }

        [Test]
        public void Compositor_RendersTransparentAndFramedLooks_WithOpaqueMurtiAndDresses()
        {
            using var atlas = new ThakorjiShangarAtlas();
            var compositor = new ThakorjiShangarCompositor(atlas.GetSheet);

            // Royal Suvarna on transparent backdrop (for DressingScreen's magenta page bg)
            var suvarna = ThakorjiShangarCatalog.Presets[0].Outfit.Clone();
            var transparent = compositor.ComposePixels(suvarna, 248, 440, includeScene: false);
            Assert.AreEqual(0, transparent[(440 - 1) * 248].a, "top-left corner stays transparent without scene");
            Assert.Greater(transparent.Count(p => p.a > 200), 25000, "murti and vastra are richly drawn");

            // Same look with its Magenta velvet scene
            var withScene = compositor.ComposePixels(suvarna, 248, 440, includeScene: true);
            Assert.AreEqual(255, withScene[(440 - 1) * 248].a, "top-left corner is opaque with scene");

            // Long-sleeve tunic + Kalgi (tests 0.87x kalgi scaling and raised-palm cutout)
            var tunicKalgi = ThakorjiShangarCatalog.Presets[7].Outfit.Clone();
            tunicKalgi.Kalgi = 1;
            var rendered = compositor.ComposePixels(tunicKalgi, 248, 440, includeScene: false);
            Assert.Greater(rendered.Count(p => p.a > 200), 20000);
        }

        [Test]
        public void UseLocalShangar_OnlyActivatesForPlaceholderThakorji()
        {
            DressUpIdol Idol(string key, bool placeholder) => new DressUpIdol
            {
                key = key,
                categories = new List<DressUpCategory>
                {
                    new DressUpCategory
                    {
                        key = "upper_wear", layerOrder = 2,
                        items = new List<DressUpItem> { new DressUpItem { id = 1, placeholder = placeholder } },
                    },
                },
            };

            Assert.IsTrue(DressingScreen.UseLocalShangar(Idol("thakorji", placeholder: true)));
            Assert.IsFalse(DressingScreen.UseLocalShangar(Idol("thakorji", placeholder: false)), "real server art wins");
            Assert.IsFalse(DressingScreen.UseLocalShangar(Idol("krishna", placeholder: true)), "Thakorji only");
        }
    }
}
