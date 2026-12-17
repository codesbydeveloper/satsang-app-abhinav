using System.Collections.Generic;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Word Search (redesign 10 Dec 2026): a rounded capsule (pill) behind the letters of each found word, in the word's
    /// own bright, see-through colour, along its direction (sideways, up / down, diagonal), and one more that follows the
    /// finger while dragging. One layer behind the cells, drawn with Painter2D, redrawn only when something changes.
    /// </summary>
    public sealed class WordSearchCapsules : VisualElement
    {
        public const string ClassName = "ws-capsules";

        /// <summary>The capsule's thickness as a share of the cell (the letters stay inside it).</summary>
        public const float WidthShare = 0.8f;

        readonly struct Capsule
        {
            public readonly Vector2 A, B;
            public readonly Color Colour;
            public Capsule(Vector2 a, Vector2 b, Color colour) { A = a; B = b; Colour = colour; }
        }

        readonly List<Capsule> found = new List<Capsule>();
        Capsule? drag;
        float cell;

        public WordSearchCapsules()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>The centre of a cell inside the board (the board's padding included).</summary>
        public static Vector2 Centre(GridCell c, float cellSize, float pad) =>
            new Vector2(pad + (c.Col + 0.5f) * cellSize, pad + (c.Row + 0.5f) * cellSize);

        /// <summary>
        /// Where the dragging capsule ends: the finger projected on the chosen straight line, never before its first cell
        /// or past its last one, so it follows the finger smoothly between cells but always along the line.
        /// </summary>
        public static Vector2 DragEnd(Vector2 start, Vector2 lineEnd, Vector2 finger)
        {
            var dir = lineEnd - start;
            float len2 = dir.sqrMagnitude;
            if (len2 < 0.01f) return start;
            float t = Mathf.Clamp01(Vector2.Dot(finger - start, dir) / len2);
            return start + dir * t;
        }

        public static Color SeeThrough(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        public void SetCellSize(float size)
        {
            cell = size;
            MarkDirtyRepaint();
        }

        public void ClearFound()
        {
            found.Clear();
            MarkDirtyRepaint();
        }

        public void AddFound(Vector2 a, Vector2 b, Color colour)
        {
            found.Add(new Capsule(a, b, SeeThrough(colour, AnimationConfig.WordSearchCapsuleAlpha)));
            MarkDirtyRepaint();
        }

        public void SetDrag(Vector2 a, Vector2 b)
        {
            drag = new Capsule(a, b, SeeThrough(AnimationConfig.BrandOrange, AnimationConfig.WordSearchDragAlpha));
            MarkDirtyRepaint();
        }

        public void ClearDrag()
        {
            if (drag == null) return;
            drag = null;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext mgc)
        {
            if (cell <= 0f) return;
            var p = mgc.painter2D;
            foreach (var c in found) DrawCapsule(p, c);
            if (drag != null) DrawCapsule(p, drag.Value);
        }

        void DrawCapsule(Painter2D p, Capsule c)
        {
            float width = cell * WidthShare;
            if ((c.B - c.A).sqrMagnitude < 0.25f)   // one cell: a round dot (a zero-length line draws nothing)
            {
                p.fillColor = c.Colour;
                p.BeginPath();
                p.Arc(c.A, width / 2f, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
                p.Fill();
                return;
            }
            p.strokeColor = c.Colour;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(c.A);
            p.LineTo(c.B);
            p.Stroke();
        }
    }

    /// <summary>The star of a game's Featured pill (navy on gold), drawn: none of the app's fonts has a star.</summary>
    [UxmlElement]
    public partial class StarGlyph : VisualElement
    {
        public StarGlyph()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        static void Draw(MeshGenerationContext mgc)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            float outer = Mathf.Min(r.width, r.height) * 0.5f;
            var p = mgc.painter2D;
            p.fillColor = AnimationConfig.NavyDeep;
            p.BeginPath();
            for (int i = 0; i < 10; i++)
            {
                float angle = (-90f + i * 36f) * Mathf.Deg2Rad, radius = i % 2 == 0 ? outer : outer * 0.45f;
                var point = r.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                if (i == 0) p.MoveTo(point);
                else p.LineTo(point);
            }
            p.Fill();
        }
    }

    /// <summary>The puzzle games' icons (no art yet, Noto Sans has no emoji): Pause, Hint (light bulb), Shuffle, Picture (Jigsaw).</summary>
    public sealed class WordSearchGlyph : VisualElement
    {
        public enum Kind { Pause, Bulb, Shuffle, Picture }

        public const string ClassName = "ws-glyph";

        readonly Kind kind;

        public WordSearchGlyph(Kind kind)
        {
            this.kind = kind;
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var p = mgc.painter2D;
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            p.strokeColor = AnimationConfig.OnNavy;
            p.fillColor = AnimationConfig.OnNavy;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            switch (kind)
            {
                case Kind.Pause: DrawPause(p, c, s); break;
                case Kind.Bulb: DrawBulb(p, c, s); break;
                case Kind.Picture: DrawPicture(p, c, s); break;
                default: DrawShuffle(p, c, s); break;
            }
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void DrawPause(Painter2D p, Vector2 c, float s)
        {
            p.lineWidth = s * 0.14f;
            Line(p, new Vector2(c.x - s * 0.13f, c.y - s * 0.2f), new Vector2(c.x - s * 0.13f, c.y + s * 0.2f));
            Line(p, new Vector2(c.x + s * 0.13f, c.y - s * 0.2f), new Vector2(c.x + s * 0.13f, c.y + s * 0.2f));
        }

        /// <summary>A bulb outline (open at the neck) and two base lines; never closed onto its own start point.</summary>
        static void DrawBulb(Painter2D p, Vector2 c, float s)
        {
            p.lineWidth = s * 0.08f;
            var centre = new Vector2(c.x, c.y - s * 0.1f);
            float radius = s * 0.25f, d = radius * 0.7071f;
            p.BeginPath();
            p.MoveTo(new Vector2(centre.x - d, centre.y + d));
            p.Arc(centre, radius, new Angle(135, AngleUnit.Degree), new Angle(405, AngleUnit.Degree));
            p.LineTo(new Vector2(c.x + s * 0.1f, c.y + s * 0.17f));
            p.LineTo(new Vector2(c.x - s * 0.1f, c.y + s * 0.17f));
            p.LineTo(new Vector2(centre.x - d, centre.y + d));
            p.Stroke();
            Line(p, new Vector2(c.x - s * 0.1f, c.y + s * 0.26f), new Vector2(c.x + s * 0.1f, c.y + s * 0.26f));
            Line(p, new Vector2(c.x - s * 0.05f, c.y + s * 0.34f), new Vector2(c.x + s * 0.05f, c.y + s * 0.34f));
        }

        /// <summary>A framed picture: a frame, a sun and a hill.</summary>
        static void DrawPicture(Painter2D p, Vector2 c, float s)
        {
            p.lineWidth = s * 0.08f;
            float w = s * 0.36f, h = s * 0.28f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - w, c.y - h));
            p.LineTo(new Vector2(c.x + w, c.y - h));
            p.LineTo(new Vector2(c.x + w, c.y + h));
            p.LineTo(new Vector2(c.x - w, c.y + h));
            p.ClosePath();
            p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - w * 0.7f, c.y + h * 0.5f));
            p.LineTo(new Vector2(c.x - w * 0.1f, c.y - h * 0.2f));
            p.LineTo(new Vector2(c.x + w * 0.25f, c.y + h * 0.25f));
            p.LineTo(new Vector2(c.x + w * 0.45f, c.y));
            p.LineTo(new Vector2(c.x + w * 0.7f, c.y + h * 0.5f));
            p.Stroke();
            p.BeginPath();
            p.Arc(new Vector2(c.x + w * 0.4f, c.y - h * 0.45f), s * 0.05f, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
            p.Fill();
        }

        /// <summary>Two crossing arrows pointing right.</summary>
        static void DrawShuffle(Painter2D p, Vector2 c, float s)
        {
            p.lineWidth = s * 0.08f;
            float left = c.x - s * 0.32f, right = c.x + s * 0.3f, top = c.y - s * 0.18f, bottom = c.y + s * 0.18f;
            p.BeginPath();
            p.MoveTo(new Vector2(left, top));
            p.BezierCurveTo(new Vector2(c.x - s * 0.05f, top), new Vector2(c.x + s * 0.05f, bottom), new Vector2(right, bottom));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(left, bottom));
            p.BezierCurveTo(new Vector2(c.x - s * 0.05f, bottom), new Vector2(c.x + s * 0.05f, top), new Vector2(right, top));
            p.Stroke();
            foreach (float y in new[] { top, bottom })
            {
                p.BeginPath();
                p.MoveTo(new Vector2(right - s * 0.1f, y - s * 0.09f));
                p.LineTo(new Vector2(right, y));
                p.LineTo(new Vector2(right - s * 0.1f, y + s * 0.09f));
                p.Stroke();
            }
        }
    }
}
