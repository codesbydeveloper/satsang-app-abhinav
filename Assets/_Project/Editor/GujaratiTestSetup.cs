using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SatsangSpark.DevTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Creates everything the Gujarati rendering test needs: UI Toolkit font assets (Noto Sans with
    /// Noto Sans Gujarati as fallback), PanelTextSettings, PanelSettings and GujaratiTest.unity.
    /// Safe to run again: it rebuilds the generated assets in place.
    /// </summary>
    public static class GujaratiTestSetup
    {
        const string FontsDir = "Assets/_Project/Fonts";
        const string UiDir = "Assets/_Project/UI";
        const string ScenePath = "Assets/_Project/Scenes/GujaratiTest.unity";
        const string ThemePath = UiDir + "/Themes/DefaultRuntimeTheme.tss";
        const string TextSettingsPath = UiDir + "/Settings/PanelTextSettings.asset";
        const string PanelSettingsPath = UiDir + "/Settings/PanelSettings.asset";

        [MenuItem("Satsang Spark/Dev/Build Gujarati Test Scene")]
        public static void Run()
        {
            EnableAdvancedText();

            var gujRegular = CreateFontAsset("NotoSansGujarati-Regular");
            var gujBold = CreateFontAsset("NotoSansGujarati-Bold");
            var latinRegular = CreateFontAsset("NotoSans-Regular");
            var latinBold = CreateFontAsset("NotoSans-Bold");
            if (gujRegular == null || gujBold == null)
                throw new FileNotFoundException($"Copy NotoSansGujarati-Regular.ttf and NotoSansGujarati-Bold.ttf into {FontsDir} first.");
            if (latinRegular == null || latinBold == null)
                Debug.LogWarning($"[GujaratiTest] NotoSans-Regular.ttf / NotoSans-Bold.ttf not found in {FontsDir}. " +
                                 "Using Noto Sans Gujarati alone; English letters may show as boxes until you add Noto Sans and run this again.");

            // Primary = Noto Sans (Latin, digits, punctuation); fallback = Noto Sans Gujarati.
            var regular = Chain(latinRegular, gujRegular);
            var bold = Chain(latinBold, gujBold);

            var textSettings = LoadOrCreate<PanelTextSettings>(TextSettingsPath);
            textSettings.defaultFontAsset = regular;
            textSettings.fallbackFontAssets = new List<FontAsset> { gujRegular };
            EditorUtility.SetDirty(textSettings);

            var panelSettings = LoadOrCreate<PanelSettings>(PanelSettingsPath);
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1080, 1920);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            panelSettings.textSettings = textSettings;
            panelSettings.themeStyleSheet = CreateTheme();
            EditorUtility.SetDirty(panelSettings);
            AssetDatabase.SaveAssets();

            CreateScene(panelSettings, regular, bold);
            Debug.Log($"[GujaratiTest] Done. Scene: {ScenePath}. Advanced text enabled: {IsAdvancedTextEnabled()}");
        }

        static FontAsset Chain(FontAsset primary, FontAsset fallback)
        {
            if (primary == null) return fallback;
            primary.fallbackFontAssetTable = new List<FontAsset> { fallback };
            EditorUtility.SetDirty(primary);
            return primary;
        }

        static FontAsset CreateFontAsset(string fileName)
        {
            var fontPath = $"{FontsDir}/{fileName}.ttf";
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) return null;

            var assetPath = $"{FontsDir}/{fileName} SDF.asset";
            AssetDatabase.DeleteAsset(assetPath);

            // Dynamic atlas: glyphs are rendered on demand from the .ttf, which is included in the build.
            var asset = FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            asset.name = $"{fileName} SDF";
            AssetDatabase.CreateAsset(asset, assetPath);

            // The atlas texture and material must be stored inside the font asset or they are lost on reload.
            foreach (var tex in asset.atlasTextures.Where(t => t != null))
            {
                tex.name = $"{fileName} Atlas";
                AssetDatabase.AddObjectToAsset(tex, asset);
            }
            if (asset.material != null)
            {
                asset.material.name = $"{fileName} Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<FontAsset>(assetPath);
        }

        static ThemeStyleSheet CreateTheme()
        {
            if (!File.Exists(ThemePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ThemePath)!);
                File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ThemePath);
            }
            return AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
        }

        static void CreateScene(PanelSettings panelSettings, FontAsset regular, FontAsset bold)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.white;

            var go = new GameObject("GujaratiTest");
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            go.AddComponent<GujaratiTextTest>().SetFonts(regular, bold);

            EditorSceneManager.SaveScene(scene, ScenePath);

            if (EditorBuildSettings.scenes.All(s => s.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        // Project Settings > UI Toolkit > "Enable Advanced Text". The setting class is internal in
        // Unity 6.3, so it is reached by reflection; if that fails, tick the box by hand.
        static PropertyInfo AdvancedTextProperty(out object target)
        {
            target = null;
            var type = Type.GetType("UnityEditor.UIElements.UIToolkitProjectSettings, UnityEditor.UIElementsModule");
            var prop = type?.GetProperty("enableAdvancedText", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
            if (prop == null || prop.GetMethod.IsStatic) return prop;
            target = type.GetProperty("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetValue(null);
            return target == null ? null : prop;
        }

        public static bool IsAdvancedTextEnabled()
        {
            var prop = AdvancedTextProperty(out var target);
            return prop != null && (bool)prop.GetValue(target);
        }

        static void EnableAdvancedText()
        {
            var prop = AdvancedTextProperty(out var target);
            if (prop == null)
            {
                Debug.LogWarning("[GujaratiTest] Could not set 'Enable Advanced Text' automatically. " +
                                 "Tick it in Edit > Project Settings > UI Toolkit, then run this menu again.");
                return;
            }
            if (!(bool)prop.GetValue(target)) prop.SetValue(target, true);
        }
    }
}
