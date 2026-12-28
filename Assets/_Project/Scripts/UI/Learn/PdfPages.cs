using System;
using System.Collections.Generic;
using System.IO;
using SatsangSpark.Core;
using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>The page renderer of this platform: Android's PdfRenderer in an Android player, else none (the URL opens).</summary>
    public static class PdfPages
    {
        public static IPdfPages ForThisDevice()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidPdfPages();
#else
            return null;
#endif
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// Android's built-in PdfRenderer through Plugins/Android/SatsangPdfRenderer.java (no third-party code). Each page is
    /// written by the plugin as raw RGBA rows, already bottom-up as Unity wants them, into one cache file that is read
    /// back here (a file instead of a big JNI array). Main thread only.
    /// </summary>
    sealed class AndroidPdfPages : IPdfPages
    {
        const string PluginClass = "org.loyadham.satsangspark.pdf.SatsangPdfRenderer";
        AndroidJavaObject renderer;
        readonly Dictionary<int, Vector2> sizes = new Dictionary<int, Vector2>();   // asked for on every layout
        readonly string pageFile = Path.Combine(Application.temporaryCachePath, "pdf_page" + ".rgba");

        public int Open(string path)
        {
            try
            {
                Dispose();
                renderer = new AndroidJavaObject(PluginClass);
                return renderer.Call<int>("open", path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: PdfRenderer not available (" + e.GetType().Name + ")");
                Dispose();
                return -1;
            }
        }

        public Vector2 PageSize(int index)
        {
            if (renderer == null) return Vector2.zero;
            if (sizes.TryGetValue(index, out var known)) return known;
            try
            {
                return sizes[index] = new Vector2(renderer.Call<int>("pageWidth", index), renderer.Call<int>("pageHeight", index));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: page size unknown (" + e.GetType().Name + ")");
                return Vector2.zero;
            }
        }

        public Texture2D Render(int index, int width) =>
            width <= 0 ? null : Read(() => renderer.Call<int>("render", index, width, pageFile));

        public Texture2D RenderPart(int index, PdfPart part) =>
            part.IsEmpty ? null : Read(() => renderer.Call<int>("renderPart", index, part.FullWidth, part.FullHeight,
                part.X, part.Y, part.Width, part.Height, pageFile));

        /// <summary>Lets the plugin draw into the page file (it returns the height) and reads that back as a texture.</summary>
        Texture2D Read(Func<int> draw)
        {
            if (renderer == null) return null;
            try
            {
                int height = draw();
                if (height <= 0) return null;
                int drawn = renderer.Call<int>("lastWidth");   // narrower only for a very tall page
                var bytes = File.ReadAllBytes(pageFile);
                if (drawn <= 0 || bytes.Length != drawn * height * 4) return null;
                var tex = new Texture2D(drawn, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                tex.LoadRawTextureData(bytes);
                tex.Apply(false, true);   // no CPU copy kept
                return tex;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: page render failed (" + e.GetType().Name + ")");
                return null;
            }
            finally
            {
                try { if (File.Exists(pageFile)) File.Delete(pageFile); } catch (Exception) { /* next page overwrites it */ }
            }
        }

        public void Dispose()
        {
            sizes.Clear();
            if (renderer == null) return;
            try { renderer.Call("close"); } catch (Exception) { /* already closed */ }
            renderer.Dispose();
            renderer = null;
        }
    }
#endif
}
