#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Dress Up Download on iPhone (chunk 2.5B): saving a Shangar to Photos needs NSPhotoLibraryAddUsageDescription in
    /// Info.plist (add-only access; iOS stops the app without it). Added to every iOS build. Untested until a Mac.
    /// </summary>
    public static class IosPhotoPermission
    {
        public const string Key = "NSPhotoLibraryAddUsageDescription";
        public const string Text = "Saves the Shangar pictures you download in Dress Up to your Photos.";

        [PostProcessBuild(100)]
        public static void AddUsageDescription(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString(Key, Text);
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
