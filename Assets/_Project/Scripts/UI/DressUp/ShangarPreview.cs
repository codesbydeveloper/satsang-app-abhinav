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
    /// Figure mode (the dressing screen, 14 Dec 2026; <see cref="FigureFit"/>): the preview fills its slot and the whole
    /// canvas (every layer, one transform) is placed so the base picture's visible figure fills the stage height, clear
    /// of the category column and the Save button (<see cref="Area"/>); the canvas' empty sides may be cut off.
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

        // Figure mode only.
        readonly bool figureMode;
        FigureArea area;
        FigureBounds figure = FigureBounds.Whole;
        string measuredFile;
        float baseLeft, baseTop;   // the base layer's offset (shares of the canvas)

        /// <summary>The figure fit of the last layout (figure mode; tests and checks).</summary>
        public FigurePlacement Placement { get; private set; }

        /// <summary>A layer could not be shown (not on the device and no internet).</summary>
        public bool Missing { get; private set; }

        /// <summary>All requested layers are loaded (or failed): <see cref="Missing"/> is final for this look.</summary>
        public event Action Updated;

        public ShangarPreview(DressUpImages images, bool thumbnails, float maxHeight) : this(images, thumbnails, maxHeight, false) { }

        /// <summary>Figure mode: see the class summary; set <see cref="Area"/> from the screen's layout.</summary>
        public static ShangarPreview ForFigure(DressUpImages images) => new ShangarPreview(images, false, 0f, true);

        ShangarPreview(DressUpImages images, bool thumbnails, float maxHeight, bool figureMode)
        {
            this.images = images;
            this.thumbnails = thumbnails;
            this.maxHeight = maxHeight;
            this.figureMode = figureMode;
            pickingMode = PickingMode.Ignore;
            AddToClassList(UssClass);
            stage = new VisualElement { name = "stage", pickingMode = PickingMode.Ignore };
            stage.AddToClassList(UssClass + "__stage");
            Add(stage);
            if (figureMode)
            {
                AddToClassList(FigureClass);   // fills the slot; the canvas is placed absolutely inside it
                stage.style.position = Position.Absolute;
            }
            else RegisterCallback<GeometryChangedEvent>(_ => Fit());
        }

        public const string FigureClass = UssClass + "--figure";

        /// <summary>
        /// Figure mode: the stage (dp, the preview's own box) with the category column and the Save button. Changes only
        /// the canvas' position and size, never the preview's own size, so setting it from a GeometryChanged is safe.
        /// </summary>
        public FigureArea Area
        {
            get => area;
            set
            {
                if (area.Same(value, 0.5f)) return;
                area = value;
                Fit();
            }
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
                if (figureMode && pair.Key == BaseKey)
                {
                    baseLeft = left / 100f;
                    baseTop = top / 100f;
                    MeasureFigure(layer, file);
                }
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

        /// <summary>The base picture's visible bounds (measured once per file by DressUpImages), then a new fit.</summary>
        async void MeasureFigure(DressUpLayer layer, string file)
        {
            if (file == measuredFile) return;
            measuredFile = file;
            if (idol?.baseImage?.placeholder == true)   // its halo and caption are not the figure
            {
                figure = FigureFit.PlaceholderFigure;
                Fit();
                return;
            }
            figure = FigureBounds.Whole;   // a cached file answers at once (no jump); else the whole canvas until measured
            FigureBounds? found = null;
            try { found = await images.VisibleBounds(layer.Url, file, layer.Size); }
            catch (Exception e) { Debug.LogException(e); }
            if (measuredFile != file) return;   // another idol meanwhile
            if (found == null)
            {
                measuredFile = null;   // offline: try again next time; until then the whole canvas
                return;
            }
            var b = found.Value;
            figure = new FigureBounds(b.X + baseLeft, b.Y + baseTop, b.W, b.H);
            Fit();
        }

        void FitFigure()
        {
            var p = FigureFit.Place(canvasWidth, canvasHeight, figure, area);
            if (p.CanvasWidth <= 0f) return;
            Placement = p;
            if (Differs(stage.resolvedStyle.width, p.CanvasWidth) || Differs(stage.resolvedStyle.height, p.CanvasHeight)
                || Differs(stage.resolvedStyle.left, p.CanvasLeft) || Differs(stage.resolvedStyle.top, p.CanvasTop))
            {
                stage.style.left = p.CanvasLeft;
                stage.style.top = p.CanvasTop;
                stage.style.width = p.CanvasWidth;
                stage.style.height = p.CanvasHeight;
            }
        }

        void Fit()
        {
            if (figureMode)
            {
                FitFigure();
                return;
            }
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
