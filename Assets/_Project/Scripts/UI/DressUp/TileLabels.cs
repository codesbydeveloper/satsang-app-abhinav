using System;
using System.Linq;
using SatsangSpark.Core;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Our name label on a client tile picture without a drawn name (<see cref="TileLabel"/>, 24 Dec 2026): a Label laid
    /// over the picture's blank bottom strip (absolute, so the tile keeps its size), text in the app language, wrapping at
    /// spaces into at most two lines. Its box is placed in whole dp from the tile's real size (<see cref="Place"/>,
    /// <see cref="TileLabel.Spec.Place"/>: the top never above the strip, even after pixel snapping); its font is fitted
    /// once the label has its size (<see cref="Fit"/>). Neither depends on the label's own size, so there is no loop.
    /// </summary>
    public static class TileLabels
    {
        public const string LabelClass = "tile-label";
        public const string SoonClass = "tile-label--soon";
        public const string CategoryClass = "tile-label--category";

        /// <summary>Marks a tile whose GeometryChanged already places its label (registered once per tile).</summary>
        public const string HostClass = "tile-label-host";

        /// <summary>Puts (or replaces) the label on <paramref name="tile"/>.</summary>
        public static Label Show(VisualElement tile, string text, TileLabel.Spec spec, string kindClass)
        {
            Remove(tile);
            var label = new Label(text ?? string.Empty) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(LabelClass);
            if (kindClass != null) label.AddToClassList(kindClass);
            label.AddToClassList("text-fit--off");   // our own fit below (TextFit would shrink by its own rule)
            label.style.position = Position.Absolute;
            label.style.fontSize = spec.Font;
            label.userData = spec;
            // Until the tile has its size: in % of the tile, a little below the strip's top (never over the picture).
            label.style.top = Length.Percent((1f - spec.StripShare - spec.BottomShare) * 100f + 1f);
            label.style.left = Length.Percent(spec.SideShare * 100f);
            label.style.right = Length.Percent(spec.SideShare * 100f);
            label.style.bottom = Length.Percent(spec.BottomShare * 100f + 1f);
            Place(label, spec, tile.layout.width);   // whole dp as soon as the tile has its size
            label.RegisterCallback<GeometryChangedEvent>(_ => Fit(label, spec));
            if (!tile.ClassListContains(HostClass))
            {
                tile.AddToClassList(HostClass);
                tile.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    var current = tile.Q<Label>(className: LabelClass);
                    if (current?.userData is TileLabel.Spec placed) Place(current, placed, tile.layout.width);
                });
            }
            tile.Add(label);
            return label;
        }

        /// <summary>The label's box on a tile of side <paramref name="tile"/> (square tiles; a later size moves it again).</summary>
        public static void Place(Label label, TileLabel.Spec spec, float tile)
        {
            if (label == null || !(tile > 0f) || float.IsNaN(tile)) return;
            var place = spec.Place(tile);
            if (label.style.top.value.unit == LengthUnit.Pixel && label.style.top.value.value == place.Top
                && label.style.left.value.value == place.Side && label.style.bottom.value.value == place.Bottom) return;   // nothing new
            label.style.top = place.Top;
            label.style.left = place.Side;
            label.style.right = place.Side;
            label.style.bottom = place.Bottom;
        }

        public static void Remove(VisualElement tile) => tile?.Q<Label>(className: LabelClass)?.RemoveFromHierarchy();

        /// <summary>The font that fits the label's box (<see cref="TileLabel.FitFont"/>), measured at the current font.</summary>
        public static void Fit(Label label, TileLabel.Spec spec)
        {
            var box = label.contentRect;
            if (!(box.width > 0f) || string.IsNullOrEmpty(label.text) || label.panel == null) return;
            float current = label.resolvedStyle.fontSize;
            float font = TileLabel.FitFont(spec, box.width, box.height, current, WidestWord(label), LineHeight(label),
                w => WrappedHeight(label, w));
            if (Math.Abs(font - current) > 0.25f) label.style.fontSize = font;
        }

        public static float WidestWord(Label label) =>
            label.text.Split(' ').Where(w => w.Length > 0)
                .Select(w => label.MeasureTextSize(w, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x)
                .DefaultIfEmpty(0f).Max();

        public static float LineHeight(Label label) =>
            label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;   // the whole text on one line: its script's height

        public static float WrappedHeight(Label label, float width) =>
            label.MeasureTextSize(label.text, width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
    }
}
