using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The client's tab backgrounds (21 Dec 2026, Art/tabs, 2160 × 3840): purple Learn, orange Play, cream Puzzles, green
    /// Quizzes. A screen opts in with <see cref="AppScreen.TabPage"/>; the picture is the screen's first child, fixed behind
    /// the scrolling content, and covers the screen (scale-and-crop: centred, never stretched; Theme.uss .tab-background).
    /// The pictures are light, so on these screens the header is a light card with the page's dark text colour
    /// (.screen--tab-learn …); everything else stays on its navy cards and pills. The strips behind the status and navigation
    /// bars take the same dark colour (<see cref="EdgeOf"/>).
    /// </summary>
    public sealed class TabBackground : VisualElement
    {
        public const string Learn = "learn", Play = "play", Puzzles = "puzzles", Quizzes = "quizzes";
        public static readonly string[] Pages = { Learn, Play, Puzzles, Quizzes };

        public const string ClassName = "tab-background", ScreenClass = "screen--tab";

        /// <summary>Resources path of a page's picture.</summary>
        public static string Picture(string page) => "Art/tabs/" + page + "_bg";

        /// <summary>The class that gives a screen the page's text colour.</summary>
        public static string PageClass(string page) => ScreenClass + "-" + page;

        /// <summary>The page's dark colour (= Theme.uss --color-tab-*): header text, back arrow tile, behind the system bars.</summary>
        public static Color EdgeOf(string page) =>
            page == Learn ? AnimationConfig.TabLearn
            : page == Play ? AnimationConfig.TabPlay
            : page == Puzzles ? AnimationConfig.TabPuzzles
            : AnimationConfig.TabQuizzes;

        TabBackground(string page)
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            var picture = Resources.Load<Texture2D>(Picture(page));
            if (picture != null) style.backgroundImage = new StyleBackground(picture);
        }

        /// <summary>Puts the page's picture behind a screen (first child) and marks the screen.</summary>
        public static TabBackground AttachTo(VisualElement screenRoot, string page)
        {
            screenRoot.AddToClassList(ScreenClass);
            screenRoot.AddToClassList(PageClass(page));
            var background = new TabBackground(page);
            screenRoot.Insert(0, background);
            return background;
        }
    }
}
