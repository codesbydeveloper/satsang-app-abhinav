using UnityEditor;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Import settings for Om's artwork in Assets/_Project/UI/Resources/Art (see ArtLibrary): crisp UI textures
    /// (no mipmaps, clamped edges, alpha kept, high-quality compression). Drop a PNG in, nothing else to set.
    /// Always a plain 2D texture: ArtLibrary and AvatarImage load Texture2D, and a .meta that says otherwise (the
    /// Spark's first .meta files came in as Cubemaps, so Resources.Load&lt;Texture2D&gt; returned null) is corrected here.
    /// </summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        const string ArtFolder = "Assets/_Project/UI/Resources/Art/";
        public const string AvatarFolder = ArtFolder + "avatars/";

        /// <summary>The 16 avatars (1254 px PNGs from the client) are never shown larger than ~120 px: 512 is plenty.</summary>
        public const int AvatarMaxSize = 512;

        /// <summary>The client's festive background (SetupBackground, 18 Nov 2026) fills the screen width: up to 2048.</summary>
        public const string FestiveBackgroundPath = ArtFolder + "client/bg_festive.png";
        public const int FestiveBackgroundMaxSize = 2048;

        /// <summary>The client's white Spark, transparent copy (18 Nov 2026): shown at 20–40 dp, so 256 is plenty.</summary>
        public const string SparkWhitePath = ArtFolder + "client/spark_white_clear.png";
        public const int SparkWhiteMaxSize = 256;

        /// <summary>The client's path card pictures (20 Nov 2026; optional _gu copies): full card width, so up to 1024.</summary>
        public const string PathCardPrefix = ArtFolder + "client/path_";
        public const int PathCardMaxSize = 1024;

        /// <summary>
        /// The client's game-style Home art (Art/home, 2 Dec 2026): the full-screen background up to 2048; the logo, the
        /// Featured frame and the bottom bar (wide, shown up to the 520 dp column) up to 1024; the ring / bar icons and the
        /// avatar frame (shown at most ~130 dp) up to 512. No mipmaps, alpha kept (the settings above).
        /// </summary>
        public const string HomeFolder = ArtFolder + "home/";
        public const string HomeBackgroundPath = HomeFolder + "home_bg.png", HomeHeaderPath = HomeFolder + "home_header.png";
        public const int HomeBackgroundMaxSize = 2048, HomeWideMaxSize = 1024, HomeIconMaxSize = 512;
        public static readonly string[] HomeWide = { "home_logo.png", "home_logo_dark_bg.png", "home_middle_frame.png", "home_bottom_bar.png" };

        /// <summary>The largest import size for a texture in Art/home.</summary>
        public static int HomeMaxSize(string assetPath) =>
            assetPath == HomeBackgroundPath || assetPath == HomeHeaderPath ? HomeBackgroundMaxSize   // the header as sharp as the picture it was cut from
            : System.Array.IndexOf(HomeWide, assetPath.Substring(HomeFolder.Length)) >= 0 ? HomeWideMaxSize : HomeIconMaxSize;

        /// <summary>The client's final Daily Spin art (Art/spin, 7 Dec 2026): sprites, 1024 (the wide titles, en + gu, up to 2048).</summary>
        public const string SpinFolder = ArtFolder + "spin/";
        public const string SpinTitlePrefix = SpinFolder + "spin_title_logo";
        public const int SpinMaxSize = 1024, SpinTitleMaxSize = 2048;

        /// <summary>
        /// The client's Shringar art (Art/dressup, 14 Dec 2026): the full-page background up to 2048; the square idol cards
        /// and the coming-soon tiles (at most ~440 dp) up to 1024. No Read/Write.
        /// </summary>
        public const string DressUpFolder = ArtFolder + "dressup/";
        public const string ShringarBackgroundPath = DressUpFolder + "shringar_bg.png";
        public const int ShringarBackgroundMaxSize = 2048, DressUpMaxSize = 1024;

        /// <summary>
        /// The Shringar page title picture (client, 18 Dec 2026; 2172 × 724, about 75 % of the screen width, so up to 2048 like
        /// the Daily Spin titles), and its Gujarati copy when it arrives (same name + _gu): a sprite, like the Daily Spin art.
        /// </summary>
        public const string ShringarTitlePrefix = DressUpFolder + "dressup_title";
        public const int ShringarTitleMaxSize = 2048;

        /// <summary>
        /// The dressing screen's pictures (15 Dec 2026, DressingPage): an idol's page background up to 2048, its category
        /// pictures (shown at most ~80 dp) up to 512.
        /// </summary>
        public const string PageBackgroundEnd = "_page_bg.png", CategoryPart = "_cat_";
        public const int DressingBackgroundMaxSize = 2048, DressingCategoryMaxSize = 512;

        /// <summary>The largest import size for a texture in Art/dressup.</summary>
        public static int DressUpSize(string assetPath) =>
            assetPath == ShringarBackgroundPath ? ShringarBackgroundMaxSize
            : assetPath.StartsWith(ShringarTitlePrefix) ? ShringarTitleMaxSize
            : assetPath.EndsWith(PageBackgroundEnd) ? DressingBackgroundMaxSize
            : assetPath.Contains(CategoryPart) ? DressingCategoryMaxSize : DressUpMaxSize;

        /// <summary>
        /// The client's tab backgrounds (Art/tabs, 21 Dec 2026; TabBackground): full-screen pictures, sprites up to 2048.
        /// </summary>
        public const string TabsFolder = ArtFolder + "tabs/";
        public const int TabBackgroundMaxSize = 2048;

        /// <summary>
        /// Ported Thakorji Shangar sprite atlases (from thakorji-kids; Art/shangar/): kept at their exact pixel sizes
        /// (murti is 1050 × 2100, atlases ≤ 1672) and readable so the C# Shangar compositor can crop, rotate and apply
        /// arm/hand/shoe occlusion masks cleanly on every platform.
        /// </summary>
        public const string ShangarFolder = ArtFolder + "shangar/";
        public const int ShangarMaxSize = 4096;

        // Raising it re-imports the art with these settings (2: texture shape and no sprite added; 3: avatars at 512;
        // 4: the Mandir at 2048; 5: the festive background picture at 2048; 6: the white Spark at 256; 7: path cards;
        // 8: the game-style Home art; 9: the Home logo for dark backgrounds; 10: the Daily Spin sprites; 11: the Gujarati title;
        // 12: the Shringar pictures and the Gujarati News icon; 13: the Thakorji dressing pictures;
        // 14: the Home header with the divider line; 15: the new Shringar background and the Shringar title picture;
        // 16: the tab backgrounds / (client branch) the ported Thakorji Shangar atlases in Art/shangar; 17: both merged).
        public override uint GetVersion() => 17;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.spriteImportMode = SpriteImportMode.None;
            importer.mipmapEnabled = false;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            bool shangar = assetPath.StartsWith(ShangarFolder);
            importer.maxTextureSize = shangar ? ShangarMaxSize
                : assetPath.StartsWith(HomeFolder) ? HomeMaxSize(assetPath)
                : assetPath.StartsWith(AvatarFolder) ? AvatarMaxSize : assetPath == FestiveBackgroundPath ? FestiveBackgroundMaxSize
                : assetPath == SparkWhitePath ? SparkWhiteMaxSize : assetPath.StartsWith(PathCardPrefix) ? PathCardMaxSize
                : assetPath.StartsWith(TabsFolder) ? TabBackgroundMaxSize
                : assetPath.StartsWith(DressUpFolder) ? DressUpSize(assetPath) : 1024;
            importer.isReadable = shangar;   // UI textures are only drawn (no Read/Write), except Shangar atlases composited in C#

            if (assetPath.StartsWith(ShringarTitlePrefix) || assetPath.StartsWith(TabsFolder))
            {
                importer.textureType = TextureImporterType.Sprite;   // Resources.Load<Texture2D> still returns the texture
                importer.spriteImportMode = SpriteImportMode.Single;
                return;
            }

            if (!assetPath.StartsWith(SpinFolder)) return;
            importer.textureType = TextureImporterType.Sprite;   // Resources.Load<Texture2D> still returns the texture
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.isReadable = false;
            importer.maxTextureSize = assetPath.StartsWith(SpinTitlePrefix) ? SpinTitleMaxSize : SpinMaxSize;
        }
    }
}
