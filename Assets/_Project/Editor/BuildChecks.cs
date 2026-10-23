using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Keeps the project's input setup correct, when the editor loads and before every player build:
    /// - Active Input Handling = "Input System Package (New)" only ("Both" is not supported on Android);
    /// - the project-wide Input Actions asset exists (without it Input System 1.20.1 fails builds with
    ///   "Destroy may not be called from edit mode").
    /// </summary>
    [InitializeOnLoad]
    public class BuildChecks : IPreprocessBuildWithReport
    {
        static BuildChecks()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                AppSetup.EnsureProjectWideInputActions();
                if (!AppSetup.UsesInputSystemOnly()) AppSetup.UseInputSystemOnly();   // asks to restart Unity
            };
        }

        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!AppSetup.UsesInputSystemOnly())
                throw new BuildFailedException(
                    "Active Input Handling must be 'Input System Package (New)' (the project's single input choice; 'Both' is not " +
                    "supported on Android). Run Satsang Spark > Setup > Use Input System Only, restart Unity, then build again.");
            if (AppSetup.EnsureProjectWideInputActions() || AppSetup.AssignedThisSession)
                throw new BuildFailedException(
                    "Project-wide Input Actions were just set up (Assets/_Project/Settings/InputSystem_Actions.inputactions) and Unity is " +
                    "reloading scripts. Wait for the reload to finish, then build again.");
            if (!AppSetup.HasProjectWideUiActions())
                throw new BuildFailedException(
                    "No project-wide Input Actions with a 'UI' map. Run Satsang Spark > Setup > Create Project-wide Input Actions, then build again.");
        }
    }
}
