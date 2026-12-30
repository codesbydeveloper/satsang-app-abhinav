#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// The in-app PDF reader on iPhone and iPad (30 Dec 2026): Plugins/iOS/SatsangPdfPages.mm uses Apple's PDFKit, which
    /// Unity does not link by itself. Added to the UnityFramework target (where plugins are compiled) of every iOS build.
    /// Untested until a Mac.
    /// </summary>
    public static class IosPdfKit
    {
        public const string Framework = "PDFKit.framework";

        [PostProcessBuild(101)]
        public static void LinkPdfKit(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            var unityFramework = project.GetUnityFrameworkTargetGuid();
            if (project.ContainsFramework(unityFramework, Framework)) return;
            project.AddFrameworkToProject(unityFramework, Framework, weak: false);
            project.WriteToFile(projectPath);
        }
    }
}
#endif
