using System.IO;
using System.Linq;
using SatsangSpark.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Builds Boot.unity (camera + one UIDocument with AppBootstrap), puts it first in the build list with
    /// GujaratiTest.unity unticked, and sets Active Input Handling to "Both". Safe to run again.
    /// </summary>
    public static class AppSetup
    {
        const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        const string GujaratiScenePath = "Assets/_Project/Scenes/GujaratiTest.unity";
        const string PanelSettingsPath = "Assets/_Project/UI/Settings/PanelSettings.asset";
        const string EnglishPath = "Assets/_Project/Localization/en.json";
        const string GujaratiPath = "Assets/_Project/Localization/gu.json";
        const int InputHandlingBoth = 2;   // 0 = Input Manager (old), 1 = Input System package, 2 = Both

        [MenuItem("Satsang Spark/Setup/Build Boot Scene")]
        public static void BuildBootScene()
        {
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panelSettings == null)
                throw new FileNotFoundException($"{PanelSettingsPath} not found. Run Satsang Spark > Dev > Build Gujarati Test Scene first.");
            if (!GujaratiTestSetup.IsAdvancedTextEnabled())
                Debug.LogWarning("[AppSetup] 'Enable Advanced Text' is off (Project Settings > UI Toolkit). Gujarati will not shape correctly.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // UI Toolkit draws on top of the camera; the camera only clears to the theme's cream colour.
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0xFF, 0xF6, 0xE5, 0xFF);
            cam.cullingMask = 0;

            var app = new GameObject("App");
            app.AddComponent<UIDocument>().panelSettings = panelSettings;
            var boot = new SerializedObject(app.AddComponent<AppBootstrap>());
            boot.FindProperty("englishStrings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(EnglishPath);
            boot.FindProperty("gujaratiStrings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(GujaratiPath);
            boot.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(BootScenePath)!);
            EditorSceneManager.SaveScene(scene, BootScenePath);
            SetBuildScenes();
            Debug.Log($"[AppSetup] {BootScenePath} created and set as the first scene in the build list.");

            UseBothInputSystems();
        }

        static void SetBuildScenes()
        {
            var scenes = EditorBuildSettings.scenes
                .Where(s => s.path != BootScenePath)
                .Select(s => s.path == GujaratiScenePath ? new EditorBuildSettingsScene(s.path, false) : s)
                .Prepend(new EditorBuildSettingsScene(BootScenePath, true))
                .ToArray();
            EditorBuildSettings.scenes = scenes;
        }

        /// <summary>
        /// "Both" keeps the old Input Manager working (Asset Store packages such as the Block Blast toolkit may use it)
        /// while new code uses the Input System package. Unity must restart after a change.
        /// </summary>
        [MenuItem("Satsang Spark/Setup/Use Both Input Systems")]
        public static void UseBothInputSystems()
        {
            var playerSettings = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var handler = playerSettings.FindProperty("activeInputHandler");
            if (handler == null)
            {
                Debug.LogWarning("[AppSetup] Set Project Settings > Player > Other Settings > Active Input Handling to 'Both' by hand.");
                return;
            }
            if (handler.intValue == InputHandlingBoth) return;

            handler.intValue = InputHandlingBoth;
            playerSettings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog("Restart Unity",
                    "Active Input Handling is now 'Both'. Unity must restart to apply it.", "Restart now", "Later"))
                EditorApplication.OpenProject(Directory.GetCurrentDirectory());
        }
    }
}
