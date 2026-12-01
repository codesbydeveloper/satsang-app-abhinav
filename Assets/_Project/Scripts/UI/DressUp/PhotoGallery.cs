using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>What a Download ended with: in the gallery, handed to the share sheet, or nothing worked.</summary>
    public enum GallerySaveResult { Saved, Shared, Failed }

    /// <summary>The rules of saving a downloaded Shangar (pure, EditMode-tested).</summary>
    public static class GalleryRules
    {
        /// <summary>MediaStore with RELATIVE_PATH (no permission) exists from Android 10 (API 29).</summary>
        public const int MediaStoreMinSdk = 29;

        /// <summary>Context.getCacheDir()/shangars: the only folder the FileProvider shares (res/xml/satsang_share_paths.xml).</summary>
        public const string ShareFolder = "shangars";

        /// <summary>The FileProvider's authority = the application id + this (AndroidManifest.xml of SatsangShare.androidlib).</summary>
        public const string AuthoritySuffix = ".satsangshare";

        public const string ProviderClass = "org.loyadham.satsangspark.share.SatsangShareProvider";

        /// <summary>Android 10+: the gallery first. Android 8–9: never (it would need the storage permission): share instead.</summary>
        public static bool TriesGallery(int sdk) => sdk >= MediaStoreMinSdk;

        /// <summary>The share sheet is the fallback whenever the gallery was not possible or failed.</summary>
        public static bool NeedsShare(int sdk, bool gallerySaved) => !gallerySaved;

        public static GallerySaveResult Result(bool gallerySaved, bool shareOpened) =>
            gallerySaved ? GallerySaveResult.Saved : shareOpened ? GallerySaveResult.Shared : GallerySaveResult.Failed;

        /// <summary>The toast after Download; null = none (the share sheet is on screen and speaks for itself).</summary>
        public static string MessageKey(GallerySaveResult r)
        {
            switch (r)
            {
                case GallerySaveResult.Saved: return "dressup.downloaded";
                case GallerySaveResult.Shared: return null;
                default: return "dressup.download_failed";
            }
        }

        public static string Authority(string packageName) => packageName + AuthoritySuffix;
    }

    /// <summary>
    /// Saves a picture (a downloaded Shangar) to the phone. No storage permission is ever requested.
    /// Android 10+ (API 29+): MediaStore into Pictures/Satsang Spark (JNI). Android 8–9, or when that fails: the PNG goes
    /// to the app's cache (cache/shangars) and the system share sheet opens (ACTION_SEND with a content:// link from our
    /// FileProvider, Plugins/Android/SatsangShare.androidlib, read access granted to the chosen app only), so the user
    /// can save it to Photos, Drive, WhatsApp …
    /// iOS: Plugins/iOS/PhotoSaver.mm (UIImageWriteToSavedPhotosAlbum; Info.plist NSPhotoLibraryAddUsageDescription is
    /// added by Editor/IosPhotoPermission.cs). Untested until a Mac.
    /// Editor: written to persistentDataPath/Shangars (developer check).
    /// </summary>
    public static class PhotoGallery
    {
        public static GallerySaveResult Save(byte[] png, string fileName, string shareTitle)
        {
            if (png == null || png.Length == 0 || string.IsNullOrEmpty(fileName)) return GallerySaveResult.Failed;
#if UNITY_ANDROID && !UNITY_EDITOR
            return SaveAndroid(png, fileName, shareTitle);
#else
            string temp = Path.Combine(Application.temporaryCachePath, fileName);
            try
            {
                File.WriteAllBytes(temp, png);
#if UNITY_IOS && !UNITY_EDITOR
                return _SatsangSpark_SaveImageToPhotos(temp) ? GallerySaveResult.Saved : GallerySaveResult.Failed;
#else
                var folder = Path.Combine(Application.persistentDataPath, "Shangars");
                Directory.CreateDirectory(folder);
                File.Copy(temp, Path.Combine(folder, fileName), true);
                return GallerySaveResult.Saved;
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("PhotoGallery: save failed (" + e.GetType().Name + ")");
                return GallerySaveResult.Failed;
            }
            finally
            {
                // The iOS plugin has read the bytes into memory before returning.
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { /* cache folder: cleaned by the system */ }
            }
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool _SatsangSpark_SaveImageToPhotos(string path);
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        static GallerySaveResult SaveAndroid(byte[] png, string fileName, string shareTitle)
        {
            int sdk = 0;
            try { using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT"); }
            catch (Exception) { /* unknown: share */ }

            // The picture is kept in cache/shangars: the gallery copies it, the share sheet's app reads it later.
            string path = null;
            try { path = WriteShareFile(png, fileName); }
            catch (Exception e) { Debug.LogWarning("PhotoGallery: cache write failed (" + e.GetType().Name + ")"); }
            if (path == null) return GallerySaveResult.Failed;

            bool saved = false;
            if (GalleryRules.TriesGallery(sdk))
            {
                try { saved = SaveToMediaStore(path, fileName); }
                catch (Exception e) { Debug.LogWarning("PhotoGallery: gallery save failed (" + e.GetType().Name + "); sharing instead"); }
            }
            bool shared = false;
            if (GalleryRules.NeedsShare(sdk, saved))
            {
                try { shared = OpenShareSheet(path, shareTitle); }
                catch (Exception e) { Debug.LogWarning("PhotoGallery: share sheet failed (" + e.GetType().Name + ")"); }
            }
            if (saved) TryDelete(path);   // in the gallery now; a shared file stays until the next Download
            return GalleryRules.Result(saved, shared);
        }

        static AndroidJavaObject Activity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        /// <summary>Context.getCacheDir()/shangars/&lt;name&gt; (older shared pictures are removed first).</summary>
        static string WriteShareFile(byte[] png, string fileName)
        {
            string cache;
            using (var activity = Activity())
            using (var dir = activity.Call<AndroidJavaObject>("getCacheDir"))
                cache = dir.Call<string>("getAbsolutePath");
            var folder = Path.Combine(cache, GalleryRules.ShareFolder);
            if (Directory.Exists(folder))
                foreach (var old in Directory.GetFiles(folder)) TryDelete(old);
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, fileName);
            File.WriteAllBytes(path, png);
            return path;
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { /* cache folder: cleaned by the system */ }
        }

        static bool SaveToMediaStore(string path, string fileName)
        {
            using (var activity = Activity())
            using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            using (var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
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
                return true;
            }
        }

        /// <summary>ACTION_SEND image/png with a content:// link from our FileProvider; read access for the chosen app only.</summary>
        static bool OpenShareSheet(string path, string title)
        {
            using (var activity = Activity())
            using (var file = new AndroidJavaObject("java.io.File", path))
            using (var provider = new AndroidJavaClass(GalleryRules.ProviderClass))
            using (var intentClass = new AndroidJavaClass("android.content.Intent"))
            using (var intent = new AndroidJavaObject("android.content.Intent"))
            {
                var authority = GalleryRules.Authority(activity.Call<string>("getPackageName"));
                using (var uri = provider.CallStatic<AndroidJavaObject>("getUriForFile", activity, authority, file))
                {
                    if (uri == null) return false;
                    int grantRead = intentClass.GetStatic<int>("FLAG_GRANT_READ_URI_PERMISSION");
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intent.Call<AndroidJavaObject>("setType", "image/png");
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_STREAM"), uri);
                    intent.Call<AndroidJavaObject>("addFlags", grantRead);
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, title ?? ""))
                    {
                        chooser.Call<AndroidJavaObject>("addFlags", grantRead);
                        activity.Call("startActivity", chooser);
                    }
                }
            }
            return true;
        }
#endif
    }
}
