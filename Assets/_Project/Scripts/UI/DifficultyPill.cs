using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The small difficulty pill of a puzzle (client, 16 Dec 2026; backend migration 040): Easy green, Medium amber, Hard
    /// red, in the app language. The same pill on the hub rows, the Featured card and at the very top of every puzzle game
    /// (above the title in the top bar). A missing or unknown difficulty shows no pill. In a game that is today's Featured
    /// puzzle a gold pill with a star stands next to it ("Featured · +10"). Looks: Puzzles.uss.
    /// </summary>
    public static class DifficultyPill
    {
        public const string ClassName = "difficulty-pill";

        /// <summary>On the game's title block while the pill shows: the title is one line, a little smaller (the bar keeps its height).</summary>
        public const string HeadingClass = "ws__heading--pill";

        /// <summary>The pills' full font size (= --font-difficulty); the two pills of a game shrink together when the bar is narrow.</summary>
        public const float Font = 12f;

        /// <summary>The colour class of a level; null when it is not known.</summary>
        public static string LevelClass(string difficulty) =>
            PuzzleDifficulty.Known(difficulty) ? ClassName + "--" + difficulty : null;

        /// <summary>Text, colour and visibility of a pill that is already on the page.</summary>
        public static void Show(Label pill, string difficulty)
        {
            foreach (var level in PuzzleDifficulty.All) pill.EnableInClassList(LevelClass(level), level == difficulty);
            bool known = PuzzleDifficulty.Known(difficulty);
            pill.text = known ? Loc.Get(PuzzleDifficulty.TextKey(difficulty)) : "";
            pill.style.display = known ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The pills above a game's title ("heading" in its top bar): the difficulty and, when it is today's Featured, the gold one.</summary>
        public static void ShowInHeading(VisualElement heading, string difficulty, bool featured = false, int bonusSparks = 0)
        {
            Show(heading.Q<Label>("difficulty"), difficulty);
            heading.Q<Label>("featured-text").text = featured ? Loc.Get(PuzzleRules.FeaturedKey(bonusSparks), bonusSparks) : "";
            heading.Q("featured-pill").style.display = featured ? DisplayStyle.Flex : DisplayStyle.None;
            heading.EnableInClassList(HeadingClass, featured || PuzzleDifficulty.Known(difficulty));
            // The same static callback is registered once only, however often this runs.
            heading.RegisterCallback<GeometryChangedEvent>(OnHeadingLaidOut);
            heading.Q("pills").RegisterCallback<GeometryChangedEvent>(OnPillsLaidOut);
        }

        static void OnHeadingLaidOut(GeometryChangedEvent e) => Fit((VisualElement)e.currentTarget);
        static void OnPillsLaidOut(GeometryChangedEvent e) => Fit(((VisualElement)e.currentTarget).parent);

        /// <summary>
        /// Both pills inside the room between Pause and the timer (its width does not depend on them): their full size, or
        /// one smaller font for both. The result is the same at every font size, so this settles at once.
        /// </summary>
        static void Fit(VisualElement heading)
        {
            if (heading?.panel == null) return;
            var texts = new[] { heading.Q<Label>("difficulty"), heading.Q<Label>("featured-text") };
            float font = texts[0].resolvedStyle.fontSize, room = heading.contentRect.width, pills = heading.Q("pills").layout.width;
            float text = 0f;
            foreach (var t in texts)
                if (t.resolvedStyle.display != DisplayStyle.None && t.contentRect.width > 0f) text += t.contentRect.width;
            if (!(font > 0f) || !(room > 0f) || !(pills > 0f) || !(text > 0f)) return;
            float fit = FitFont(room, pills - text, text * Font / font);
            if (Mathf.Abs(fit - font) <= 0.2f) return;
            foreach (var t in texts) t.style.fontSize = fit;
        }

        /// <summary>The font for pills whose texts need <paramref name="text"/> at <see cref="Font"/> plus <paramref name="around"/> (padding, star, gap).</summary>
        public static float FitFont(float room, float around, float text) =>
            Font * HomePills.FitScale(Mathf.Max(1f, room - around), text);

        /// <summary>A new pill; null when there is nothing to show.</summary>
        public static Label Create(string difficulty)
        {
            if (!PuzzleDifficulty.Known(difficulty)) return null;
            var pill = new Label { pickingMode = PickingMode.Ignore };
            pill.AddToClassList(ClassName);
            Show(pill, difficulty);
            return pill;
        }
    }
}
