using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.Networking;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The Dress Up pictures on this device (chunk 2.5B): every base, item and thumbnail PNG is downloaded once and kept
    /// by id + version in Application.persistentDataPath/dressup (a new version = a new file; old ones are deleted only
    /// after a fresh catalogue). A download goes to "&lt;name&gt;.part" first, so a half file is never shown. Loaded textures
    /// are kept in memory while Dress Up is open (<see cref="ReleaseAll"/> when it closes). Big layers are loaded at most
    /// <see cref="DressUpConfig.PreviewMaxPixels"/> on the long side (a 2048 × 2048 layer would take 16 MB each).
    /// Placeholder art and the real art are the same kind of file: no special code.
    /// </summary>
    public sealed class DressUpImages
    {
        readonly AudioFileCache files;   // the generic ".part → file" cache (also used for music)
        readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Task<Texture2D>> loading = new Dictionary<string, Task<Texture2D>>();
        readonly Dictionary<string, Task<bool>> downloads = new Dictionary<string, Task<bool>>();

        // The base pictures' visible bounds by file name (a file never changes: a new version is a new name). Kept for
        // the whole session (a few numbers), so each base is measured once (FigureFit, 14 Dec 2026).
        readonly Dictionary<string, FigureBounds> bounds = new Dictionary<string, FigureBounds>();
        readonly Dictionary<string, Task<FigureBounds?>> measuring = new Dictionary<string, Task<FigureBounds?>>();

        public DressUpImages(string folder) { files = new AudioFileCache(folder); }

        public static DressUpImages ForThisDevice() =>
            new DressUpImages(Path.Combine(Application.persistentDataPath, DressUpConfig.CacheFolderName));

        public bool Has(string name) => files.Has(name);

        /// <summary>The file is on the device (downloaded now if needed). False offline / on a server error.</summary>
        public Task<bool> Ensure(string url, string name, long expectedSize = 0)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrWhiteSpace(url)) return Task.FromResult(false);
            if (files.Has(name)) return Task.FromResult(true);
            if (downloads.TryGetValue(name, out var running)) return running;
            var run = Download(url, name, expectedSize);
            if (!run.IsCompleted) downloads[name] = run;
            return run;
        }

        async Task<bool> Download(string url, string name, long expectedSize)
        {
            try
            {
                files.EnsureFolder();
                files.Discard(name);
                using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
                {
                    request.downloadHandler = new DownloadHandlerFile(files.PartPathFor(name)) { removeFileOnAbort = true };
                    request.timeout = DressUpConfig.DownloadTimeoutSeconds;
                    await request.SendWebRequest().AsTask();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        files.Discard(name);
                        return false;
                    }
                }
                return files.Commit(name, expectedSize);
            }
            catch (Exception e)
            {
                Debug.LogWarning("DressUp: picture download failed (" + e.GetType().Name + ")");
                files.Discard(name);
                return false;
            }
            finally { downloads.Remove(name); }
        }

        /// <summary>
        /// The picture as a texture for the screen, at most <paramref name="maxPixels"/> on its long side (from memory, the
        /// device file, or downloaded first). Null when it is not on the device and cannot be downloaded (offline).
        /// </summary>
        public Task<Texture2D> Get(string url, string name, int maxPixels, long expectedSize = 0)
        {
            if (string.IsNullOrEmpty(name)) return Task.FromResult<Texture2D>(null);
            var key = name + "@" + maxPixels;
            if (loaded.TryGetValue(key, out var t) && t != null) return Task.FromResult(t);
            if (loading.TryGetValue(key, out var running)) return running;
            var run = Load(url, name, maxPixels, expectedSize, key);
            if (!run.IsCompleted) loading[key] = run;
            return run;
        }

        async Task<Texture2D> Load(string url, string name, int maxPixels, long expectedSize, string key)
        {
            try
            {
                if (!await Ensure(url, name, expectedSize)) return null;
                var tex = ReadFile(files.PathFor(name), maxPixels, readable: false);
                if (tex != null) loaded[key] = tex;
                return tex;
            }
            finally { loading.Remove(key); }
        }

        /// <summary>
        /// The bounds of the figure in a base picture (<see cref="FigureFit.SolidBounds"/>), measured once per file on a small readable copy (at most
        /// <see cref="FigureFit.MeasurePixels"/>, destroyed at once) and cached. Null when the file is missing (offline).
        /// </summary>
        public Task<FigureBounds?> VisibleBounds(string url, string name, long expectedSize = 0)
        {
            if (string.IsNullOrEmpty(name)) return Task.FromResult<FigureBounds?>(null);
            if (bounds.TryGetValue(name, out var known)) return Task.FromResult<FigureBounds?>(known);
            if (measuring.TryGetValue(name, out var running)) return running;
            var run = Measure(url, name, expectedSize);
            if (!run.IsCompleted) measuring[name] = run;
            return run;
        }

        async Task<FigureBounds?> Measure(string url, string name, long expectedSize)
        {
            try
            {
                if (!await Ensure(url, name, expectedSize)) return null;
                var tex = ReadFile(files.PathFor(name), FigureFit.MeasurePixels, readable: true);
                if (tex == null) return null;
                FigureBounds result;
                try
                {
                    var pixels = tex.GetPixels32();
                    result = FigureFit.SolidBounds(tex.width, tex.height, i => pixels[i].a, bottomUp: true);
                }
                finally { UnityEngine.Object.Destroy(tex); }
                bounds[name] = result;
                return result;
            }
            catch (Exception e)
            {
                Debug.LogWarning("DressUp: could not measure a picture (" + e.GetType().Name + ")");
                return null;
            }
            finally { measuring.Remove(name); }
        }

        /// <summary>A readable full-size copy for the Download render (the caller destroys it). Null when missing.</summary>
        public async Task<Texture2D> GetReadable(string url, string name, long expectedSize, int width, int height)
        {
            if (!await Ensure(url, name, expectedSize)) return null;
            var tex = ReadFile(files.PathFor(name), 0, readable: true);
            if (tex == null) return null;
            if (tex.width == width && tex.height == height) return tex;
            var resized = Resize(tex, width, height, readable: true);   // the server sends canvas-sized files; this is a guard
            UnityEngine.Object.Destroy(tex);
            return resized;
        }

        static Texture2D ReadFile(string path, int maxPixels, bool readable)
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(path); }
            catch (Exception) { return null; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            bool keepReadable = readable || maxPixels > 0;   // a texture to be downscaled must stay readable until then
            if (!tex.LoadImage(bytes, !keepReadable))
            {
                UnityEngine.Object.Destroy(tex);
                try { File.Delete(path); } catch (Exception) { /* broken file: next time */ }
                return null;
            }
            var (w, h) = DressUpRules.LoadSize(tex.width, tex.height, maxPixels);
            if (maxPixels <= 0 || (w == tex.width && h == tex.height))
            {
                if (keepReadable && !readable) tex.Apply(false, true);   // free the CPU copy
                return tex;
            }
            var small = Resize(tex, w, h, readable);
            UnityEngine.Object.Destroy(tex);
            return small;
        }

        /// <summary>A scaled copy (GPU blit, bilinear). Alpha is copied, never blended.</summary>
        static Texture2D Resize(Texture2D source, int width, int height, bool readable)
        {
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var result = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                result.Apply(false, !readable);
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>After a fresh catalogue: deletes the files it no longer uses (old versions, removed items).</summary>
        public int Prune(DressUpCatalog catalog)
        {
            var keep = DressUpRules.WantedFiles(catalog);
            int removed = 0;
            foreach (var prefix in DressUpRules.Prefixes) removed += files.Prune(prefix, keep);
            return removed;
        }

        /// <summary>Dress Up closed: the textures go (the files stay for next time and offline).</summary>
        public void ReleaseAll()
        {
            foreach (var t in loaded.Values) if (t != null) UnityEngine.Object.Destroy(t);
            loaded.Clear();
        }
    }

    /// <summary>
    /// Download: the look rendered at the full canvas size (base + one item per category in layer order, offsets applied),
    /// encoded as PNG (transparency kept). One layer at a time, blended off the main thread, so memory stays at about
    /// three canvas-sized buffers.
    /// </summary>
    public static class ShangarRenderer
    {
        public sealed class Result
        {
            public byte[] Png;
            public int Width;
            public int Height;
            public bool MissingLayer;   // a layer was not on the device and could not be downloaded (offline)
        }

        public static async Task<Result> Render(DressUpImages images, DressUpIdol idol, IReadOnlyDictionary<string, long> look)
        {
            var (w, h) = DressUpRules.ExportSize(idol);
            var canvas = new Color32[w * h];   // transparent
            bool missing = false;
            foreach (var layer in DressUpRules.Layers(idol, look))
            {
                var tex = await images.GetReadable(layer.Url, DressUpRules.FileName(layer, idol.key), layer.Size, w, h);
                if (tex == null) { missing = true; continue; }
                Color32[] pixels;
                try { pixels = tex.GetPixels32(); }
                finally { UnityEngine.Object.Destroy(tex); }
                int ox = layer.OffsetX, oy = layer.OffsetY;
                await Task.Run(() => ShangarCompositor.Blend(canvas, w, h, pixels, w, h, ox, oy));
            }
            if (missing) return new Result { MissingLayer = true, Width = w, Height = h };
            var output = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                output.SetPixels32(canvas);
                output.Apply(false, false);
                return new Result { Png = output.EncodeToPNG(), Width = w, Height = h };
            }
            finally { UnityEngine.Object.Destroy(output); }
        }
    }
}
