using System;
using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Keeps files that can be downloaded again out of the iCloud backup (App Store rule: NSURLIsExcludedFromBackupKey,
    /// set by Unity's Device.SetNoBackupFlag; 30 Dec 2026). Used by <see cref="AudioFileCache"/>, the one cache behind the
    /// PDFs, covers, Dress Up pictures and audio: its folder and every finished file. Only downloads: login data and
    /// settings are not files of ours and stay as they are. Android and the Unity Editor: nothing happens.
    /// </summary>
    public static class NoBackup
    {
        /// <summary>The platform's call for one file or folder; null = this platform needs none (replaced by tests).</summary>
        public static Action<string> Flag =
#if UNITY_IOS && !UNITY_EDITOR
            UnityEngine.iOS.Device.SetNoBackupFlag;
#else
            null;
#endif

        /// <summary>Marks an existing file or folder. Never throws: a download is not lost because the mark failed.</summary>
        public static void Mark(string path)
        {
            if (Flag == null || string.IsNullOrEmpty(path)) return;
            try { Flag(path); }
            catch (Exception e) { Debug.LogWarning("NoBackup: not marked (" + e.GetType().Name + ")"); }
        }
    }
}
