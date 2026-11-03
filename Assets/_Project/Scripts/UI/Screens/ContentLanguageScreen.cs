using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Settings → Content language (client, 3 Nov 2026): the language of questions, games, PDFs and learning content for
    /// the active profile (independent accounts; a parent sets a child's in Edit child). English / ગુજરાતી, the current
    /// one selected; Save stores it with <see cref="UserSettings.SetContentLanguage"/> and returns. The app / menu
    /// language never changes here (that is Settings → App language).
    /// </summary>
    public class ContentLanguageScreen : AppScreen
    {
        readonly ChoiceGroup choices = new ChoiceGroup();
        string chosen;   // the ticked card, stored on the tap (never re-read from the cards)
        Button save;

        protected override string UxmlPath => "Screens/ContentLanguage";

        protected override ScreenLook Look => ScreenLook.Light;

        public override bool ShowsBackArrow => true;

        protected override void OnCreate()
        {
            choices.Add(Loc.English, Q<Button>("choice-en"));
            choices.Add(Loc.Gujarati, Q<Button>("choice-gu"));
            chosen = App.Settings.ContentLanguage;
            choices.Select(chosen, notify: false);
            choices.Changed += lang => chosen = lang;
            save = OnClick("save-button", Save);
        }

        void Save()
        {
            if (chosen == null || IsSubmitting) return;
            var language = chosen;
            Submit(save, async () =>
            {
                var result = await App.Settings.SetContentLanguage(language);
                App.Shell.Toast(Loc.Get(result == SaveResult.SavedOnDevice ? "mode.saved_offline" : "content_language.saved"));
                App.Screens.Back();
            }, e => App.Shell.Toast(e.IsNetwork ? Loc.Get("common.offline_banner") : e.Message));
        }
    }
}
