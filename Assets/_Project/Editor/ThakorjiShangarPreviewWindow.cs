using System;
using System.IO;
using SatsangSpark.Core;
using SatsangSpark.UI;
using UnityEditor;
using UnityEngine;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Interactive Editor preview window for verifying Thakorji Shangar dress fitting (ported from thakorji-kids).
    /// Open via: Satsang Spark → Dev → Thakorji Shangar Preview.
    /// Lets you inspect every preset look and every individual garment/ornament with arm/hand/shoe occlusion cutouts,
    /// with either the app's magenta page background, a Shangar scene, or transparency, and export full 990×1760 PNGs.
    /// </summary>
    public sealed class ThakorjiShangarPreviewWindow : EditorWindow
    {
        ThakorjiShangarAtlas atlas;
        ShangarOutfit outfit;
        Texture2D previewTex;
        Texture2D pageBgTex;
        bool showScene = true;
        bool useAppBgWhenNoScene = true;
        bool gujarati;
        Vector2 scroll;

        [MenuItem("Satsang Spark/Dev/Thakorji Shangar Preview")]
        public static void Open()
        {
            var win = GetWindow<ThakorjiShangarPreviewWindow>("Thakorji Shangar Preview");
            win.minSize = new Vector2(820, 660);
            win.Show();
        }

        void OnEnable()
        {
            atlas = new ThakorjiShangarAtlas();
            pageBgTex = Resources.Load<Texture2D>(DressingPage.Background("thakorji"));
            if (outfit == null) outfit = ThakorjiShangarCatalog.Presets[0].Outfit.Clone();
            Rebuild();
        }

        void OnDisable()
        {
            if (previewTex != null) { DestroyImmediate(previewTex); previewTex = null; }
            atlas?.Dispose();
            atlas = null;
        }

        void Rebuild()
        {
            if (atlas == null || !ThakorjiShangarAtlas.IsAvailable) return;
            previewTex = atlas.RenderPreview(outfit, previewTex, ThakorjiShangarAtlas.PreviewWidth, ThakorjiShangarAtlas.PreviewHeight, includeScene: showScene);
            Repaint();
        }

        void OnGUI()
        {
            if (!ThakorjiShangarAtlas.IsAvailable)
            {
                EditorGUILayout.HelpBox("Ported Shangar atlases not found under Assets/_Project/UI/Resources/Art/shangar/.", MessageType.Warning);
                return;
            }

            string lang = gujarati ? "gu" : "en";
            EditorGUILayout.BeginHorizontal();

            // Left column: live composited Thakorji preview
            float stageH = Mathf.Max(460f, position.height - 80f);
            float stageW = stageH * (ThakorjiShangarCatalog.StageWidth / (float)ThakorjiShangarCatalog.StageHeight);
            EditorGUILayout.BeginVertical(GUILayout.Width(stageW + 16f));
            var rect = GUILayoutUtility.GetRect(stageW, stageH, GUILayout.ExpandWidth(false), GUILayout.ExpandHeight(false));
            if ((!showScene || outfit.Scene < 0) && useAppBgWhenNoScene && pageBgTex != null)
                GUI.DrawTexture(rect, pageBgTex, ScaleMode.ScaleAndCrop);
            else
                EditorGUI.DrawRect(rect, new Color(0.14f, 0.08f, 0.12f, 1f));
            if (previewTex != null) GUI.DrawTexture(rect, previewTex, ScaleMode.ScaleToFit, alphaBlend: true);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Bare Murti"))
            {
                outfit = new ShangarOutfit();
                Rebuild();
            }
            if (GUILayout.Button("Export 990×1760 PNG"))
            {
                ExportPng();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            bool nextScene = GUILayout.Toggle(showScene, "Show Scene");
            bool nextBg = GUILayout.Toggle(useAppBgWhenNoScene, "App Page BG");
            gujarati = GUILayout.Toggle(gujarati, "Gujarati");
            if (nextScene != showScene || nextBg != useAppBgWhenNoScene)
            {
                showScene = nextScene;
                useAppBgWhenNoScene = nextBg;
                Rebuild();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            // Right column: curated presets + all 14 individual part selectors
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Complete Shangar Presets (from thakorji-kids)", EditorStyles.boldLabel);
            string currentCol = null;
            for (int i = 0; i < ThakorjiShangarCatalog.Presets.Count; i++)
            {
                var p = ThakorjiShangarCatalog.Presets[i];
                if (p.CollectionEn != currentCol)
                {
                    if (currentCol != null) EditorGUILayout.EndHorizontal();
                    currentCol = p.CollectionEn;
                    EditorGUILayout.LabelField(gujarati ? p.CollectionGu : p.CollectionEn, EditorStyles.miniBoldLabel);
                    EditorGUILayout.BeginHorizontal();
                }
                if (GUILayout.Button(p.Name(lang)))
                {
                    outfit = p.Outfit.Clone();
                    Rebuild();
                }
            }
            if (currentCol != null) EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Individual Garments & Ornaments (all 14 layers)", EditorStyles.boldLabel);
            foreach (var key in ThakorjiShangarCatalog.GroupKeys)
            {
                var group = ThakorjiShangarCatalog.Groups[key];
                var choices = group.ActiveChoices();
                var labels = new string[key == "scene" ? choices.Count + 1 : choices.Count];
                var values = new int[labels.Length];
                int offset = 0;
                if (key == "scene")
                {
                    labels[0] = "Transparent (App BG)";
                    values[0] = -1;
                    offset = 1;
                }
                for (int i = 0; i < choices.Count; i++)
                {
                    labels[offset + i] = choices[i].Name(lang);
                    values[offset + i] = choices[i].Index;
                }
                int curVal = outfit.Get(key);
                int curPos = Math.Max(0, Array.IndexOf(values, curVal));
                int nextPos = EditorGUILayout.Popup(group.Name(lang), curPos, labels);
                if (nextPos != curPos)
                {
                    outfit.Set(key, values[nextPos]);
                    Rebuild();
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndHorizontal();
        }

        void ExportPng()
        {
            string path = EditorUtility.SaveFilePanel("Export Thakorji Shangar PNG", "", "Thakorji_Shangar.png", "png");
            if (string.IsNullOrEmpty(path)) return;
            var compositor = new ThakorjiShangarCompositor(atlas.GetSheet);
            var pixels = compositor.ComposePixels(outfit, ThakorjiShangarCatalog.StageWidth, ThakorjiShangarCatalog.StageHeight, includeScene: showScene);
            var tex = new Texture2D(ThakorjiShangarCatalog.StageWidth, ThakorjiShangarCatalog.StageHeight, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log("Thakorji Shangar exported to: " + path);
            }
            finally { DestroyImmediate(tex); }
        }
    }
}
