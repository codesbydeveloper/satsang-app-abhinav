using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>
    /// One part of a PDF page in render pixels: the page as if drawn <see cref="FullWidth"/> × <see cref="FullHeight"/>,
    /// of which only the rectangle X, Y (from the top left), Width × Height is rendered.
    /// </summary>
    public struct PdfPart
    {
        public int FullWidth, FullHeight, X, Y, Width, Height;

        public bool IsEmpty => Width <= 0 || Height <= 0 || FullWidth <= 0 || FullHeight <= 0;

        /// <summary>The part's place on the page, 0..1 (y from the top).</summary>
        public Rect OnPage => IsEmpty ? Rect.zero : new Rect(X / (float)FullWidth, Y / (float)FullHeight,
            Width / (float)FullWidth, Height / (float)FullHeight);
    }

    /// <summary>
    /// How a PDF page lies in the reader (pure; client's Sabha slides are 960 × 540 landscape, 28 Dec 2026): as large as
    /// the frame allows with its ratio kept, so a slide takes the whole width of an upright phone, and how many pixels
    /// are rendered for it. Sizes in dp, <c>pixelsPerDp</c> = the panel's scale.
    /// </summary>
    public static class PdfPageFit
    {
        public static bool IsLandscape(Vector2 size) => size.x > size.y && size.y > 0f;

        /// <summary>The page's rectangle in the frame, centred; an unknown page size takes the whole frame.</summary>
        public static Rect Fit(Vector2 frame, Vector2 page)
        {
            if (!IsKnown(frame)) return Rect.zero;
            if (!IsKnown(page)) return new Rect(0f, 0f, frame.x, frame.y);
            float scale = Mathf.Min(frame.x / page.x, frame.y / page.y);
            float w = page.x * scale, h = page.y * scale;
            return new Rect((frame.x - w) / 2f, (frame.y - h) / 2f, w, h);
        }

        /// <summary>False for zero and for NaN (an element that is not laid out yet).</summary>
        public static bool IsKnown(Vector2 size) => size.x > 0f && size.y > 0f;

        /// <summary>
        /// Pixels across for the whole page: one per screen pixel of its fitted width, less only when the page would have
        /// more than <paramref name="maxPixels"/> pixels (memory). 0 = nothing to render yet.
        /// </summary>
        public static int RenderWidth(Vector2 fitted, float pixelsPerDp, int maxPixels)
        {
            if (!IsKnown(fitted) || !(pixelsPerDp > 0f)) return 0;
            float w = fitted.x * pixelsPerDp, h = fitted.y * pixelsPerDp;
            float pixels = w * h;
            if (pixels > maxPixels) w *= Mathf.Sqrt(maxPixels / pixels);
            return Mathf.Clamp(Mathf.RoundToInt(w), 1, LearnConfig.MaxTextureSide);
        }

        /// <summary>
        /// The whole page as one part, <paramref name="width"/> pixels wide (iOS draws every page through a part): its
        /// height from the page's ratio; a very tall page is drawn narrower instead (texture limit), like Android's plugin.
        /// Empty while the page's size is unknown.
        /// </summary>
        public static PdfPart WholePage(Vector2 page, int width)
        {
            var part = new PdfPart();
            if (!IsKnown(page) || width <= 0) return part;
            int w = Mathf.Min(width, LearnConfig.MaxTextureSide), h = Mathf.Max(1, Mathf.RoundToInt(w * page.y / page.x));
            if (h > LearnConfig.MaxTextureSide)
            {
                w = Mathf.Max(1, Mathf.RoundToInt(w * (float)LearnConfig.MaxTextureSide / h));
                h = LearnConfig.MaxTextureSide;
            }
            part.Width = part.FullWidth = w;
            part.Height = part.FullHeight = h;
            return part;
        }

        /// <summary>
        /// The part of the zoomed page that is on screen, at the screen's own pixels: sharp at every zoom, and never more
        /// pixels than the screen has (rendering the whole page 4 times as large would need 16 times the memory).
        /// The page is scaled about the frame's centre and then moved by <paramref name="pan"/>.
        /// </summary>
        public static PdfPart Visible(Vector2 frame, Vector2 fitted, float zoom, Vector2 pan, float pixelsPerDp, int maxPixels)
        {
            var part = new PdfPart();
            if (!IsKnown(frame) || !IsKnown(fitted) || !(zoom > 0f) || !(pixelsPerDp > 0f)) return part;
            float left = Edge(-frame.x / 2f, pan.x, zoom, fitted.x), right = Edge(frame.x / 2f, pan.x, zoom, fitted.x);
            float top = Edge(-frame.y / 2f, pan.y, zoom, fitted.y), bottom = Edge(frame.y / 2f, pan.y, zoom, fitted.y);
            if (right <= left || bottom <= top) return part;

            float fullW = fitted.x * zoom * pixelsPerDp, fullH = fitted.y * zoom * pixelsPerDp;
            float pixels = (right - left) * fullW * (bottom - top) * fullH;
            if (pixels > maxPixels)
            {
                float shrink = Mathf.Sqrt(maxPixels / pixels);
                fullW *= shrink;
                fullH *= shrink;
            }
            part.FullWidth = Mathf.Max(1, Mathf.RoundToInt(fullW));
            part.FullHeight = Mathf.Max(1, Mathf.RoundToInt(fullH));
            part.X = Mathf.Clamp(Mathf.FloorToInt(left * part.FullWidth), 0, part.FullWidth - 1);
            part.Y = Mathf.Clamp(Mathf.FloorToInt(top * part.FullHeight), 0, part.FullHeight - 1);
            part.Width = Mathf.Clamp(Mathf.CeilToInt(right * part.FullWidth) - part.X, 1, part.FullWidth - part.X);
            part.Height = Mathf.Clamp(Mathf.CeilToInt(bottom * part.FullHeight) - part.Y, 1, part.FullHeight - part.Y);
            return part;
        }

        /// <summary>A frame edge (from the centre) as a place on the page, 0..1.</summary>
        static float Edge(float fromCentre, float pan, float zoom, float size) =>
            Mathf.Clamp01((fromCentre - pan) / zoom / size + 0.5f);
    }

    /// <summary>
    /// "Turn your phone sideways for a bigger view": once per device, the first time a landscape page is shown on an
    /// upright screen (plain prefs, a device choice).
    /// </summary>
    public sealed class TurnPhoneHint
    {
        public const string Key = "ss_learn_turn_hint";
        public const string TextKey = "learn.turn_phone";

        readonly IKeyValueStore store;
        bool shown;

        public TurnPhoneHint(IKeyValueStore store) { this.store = store; }

        /// <summary>True exactly once: the caller shows the hint now.</summary>
        public bool Take(bool landscapePage, bool landscapeScreen)
        {
            if (!landscapePage || landscapeScreen || shown || store?.Get(Key) != null) return false;
            shown = true;
            store?.Set(Key, "1");
            return true;
        }
    }
}
