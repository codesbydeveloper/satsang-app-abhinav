using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Simple vector stand-ins (Painter2D) until Om's artwork arrives: lotus, diya, petals, sparks, glow, check and
    /// the Sanatan / Satsang emblems. Drawn once per size change, so they cost nothing while animating.
    /// </summary>
    public static class PlaceholderArt
    {
        /// <summary>
        /// Slots with their own drawing. Every other slot without a PNG (<c>farewell</c>, <c>comingsoon</c>, any new key) is
        /// a soft circle with the official Spark logo image on it (<see cref="ShowsLogo"/>), never a drawn star.
        /// </summary>
        public static readonly string[] OwnDrawing =
        {
            "logo", "lotus", "diya", "petal", "ember", "compass", "signup", "login", "chevron", "arrow", "mascot", "cloud",
            "phone", "trophy", "restore", "glow", "check", "sanatan", "satsang", "offline", "update", "mail", "eye", "eye-off",
            "lock", "settings",
        };

        /// <summary>True when the placeholder for <paramref name="key"/> is the circle with the official logo image on it.</summary>
        public static bool ShowsLogo(string key) => System.Array.IndexOf(OwnDrawing, key) < 0;

        /// <param name="onNavy">Inside a navy brand screen: line icons (the gear) are drawn light.</param>
        public static void Draw(string key, Painter2D p, Rect r, bool onNavy = false)
        {
            if (r.width <= 0 || r.height <= 0) return;
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            switch (key)
            {
                case "logo":   // stand-in only if logo.png is missing; the file is the layered Spark (never shown: logo.png is in the project)
                    Spark(p, c, s * 0.5f);
                    break;
                case "lotus":
                    Lotus(p, c + new Vector2(0, s * 0.18f), s * 0.9f);
                    break;
                case "diya":
                    Diya(p, c, s);
                    break;
                case "petal":
                    Petal(p, c + new Vector2(0, s * 0.45f), s * 0.9f, s * 0.42f, 0f, AnimationConfig.GoldGlow);
                    break;
                case "ember":   // soft orange particle on navy screens
                    for (int i = 4; i >= 1; i--)
                    {
                        var g = AnimationConfig.OrangeGlow;
                        g.a = 0.18f;
                        Circle(p, c, s * 0.5f * i / 4f, g);
                    }
                    Circle(p, c, s * 0.14f, AnimationConfig.OrangeLight);
                    break;
                case "compass":   // Welcome: Explore
                    Ring(p, c, s * 0.4f, s * 0.07f, AnimationConfig.OnNavy);
                    Quad(p, c + Dir(-45f) * s * 0.24f, c + Dir(45f) * s * 0.08f, c + Dir(135f) * s * 0.24f, c + Dir(225f) * s * 0.08f, AnimationConfig.OnNavy);
                    break;
                case "signup":   // Welcome: Sign Up (a person with a plus)
                    StrokeStyle(p, s * 0.075f);
                    p.BeginPath();
                    p.Arc(c + new Vector2(-s * 0.08f, -s * 0.14f), s * 0.12f, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(c + new Vector2(-s * 0.08f, s * 0.3f), s * 0.24f, new Angle(200, AngleUnit.Degree), new Angle(340, AngleUnit.Degree));
                    p.Stroke();
                    Line(p, c + new Vector2(s * 0.27f, -s * 0.16f), c + new Vector2(s * 0.27f, s * 0.04f));
                    Line(p, c + new Vector2(s * 0.17f, -s * 0.06f), c + new Vector2(s * 0.37f, -s * 0.06f));
                    break;
                case "login":   // Welcome: Login (an arrow going through a door)
                    StrokeStyle(p, s * 0.075f);
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(s * 0.02f, -s * 0.3f));
                    p.LineTo(c + new Vector2(s * 0.3f, -s * 0.3f));
                    p.LineTo(c + new Vector2(s * 0.3f, s * 0.3f));
                    p.LineTo(c + new Vector2(s * 0.02f, s * 0.3f));
                    p.Stroke();
                    Line(p, c + new Vector2(-s * 0.32f, 0), c + new Vector2(s * 0.12f, 0));
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.02f, -s * 0.13f));
                    p.LineTo(c + new Vector2(s * 0.12f, 0));
                    p.LineTo(c + new Vector2(-s * 0.02f, s * 0.13f));
                    p.Stroke();
                    break;
                case "chevron":   // ">" at the right of the Welcome / Explore cards
                    StrokeStyle(p, s * 0.12f, AnimationConfig.OnNavySecondary);
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.12f, -s * 0.26f));
                    p.LineTo(c + new Vector2(s * 0.14f, 0));
                    p.LineTo(c + new Vector2(-s * 0.12f, s * 0.26f));
                    p.Stroke();
                    break;
                case "arrow":   // "Continue →": white arrow on the orange button
                    StrokeStyle(p, s * 0.12f, AnimationConfig.OnNavy);   // white
                    Line(p, c + new Vector2(-s * 0.34f, 0), c + new Vector2(s * 0.3f, 0));
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(s * 0.04f, -s * 0.27f));
                    p.LineTo(c + new Vector2(s * 0.32f, 0));
                    p.LineTo(c + new Vector2(s * 0.04f, s * 0.27f));
                    p.Stroke();
                    break;
                case "mascot":   // stand-in only if mascot.png is missing: the Spark (never shown: mascot.png is in the project)
                    Spark(p, c, s * 0.45f);
                    break;
                case "cloud":   // Explore info: protect your progress
                    Circle(p, c + new Vector2(-s * 0.16f, s * 0.06f), s * 0.17f, AnimationConfig.OnNavy);
                    Circle(p, c + new Vector2(s * 0.04f, -s * 0.06f), s * 0.22f, AnimationConfig.OnNavy);
                    Circle(p, c + new Vector2(s * 0.22f, s * 0.08f), s * 0.15f, AnimationConfig.OnNavy);
                    Quad(p, c + new Vector2(-s * 0.16f, s * 0.08f), c + new Vector2(s * 0.22f, s * 0.08f),
                        c + new Vector2(s * 0.22f, s * 0.23f), c + new Vector2(-s * 0.16f, s * 0.23f), AnimationConfig.OnNavy);
                    break;
                case "phone":   // Explore info: other devices
                    StrokeStyle(p, s * 0.07f);
                    p.BeginPath();
                    RoundedRect(p, new Rect(c.x - s * 0.18f, c.y - s * 0.32f, s * 0.36f, s * 0.64f), s * 0.07f);
                    p.Stroke();
                    Circle(p, c + new Vector2(0, s * 0.2f), s * 0.04f, AnimationConfig.OnNavy);
                    break;
                case "trophy":   // Explore info: leaderboards and achievements
                    p.fillColor = AnimationConfig.OnNavy;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.22f, -s * 0.3f));
                    p.LineTo(c + new Vector2(s * 0.22f, -s * 0.3f));
                    p.BezierCurveTo(c + new Vector2(s * 0.22f, s * 0.02f), c + new Vector2(s * 0.08f, s * 0.08f), c + new Vector2(0, s * 0.08f));
                    p.BezierCurveTo(c + new Vector2(-s * 0.08f, s * 0.08f), c + new Vector2(-s * 0.22f, s * 0.02f), c + new Vector2(-s * 0.22f, -s * 0.3f));
                    p.ClosePath();
                    p.Fill();
                    Quad(p, c + new Vector2(-s * 0.04f, s * 0.06f), c + new Vector2(s * 0.04f, s * 0.06f),
                        c + new Vector2(s * 0.04f, s * 0.22f), c + new Vector2(-s * 0.04f, s * 0.22f), AnimationConfig.OnNavy);
                    Quad(p, c + new Vector2(-s * 0.16f, s * 0.22f), c + new Vector2(s * 0.16f, s * 0.22f),
                        c + new Vector2(s * 0.16f, s * 0.3f), c + new Vector2(-s * 0.16f, s * 0.3f), AnimationConfig.OnNavy);
                    StrokeStyle(p, s * 0.05f);
                    p.BeginPath();
                    p.Arc(c + new Vector2(-s * 0.22f, -s * 0.18f), s * 0.1f, new Angle(90, AngleUnit.Degree), new Angle(270, AngleUnit.Degree));
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(c + new Vector2(s * 0.22f, -s * 0.18f), s * 0.1f, new Angle(-90, AngleUnit.Degree), new Angle(90, AngleUnit.Degree));
                    p.Stroke();
                    break;
                case "restore":   // Explore info: restore on a new device (a circular arrow)
                    StrokeStyle(p, s * 0.075f);
                    p.BeginPath();
                    p.Arc(c, s * 0.28f, new Angle(-60, AngleUnit.Degree), new Angle(230, AngleUnit.Degree));
                    p.Stroke();
                    var tip = c + Dir(-60f) * s * 0.28f;   // where the arc starts (upper right): the arrow head
                    Triangle(p, tip + new Vector2(-s * 0.15f, -s * 0.06f), tip + new Vector2(s * 0.09f, -s * 0.12f),
                        tip + new Vector2(s * 0.02f, s * 0.12f), AnimationConfig.OnNavy);
                    break;
                case "glow":
                    for (int i = 6; i >= 1; i--)
                    {
                        var g = AnimationConfig.GoldGlow;
                        g.a = 0.10f;
                        Circle(p, c, s * 0.5f * i / 6f, g);
                    }
                    break;
                case "check":
                    Circle(p, c, s * 0.5f, AnimationConfig.Gold);
                    p.strokeColor = Color.white;
                    p.lineWidth = s * 0.12f;
                    p.lineCap = LineCap.Round;
                    p.lineJoin = LineJoin.Round;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.22f, 0));
                    p.LineTo(c + new Vector2(-s * 0.05f, s * 0.17f));
                    p.LineTo(c + new Vector2(s * 0.24f, -s * 0.16f));
                    p.Stroke();
                    break;
                case "sanatan":
                    Circle(p, c, s * 0.5f, AnimationConfig.Peach);
                    Lotus(p, c + new Vector2(0, s * 0.14f), s * 0.6f);
                    break;
                case "satsang":
                    Circle(p, c, s * 0.5f, new Color(0.93f, 0.87f, 0.95f));
                    Temple(p, c, s * 0.62f);
                    break;
                case "offline":
                    Circle(p, c, s * 0.5f, AnimationConfig.Peach);
                    Diya(p, c, s * 0.7f, dim: true);
                    break;
                case "update":
                    Circle(p, c, s * 0.5f, AnimationConfig.Peach);
                    Arrow(p, c, s * 0.42f, AnimationConfig.Primary);
                    break;
                case "mail":
                    Circle(p, c, s * 0.5f, AnimationConfig.Peach);
                    Envelope(p, c, s * 0.5f);
                    break;
                case "eye":       // password hidden: tap to show
                    Eye(p, c, s, EyeColor(onNavy));
                    break;
                case "eye-off":   // password shown: tap to hide (the eye with a slash, a gap of field colour around it)
                    Eye(p, c, s, EyeColor(onNavy));
                    var slashA = c + new Vector2(-s * 0.38f, -s * 0.38f);
                    var slashB = c + new Vector2(s * 0.38f, s * 0.38f);
                    StrokeStyle(p, s * EyeStroke * 3f, onNavy ? AnimationConfig.NavyDeep : AnimationConfig.Surface);
                    Line(p, slashA, slashB);
                    StrokeStyle(p, s * EyeStroke, EyeColor(onNavy));
                    Line(p, slashA, slashB);
                    break;
                case "lock":   // padlock: parent area
                    p.strokeColor = AnimationConfig.PrimaryPressed;
                    p.lineWidth = s * 0.1f;
                    p.BeginPath();
                    p.Arc(c + new Vector2(0, -s * 0.08f), s * 0.2f, new Angle(180, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
                    p.LineTo(c + new Vector2(s * 0.2f, s * 0.05f));
                    p.MoveTo(c + new Vector2(-s * 0.2f, -s * 0.08f));
                    p.LineTo(c + new Vector2(-s * 0.2f, s * 0.05f));
                    p.Stroke();
                    p.fillColor = AnimationConfig.Primary;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.34f, s * 0.02f));
                    p.LineTo(c + new Vector2(s * 0.34f, s * 0.02f));
                    p.LineTo(c + new Vector2(s * 0.34f, s * 0.44f));
                    p.LineTo(c + new Vector2(-s * 0.34f, s * 0.44f));
                    p.ClosePath();
                    p.Fill();
                    Circle(p, c + new Vector2(0, s * 0.2f), s * 0.07f, AnimationConfig.Surface);
                    break;
                case "settings":   // gear: 8 rounded teeth around a ring
                    Gear(p, c, s * 0.5f, onNavy ? AnimationConfig.OnNavySecondary : AnimationConfig.TextSecondary, onNavy ? AnimationConfig.NavyCard : AnimationConfig.Background);
                    break;
                case "farewell":   // account deleted (gentle, not sad): the soft circle; the official logo sits on it
                default:           // "comingsoon" and any new slot without art yet: the same
                    // Only the circle: ArtLibrary lays the official logo image on top (ShowsLogo; client, 19 Nov 2026:
                    // "the spark symbol is not the official one"). Never a drawn star here.
                    Circle(p, c, s * 0.5f, AnimationConfig.Peach);
                    break;
            }
        }

        /// <summary>
        /// Avatar stand-in until Om's art arrives: a tinted circle with a calm animal (round, pointed or long ears) or
        /// human (two hair styles) silhouette. Id 0 = nothing chosen yet: an empty peach circle with a faint outline.
        /// </summary>
        public static void DrawAvatar(int id, string kind, Painter2D p, Rect r)
        {
            if (r.width <= 0 || r.height <= 0) return;
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Color[] tints =
            {
                AnimationConfig.Peach,
                Color.Lerp(AnimationConfig.GoldGlow, AnimationConfig.Surface, 0.45f),
                Color.Lerp(AnimationConfig.Primary, AnimationConfig.Surface, 0.78f),
                Color.Lerp(AnimationConfig.Success, AnimationConfig.Surface, 0.78f),
            };
            if (id <= 0)
            {
                Circle(p, c, s * 0.5f, AnimationConfig.Peach);
                var faint = AnimationConfig.TextSecondary;
                faint.a = 0.25f;
                Person(p, c, s, faint, faint, 0);
                return;
            }
            var bg = tints[(id - 1) % tints.Length];
            Circle(p, c, s * 0.5f, bg);
            if (kind == "human")
                Person(p, c, s, Color.Lerp(AnimationConfig.Gold, AnimationConfig.Text, 0.25f),
                    Color.Lerp(AnimationConfig.Text, AnimationConfig.PrimaryPressed, 0.3f), id % 2);
            else
                Animal(p, c, s, Color.Lerp(AnimationConfig.Primary, AnimationConfig.Text, 0.2f), bg, id % 3);
        }

        static void Animal(Painter2D p, Vector2 c, float s, Color fur, Color bg, int ears)
        {
            var head = c + new Vector2(0, s * 0.06f);
            float hr = s * 0.25f;
            switch (ears)
            {
                case 0:   // round ears
                    Circle(p, head + new Vector2(-hr * 0.85f, -hr * 0.8f), hr * 0.42f, fur);
                    Circle(p, head + new Vector2(hr * 0.85f, -hr * 0.8f), hr * 0.42f, fur);
                    break;
                case 1:   // pointed ears
                    Triangle(p, head + new Vector2(-hr * 0.95f, -hr * 0.2f), head + new Vector2(-hr * 0.75f, -hr * 1.45f),
                        head + new Vector2(-hr * 0.1f, -hr * 0.85f), fur);
                    Triangle(p, head + new Vector2(hr * 0.95f, -hr * 0.2f), head + new Vector2(hr * 0.75f, -hr * 1.45f),
                        head + new Vector2(hr * 0.1f, -hr * 0.85f), fur);
                    break;
                default:  // long ears
                    Petal(p, head + new Vector2(-hr * 0.38f, -hr * 0.6f), hr * 1.25f, hr * 0.5f, -12f, fur);
                    Petal(p, head + new Vector2(hr * 0.38f, -hr * 0.6f), hr * 1.25f, hr * 0.5f, 12f, fur);
                    break;
            }
            Circle(p, head, hr, fur);
            Circle(p, head + new Vector2(0, hr * 0.38f), hr * 0.42f, Color.Lerp(fur, AnimationConfig.Surface, 0.55f));   // muzzle
            Circle(p, head + new Vector2(-hr * 0.38f, -hr * 0.12f), hr * 0.11f, bg);                                    // eyes
            Circle(p, head + new Vector2(hr * 0.38f, -hr * 0.12f), hr * 0.11f, bg);
            Circle(p, head + new Vector2(0, hr * 0.25f), hr * 0.12f, AnimationConfig.Text);                              // nose
        }

        static void Person(Painter2D p, Vector2 c, float s, Color skin, Color hair, int style)
        {
            // Shoulders: a rounded hill that stays inside the circle.
            p.fillColor = skin;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-s * 0.32f, s * 0.36f));
            p.BezierCurveTo(c + new Vector2(-s * 0.3f, s * 0.12f), c + new Vector2(-s * 0.14f, s * 0.08f), c + new Vector2(0, s * 0.08f));
            p.BezierCurveTo(c + new Vector2(s * 0.14f, s * 0.08f), c + new Vector2(s * 0.3f, s * 0.12f), c + new Vector2(s * 0.32f, s * 0.36f));
            p.ClosePath();
            p.Fill();
            var head = c + new Vector2(0, -s * 0.1f);
            float hr = s * 0.17f;
            if (style == 1) Circle(p, head + new Vector2(0, hr * 0.45f), hr * 1.12f, hair);   // longer hair behind the head
            Circle(p, head, hr, skin);
            // Hair cap on top of the head.
            p.fillColor = hair;
            p.BeginPath();
            p.Arc(head, hr * 1.04f, new Angle(180, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
            p.BezierCurveTo(head + new Vector2(hr * 0.6f, -hr * 0.35f), head + new Vector2(-hr * 0.6f, -hr * 0.35f),
                head + new Vector2(-hr * 1.04f, 0));
            p.ClosePath();
            p.Fill();
        }

        static void Triangle(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            p.fillColor = color;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.LineTo(c);
            p.ClosePath();
            p.Fill();
        }

        static void Gear(Painter2D p, Vector2 c, float radius, Color color, Color hole)
        {
            const int teeth = 8;
            float outer = radius * 0.92f, inner = radius * 0.7f;
            p.fillColor = color;
            p.BeginPath();
            for (int i = 0; i < teeth * 4; i++)
            {
                // each tooth: two points on the outer radius, then two on the inner one
                float a = (i - 0.5f) * Mathf.PI * 2f / (teeth * 4);
                float rr = (i % 4 == 0 || i % 4 == 1) ? outer : inner;
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
            Circle(p, c, radius * 0.28f, hole);
        }

        static void Circle(Painter2D p, Vector2 c, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(c, radius, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
            p.ClosePath();
            p.Fill();
        }

        static void Ring(Painter2D p, Vector2 c, float radius, float width, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(c, radius - width / 2f, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
            p.ClosePath();
            p.Stroke();
        }

        /// <summary>A petal from <paramref name="b"/> (its base) pointing at <paramref name="degrees"/> (0 = up).</summary>
        static void Petal(Painter2D p, Vector2 b, float length, float width, float degrees, Color color)
        {
            float a = degrees * Mathf.Deg2Rad;
            var up = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
            var side = new Vector2(-up.y, up.x);
            Vector2 P(float across, float along) => b + side * across + up * along;

            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(b);
            p.BezierCurveTo(P(width * 0.62f, length * 0.25f), P(width * 0.45f, length * 0.8f), P(0, length));
            p.BezierCurveTo(P(-width * 0.45f, length * 0.8f), P(-width * 0.62f, length * 0.25f), b);
            // Already back at the base b: Fill() fills it as it is (no zero-length closing edge, no stray spike).
            p.Fill();
        }

        static void Lotus(Painter2D p, Vector2 baseCentre, float size)
        {
            var back = Color.Lerp(AnimationConfig.Gold, AnimationConfig.GoldGlow, 0.5f);
            Petal(p, baseCentre, size * 0.62f, size * 0.36f, -62f, back);
            Petal(p, baseCentre, size * 0.62f, size * 0.36f, 62f, back);
            Petal(p, baseCentre, size * 0.72f, size * 0.38f, -30f, AnimationConfig.Primary);
            Petal(p, baseCentre, size * 0.72f, size * 0.38f, 30f, AnimationConfig.Primary);
            Petal(p, baseCentre, size * 0.8f, size * 0.4f, 0f, Color.Lerp(AnimationConfig.Primary, AnimationConfig.GoldGlow, 0.25f));
        }

        static void Diya(Painter2D p, Vector2 c, float s, bool dim = false)
        {
            // Flame: outer gold glow, inner bright core.
            var flameBase = c + new Vector2(0, s * 0.02f);
            var glow = AnimationConfig.GoldGlow;
            glow.a = dim ? 0.25f : 0.55f;
            Petal(p, flameBase, s * 0.5f, s * 0.3f, 0f, glow);
            Petal(p, flameBase, s * 0.36f, s * 0.18f, 0f, dim ? AnimationConfig.TextSecondary : AnimationConfig.Gold);
            // Bowl.
            p.fillColor = dim ? AnimationConfig.TextSecondary : AnimationConfig.Primary;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-s * 0.4f, s * 0.08f));
            p.LineTo(c + new Vector2(s * 0.4f, s * 0.08f));
            p.BezierCurveTo(c + new Vector2(s * 0.36f, s * 0.34f), c + new Vector2(s * 0.16f, s * 0.4f), c + new Vector2(0, s * 0.4f));
            p.BezierCurveTo(c + new Vector2(-s * 0.16f, s * 0.4f), c + new Vector2(-s * 0.36f, s * 0.34f), c + new Vector2(-s * 0.4f, s * 0.08f));
            p.ClosePath();
            p.Fill();
        }

        /// <summary>
        /// The brand Spark: a four-point star with slim curved points, layered from orange (outside) to gold (inside),
        /// a bright centre and a soft orange glow around it. Om's spark.png replaces it.
        /// </summary>
        static void Spark(Painter2D p, Vector2 c, float r)
        {
            for (int i = 5; i >= 1; i--)
            {
                var g = AnimationConfig.OrangeGlow;
                g.a = 0.07f;
                Circle(p, c, r * (0.45f + 0.11f * i), g);
            }
            CurvedStar(p, c, r * 0.94f, AnimationConfig.BrandOrange);
            CurvedStar(p, c, r * 0.72f, AnimationConfig.OrangeLight);
            CurvedStar(p, c, r * 0.5f, AnimationConfig.OrangeGlow);
            CurvedStar(p, c, r * 0.28f, AnimationConfig.GoldGlow);
            Circle(p, c, r * 0.1f, new Color(1f, 1f, 1f, 0.95f));
        }

        /// <summary>Four points (up, right, down, left); the sides curve inwards close to the centre.</summary>
        static void CurvedStar(Painter2D p, Vector2 c, float tip, Color color)
        {
            const float pull = 0.12f;   // control points near the centre: slim, curved points
            p.fillColor = color;
            p.BeginPath();
            for (int i = 0; i < 4; i++)
            {
                float a = -90f + i * 90f;
                if (i == 0) p.MoveTo(c + Dir(a) * tip);
                p.BezierCurveTo(c + Dir(a) * tip * pull, c + Dir(a + 90f) * tip * pull, c + Dir(a + 90f) * tip);
            }
            p.ClosePath();
            p.Fill();
        }

        /// <summary>Unit vector for an angle in degrees, Painter2D style (0° = right, 90° = down).</summary>
        static Vector2 Dir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        static void StrokeStyle(Painter2D p, float width, Color? color = null)
        {
            p.strokeColor = color ?? AnimationConfig.OnNavy;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void Quad(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.LineTo(c);
            p.LineTo(d);
            p.ClosePath();
            p.Fill();
        }

        static void RoundedRect(Painter2D p, Rect r, float radius)
        {
            Angle A(float deg) => new Angle(deg, AngleUnit.Degree);
            p.MoveTo(new Vector2(r.xMin + radius, r.yMin));
            p.LineTo(new Vector2(r.xMax - radius, r.yMin));
            p.Arc(new Vector2(r.xMax - radius, r.yMin + radius), radius, A(270), A(360));
            p.LineTo(new Vector2(r.xMax, r.yMax - radius));
            p.Arc(new Vector2(r.xMax - radius, r.yMax - radius), radius, A(0), A(90));
            p.LineTo(new Vector2(r.xMin + radius, r.yMax));
            p.Arc(new Vector2(r.xMin + radius, r.yMax - radius), radius, A(90), A(180));
            p.LineTo(new Vector2(r.xMin, r.yMin + radius));
            p.Arc(new Vector2(r.xMin + radius, r.yMin + radius), radius, A(180), A(270));
            p.ClosePath();
        }

        static void Star(Painter2D p, Vector2 c, float outer, float inner, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f - Mathf.PI / 2f;
                float rad = i % 2 == 0 ? outer : inner;
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }

        static void Temple(Painter2D p, Vector2 c, float s)
        {
            p.fillColor = AnimationConfig.Primary;
            p.BeginPath();   // shikhara (spire)
            p.MoveTo(c + new Vector2(0, -s * 0.48f));
            p.BezierCurveTo(c + new Vector2(s * 0.2f, -s * 0.2f), c + new Vector2(s * 0.26f, 0), c + new Vector2(s * 0.26f, s * 0.12f));
            p.LineTo(c + new Vector2(-s * 0.26f, s * 0.12f));
            p.BezierCurveTo(c + new Vector2(-s * 0.26f, 0), c + new Vector2(-s * 0.2f, -s * 0.2f), c + new Vector2(0, -s * 0.48f));
            p.ClosePath();
            p.Fill();
            p.fillColor = AnimationConfig.Gold;   // base
            p.BeginPath();
            p.MoveTo(c + new Vector2(-s * 0.4f, s * 0.12f));
            p.LineTo(c + new Vector2(s * 0.4f, s * 0.12f));
            p.LineTo(c + new Vector2(s * 0.4f, s * 0.3f));
            p.LineTo(c + new Vector2(-s * 0.4f, s * 0.3f));
            p.ClosePath();
            p.Fill();
        }

        static void Envelope(Painter2D p, Vector2 c, float s)
        {
            var r = new Rect(c.x - s * 0.55f, c.y - s * 0.38f, s * 1.1f, s * 0.76f);
            p.fillColor = AnimationConfig.Surface;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
            p.strokeColor = AnimationConfig.Primary;
            p.lineWidth = s * 0.08f;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(c.x, c.y + s * 0.05f));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.Stroke();
        }

        /// <summary>The password eye: navy-grey on light fields, light blue-grey on navy (dark) fields.</summary>
        public static Color EyeColor(bool onNavy) => onNavy ? AnimationConfig.OnNavySecondary : AnimationConfig.TextSecondary;

        const float EyeStroke = 0.085f;   // ~2 dp at 24 dp: a clean outline icon

        /// <summary>Outline eye: a soft almond (rounded corners, never mitred spikes) around a ring pupil.</summary>
        static void Eye(Painter2D p, Vector2 c, float s, Color color)
        {
            StrokeStyle(p, s * EyeStroke, color);
            var left = c + new Vector2(-s * 0.44f, 0);
            var right = c + new Vector2(s * 0.44f, 0);
            p.BeginPath();
            p.MoveTo(left);
            p.BezierCurveTo(c + new Vector2(-s * 0.24f, -s * 0.36f), c + new Vector2(s * 0.24f, -s * 0.36f), right);
            p.BezierCurveTo(c + new Vector2(s * 0.24f, s * 0.36f), c + new Vector2(-s * 0.24f, s * 0.36f), left);
            p.ClosePath();
            p.Stroke();
            p.BeginPath();
            p.Arc(c, s * 0.13f, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
            p.Stroke();
        }

        static void Arrow(Painter2D p, Vector2 c, float s, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = s * 0.16f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(c + new Vector2(0, s * 0.5f));
            p.LineTo(c + new Vector2(0, -s * 0.45f));
            p.MoveTo(c + new Vector2(-s * 0.35f, -s * 0.1f));
            p.LineTo(c + new Vector2(0, -s * 0.45f));
            p.LineTo(c + new Vector2(s * 0.35f, -s * 0.1f));
            p.Stroke();
        }
    }
}
