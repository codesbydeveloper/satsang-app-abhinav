using System;
using System.Collections.Generic;
using SatsangSpark.Localization;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// The game-style Home (client mockup + client art, 2 Dec 2026): which icons the ring and the bottom bar show, their
    /// pictures (Resources/Art/home) and whether the picture already contains its label. Pure data, no UI.
    /// </summary>
    public static class HomeIcons
    {
        /// <summary>Resources folder of the client's Home art.</summary>
        public const string Folder = "Art/home/";

        public const string Background = Folder + "home_bg", Header = Folder + "home_header", CardFrame = Folder + "home_middle_frame",
            AvatarFrame = Folder + "home_avatar_frame", BottomBar = Folder + "home_bottom_bar";

        /// <summary>
        /// The logo on Home: home_logo_dark_bg = a copy of the client's home_logo with only the navy "Satsang" letters made
        /// white (docs/client-home-originals/make_logo_dark_bg.ps1), because navy text disappears on the dark background.
        /// The client's original stays unchanged (<see cref="LogoOriginal"/>, for light backgrounds).
        /// </summary>
        public const string Logo = Folder + "home_logo_dark_bg", LogoOriginal = Folder + "home_logo";

        public sealed class Icon
        {
            /// <summary>Element name in Home.uxml / HomeScreen (e.g. "spin-button").</summary>
            public readonly string Name;
            /// <summary>The English picture (Resources path) or null: drawn by the app (the round frame + a symbol).</summary>
            public readonly string Picture;
            /// <summary>The selected look of a bottom-bar tab (Home: the client's orange button), else null.</summary>
            public readonly string SelectedPicture;
            /// <summary>The Gujarati copy of <see cref="Picture"/> (client, 12 Dec 2026), or null: Gujarati shows the English one.</summary>
            public readonly string PictureGu;
            /// <summary>The Gujarati copy of <see cref="SelectedPicture"/>, or null.</summary>
            public readonly string SelectedPictureGu;
            /// <summary>Localization key of the label (also the button's tooltip).</summary>
            public readonly string LabelKey;
            /// <summary>
            /// True while the client's pictures already show the label (English, and the Gujarati copies in Gujarati): our
            /// own label is hidden so it is never shown twice. Text-free pictures later: set it to false and our en / gu
            /// label appears (one flag per icon).
            /// </summary>
            public readonly bool TextInImage;
            /// <summary>Coming Soon in this milestone: a small "Soon" chip, a tap shows the Coming Soon toast.</summary>
            public readonly bool ComingSoon;
            /// <summary>Its place on the gold ring of home_bg (ring icons only; <see cref="HomeRing.Spot"/>).</summary>
            public readonly HomeRing.Spot Spot;

            public Icon(string name, string picture, string labelKey, bool textInImage, bool comingSoon = false, string selectedPicture = null,
                HomeRing.Spot spot = HomeRing.Spot.Bottom, string pictureGu = null, string selectedPictureGu = null)
            {
                Spot = spot;
                Name = name;
                Picture = picture;
                LabelKey = labelKey;
                TextInImage = textInImage;
                ComingSoon = comingSoon;
                SelectedPicture = selectedPicture;
                PictureGu = pictureGu;
                SelectedPictureGu = selectedPictureGu;
            }

            /// <summary>Whether our own (localized) label is shown under / on the picture.</summary>
            public bool ShowsOwnLabel => !TextInImage || Picture == null;

            /// <summary>
            /// The picture to show in the APP language (<c>Loc.Language</c>, never the content language): in Gujarati the
            /// Gujarati copy when it is set and <paramref name="exists"/> finds it, otherwise (English, or no Gujarati
            /// copy) the English picture. <paramref name="selected"/>: a tab's selected look when it has one.
            /// </summary>
            public string PictureIn(string language, bool selected, Func<string, bool> exists)
            {
                bool useSelected = selected && SelectedPicture != null;
                var english = useSelected ? SelectedPicture : Picture;
                if (language != Loc.Gujarati) return english;
                var gujarati = useSelected ? SelectedPictureGu : PictureGu;
                return gujarati != null && (exists == null || exists(gujarati)) ? gujarati : english;
            }

            /// <summary>
            /// How large the picture <see cref="PictureIn"/> chooses is drawn: <see cref="GujaratiScales"/> while the
            /// Gujarati copy itself is shown, 1 for English (and for an English picture shown because the copy is missing).
            /// </summary>
            public float ScaleIn(string language, bool selected, Func<string, bool> exists)
            {
                var gujarati = selected && SelectedPicture != null ? SelectedPictureGu : PictureGu;
                if (language != Loc.Gujarati || gujarati == null || PictureIn(language, selected, exists) != gujarati) return 1f;
                return GujaratiScales.TryGetValue(Name, out float scale) ? scale : 1f;
            }
        }

        /// <summary>
        /// The client's "News &amp; Updates" picture (12 Dec 2026; replaces the drawn frame + symbol); its Gujarati copy
        /// (14 Dec 2026) is <see cref="NewsPictureGu"/>.
        /// </summary>
        public const string NewsPicture = Folder + "icon_news";

        /// <summary>The client's Gujarati "News &amp; Updates" picture (14 Dec 2026), shown while the app language is Gujarati.</summary>
        public const string NewsPictureGu = NewsPicture + GujaratiSuffix;

        /// <summary>
        /// The client's Gujarati copy of a picture (12 Dec 2026): the same name + <c>_gu</c> (<c>icon_spin_gu</c>, <c>nav_learn_gu</c>; in
        /// the bottom bar the Home tab has <c>nav_home_gu</c>, selected and orange, and <c>nav_home_white_gu</c>, unselected, 15 Dec 2026).
        /// </summary>
        public const string GujaratiSuffix = "_gu";

        public static string Gu(string picture) => picture + GujaratiSuffix;

        /// <summary>
        /// The label text in some Gujarati pictures is drawn larger than in the others (client, 16 Dec 2026): those icons are
        /// drawn a little smaller so the labels look alike. By icon name, Gujarati only; every other icon is 1. The ONE
        /// place to tune them (0.88–0.92).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, float> GujaratiScales = new Dictionary<string, float>
        {
            ["news-button"] = 0.80f,      // સમાચાર
            ["puzzles-button"] = 0.90f,   // પઝલ્સ
            ["donate-button"] = 0.90f,    // સેવા
            ["nav-dressup"] = 0.88f,      // શણગાર
        };

        /// <summary>
        /// The ring (contract 6.7 + client mockup), each icon on its spot of the gold ring in home_bg: Daily Spark Spin
        /// top-left, Daily Challenge top-right (Coming Soon), Quizzes left (M3), News &amp; Updates right,
        /// Invite Friends lower-left, Puzzles lower-right (M3), Donate bottom-centre (only with a donateUrl).
        /// Every picture carries its label (Gujarati copies in Gujarati, 12 Dec 2026; News since 12 Dec 2026 the client's
        /// picture, its Gujarati copy since 14 Dec 2026).
        /// </summary>
        public static readonly Icon[] Ring =
        {
            new Icon("spin-button", Folder + "icon_spin", "home.section_spin", textInImage: true, spot: HomeRing.Spot.TopLeft, pictureGu: Gu(Folder + "icon_spin")),
            new Icon("challenge-button", Folder + "icon_challenge", "home.section_challenge", textInImage: true, comingSoon: true, spot: HomeRing.Spot.TopRight,
                pictureGu: Gu(Folder + "icon_challenge")),
            new Icon("quizzes-button", Folder + "icon_quizzes", "home.section_quizzes", textInImage: true, spot: HomeRing.Spot.Left, pictureGu: Gu(Folder + "icon_quizzes")),
            new Icon("news-button", NewsPicture, "home.section_news", textInImage: true, spot: HomeRing.Spot.Right, pictureGu: NewsPictureGu),
            new Icon("invite-button", Folder + "icon_invite", "home.section_invite", textInImage: true, spot: HomeRing.Spot.LowerLeft, pictureGu: Gu(Folder + "icon_invite")),
            new Icon("puzzles-button", Folder + "icon_puzzles", "home.section_puzzles", textInImage: true, spot: HomeRing.Spot.LowerRight, pictureGu: Gu(Folder + "icon_puzzles")),
            new Icon("donate-button", Folder + "icon_donate", "home.section_donate", textInImage: true, spot: HomeRing.Spot.Bottom, pictureGu: Gu(Folder + "icon_donate")),
        };

        /// <summary>
        /// The bottom bar: Home, Learn, Play (Coming Soon until Bhakti Blast is ready), Dressup, More. Gujarati copies (12 Dec 2026); the
        /// Home tab has two: its selected, orange look and the white, unselected icon (15 Dec 2026).
        /// </summary>
        public static readonly Icon[] Nav =
        {
            new Icon("nav-home", Folder + "nav_home_white", "home.nav_home", textInImage: true, selectedPicture: Folder + "nav_home",
                pictureGu: Gu(Folder + "nav_home_white"), selectedPictureGu: Gu(Folder + "nav_home")),
            new Icon("nav-learn", Folder + "nav_learn", "home.nav_learn", textInImage: true, pictureGu: Gu(Folder + "nav_learn")),
            new Icon("nav-play", Folder + "nav_play", "home.nav_play", textInImage: true, comingSoon: true, pictureGu: Gu(Folder + "nav_play")),
            new Icon("nav-dressup", Folder + "nav_dressup", "home.nav_dressup", textInImage: true, pictureGu: Gu(Folder + "nav_dressup")),
            new Icon("nav-more", Folder + "nav_more", "home.nav_more", textInImage: true, pictureGu: Gu(Folder + "nav_more")),
        };

        public const string DonateName = "donate-button", SpinName = "spin-button", NewsName = "news-button", InviteName = "invite-button",
            QuizzesName = "quizzes-button", PuzzlesName = "puzzles-button";

        /// <summary>The bottom bar's Dress Up tab (= HomeScreen.TabDressUp).</summary>
        public const string DressUpTab = "nav-dressup";

        /// <summary>The ring icons shown now (Donate only while /meta/config has a donateUrl).</summary>
        public static List<Icon> RingShown(bool showsDonate)
        {
            var list = new List<Icon>();
            foreach (var icon in Ring)
                if (icon.Name != DonateName || showsDonate) list.Add(icon);
            return list;
        }
    }

    /// <summary>"Good Morning / Afternoon / Evening, {name}" by the device's local time.</summary>
    public static class HomeGreeting
    {
        public const string Morning = "home.greeting_morning", Afternoon = "home.greeting_afternoon", Evening = "home.greeting_evening";

        /// <summary>5:00–11:59 morning, 12:00–16:59 afternoon, otherwise evening.</summary>
        public static string KeyFor(int hour) => hour >= 5 && hour < 12 ? Morning : hour >= 12 && hour < 17 ? Afternoon : Evening;

        public static string KeyFor(DateTime localNow) => KeyFor(localNow.Hour);
    }

    /// <summary>
    /// The game-style Home in Explore mode (client, 3 Dec 2026; ExploreHomeScreen = HomeScreen with IsExplore): what needs
    /// an account (a small lock, a tap opens the sign-up prompt), the local Explore Sparks, no Streak pill. News stays
    /// public, and so are the Quizzes list and the Puzzles hub (playing asks to sign up); Daily Challenge, Featured Today and Rank are Coming Soon as on the signed-in Home; Donate
    /// opens behind the parental gate (no account, age unknown); More = Explore Settings.
    /// </summary>
    public static class ExploreHomeRules
    {
        /// <summary>Daily Spin, Invite Friends (the account's referral) and Dress Up (server purchases) need an account.</summary>
        public static bool NeedsAccount(string name) =>
            name == HomeIcons.SpinName || name == HomeIcons.InviteName || name == HomeIcons.DressUpTab;

        /// <summary>The streak is counted on the server for a profile: no Streak pill in Explore mode.</summary>
        public static bool ShowsStreakPill(bool explore) => !explore;

        /// <summary>The Sparks pill in Explore: earned on this device minus spent on this device (never below 0).</summary>
        public static int Sparks(ExploreProgress p)
        {
            if (p == null) return 0;
            long total = 0;
            if (p.sparks != null) foreach (var s in p.sparks) total += Math.Max(0, s?.amount ?? 0);
            if (p.purchases != null) foreach (var b in p.purchases) total -= Math.Max(0, b?.sparks ?? 0);
            return (int)Math.Max(0, Math.Min(int.MaxValue, total));
        }
    }

    /// <summary>
    /// The Daily Spin popup (client, 2 Dec 2026): when Home opens and the playing profile's free spin is ready, the Daily
    /// Spin screen opens by itself, once per profile per app session (not again after it was closed), never in the
    /// parent area (no playing profile) and never offline (a spin needs the server).
    /// </summary>
    public sealed class SpinPopupSession
    {
        /// <summary>The app session's memory (static: it lives as long as the app process).</summary>
        public static readonly SpinPopupSession Current = new SpinPopupSession();

        readonly HashSet<long> opened = new HashSet<long>();

        public static bool Wants(long profileId, SpinStatus spin, bool offline) =>
            profileId > 0 && spin != null && spin.available && !offline;

        /// <summary>True once per profile while <see cref="Wants"/>; the caller then opens the Daily Spin screen.</summary>
        public bool TryClaim(long profileId, SpinStatus spin, bool offline)
        {
            if (!Wants(profileId, spin, offline) || opened.Contains(profileId)) return false;
            opened.Add(profileId);
            return true;
        }

        public bool Opened(long profileId) => opened.Contains(profileId);

        /// <summary>Tests only.</summary>
        public void Reset() => opened.Clear();
    }

    /// <summary>
    /// The top-bar pills on a phone (phone test, 2 Dec 2026: "110" broke onto two lines on a narrow screen with large
    /// text): the three pills share the row equally, their text never wraps (white-space: nowrap) and shrinks a little
    /// instead, never below <see cref="MinScale"/>; when even that is too much, the short form is shown (<see cref="Choose"/>).
    /// </summary>
    public static class HomePills
    {
        public const float MinScale = 0.6f;

        /// <summary>Below this font factor a pill switches to its short form (the number alone next to its icon).</summary>
        public const float FullMinScale = 0.75f;

        /// <summary>
        /// Full form ("110 Sparks", "Rank Soon", "12 Day Streak") while it fits at ≥ <see cref="FullMinScale"/>, else the
        /// short form ("110", "Rank", "12": the icon says what it is; the full text stays in the tooltip). Returns true for
        /// the full form; <paramref name="scale"/> is the font factor for the chosen form.
        /// </summary>
        public static bool Choose(float available, float neededFull, float neededShort, out float scale)
        {
            if (neededFull <= 0 || available >= neededFull * FullMinScale - 0.01f)
            {
                scale = FitScale(available, neededFull);
                return true;
            }
            scale = FitScale(available, neededShort);
            return false;
        }

        /// <summary>The font factor so that <paramref name="needed"/> (the pill's texts at full size) fits <paramref name="available"/>.</summary>
        public static float FitScale(float available, float needed) => FitScale(available, needed, MinScale);

        static float FitScale(float available, float needed, float min)
        {
            if (needed <= 0 || available <= 0 || needed <= available) return 1f;
            return Math.Max(min, (float)Math.Floor(available / needed * 0.98f * 100f) / 100f);
        }

        /// <summary>The streak pill's floor: it always shows "3 Day Streak", only an extreme size / font needs this little.</summary>
        public const float AlwaysFullMinScale = 0.35f;

        /// <summary>
        /// A pill that always shows its full text ("3 Day Streak", client 2 Dec 2026: never the number alone), on one line:
        /// shrunk to fit like the Sparks pill, never below <see cref="AlwaysFullMinScale"/>. Returns true (the full form).
        /// </summary>
        public static bool FitAlwaysFull(float available, float neededFull, out float scale)
        {
            scale = FitScale(available, neededFull, AlwaysFullMinScale);
            return true;
        }
    }

    /// <summary>
    /// The pills on a narrow screen (30 Dec 2026, a Galaxy Fold's cover): not three equal thirds, each pill is as wide as its
    /// own texts need, so "3 Day Streak" is not squeezed next to a half-empty "Rank". One font factor for the row.
    /// </summary>
    public static class HomePillRow
    {
        /// <summary>
        /// Which pills show their full form, and the row's font factor. All full while everything fits; then the first pill's
        /// short form (Sparks: the number next to its icon); the next ones only when the texts would get smaller than
        /// <see cref="ReadableScale"/>. A pill without a short form has the same need twice.
        /// </summary>
        public static float Share(float room, float[] neededFull, float[] neededShort, bool[] full)
        {
            float sum = 0f;
            for (int i = 0; i < neededFull.Length; i++) { full[i] = true; sum += neededFull[i]; }
            for (int i = 0; i < neededFull.Length; i++)
            {
                if (sum <= (i == 0 ? room : room / ReadableScale)) break;
                if (neededShort[i] >= neededFull[i]) continue;
                full[i] = false;
                sum += neededShort[i] - neededFull[i];
            }
            return HomePills.FitScale(room, sum);
        }

        public const float ReadableScale = 0.85f;

        /// <summary>A pill's width: its own needs and an equal part of what is left of the row.</summary>
        public static float Width(float need, float scale, float room, float allNeeds, int count) =>
            HomeLayout.NarrowPillFixed + need * scale + Math.Max(0f, room - allNeeds * scale) / Math.Max(1, count);
    }

    /// <summary>The greeting: at most <see cref="MaxLines"/> lines; a long name makes the font a little smaller instead.</summary>
    public static class HomeGreetingFit
    {
        public const int MaxLines = 2;

        /// <summary>
        /// The smallest font factor (fix 3 Dec 2026: 0.7 let a long greeting in a narrow ring take a third line, e.g. 900 dp
        /// of text in a 300 dp row). 0.55 (≈ 12 dp from 22) keeps even that within two lines; usual names stay near full size.
        /// </summary>
        public const float MinScale = 0.55f;

        /// <summary>A line is planned this much narrower than its box, so a rounded measurement never pushes a word down.</summary>
        public const float LineShare = 0.97f;

        /// <summary>
        /// The narrowest box this text needs for two lines (fix 30 Dec 2026: the real words, not the text's length; on an
        /// iPad "Good Afternoon, Child_Two" took three): the longer line of the best break at a space. A text without a
        /// space needs its one line. <paramref name="widthOf"/> measures a text on one line.
        /// </summary>
        public static float TwoLineWidth(string text, Func<string, float> widthOf)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float best = widthOf(text);
            for (int i = text.IndexOf(' '); i > 0; i = text.IndexOf(' ', i + 1))
                best = Math.Min(best, Math.Max(widthOf(text.Substring(0, i)), widthOf(text.Substring(i + 1))));
            return best;
        }

        /// <summary>
        /// The font size for a greeting that needs <paramref name="twoLineWidthAtBase"/> (<see cref="TwoLineWidth"/> at
        /// <paramref name="baseSize"/>) in a row <paramref name="available"/> wide: full size while two lines are enough.
        /// </summary>
        public static float SizeFor(float baseSize, float twoLineWidthAtBase, float available)
        {
            if (baseSize <= 0 || twoLineWidthAtBase <= 0 || available <= 0) return baseSize;
            float room = available * LineShare;
            if (twoLineWidthAtBase <= room) return baseSize;
            float size = baseSize * room / twoLineWidthAtBase;
            return Math.Max(baseSize * MinScale, (float)Math.Floor(size * 2f) / 2f);
        }

        /// <summary>The greeting in one row: its font, its height (one or two lines) and whether the gold lines and sparkles have room.</summary>
        public struct Plan
        {
            public float Size, Height;
            /// <summary>The label's own width. Set, never left to the layout: a label sized by its own text is exactly as
            /// wide as its longest line, and one rounded pixel less makes a third line ("Good / Afternoon, / Child_Two").</summary>
            public float TextWidth;
            public bool Decorated;
        }

        /// <summary>
        /// Plans the greeting for a row <paramref name="rowWidth"/> wide. The gold lines and sparkles give way before the
        /// text gets smaller (the narrow row inside the ring on tablets). <paramref name="widthAtOne"/> measures a text
        /// on one line at font size 1. <paramref name="slim"/>: <see cref="HomeLayout.SlimGreeting"/>.
        /// </summary>
        public static Plan For(string text, Func<string, float> widthAtOne, float rowWidth, float baseSize, bool slim)
        {
            var plan = new Plan { Size = baseSize };
            if (string.IsNullOrEmpty(text)) return plan;
            float oneLine = widthAtOne(text), twoLines = TwoLineWidth(text, widthAtOne);
            if (slim)   // a narrow screen that is not tall: one line when it can be read
            {
                float size = HomeLayout.SlimGreetingSize(oneLine * HomeLayout.SlimGreetingFont, rowWidth);
                if (size > 0f)
                {
                    plan.Size = size;
                    plan.Height = size * HomeLayout.LineHeight;
                    plan.TextWidth = WidthFor(oneLine * size, rowWidth - HomeLayout.SlimGreetingMargins);
                    return plan;
                }
                baseSize = HomeLayout.SlimGreetingFont;
            }
            float available = rowWidth - HomeLayout.GreetingDecoration;
            plan.Decorated = !slim && twoLines * baseSize <= available * LineShare;
            if (!plan.Decorated) available = rowWidth - HomeLayout.SlimGreetingMargins;
            plan.Size = SizeFor(baseSize, twoLines * baseSize, available);
            plan.Height = HomeLayout.GreetingHeight(oneLine * plan.Size, available, plan.Size);
            bool oneLineFits = oneLine * plan.Size <= available * LineShare;
            plan.TextWidth = WidthFor((oneLineFits ? oneLine : twoLines) * plan.Size, available);
            return plan;
        }

        /// <summary>A label's width for a line this long: a little more than the line, never more than there is.</summary>
        static float WidthFor(float line, float available) => Math.Max(0f, Math.Min(available, line / LineShare + 1f));

        /// <summary>
        /// The plan checked with the greeting's real line breaks at the width it will have: too many lines → the gold lines
        /// give way and the text gets the whole row, then a smaller font. <paramref name="linesAt"/> (size, width) only
        /// measures and lays nothing out (0 = cannot measure yet), so this can never start a layout loop.
        /// </summary>
        public static Plan Checked(Plan plan, float rowWidth, Func<float, float, int> linesAt)
        {
            if (plan.Height <= 0f || plan.TextWidth <= 0f) return plan;
            float whole = rowWidth - HomeLayout.SlimGreetingMargins, smallest = plan.Size * MinScale;
            while (true)
            {
                int lines = linesAt(plan.Size, plan.TextWidth - 1f);   // 1 dp less: the box is rounded to whole pixels
                if (lines <= 0) return plan;
                bool smaller = plan.Size - 0.5f >= smallest;
                if (lines <= MaxLines || (plan.TextWidth >= whole - 0.01f && !smaller))
                {
                    plan.Height = lines * plan.Size * HomeLayout.LineHeight;
                    return plan;
                }
                if (plan.TextWidth < whole - 0.01f)
                {
                    plan.Decorated = false;
                    plan.TextWidth = whole;
                }
                else plan.Size -= 0.5f;
            }
        }

        /// <summary>
        /// The scene with the greeting inside (or beside) the ring: planned until the text really fits the row the scene
        /// gives it (a taller greeting can make the picture, and so its row, narrower).
        /// <paramref name="greetingFor"/> and <paramref name="bannerFor"/> (the Explore banner's height) get the row's width.
        /// </summary>
        public static HomeRing.Scene Settle(HomeRing.Input input, HomeRing.Scene scene, Func<float, Plan> greetingFor,
            Func<float, float> bannerFor, out Plan greeting, out float banner)
        {
            for (int i = 0; ; i++)
            {
                greeting = greetingFor(scene.GreetingWidth);
                banner = bannerFor(scene.GreetingWidth);
                float height = HomeLayout.Stack(greeting.Height, banner);
                if (i == 4 || (i > 0 && height <= input.GreetingHeight + 0.01f)) return scene;   // the scene kept room for it
                input.GreetingHeight = height;
                scene = HomeRing.For(input);
            }
        }
    }

    /// <summary>
    /// The Home layout pass (fix 2 Dec 2026: the phone-fit build resized elements inside their own GeometryChanged
    /// callbacks → "Layout update is struggling" and a half-drawn Home). The pass runs once per visible size (or when a
    /// text changes), scheduled for the next frame, never inside a layout callback; it never reads the size of anything
    /// it changes: the top bar, pill, greeting and bar sizes come from these formulas (the dp values of HomeHub.uss) and
    /// from text measurement, which does not lay anything out.
    /// </summary>
    public static class HomeLayout
    {
        /// <summary>A size change smaller than this (dp) is not a change.</summary>
        public const float SizeTolerance = 0.5f;

        public static bool SizeChanged(float lastWidth, float lastHeight, float width, float height) =>
            float.IsNaN(lastWidth) || float.IsNaN(lastHeight) ||
            Math.Abs(lastWidth - width) > SizeTolerance || Math.Abs(lastHeight - height) > SizeTolerance;

        /// <summary>Two passes' style values (the guard): the same when every value is within <see cref="SizeTolerance"/>.</summary>
        public static bool Same(IList<float> a, IList<float> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (Math.Abs(a[i] - b[i]) > SizeTolerance) return false;
            return true;
        }

        // ---- HomeHub.uss in dp (keep in step: HomeLayoutTests compare them) ----
        public const float SidePadding = 8f, TopPadding = 4f, AvatarFrame = 91f, AvatarFrameCompact = 70f, PillsGap = 4f;
        /// <summary>The avatar picture in the frame (client, 16 Dec 2026): its face fills the frame's whole inner disc, its own
        /// thin gold edge lies on the frame's gold ring (≈ 91 % of the frame), so only the ring shows around it.</summary>
        public const float AvatarArt = 83f, AvatarArtCompact = 64f;
        /// <summary>The username: one line, at full size; a long one shrinks (never below <see cref="NameMinFont"/>, then "…").</summary>
        public const float NameFont = 22f, NameFontCompact = 20f, NameMinFont = 13f;
        public const float PillHeight = 44f, PillHeightCompact = 36f, PillMargin = 4f, PillPadding = 8f, PillBorder = 2f;
        public const float PillIcon = 24f, PillIconCompact = 20f, PillIconGap = 4f, MusicButton = 48f, MusicButtonCompact = 40f;
        /// <summary>16:9: the name and the Music button start this far below the screen's top.</summary>
        public const float NameTopCompact = 4f;
        public const float NameGap = 8f, ChipBlock = 26f, LineHeight = 1.35f;
        public const float GreetingDecoration = 2f * 18f + 2f * (12f + 2f * 4f) + 2f * 4f;   // lines, sparkles + margins, text margins

        /// <summary>
        /// The top bar's height: the avatar row (the frame or the name + age chip, whichever is taller) + the pills. Compact
        /// (16:9): no padding and no gap of its own, the avatar frame picture has 5 % transparent margins.
        /// </summary>
        public static float TopBarHeight(bool compact, float nameHeight) => compact
            ? Math.Max(AvatarFrameCompact, nameHeight + NameTopCompact + ChipBlock) + PillHeightCompact
            : TopPadding + Math.Max(AvatarFrame, nameHeight + ChipBlock) + PillsGap + PillHeight;

        /// <summary>The username's font size: its full size while its one line fits <paramref name="room"/>, else just as much smaller.</summary>
        public static float NameSize(bool compact, float widthAtFullSize, float room)
        {
            float full = compact ? NameFontCompact : NameFont;
            if (widthAtFullSize <= room || widthAtFullSize <= 0f || room <= 0f) return full;
            return Math.Max(NameMinFont, (float)Math.Floor(full * room / widthAtFullSize * 0.98f * 2f) / 2f);
        }

        /// <summary>The room for the username next to the avatar and the Music button.</summary>
        public static float NameWidth(float column, bool compact) =>
            column - 2f * SidePadding - (compact ? AvatarFrameCompact : AvatarFrame) - NameGap - (compact ? MusicButtonCompact : MusicButton);

        /// <summary>Each pill: an equal share of the row (minus their margins); three pills, two in Explore mode (no Streak).</summary>
        public static float PillWidth(float column, int count = 3)
        {
            count = Math.Max(1, count);
            return (column - 2f * SidePadding - count * 2f * PillMargin) / count;
        }

        /// <summary>The room for a pill's texts next to its icon.</summary>
        public static float PillTextRoom(float column, bool compact, int count = 3) =>
            PillWidth(column, count) - 2f * PillPadding - 2f * PillBorder - (compact ? PillIconCompact : PillIcon) - PillIconGap;

        // ---- Narrow screens (30 Dec 2026: a Galaxy Fold's cover, 360 dp phones) ----

        /// <summary>Below HomeRing.NarrowWidth: the pills' own sizes (HomeHub.uss .home--narrow; keep in step) and font.</summary>
        public const float NarrowPillPadding = 5f, NarrowPillMargin = 2f, NarrowPillIcon = 20f, NarrowPillFont = 13f;

        public static bool Narrow(float width) => width > 0f && width < HomeRing.NarrowWidth;

        /// <summary>What a pill needs besides its texts (each text brings its own <see cref="PillIconGap"/>).</summary>
        public const float NarrowPillFixed = 2f * NarrowPillPadding + 2f * PillBorder + NarrowPillIcon + PillIconGap;

        /// <summary>The room for the texts of all <paramref name="count"/> pills together.</summary>
        public static float NarrowPillsRoom(float column, int count) =>
            column - 2f * SidePadding - count * (2f * NarrowPillMargin + NarrowPillFixed);

        /// <summary>The greeting's font on a narrow screen that is not tall: one line without its gold lines, so the ring keeps its room.</summary>
        public const float SlimGreetingFont = 16f, SlimGreetingMinFont = 12f, SlimGreetingMargins = 16f;

        public static bool SlimGreeting(float width, float height) => Narrow(width) && height < 2.15f * width;

        /// <summary>The one-line size in a row this wide, or 0 when it would be smaller than <see cref="SlimGreetingMinFont"/> (then two lines).</summary>
        public static float SlimGreetingSize(float oneLineAtFull, float rowWidth)
        {
            float available = rowWidth - SlimGreetingMargins;
            if (oneLineAtFull <= 0f || available <= 0f) return 0f;
            float size = Math.Min(SlimGreetingFont, (float)Math.Floor(SlimGreetingFont * available / oneLineAtFull * 0.98f * 2f) / 2f);
            return size >= SlimGreetingMinFont ? size : 0f;
        }

        // ---- Featured Today's texts (always one line each) ----
        public const float FeaturedSoonFont = 11f, FeaturedSoonPadding = 14f, FeaturedSoonHeight = 18f, FeaturedGap = 4f;

        /// <summary>The title's font: grows with the card (12–20), always on one line inside the gold border, with room for the chip below.</summary>
        public static float FeaturedTitleFont(HomeRing.Box card, float widthPerDp)
        {
            float size = Math.Max(12f, Math.Min(20f, card.Width * 0.12f));
            if (widthPerDp > 0f) size = Math.Min(size, HomeRing.CardTextWidth(card) / widthPerDp * 0.98f);
            size = Math.Min(size, (HomeRing.CardTextHeight(card) - FeaturedGap - FeaturedSoonHeight) / LineHeight);
            return Math.Max(9f, (float)Math.Floor(size * 2f) / 2f);
        }

        /// <summary>The chip's font: full size while the chip fits inside the border.</summary>
        public static float FeaturedSoonFontFor(HomeRing.Box card, float widthPerDp)
        {
            if (!(widthPerDp > 0f)) return FeaturedSoonFont;
            float size = (HomeRing.CardTextWidth(card) - FeaturedSoonPadding) / widthPerDp * 0.98f;
            return Math.Max(8f, Math.Min(FeaturedSoonFont, (float)Math.Floor(size * 2f) / 2f));
        }

        // ---- The Explore sign-up banner under the greeting (HomeHub.uss .home-explore-banner; keep in step) ----
        public const float BannerFont = 14f, BannerPadX = 12f, BannerPadY = 8f, BannerIcon = 22f, BannerIconGap = 8f;
        public const float BannerChevron = 16f, BannerChevronGap = 6f, BannerMinHeight = 40f, BannerMaxLines = 3f;

        /// <summary>
        /// The banner's height for its text (<paramref name="oneLineWidth"/> = the text on one line at <see cref="BannerFont"/>)
        /// in a banner <paramref name="width"/> wide: as many lines as the words need (≤ <see cref="BannerMaxLines"/>),
        /// never below <see cref="BannerMinHeight"/> (a slim, easy tap target).
        /// </summary>
        public static float BannerHeight(float oneLineWidth, float width)
        {
            float room = width - 2f * BannerPadX - BannerIcon - BannerIconGap - BannerChevron - BannerChevronGap;
            if (room <= 0f || oneLineWidth <= 0f) return BannerMinHeight;
            float lines = Math.Min(BannerMaxLines, (float)Math.Ceiling(oneLineWidth / (room * 0.9f)));   // wrapping at spaces wastes part of a line
            return Math.Max(BannerMinHeight, lines * BannerFont * LineHeight + 2f * BannerPadY);
        }

        /// <summary>The smallest banner text (dp): only in a narrow row (inside or beside the ring on tablets and foldables).</summary>
        public const float BannerMinFont = 10f;

        /// <summary>The banner's font: <see cref="BannerFont"/>, smaller only when the text needs more than <see cref="BannerMaxLines"/> lines.</summary>
        public static float BannerFontFor(float oneLineWidth, float width)
        {
            float room = (width - 2f * BannerPadX - BannerIcon - BannerIconGap - BannerChevron - BannerChevronGap) * 0.9f * BannerMaxLines;
            if (room <= 0f || oneLineWidth <= room) return BannerFont;
            return Math.Max(BannerMinFont, (float)Math.Floor(BannerFont * room / oneLineWidth * 2f) / 2f);
        }

        /// <summary>The greeting and (Explore) the banner below it as one block for the scene: heights + the gap between.</summary>
        public static float Stack(float greeting, float banner) =>
            greeting > 0f && banner > 0f ? greeting + HomeRing.HeroGap + banner : greeting + banner;

        /// <summary>The greeting's height: one line when it fits, else two (HomeGreetingFit keeps it to two).</summary>
        public static float GreetingHeight(float oneLineAtSize, float available, float size) =>
            (oneLineAtSize <= available * HomeGreetingFit.LineShare ? 1 : HomeGreetingFit.MaxLines) * size * LineHeight;
    }
}
