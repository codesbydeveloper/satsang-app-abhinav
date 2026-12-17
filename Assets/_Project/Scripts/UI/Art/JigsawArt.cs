using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// One jigsaw piece: its shape from <see cref="JigsawCut"/> drawn as triangles over the ONE downloaded picture (no
    /// picture per piece, no pixels are copied) with a thin line around it. Drawn only when the board's size changes:
    /// moving, turning and scaling are transforms, so dragging stays smooth with 100 pieces. The element has the size of the
    /// cell; tabs stand out of it. Never takes a tap itself (the screen finds the piece under the finger).
    /// </summary>
    public sealed class JigsawPieceElement : VisualElement
    {
        public const string ClassName = "jg-piece";
        const float LineWidth = 1.2f;

        readonly JigsawCut cut;
        readonly Texture2D picture;
        float unit;         // dp per picture unit (= the board's height)
        Vector2 half;       // half the cell in dp
        JigsawOutline glow;

        public JigsawPiece Piece { get; }

        /// <summary>The piece's centre in its parent (dp), where it was placed last.</summary>
        public Vector2 Centre { get; private set; }

        /// <summary>Degrees shown now, and where a turn is going (never wrapped, so it always turns forward).</summary>
        public float Degrees { get; private set; }
        public float TargetDegrees { get; set; }

        public JigsawPieceElement(JigsawCut cut, JigsawPiece piece, Texture2D picture, int turns)
        {
            this.cut = cut;
            this.picture = picture;
            Piece = piece;
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            AddToClassList(ClassName);
            TargetDegrees = turns * 90f;
            SetAngle(TargetDegrees);
            generateVisualContent += Draw;
        }

        public void Resize(float boardHeight)
        {
            if (Mathf.Approximately(unit, boardHeight)) return;
            unit = boardHeight;
            half = new Vector2(cut.CellW, cut.CellH) * unit / 2f;
            style.width = half.x * 2f;
            style.height = half.y * 2f;
            style.transformOrigin = new TransformOrigin(half.x, half.y);   // exact, also when the box is rounded to pixels
            glow?.Resize(unit, half);
            MoveTo(Centre);   // the translation depends on the size
            MarkDirtyRepaint();
        }

        public void MoveTo(Vector2 centre)
        {
            Centre = centre;
            style.translate = new Translate(centre.x - half.x, centre.y - half.y);
        }

        public void SetScale(float s) => style.scale = new Scale(new Vector2(s, s));

        public void SetAngle(float degrees)
        {
            Degrees = degrees;
            style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
        }

        /// <summary>The hint's glow around this piece (null = none); it moves and turns with the piece.</summary>
        public JigsawOutline ShowGlow(bool show)
        {
            glow?.RemoveFromHierarchy();
            glow = null;
            if (!show) return null;
            glow = new JigsawOutline(Piece);
            glow.Resize(unit, half);
            Add(glow);
            return glow;
        }

        void Draw(MeshGenerationContext mgc)
        {
            if (picture == null || unit <= 0f) return;
            var outline = Piece.Outline;
            var md = mgc.Allocate(outline.Length, Piece.Triangles.Length, picture);
            var uv = md.uvRegion;
            foreach (var p in outline)
            {
                float u = (Piece.CentreX + p.X) / cut.Aspect, v = Piece.CentreY + p.Y;
                md.SetNextVertex(new Vertex
                {
                    position = new Vector3(half.x + p.X * unit, half.y + p.Y * unit, Vertex.nearZ),
                    tint = Color.white,
                    uv = new Vector2(uv.x + u * uv.width, uv.y + (1f - v) * uv.height),   // texture rows start at the bottom
                });
            }
            md.SetAllIndices(Piece.Triangles);
            JigsawOutline.Stroke(mgc.painter2D, outline, unit, half, AnimationConfig.JigsawLine, LineWidth);
        }
    }

    /// <summary>
    /// A piece's glowing outline: on the board where a hint says the piece belongs, and around the piece itself. A soft
    /// wide orange line, an orange line and a white one on top: visible on any picture colour. No fill.
    /// </summary>
    public sealed class JigsawOutline : VisualElement
    {
        public const string ClassName = "jg-outline";

        readonly JigsawPiece piece;
        float unit;
        Vector2 half;

        public JigsawOutline(JigsawPiece piece)
        {
            this.piece = piece;
            pickingMode = PickingMode.Ignore;
            AddToClassList(ClassName);
            generateVisualContent += Draw;
        }

        public void Resize(float boardHeight, Vector2 halfCell)
        {
            unit = boardHeight;
            half = halfCell;
            style.width = half.x * 2f;
            style.height = half.y * 2f;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext mgc)
        {
            if (unit <= 0f) return;
            var p = mgc.painter2D;
            var soft = AnimationConfig.BrandOrange;
            soft.a = 0.35f;
            Stroke(p, piece.Outline, unit, half, soft, 12f);
            Stroke(p, piece.Outline, unit, half, AnimationConfig.BrandOrange, 6f);
            Stroke(p, piece.Outline, unit, half, AnimationConfig.OnNavy, 2.5f);
        }

        /// <summary>The closed outline as one line (its last point is never its first, so closing adds a real edge).</summary>
        public static void Stroke(Painter2D p, JigsawPoint[] outline, float unit, Vector2 centre, Color colour, float width)
        {
            p.strokeColor = colour;
            p.lineWidth = width;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            for (int i = 0; i < outline.Length; i++)
            {
                var at = new Vector2(centre.x + outline[i].X * unit, centre.y + outline[i].Y * unit);
                if (i == 0) p.MoveTo(at);
                else p.LineTo(at);
            }
            p.ClosePath();
            p.Stroke();
        }
    }
}
