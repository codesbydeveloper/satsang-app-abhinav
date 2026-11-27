using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Music &amp; sounds (Milestone 2, chunk 2.4B; contract section 7), from Settings (also Explore Settings) and the Home
    /// "Music" card. Music On/Off, one of the up to 3 featured tracks (GET /music, slot order) or "No Music" (always
    /// offered; the only card when no tracks are uploaded), "Music on Home" (soft, default off) and Sound effects On/Off.
    /// Everything is saved on the device at once (<see cref="AudioPrefs"/>); the chosen track plays here so it can be heard
    /// (preview, Music switch on). A track already downloaded shows "Saved for offline". Offline: the saved list.
    /// </summary>
    public class MusicScreen : AppScreen
    {
        VisualElement list;
        Label empty, offline;
        SwitchControl musicSwitch, homeSwitch, effectsSwitch;
        ChoiceGroup choices;

        protected override string UxmlPath => "Screens/Music";

        protected override ScreenLook Look => ScreenLook.Light;

        public override bool ShowsBackArrow => true;

        AudioManager Audio => App.Audio;

        /// <summary>The value shown on the Settings row and the Home card: "Off", "No Music" or the track's title.</summary>
        public static string Summary(AudioManager audio)
        {
            if (audio == null) return string.Empty;
            if (!audio.Prefs.MusicOn) return Loc.Get("music.off");
            var track = audio.CurrentTrack;
            return track == null ? Loc.Get("music.none") : MusicRules.Title(track, Loc.Language);
        }

        protected override void OnCreate()
        {
            list = Q<VisualElement>("track-list");
            empty = Q<Label>("music-empty");
            offline = Q<Label>("music-offline");
            var prefs = Audio?.Prefs;
            musicSwitch = new SwitchControl(Root, "music-switch", prefs?.MusicOn ?? true);
            homeSwitch = new SwitchControl(Root, "home-switch", prefs?.HomeMusicOn ?? false);
            effectsSwitch = new SwitchControl(Root, "effects-switch", prefs?.EffectsOn ?? true);
            musicSwitch.Changed += on =>
            {
                if (Audio != null) Audio.Prefs.MusicOn = on;
                ShowMusicState();
            };
            homeSwitch.Changed += on => { if (Audio != null) Audio.Prefs.HomeMusicOn = on; };
            effectsSwitch.Changed += on => { if (Audio != null) Audio.Prefs.EffectsOn = on; };

            Build();
            ShowMusicState();
            Loc.LanguageChanged += Build;   // track titles in the app language
            if (App.Music != null) App.Music.Changed += OnLibraryChanged;
            if (Audio != null) Audio.CacheChanged += OnLibraryChanged;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Build;
            if (App.Music != null) App.Music.Changed -= OnLibraryChanged;
            if (Audio != null)
            {
                Audio.CacheChanged -= OnLibraryChanged;
                Audio.SetPreview(false);
            }
        }

        protected override void OnShow()
        {
            Audio?.SetPreview(true);   // hear the chosen track while choosing (only with the Music switch on)
            Audio?.RefreshLibrary();   // fresh list (never throws; offline keeps the saved one)
        }

        protected override void OnHide() => Audio?.SetPreview(false);

        void OnLibraryChanged()
        {
            if (!IsDestroyed) Build();
        }

        /// <summary>"No Music" first, then the featured tracks in slot order; the remembered (or first) one is ticked.</summary>
        void Build()
        {
            if (IsDestroyed || list == null) return;
            list.Clear();
            choices = new ChoiceGroup();
            var tracks = App.Music?.Tracks;
            var noMusic = Card(Loc.Get("music.none"), null);
            choices.Add(MusicRules.NoMusic, noMusic);
            list.Add(noMusic);
            if (tracks != null)
            {
                foreach (var track in tracks)
                {
                    var hint = MusicRules.Duration(track.duration);
                    if (Audio != null && Audio.IsCached(track))
                        hint = string.IsNullOrEmpty(hint) ? Loc.Get("music.saved_offline") : hint + "  •  " + Loc.Get("music.saved_offline");
                    var card = Card(MusicRules.Title(track, Loc.Language), hint);
                    choices.Add(MusicRules.ValueOf(track), card);
                    list.Add(card);
                }
            }
            choices.Select(MusicRules.ValueOf(Audio?.CurrentTrack), notify: false);
            choices.Changed += value => { if (Audio != null) Audio.Prefs.SelectedTrack = value; };
            Decorations.Apply(list);   // shadows, glow and the check art of the new cards

            bool none = tracks == null || tracks.Count == 0;
            bool isOffline = App.Music != null && App.Music.IsOffline;
            offline.style.display = none && isOffline ? DisplayStyle.Flex : DisplayStyle.None;
            empty.style.display = none && !isOffline ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>A choice card like the Language ones: text (title + hint), then the check circle.</summary>
        static Button Card(string title, string hint)
        {
            var card = new Button();
            card.AddToClassList("choice-card");
            var text = new VisualElement();
            text.AddToClassList("choice-card__text");
            var titleLabel = new Label(title);   // the admin's title (or "No Music"): already in the app language
            titleLabel.AddToClassList("choice-card__title");
            text.Add(titleLabel);
            if (!string.IsNullOrEmpty(hint))
            {
                var hintLabel = new Label(hint);
                hintLabel.AddToClassList("choice-card__hint");
                text.Add(hintLabel);
            }
            card.Add(text);
            var radio = new VisualElement();
            radio.AddToClassList("choice-card__radio");
            var check = new VisualElement();
            check.AddToClassList("art");
            check.AddToClassList("art--check");
            check.AddToClassList("choice-card__check");
            radio.Add(check);
            card.Add(radio);
            return card;
        }

        /// <summary>Music off: the track cards and "Music on Home" look quiet (they can still be changed).</summary>
        void ShowMusicState()
        {
            bool on = musicSwitch.Value;
            list.EnableInClassList("music--off", !on);
            homeSwitch.Button.EnableInClassList("music--off", !on);
        }
    }
}
