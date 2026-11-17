using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Home in Explore mode (no account; the profile lives on this device only): avatar, nickname, an "Explore mode"
    /// chip and the path, a gentle banner to create a free account (→ the existing sign-up flow), Sparks and
    /// Leaderboard tiles ("Coming in Milestone 2" when tapped) and the existing coming-soon card. Settings: the gear.
    /// It is the root screen: Back opens the exit prompt.
    /// </summary>
    public class ExploreHomeScreen : AppScreen
    {
        AvatarImage avatar;
        Label nickname, modePill;

        protected override string UxmlPath => "Screens/ExploreHome";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnCreate()
        {
            nickname = Q<Label>("nickname");
            modePill = Q<Label>("mode-pill");
            avatar = new AvatarImage();
            Q<VisualElement>("avatar-slot").Add(avatar);

            OnClick("settings-button", () => App.Screens.Push(new ExploreSettingsScreen()));
            OnClick("signup-banner", () => App.Screens.Push(new AboutYouScreen()));
            OnClick("sparks-tile", ComingInMilestone2);
            OnClick("leaderboard-tile", ComingInMilestone2);

            Loc.LanguageChanged += Refresh;   // the path name is an argument: re-translate it
            App.Explore.Changed += Refresh;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Explore.Changed -= Refresh;
        }

        protected override void OnShow() => Refresh();

        void ComingInMilestone2() => App.Shell.Toast(Loc.Get("explore.coming_m2"));

        void Refresh()
        {
            var profile = App.Explore.Current;
            if (profile == null) return;   // left Explore mode: Settings has already moved on to Welcome
            nickname.text = profile.nickname;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            SetText(modePill, "home.mode_info", Loc.Get(HomeScreen.ModeNameKey(profile.mode)));
        }
    }
}
