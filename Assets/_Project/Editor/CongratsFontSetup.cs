using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// The stylish font of the Congratulations bubble (client, 19 Nov 2026): Baloo Bhai 2 ExtraBold (Latin + Gujarati,
    /// SIL OFL 1.1), used ONLY for "Congratulations," and the name (Congratulations.uss). Its UI Toolkit font asset is made
    /// exactly like the Noto Sans ones (<see cref="GujaratiTestSetup"/>): dynamic SDF atlas (90 pt, padding 9, 1024², multi
    /// atlas), shaped by the Advanced text generator (HarfBuzz), with Noto Sans Bold and Noto Sans Gujarati Bold as
    /// fallbacks. Created automatically when the editor loads and the asset is missing (then the USS is re-imported so it
    /// finds the font), or again from the menu.
    /// </summary>
    [InitializeOnLoad]
    public static class CongratsFontSetup
    {
        public const string FontsDir = "Assets/_Project/Fonts";
        public const string FontName = "BalooBhai2-ExtraBold";
        public const string FontPath = FontsDir + "/" + FontName + ".ttf";
        public const string AssetPath = FontsDir + "/" + FontName + " SDF.asset";
        public const string UssPath = "Assets/_Project/UI/Resources/Screens/Congratulations.uss";
        static readonly string[] Fallbacks = { FontsDir + "/NotoSans-Bold SDF.asset", FontsDir + "/NotoSansGujarati-Bold SDF.asset" };

        static CongratsFontSetup()
        {
            EditorApplication.delayCall += EnsureFontAsset;
        }

        static void EnsureFontAsset()
        {
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<FontAsset>(AssetPath) != null) return;
            if (AssetDatabase.LoadAssetAtPath<Font>(FontPath) == null) return;   // not imported yet: the next load tries again
            Create();
        }

        [MenuItem("Satsang Spark/Fonts/Re-create Congratulations Font (Baloo Bhai 2)")]
        public static void Create()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null)
            {
                Debug.LogWarning($"[Fonts] {FontPath} not found.");
                return;
            }
            AssetDatabase.DeleteAsset(AssetPath);

            // Dynamic atlas: glyphs are rendered on demand from the .ttf, which is included in the build.
            var asset = FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = $"{FontName} SDF";
            AssetDatabase.CreateAsset(asset, AssetPath);

            // The atlas texture and material must be stored inside the font asset or they are lost on reload.
            foreach (var tex in asset.atlasTextures.Where(t => t != null))
            {
                tex.name = $"{FontName} Atlas";
                AssetDatabase.AddObjectToAsset(tex, asset);
            }
            if (asset.material != null)
            {
                asset.material.name = $"{FontName} Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }

            var fallbacks = new List<FontAsset>();
            foreach (var path in Fallbacks)
            {
                var fallback = AssetDatabase.LoadAssetAtPath<FontAsset>(path);
                if (fallback != null) fallbacks.Add(fallback);
            }
            asset.fallbackFontAssetTable = fallbacks;

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(UssPath, ImportAssetOptions.ForceUpdate);   // the USS resolves the new font asset
            Debug.Log($"[Fonts] Created {AssetPath} (fallbacks: {fallbacks.Count}).");
        }
    }
}
