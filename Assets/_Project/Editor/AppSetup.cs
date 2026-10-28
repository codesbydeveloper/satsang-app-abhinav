using System.IO;
using System.Linq;
using SatsangSpark.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Builds Boot.unity (camera + one UIDocument with AppBootstrap), puts it first in the build list with
    /// GujaratiTest.unity unticked, and sets Active Input Handling to "Input System Package (New)". Safe to run again.
    /// </summary>
    public static class AppSetup
    {
        const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        const string GujaratiScenePath = "Assets/_Project/Scenes/GujaratiTest.unity";
        const string PanelSettingsPath = "Assets/_Project/UI/Settings/PanelSettings.asset";
        const string EnglishPath = "Assets/_Project/Localization/en.json";
        const string GujaratiPath = "Assets/_Project/Localization/gu.json";
        const int InputHandlingNew = 1;   // 0 = Input Manager (old), 1 = Input System Package (New), 2 = Both
        const string InputActionsPath = "Assets/_Project/Settings/InputSystem_Actions.inputactions";
        const string InputActionsTemplatePath = "Packages/com.unity.inputsystem/InputSystem/Editor/ProjectWideActions/ProjectWideActionsTemplate.json";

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

            // UI Toolkit draws on top of the camera; the camera only clears to deep navy (the splash), so nothing
            // light flashes before the first screen.
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SatsangSpark.UI.AnimationConfig.NavyDeep;
            cam.cullingMask = 0;

            var app = new GameObject("App");
            var doc = app.AddComponent<UIDocument>();
            var boot = app.AddComponent<AppBootstrap>();

            // Written through SerializedObject: the UIDocument.panelSettings setter alone was not saved into
            // Boot.unity (the scene ended up with m_PanelSettings: {fileID: 0} and drew nothing).
            var docProps = new SerializedObject(doc);
            docProps.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            docProps.ApplyModifiedPropertiesWithoutUndo();

            var bootProps = new SerializedObject(boot);
            bootProps.FindProperty("englishStrings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(EnglishPath);
            bootProps.FindProperty("gujaratiStrings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(GujaratiPath);
            bootProps.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(BootScenePath)!);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, BootScenePath);
            VerifySavedScene(AssetDatabase.AssetPathToGUID(PanelSettingsPath));
            SetBuildScenes();
            Debug.Log($"[AppSetup] {BootScenePath} created (UIDocument → {PanelSettingsPath}) and set as the first scene in the build list.");

            EnsureProjectWideInputActions();
            UseInputSystemOnly();
        }

        /// <summary>Reads the saved scene file back and fails loudly if the UIDocument lost its Panel Settings.</summary>
        static void VerifySavedScene(string panelSettingsGuid)
        {
            var yaml = File.ReadAllText(BootScenePath);
            if (!yaml.Contains($"m_PanelSettings: {{fileID: 11400000, guid: {panelSettingsGuid}"))
                throw new InvalidDataException($"[AppSetup] {BootScenePath} was saved without Panel Settings on the UIDocument. " +
                                               $"Select App and drag {PanelSettingsPath} into UIDocument > Panel Settings, then save.");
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
        /// Gives the Input System a project-wide actions asset with a "UI" map (Unity's default template).
        /// Without it, Input System 1.20.1 creates a temporary DefaultInputActions for UI Toolkit and later frees it
        /// with Object.Destroy — also in edit mode, while a build disposes UI panels, which fails the build with
        /// "Destroy may not be called from edit mode!".
        /// </summary>
        [MenuItem("Satsang Spark/Setup/Create Project-wide Input Actions")]
        static void CreateProjectWideInputActionsMenu()
        {
            if (!EnsureProjectWideInputActions())
                Debug.Log($"[AppSetup] Project-wide Input Actions already set: {AssetDatabase.GetAssetPath(InputSystem.actions)}");
        }

        /// <summary>True when this call had to create or assign the asset (scripts then reload once, see below).</summary>
        public static bool AssignedThisSession { get; private set; }

        /// <summary>Creates/assigns the asset if needed. Returns true if anything changed.</summary>
        public static bool EnsureProjectWideInputActions()
        {
            if (HasProjectWideUiActions()) return false;

            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (asset == null)
            {
                var json = File.ReadAllText(Path.GetFullPath(InputActionsTemplatePath))
                    .Replace("\"name\": \"ProjectWideActionsTemplate\"", "\"name\": \"InputSystem_Actions\"");
                Directory.CreateDirectory(Path.GetDirectoryName(InputActionsPath)!);
                File.WriteAllText(InputActionsPath, json);
                AssetDatabase.ImportAsset(InputActionsPath);
                asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            }
            if (asset == null || asset.FindActionMap("UI") == null)
                throw new InvalidDataException($"[AppSetup] {InputActionsPath} could not be created or has no 'UI' action map.");

            InputSystem.actions = asset;   // edit mode: stored in EditorBuildSettings as the project-wide asset
            AssetDatabase.SaveAssets();
            AssignedThisSession = true;

            // UI Toolkit's input provider picked its actions when it started in this session and may still hold the
            // temporary DefaultInputActions that a build would Destroy. Reloading scripts restarts it with the new asset.
            Debug.Log($"[AppSetup] Project-wide Input Actions set to {InputActionsPath}. Reloading scripts once so UI input uses it.");
            EditorUtility.RequestScriptReload();
            return true;
        }

        public static bool HasProjectWideUiActions() =>
            InputSystem.actions != null && InputSystem.actions.FindActionMap("UI") != null;

        /// <summary>True when Active Input Handling is "Input System Package (New)" only (the project's single choice).</summary>
        public static bool UsesInputSystemOnly()
        {
            var handler = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"))
                .FindProperty("activeInputHandler");
            return handler != null && handler.intValue == InputHandlingNew;
        }

        /// <summary>
        /// Active Input Handling = "Input System Package (New)" only ("Both" shows a warning in Unity 6.3). The Android
        /// back button arrives as Keyboard.escapeKey. Unity must restart after a change.
        /// </summary>
        [MenuItem("Satsang Spark/Setup/Use Input System Only")]
        public static void UseInputSystemOnly()
        {
            var playerSettings = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var handler = playerSettings.FindProperty("activeInputHandler");
            if (handler == null)
            {
                Debug.LogWarning("[AppSetup] Set Project Settings > Player > Other Settings > Active Input Handling to 'Input System Package (New)' by hand.");
                return;
            }
            if (handler.intValue == InputHandlingNew) return;
            Debug.Log($"[AppSetup] Active Input Handling was {handler.intValue} (0 = old Input Manager, 2 = Both); setting 'Input System Package (New)'.");

            handler.intValue = InputHandlingNew;
            playerSettings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog("Restart Unity",
                    "Active Input Handling is now 'Input System Package (New)'. Unity must restart to apply it.", "Restart now", "Later"))
                EditorApplication.OpenProject(Directory.GetCurrentDirectory());
        }
    }
}
