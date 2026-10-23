using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>Inset sizes (in panel units) that keep content clear of notches, cutouts and gesture bars.</summary>
    public readonly struct SafeAreaInsets
    {
        public readonly float Left, Top, Right, Bottom;

        public SafeAreaInsets(float left, float top, float right, float bottom)
        {
            Left = left; Top = top; Right = right; Bottom = bottom;
        }
    }

    /// <summary>Applies Screen.safeArea to a UI Toolkit element as padding. Call Apply again when the screen size or orientation changes.</summary>
    public static class SafeArea
    {
        /// <summary>
        /// Converts a safe area in screen pixels (origin bottom-left, as Screen.safeArea reports it)
        /// into insets in panel units (origin top-left, scaled by the PanelSettings scale mode).
        /// </summary>
        public static SafeAreaInsets ComputeInsets(Rect safeArea, Vector2 screenPixels, Vector2 panelSize)
        {
            if (screenPixels.x <= 0 || screenPixels.y <= 0) return default;
            float sx = panelSize.x / screenPixels.x;
            float sy = panelSize.y / screenPixels.y;
            return new SafeAreaInsets(
                Mathf.Max(0, safeArea.xMin) * sx,
                Mathf.Max(0, screenPixels.y - safeArea.yMax) * sy,
                Mathf.Max(0, screenPixels.x - safeArea.xMax) * sx,
                Mathf.Max(0, safeArea.yMin) * sy);
        }

        /// <summary>Sets padding on <paramref name="element"/> so its children stay inside the device safe area.</summary>
        public static void Apply(VisualElement element)
        {
            var root = element?.panel?.visualTree;
            if (root == null) return;
            var panelSize = new Vector2(root.layout.width, root.layout.height);
            if (float.IsNaN(panelSize.x) || panelSize.x <= 0) return;

            var insets = ComputeInsets(Screen.safeArea, new Vector2(Screen.width, Screen.height), panelSize);
            element.style.paddingLeft = insets.Left;
            element.style.paddingTop = insets.Top;
            element.style.paddingRight = insets.Right;
            element.style.paddingBottom = insets.Bottom;
        }
    }
}
