using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SatsangSpark.Core;
using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Unity Resources loader and Texture2D cache for the ported Thakorji Shangar sprite atlases
    /// (Assets/_Project/UI/Resources/Art/shangar/*.png). Loads each sheet on demand, caches its CPU pixels for fast
    /// compositing via <see cref="ThakorjiShangarCompositor"/>, and caches small cropped item icon textures.
    /// </summary>
    public sealed class ThakorjiShangarAtlas : IDisposable
    {
        public const int PreviewWidth = 495;
        public const int PreviewHeight = 880;
        public const int IconSize = 112;

        readonly Dictionary<string, ShangarSheetPixels> sheets = new Dictionary<string, ShangarSheetPixels>();
        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        readonly ThakorjiShangarCompositor compositor;

        public ThakorjiShangarAtlas()
        {
            compositor = new ThakorjiShangarCompositor(GetSheet);
        }

        /// <summary>True when the ported Shangar atlas PNGs are present in Resources/Art/shangar.</summary>
        public static bool IsAvailable =>
            Resources.Load<Texture2D>(ThakorjiShangarCatalog.ArtFolder + ThakorjiShangarCatalog.MurtiSheet) != null;

        public ShangarSheetPixels GetSheet(string sheetName)
        {
            if (string.IsNullOrEmpty(sheetName)) return default;
            if (sheets.TryGetValue(sheetName, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(ThakorjiShangarCatalog.ArtFolder + sheetName);
            if (tex == null) return default;
            try
            {
                var pixels = tex.isReadable ? tex.GetPixels32() : ReadPixelsViaGpu(tex);
                var data = new ShangarSheetPixels(tex.width, tex.height, pixels);
                sheets[sheetName] = data;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("ThakorjiShangarAtlas: sheet read failed (" + sheetName + "): " + e.Message);
                return default;
            }
        }

        static Color32[] ReadPixelsViaGpu(Texture2D source)
        {
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                try
                {
                    copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                    return copy.GetPixels32();
                }
                finally
                {
                    UnityObjects.Release(copy);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>Preloads all sheets referenced by <paramref name="outfit"/> on the main thread (needed before Task.Run).</summary>
        public void PreloadOutfit(ShangarOutfit outfit)
        {
            GetSheet(ThakorjiShangarCatalog.MurtiSheet);
            if (outfit == null) return;
            foreach (var key in ThakorjiShangarCatalog.GroupKeys)
            {
                var part = ThakorjiShangarCatalog.GetPart(key, outfit.Get(key));
                if (part != null && !part.IsNone) GetSheet(part.Sheet);
            }
        }

        /// <summary>Renders <paramref name="outfit"/> into a reusable <see cref="Texture2D"/> at preview resolution.</summary>
        public Texture2D RenderPreview(ShangarOutfit outfit, Texture2D reuse, int width = PreviewWidth, int height = PreviewHeight, bool includeScene = true)
        {
            var pixels = compositor.ComposePixels(outfit, width, height, includeScene);
            var tex = reuse;
            if (tex == null || tex.width != width || tex.height != height)
            {
                UnityObjects.Release(tex);
                tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>
        /// The chosen Background alone, at its own pixel size (cut from its atlas, never scaled), for the Dressing stage
        /// to show behind Thakorji with cover scaling (<see cref="ThakorjiShangarStage"/>). Null when no Background is chosen
        /// or its sheet is missing. <paramref name="reuse"/> is kept when it has the right size, else destroyed.
        /// </summary>
        public Texture2D RenderScene(ShangarOutfit outfit, Texture2D reuse)
        {
            var part = ThakorjiShangarStage.ScenePart(outfit);
            var pixels = part == null ? null : ThakorjiShangarStage.CropPixels(GetSheet(part.Sheet), part.Crop);
            if (pixels == null)
            {
                UnityObjects.Release(reuse);
                return null;
            }
            var tex = reuse;
            if (tex == null || tex.width != part.Crop.W || tex.height != part.Crop.H)
            {
                UnityObjects.Release(tex);
                tex = new Texture2D(part.Crop.W, part.Crop.H, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Renders <paramref name="outfit"/> at full 990 × 1760 stage resolution and encodes a transparent PNG.</summary>
        public async Task<byte[]> RenderExportPngAsync(ShangarOutfit outfit, bool includeScene = true)
        {
            var copy = (outfit ?? new ShangarOutfit()).Clone();
            PreloadOutfit(copy);   // Resources.Load + GetPixels32 must happen on the main thread
            const int w = ThakorjiShangarCatalog.StageWidth;
            const int h = ThakorjiShangarCatalog.StageHeight;
            var pixels = await Task.Run(() => compositor.ComposePixels(copy, w, h, includeScene));
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                return tex.EncodeToPNG();
            }
            finally
            {
                UnityObjects.Release(tex);   // Destroy while playing, DestroyImmediate in edit mode (EditMode tests)
            }
        }

        /// <summary>
        /// The whole 990 × 1760 picture as a texture, for "Full view": the same compose call as
        /// <see cref="RenderExportPngAsync"/> (same size, same scene choice), only kept as a texture instead of a PNG.
        /// Composed off the main thread. <paramref name="reuse"/> is filled when it has the right size, else released.
        /// </summary>
        public async Task<Texture2D> RenderFullAsync(ShangarOutfit outfit, bool includeScene, Texture2D reuse)
        {
            var copy = (outfit ?? new ShangarOutfit()).Clone();
            PreloadOutfit(copy);   // Resources.Load + GetPixels32 must happen on the main thread
            const int w = ThakorjiShangarCatalog.StageWidth;
            const int h = ThakorjiShangarCatalog.StageHeight;
            var pixels = await Task.Run(() => compositor.ComposePixels(copy, w, h, includeScene));
            var tex = reuse;
            if (tex == null || tex.width != w || tex.height != h)
            {
                UnityObjects.Release(tex);
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Returns a cached square icon texture cropped from the part's sprite atlas.</summary>
        public Texture2D GetIcon(string groupKey, ShangarPart part)
        {
            if (part == null || part.IsNone) return null;
            string key = groupKey + ":" + part.Index;
            if (icons.TryGetValue(key, out var cached) && cached != null) return cached;
            var pixels = compositor.RenderIconPixels(part, IconSize);
            var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            icons[key] = tex;
            return tex;
        }

        public void Dispose()
        {
            foreach (var tex in icons.Values)
            {
                UnityObjects.Release(tex);
            }
            icons.Clear();
            sheets.Clear();
        }
    }
}
