using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Settings → Content language (client, 3 Nov 2026): the language of questions, games, PDFs and learning content for
    /// the active profile (independent accounts; a parent sets a child's in Edit child). English / ગુજરાતી, the current
    /// one selected; Save stores it with <see cref="UserSettings.SetContentLanguage"/> and returns. The app / menu
    /// language never changes here (that is Settings → App language).
    /// With a child's id (a parent's Settings opened while that child was playing, after the PIN): that child's Content
    /// language, saved with PATCH /profiles/{id} (online only, the same call as Edit child); it runs in the parent area
    /// and shows "For {child}" under the title. The cached child is updated (ParentService.ApplyChildContentLanguage), so
    /// the parent area's "Content: …" chip shows the new value; "saved" is shown only when the server kept it.
    /// </summary>
    public class ContentLanguageScreen : AppScreen, IParentAreaScreen
    {
        readonly long? childId;
        readonly ChoiceGroup choices = new ChoiceGroup();
        string chosen;   // the ticked card, stored on the tap (never re-read from the cards)
        Button save;

        public ContentLanguageScreen(long? childId = null) { this.childId = childId; }

        public bool ClosesWhenLocked => childId.HasValue;

        ProfileView Child => childId == null ? null : ParentService.Children(App.Auth.Current).FirstOrDefault(p => p.id == childId);

        protected override string UxmlPath => "Screens/ContentLanguage";

        protected override ScreenLook Look => ScreenLook.Light;

        public override bool ShowsBackArrow => true;

        protected override void OnCreate()
        {
            choices.Add(Loc.English, Q<Button>("choice-en"));
            choices.Add(Loc.Gujarati, Q<Button>("choice-gu"));
            chosen = Child != null ? UserSettings.ContentLanguageOf(Child) : App.Settings.ContentLanguage;
            choices.Select(chosen, notify: false);
            choices.Changed += lang => chosen = lang;
            var forChild = Q<Label>("for-child");
            forChild.style.display = Child != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (Child != null) SetText(forChild, "settings.content_language_for", Child.username);
            save = OnClick("save-button", Save);
        }

        void Save()
        {
            if (chosen == null || IsSubmitting) return;
            var language = chosen;
            Submit(save, async () =>
            {
                if (childId.HasValue)
                {
                    // The child's profile, never the active one (Settings runs in the parent area; the parent's app stays).
                    var updated = await App.Parent.EditChild(childId.Value, new EditChildRequest { contentLanguage = language });
                    if (!ParentService.ApplyChildContentLanguage(App.Auth.Current, childId.Value, updated, language))
                    {
                        App.Shell.Toast(Loc.Get("content_language.not_saved"));
                        return;
                    }
                    App.Shell.Toast(Loc.Get("content_language.saved"));
                    App.Screens.Back();
                    return;
                }
                var result = await App.Settings.SetContentLanguage(language);
                if (result == SaveResult.NoProfile)
                {
                    App.Shell.Toast(Loc.Get("content_language.not_saved"));   // no profile is active: nothing was saved
                    return;
                }
                App.Shell.Toast(Loc.Get(result == SaveResult.SavedOnDevice ? "mode.saved_offline" : "content_language.saved"));
                App.Screens.Back();
            }, e => App.Shell.Toast(e.IsNetwork ? Loc.Get("common.offline_banner") : e.Message));
        }
    }
}
