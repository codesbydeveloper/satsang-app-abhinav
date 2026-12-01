using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Saves a picture (a downloaded Shangar) to the phone's gallery.
    /// Android 10+ (API 29+): MediaStore into Pictures/Satsang Spark — no permission needed (JNI, no plugin file).
    /// Android 8–9 (API 26–28): MediaStore.Images.Media.insertImage, which needs the storage permission the app does not
    /// ask for; it then fails and the caller says "Could not save" (open question in MILESTONES.md).
    /// iOS: Plugins/iOS/PhotoSaver.mm (UIImageWriteToSavedPhotosAlbum; Info.plist NSPhotoLibraryAddUsageDescription is
    /// added by Editor/IosPhotoPermission.cs). Untested until a Mac.
    /// Editor: written to persistentDataPath/Shangars (developer check).
    /// The picture is written to the app's cache folder first and deleted afterwards.
    /// </summary>
    public static class PhotoGallery
    {
        public static bool Save(byte[] png, string fileName)
        {
            if (png == null || png.Length == 0 || string.IsNullOrEmpty(fileName)) return false;
            string temp = Path.Combine(Application.temporaryCachePath, fileName);
            try
            {
                File.WriteAllBytes(temp, png);
#if UNITY_ANDROID && !UNITY_EDITOR
                return SaveAndroid(temp, fileName);
#elif UNITY_IOS && !UNITY_EDITOR
                return _SatsangSpark_SaveImageToPhotos(temp);
#else
                var folder = Path.Combine(Application.persistentDataPath, "Shangars");
                Directory.CreateDirectory(folder);
                File.Copy(temp, Path.Combine(folder, fileName), true);
                return true;
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("PhotoGallery: save failed (" + e.GetType().Name + ")");
                return false;
            }
            finally
            {
                // Every platform has read the bytes before returning (the iOS plugin loads them into memory first).
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { /* cache folder: cleaned by the system */ }
            }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool _SatsangSpark_SaveImageToPhotos(string path);
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool SaveAndroid(string path, string fileName)
        {
            int sdk;
            using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            using (var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
            {
                if (sdk < 29)
                {
                    // Needs WRITE_EXTERNAL_STORAGE on Android 8–9 (not requested): a SecurityException ends up in the catch.
                    var uri = media.CallStatic<string>("insertImage", resolver, path, fileName, fileName);
                    return !string.IsNullOrEmpty(uri);
                }
                using (var values = new AndroidJavaObject("android.content.ContentValues"))
                {
                    values.Call("put", "_display_name", fileName);
                    values.Call("put", "mime_type", "image/png");
                    values.Call("put", "relative_path", "Pictures/" + Core.DressUpConfig.GalleryFolder);
                    using (var collection = media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                    using (var item = resolver.Call<AndroidJavaObject>("insert", collection, values))
                    {
                        if (item == null) return false;
                        using (var output = resolver.Call<AndroidJavaObject>("openOutputStream", item))
                        using (var input = new AndroidJavaObject("java.io.FileInputStream", path))
                        using (var fileUtils = new AndroidJavaClass("android.os.FileUtils"))
                        {
                            fileUtils.CallStatic<long>("copy", input, output);
                            input.Call("close");
                            output.Call("close");
                        }
                    }
                }
                return true;
            }
        }
#endif
    }
}
