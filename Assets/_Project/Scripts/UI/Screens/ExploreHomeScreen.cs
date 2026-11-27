using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Home in Explore mode (no account; the profile lives on this device only): avatar, nickname, an "Explore mode"
    /// chip and the path, a gentle banner to create a free account (→ the existing sign-up flow), Sparks and
    /// Leaderboard tiles ("Coming in Milestone 2" when tapped) and the existing coming-soon card. Settings: the gear.
    /// It is the root screen: Back opens the exit prompt. Soft music plays here only when "Music on Home" is on (chunk 2.4B).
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
            // News & Updates (chunk 2.3B): public, no account needed; the newest title as the hint.
            OnClick("news-card", () => App.Screens.Push(new NewsScreen()));
            newsLatest = Q<Label>("news-latest");

            Loc.LanguageChanged += Refresh;   // the path name is an argument: re-translate it
            App.Explore.Changed += Refresh;
            if (App.Home != null) App.Home.NewsChanged += ShowLatestNews;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Explore.Changed -= Refresh;
            if (App.Home != null) App.Home.NewsChanged -= ShowLatestNews;
            App.Audio?.SetHomeShowing(false);
        }

        protected override void OnHide() => App.Audio?.SetHomeShowing(false);

        protected override void OnShow()
        {
            App.Audio?.SetHomeShowing(true);   // Home music (default off) also in Explore mode
            Refresh();
            LoadNews();
        }

        Label newsLatest;

        async void LoadNews()
        {
            if (App.Home == null) return;
            try { await App.Home.News(1); }
            catch (SatsangSpark.Networking.ApiException) { /* offline: the saved news */ }
            catch (System.Exception e) { UnityEngine.Debug.LogException(e); }
        }

        void ShowLatestNews()
        {
            if (IsDestroyed || newsLatest == null) return;
            var items = SatsangSpark.Core.NewsRules.Ordered(App.Home?.Cache.News?.items);
            if (items.Count == 0) SetText(newsLatest, "home.news_empty");
            else newsLatest.text = SatsangSpark.Core.NewsRules.Text(items[0].title, Loc.Language);
        }

        void ComingInMilestone2() => App.Shell.Toast(Loc.Get("explore.coming_m2"));

        void Refresh()
        {
            ShowLatestNews();
            var profile = App.Explore.Current;
            if (profile == null) return;   // left Explore mode: Settings has already moved on to Welcome
            nickname.text = profile.nickname;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            SetText(modePill, "home.mode_info", Loc.Get(HomeScreen.ModeNameKey(profile.mode)));
        }
    }
}
