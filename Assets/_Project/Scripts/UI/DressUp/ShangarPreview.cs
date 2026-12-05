using System;
using System.Collections.Generic;
using System.Globalization;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// A look drawn from its layers (chunk 2.5B): the base, then one element per category in the server's layer order,
    /// all the size of the canvas and scaled together; an item's offset moves its layer (in % of the canvas, so it scales
    /// with the preview). Big preview: the full layers (at most <see cref="DressUpConfig.PreviewMaxPixels"/>); gallery
    /// cards and idol tiles: the server's thumbnails (each the whole canvas scaled down, so they stack the same way).
    /// The box keeps the canvas' shape: as wide as its parent, never taller than <c>maxHeight</c>.
    /// </summary>
    public sealed class ShangarPreview : VisualElement
    {
        public const string UssClass = "shangar-preview";
        public const string BaseLayerClass = "shangar-preview__layer--base";
        const string BaseKey = "\u0001base";   // never a category key

        readonly DressUpImages images;
        readonly bool thumbnails;
        float maxHeight;
        readonly VisualElement stage;
        readonly Dictionary<string, VisualElement> layerElements = new Dictionary<string, VisualElement>();
        readonly Dictionary<string, string> shownFile = new Dictionary<string, string>();
        DressUpIdol idol;
        int canvasWidth = DressUpConfig.DefaultCanvas, canvasHeight = DressUpConfig.DefaultCanvas;
        int pending;

        /// <summary>A layer could not be shown (not on the device and no internet).</summary>
        public bool Missing { get; private set; }

        /// <summary>All requested layers are loaded (or failed): <see cref="Missing"/> is final for this look.</summary>
        public event Action Updated;

        public ShangarPreview(DressUpImages images, bool thumbnails, float maxHeight)
        {
            this.images = images;
            this.thumbnails = thumbnails;
            this.maxHeight = maxHeight;
            pickingMode = PickingMode.Ignore;
            AddToClassList(UssClass);
            stage = new VisualElement { name = "stage", pickingMode = PickingMode.Ignore };
            stage.AddToClassList(UssClass + "__stage");
            Add(stage);
            RegisterCallback<GeometryChangedEvent>(_ => Fit());
        }

        /// <summary>
        /// The tallest the preview may be (0 = no limit). The dressing screen (redesign, 5 Dec 2026) sets it to the stage's
        /// height, so the idol fills most of the screen on every phone.
        /// </summary>
        public float MaxHeight
        {
            get => maxHeight;
            set
            {
                if (Math.Abs(maxHeight - value) < 0.5f) return;
                maxHeight = value;
                Fit();
            }
        }

        /// <summary>Shows <paramref name="look"/> ({ categoryKey: itemId }) on <paramref name="forIdol"/>.</summary>
        public void Show(DressUpIdol forIdol, IReadOnlyDictionary<string, long> look)
        {
            if (forIdol == null) return;
            if (idol == null || idol.key != forIdol.key || LayersChanged(forIdol)) Build(forIdol);
            idol = forIdol;
            (canvasWidth, canvasHeight) = DressUpRules.Canvas(forIdol);
            Fit();

            var wanted = new Dictionary<string, DressUpLayer>();
            foreach (var layer in DressUpRules.Layers(forIdol, look, thumbnails)) wanted[layer.Category ?? BaseKey] = layer;
            Missing = false;
            foreach (var pair in layerElements)
            {
                var el = pair.Value;
                if (!wanted.TryGetValue(pair.Key, out var layer))
                {
                    shownFile.Remove(pair.Key);
                    el.style.backgroundImage = StyleKeyword.Null;
                    continue;
                }
                var (left, top) = DressUpRules.OffsetPercent(canvasWidth, canvasHeight, layer.OffsetX, layer.OffsetY);
                el.style.left = Length.Percent(left);
                el.style.top = Length.Percent(top);
                var file = DressUpRules.FileName(layer, forIdol.key);
                if (shownFile.TryGetValue(pair.Key, out var current) && current == file) continue;
                shownFile[pair.Key] = file;
                Load(pair.Key, el, layer, file);
            }
            if (pending == 0) Updated?.Invoke();
        }

        bool LayersChanged(DressUpIdol forIdol)
        {
            int count = 1;
            foreach (var c in DressUpRules.Categories(forIdol))
            {
                if (!layerElements.ContainsKey(c.key)) return true;
                count++;
            }
            return count != layerElements.Count;
        }

        void Build(DressUpIdol forIdol)
        {
            stage.Clear();
            layerElements.Clear();
            shownFile.Clear();
            AddLayer(BaseKey);
            foreach (var c in DressUpRules.Categories(forIdol)) AddLayer(c.key);   // bottom → top: later children draw on top
        }

        void AddLayer(string key)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList(UssClass + "__layer");
            if (key == BaseKey) el.AddToClassList(BaseLayerClass);
            stage.Add(el);
            layerElements[key] = el;
        }

        async void Load(string key, VisualElement el, DressUpLayer layer, string file)
        {
            pending++;
            Texture2D tex = null;
            try
            {
                int max = thumbnails ? DressUpConfig.ThumbMaxPixels : DressUpConfig.PreviewMaxPixels;
                tex = await images.Get(layer.Url, file, max, layer.Size);
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { pending--; }
            if (!shownFile.TryGetValue(key, out var still) || still != file) { if (pending == 0) Updated?.Invoke(); return; }   // replaced meanwhile
            if (tex != null) el.style.backgroundImage = new StyleBackground(tex);
            else
            {
                Missing = true;
                shownFile.Remove(key);   // try again next time
            }
            if (pending == 0) Updated?.Invoke();
        }

        void Fit()
        {
            float available = resolvedStyle.width;
            if (float.IsNaN(available) || available <= 0) return;
            var (w, h) = DressUpRules.Fit(available, maxHeight, canvasWidth, canvasHeight);
            if (Differs(stage.resolvedStyle.width, w) || Differs(stage.resolvedStyle.height, h))
            {
                stage.style.width = w;
                stage.style.height = h;
            }
            if (Differs(resolvedStyle.height, h)) style.height = h;
        }

        static bool Differs(float current, float wanted) => float.IsNaN(current) || Math.Abs(current - wanted) > 0.5f;

        public override string ToString() => UssClass + " " + (idol?.key ?? "-") + " " + layerElements.Count.ToString(CultureInfo.InvariantCulture);
    }
}
