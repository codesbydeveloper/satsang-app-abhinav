using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Daily Spark Spin (Milestone 2, chunk 2.3B; contract 6.7 + 8.3; redesign from client feedback, 3 Dec 2026), for the
    /// profile playing on this device. The wheel is the client's picture (7 Dec 2026); Spin → POST /profiles/{id}/spin with a new
    /// transactionId (the SAME id again after a network error, so the server pays once), then the wheel slows down onto
    /// the server's reward (rim lights twinkle, then flash, a celebration burst) and shows "+X Sparks added"; the
    /// balance refreshes. Not available: a countdown pill to the server's nextAvailableAt (server clock, never the
    /// device's for the rule; at zero the server is asked again). Offline: the saved wheel and "Connect to the internet".
    /// Reduce motion: the wheel does not turn, no twinkle or burst, the result fades in.
    /// Layout: the wheel takes <see cref="SpinLayout.WheelShare"/> of the width and shrinks only as far as needed for the
    /// Spin button to end above the Mandir (<see cref="FitAboveMandir"/>, 16:9 – 21:9). The title and the Spin button are
    /// the client's pictures in the app language (9 Dec 2026). The rim and pointer are drawn unless the client's pictures exist (<see cref="SpinArt"/>).
    /// </summary>
    public sealed class DailySpinScreen : AppScreen
    {
        readonly long profileId;
        SpinWheel wheel;
        SpinWinBurst winBurst;
        VisualElement loading, stage, result, error, glowSlot, wheelSlot, hubSlot, pointerSlot, title, buttonPicture, statusPill, clock;
        Label status, resultSparks, winnersTitle, winnersNames;
        VisualElement winnersPill;
        SpinWinners winners;
        int winnersAsked;
        Button spinButton;
        IVisualElementScheduledItem ticker, glowPulse;
        bool spinning, loadedOnce, asking, wheelWarned;
        float wheelSize;

        public DailySpinScreen(long profileId) { this.profileId = profileId; }

        protected override string UxmlPath => "Screens/DailySpin";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        protected override VisualElement BackArrowHost => Q<VisualElement>("back-slot");

        protected override void OnCreate()
        {
            loading = Q<VisualElement>("loading");
            stage = Q<VisualElement>("stage");
            result = Q<VisualElement>("result");
            winBurst = SpinWin.Dress(result);
            error = Q<VisualElement>("error");
            status = Q<Label>("status");
            statusPill = Q<VisualElement>("status-pill");
            resultSparks = Q<Label>("result-sparks");
            winnersPill = Q<VisualElement>("winners-pill");
            winnersTitle = Q<Label>("winners-title");
            winnersNames = Q<Label>("winners-names");
            var trophy = new HomeGlyph(HomeGlyph.Kind.Trophy);
            trophy.style.width = Length.Percent(100);
            trophy.style.height = Length.Percent(100);
            Q<VisualElement>("winners-icon").Add(trophy);
            glowSlot = Q<VisualElement>("glow-slot");
            wheelSlot = Q<VisualElement>("wheel-slot");
            hubSlot = Q<VisualElement>("hub-slot");
            pointerSlot = Q<VisualElement>("pointer-slot");
            foreach (var slot in new[] { stage, glowSlot, wheelSlot, hubSlot, pointerSlot }) slot.pickingMode = PickingMode.Ignore;   // never over the back arrow's tap area

            glowSlot.style.backgroundImage = new StyleBackground(SpinArt.Glow);
            wheel = new SpinWheel();
            wheelSlot.Add(wheel);
            hubSlot.Add(new SpinHub());
            pointerSlot.Add(new SpinPointer());
            clock = new SpinClock();
            Q<VisualElement>("clock-slot").Add(clock);
            title = Q<VisualElement>("title-logo");

            spinButton = OnClick("spin-button", DoSpin);
            buttonPicture = Q<VisualElement>("button-picture");
            buttonPicture.pickingMode = PickingMode.Ignore;   // the button takes the taps
            ApplyLanguageArt();
            result.RegisterCallback<PointerDownEvent>(_ => HideResult());

            OnClick("retry-button", Load);
            ApplyWheel(SpinLayout.WheelMin);
            Root.RegisterCallback<GeometryChangedEvent>(_ => { FitAboveMandir(); FitWinners(); });
            // The button row moves when the header wraps, the compact look switches or the stage resizes: fit again
            // (it settles at once: FitWheel is exact and stops within a pixel).
            Q<VisualElement>("button-row").RegisterCallback<GeometryChangedEvent>(_ => FitAboveMandir());
            if (App.Home != null) App.Home.Changed += OnChanged;
        }

        protected override void OnDestroy()
        {
            if (App.Home != null) App.Home.Changed -= OnChanged;
            ticker?.Pause();
            glowPulse?.Pause();
            wheel?.Stop();
        }

        protected override void OnShow()
        {
            Render();   // the saved wheel at once
            Load();
            LoadWinners();   // fresh each time the screen opens
            ticker ??= Root.schedule.Execute(Tick).Every(1000);
            ticker.Resume();
        }

        protected override void OnHide()
        {
            ticker?.Pause();
            StopGlowPulse();
        }

        SpinStatus Status => App.Home?.CachedSpin(profileId);
        bool Offline => App.Home != null && App.Home.IsOffline(profileId);

        /// <summary>The title and button pictures, the countdown and the winners line in the new app language (AppScreen hook).</summary>
        protected override void RefreshLanguage()
        {
            ApplyLanguageArt();
            Render();
            ShowWinners();
        }

        void ApplyLanguageArt() => ShowLanguageArt(title, buttonPicture, spinButton, Loc.Language);

        /// <summary>
        /// The title and the Spin button in the app language: their text is inside the pictures, so the button's own text
        /// is its tooltip. The greyed disabled look and the pressed look are in DailySpin.uss.
        /// </summary>
        public static void ShowLanguageArt(VisualElement title, VisualElement buttonPicture, Button button, string language)
        {
            title.style.backgroundImage = new StyleBackground(SpinArt.Image(SpinArt.NameIn(SpinArt.Title, language)));
            buttonPicture.style.backgroundImage = new StyleBackground(SpinArt.Image(SpinArt.NameIn(SpinArt.Button, language)));
            button.tooltip = Loc.GetIn(language, "spin.button");
        }

        // ---- Layout: the wheel as big as the width asks, the button above the Mandir ----

        /// <summary>Sizes every slot of the stage for a wheel <paramref name="size"/> dp wide (SpinLayout).</summary>
        void ApplyWheel(float size)
        {
            wheelSize = size;
            float top = SpinLayout.WheelTop(size);
            stage.style.width = size;
            stage.style.height = SpinLayout.StageBox(size);
            stage.style.marginTop = SpinLayout.StageMargin(size);   // the glow above the wheel never reaches the header
            const float x = 0f;
            // The glow is wider than the wheel but absolute: it overhangs without taking room (it is only light).
            float glow = size * SpinLayout.GlowScale;
            Place(glowSlot, -(glow - size) / 2f, top - (glow - size) / 2f, glow);
            Place(wheelSlot, x, top, size);
            float hub = SpinLayout.HubSize(size);
            Place(hubSlot, x + (size - hub) / 2f, top + (size - hub) / 2f, hub);
            float pw = SpinLayout.PointerWidth(size);
            pointerSlot.style.left = x + (size - pw) / 2f;
            pointerSlot.style.top = 0f;
            pointerSlot.style.width = pw;
            pointerSlot.style.height = SpinLayout.PointerHeight(size);
            result.style.maxWidth = size * 0.9f;
        }

        static void Place(VisualElement e, float left, float top, float size)
        {
            e.style.left = left;
            e.style.top = top;
            e.style.width = size;
            e.style.height = size;
        }

        static float LayoutTopIn(VisualElement e, VisualElement ancestor)
        {
            float y = 0f;
            for (var v = e; v != null && v != ancestor; v = v.parent) y += v.layout.y;
            return y;
        }

        /// <summary>The title picture, aspect kept: at most 9 % of the screen height, so the wheel stays big (SpinLayout).</summary>
        void FitTitle(float screenWidth, float screenHeight)
        {
            float row = title.parent.contentRect.width;
            if (float.IsNaN(row) || row <= 0f || float.IsNaN(screenHeight)) return;
            float width = SpinLayout.TitleWidth(screenWidth, screenHeight, row);
            title.style.width = width;
            title.style.height = width / SpinLayout.TitleAspect;
        }

        /// <summary>The Spin button's picture, aspect kept, centred on the button (SpinLayout).</summary>
        void FitButton(float screenWidth)
        {
            if (float.IsNaN(screenWidth) || screenWidth <= 0f) return;
            float width = SpinLayout.ButtonWidth(screenWidth);
            buttonPicture.style.width = width;
            buttonPicture.style.height = width / SpinLayout.ButtonAspect;
        }

        /// <summary>
        /// Grows the wheel to <see cref="SpinLayout.DesiredWheel"/> (88 % of the width). To make room the Mandir picture
        /// first sits lower (<see cref="SetupBackground.MandirDrop"/>, at most <see cref="SpinLayout.MaxDropShare"/> of
        /// it, its bottom under the screen edge); the button may reach into the Mandir's sky but ends
        /// <see cref="SpinLayout.FlagGap"/> above the flag's tip (<see cref="SetupBackground.FlagTopV"/>). Only what is still
        /// missing shrinks the wheel (16:9). Layout positions only; it settles within a pixel (SpinLayout.Plan is exact).
        /// </summary>
        void FitAboveMandir()
        {
            if (IsDestroyed) return;
            FitTitle(Root.contentRect.width, Root.contentRect.height);   // screen size only, also while loading; a new height moves the button row, which fits again
            FitButton(Root.contentRect.width);
            if (stage.resolvedStyle.display == DisplayStyle.None) return;
            var background = Root.Q<SetupBackground>();
            var r = background != null ? background.contentRect : Root.contentRect;
            if (float.IsNaN(r.height) || r.width <= 0f || r.height <= 0f) return;
            bool compact = SpinLayout.IsCompact(r.height);
            bool isShort = SpinLayout.IsShort(r.width, r.height);
            if (Root.ClassListContains(SpinLayout.CompactClass) != compact || Root.ClassListContains(SpinLayout.ShortClass) != isShort)
            {
                Root.EnableInClassList(SpinLayout.ShortClass, isShort);
                Root.EnableInClassList(SpinLayout.CompactClass, compact);
                Root.schedule.Execute(FitAboveMandir).ExecuteLater(16);   // measure again once the compact sizes are laid out
                return;
            }
            float share = SetupBackground.MandirMaxHeightShare;   // the full-width picture: it only moves down
            if (background != null) background.MandirMaxShare = share;

            var column = stage.parent;
            float columnWidth = column.contentRect.width;
            if (float.IsNaN(columnWidth) || columnWidth <= 0f) return;
            float desired = SpinLayout.DesiredWheel(r.width, columnWidth);
            var image = SetupBackground.ImageRect(r.width, r.height, SetupBackground.ImageAspect, share);
            float flagTop = (background != null ? LayoutTopIn(background, Root) : 0f)
                + SetupBackground.FlagTop(r.width, r.height, SetupBackground.ImageAspect, share);
            var row = Q<VisualElement>("button-row");
            float bottom = LayoutTopIn(row, Root) + row.layout.height;
            if (float.IsNaN(bottom)) return;
            var (target, drop) = SpinLayout.Plan(wheelSize, bottom, flagTop, image.height, desired);
            if (background != null) background.MandirDrop = drop;
            if (Mathf.Abs(target - wheelSize) <= 1f) return;
            ApplyWheel(target);
        }

        // ---- Today's winners (GET /spin/winners/today) ----

        /// <summary>The winners line at full size (dp; = --font-spin-winners in Theme.uss). It shrinks to fit one line.</summary>
        public const float WinnersFont = 15f;
        /// <summary>The pill's own width around the texts: padding 16 + 16, border 1.5 + 1.5, trophy 18 + 6, gap 4.</summary>
        public const float WinnersChrome = 16f + 16f + 3f + 18f + 6f + 4f;

        /// <summary>Asks the server; only the newest answer counts. A failure (null) or an empty list hides the line.</summary>
        async void LoadWinners()
        {
            if (App.Home == null) return;
            int ask = ++winnersAsked;
            var w = await App.Home.SpinWinnersToday();
            if (IsDestroyed || ask != winnersAsked) return;
            winners = w;
            ShowWinners();
        }

        void ShowWinners()
        {
            if (IsDestroyed || winnersPill == null) return;
            bool visible = SpinWinnersRules.Visible(winners);
            winnersPill.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            SetText(winnersTitle, "spin.winners", SparksText.Number(winners.topReward));
            winnersNames.text = SpinWinnersRules.NamesText(SpinWinnersRules.Names(winners), int.MaxValue);
            winnersPill.schedule.Execute(FitWinners);   // once the new texts have their style
        }

        /// <summary>
        /// One line: the texts are measured once at their current size, scaled to <see cref="WinnersFont"/> (text width
        /// grows with the font size), then <see cref="SpinWinnersRules.Fit"/> picks the font scale and how many names.
        /// </summary>
        void FitWinners()
        {
            if (IsDestroyed || winnersPill == null || winnersPill.resolvedStyle.display == DisplayStyle.None) return;
            var names = SpinWinnersRules.Names(winners);
            if (names.Count == 0) return;
            float room = winnersPill.parent.contentRect.width - WinnersChrome;
            if (float.IsNaN(room) || room <= 0f) return;
            float Size(Label l) => l.resolvedStyle.fontSize > 0f ? l.resolvedStyle.fontSize : WinnersFont;
            float Measure(Label l, string text) =>
                l.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * WinnersFont / Size(l);
            float title = Measure(winnersTitle, winnersTitle.text);
            var (text, scale) = SpinWinnersRules.Fit(names, room, (t, k) => (title + Measure(winnersNames, t)) * k);
            winnersNames.text = text;
            winnersTitle.style.fontSize = WinnersFont * scale;
            winnersNames.style.fontSize = WinnersFont * scale;
        }

        // ---- Data ----

        void OnChanged(long id)
        {
            if (id == profileId && !IsDestroyed && Root?.panel != null && !spinning) Render();
        }

        async void Load()
        {
            if (App.Home == null || asking) return;
            asking = true;
            error.style.display = DisplayStyle.None;
            try { await App.Home.RefreshSpin(profileId); }   // never throws: offline / errors keep the saved wheel
            finally
            {
                asking = false;
                loadedOnce = true;
                if (!IsDestroyed) Render();
            }
        }

        void Render()
        {
            if (IsDestroyed) return;
            var s = Status;
            bool hasWheel = s?.segments != null && s.segments.Count >= 2;
            loading.style.display = !hasWheel && !loadedOnce ? DisplayStyle.Flex : DisplayStyle.None;
            stage.style.display = hasWheel ? DisplayStyle.Flex : DisplayStyle.None;
            error.style.display = !hasWheel && loadedOnce ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasWheel && !wheelWarned && !SpinRules.MatchesWheel(s.segments))
            {
                wheelWarned = true;
                Debug.LogWarning("Wheel: the server's values differ from the wheel picture (changed in the Admin Panel?)");
            }

            Q<VisualElement>("button-row").style.display = hasWheel ? DisplayStyle.Flex : DisplayStyle.None;
            statusPill.style.display = hasWheel ? DisplayStyle.Flex : DisplayStyle.None;
            spinButton.SetEnabled(SpinRules.CanSpin(s, Offline, spinning));
            ShowStatus();
        }

        void ShowStatus()
        {
            var s = Status;
            bool counting = false;
            if (spinning || s == null) status.text = string.Empty;
            else if (s.available)
            {
                if (Offline) SetText(status, "home.connect");
                else status.text = string.Empty;
            }
            else
            {
                var left = SpinRules.Remaining(s.nextAvailableAt, App.Home.ServerNow);
                if (left <= TimeSpan.Zero)
                {
                    status.text = string.Empty;
                    if (!Offline && !asking) Load();   // the server decides that a new spin is available
                }
                else
                {
                    SetText(status, "spin.next", SpinRules.Countdown(left));
                    counting = true;
                }
            }
            // The pill keeps its room while empty (nothing jumps); the clock only beside a countdown.
            statusPill.style.visibility = string.IsNullOrEmpty(status.text) ? Visibility.Hidden : Visibility.Visible;
            clock.parent.style.display = counting ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Tick()
        {
            if (IsDestroyed || Root?.panel == null || spinning) return;
            var s = Status;
            if (s != null && !s.available) ShowStatus();
        }

        void HideResult()
        {
            if (result.style.display == DisplayStyle.None) return;
            Motion.FadeOut(result, AnimationConfig.Fade, () => result.style.display = DisplayStyle.None);
        }

        /// <summary>The soft glow breathes while the wheel turns (opacity only; none with reduce motion).</summary>
        void StartGlowPulse()
        {
            StopGlowPulse();
            if (AnimationConfig.ReduceMotion) return;
            float started = Time.realtimeSinceStartup;
            glowPulse = glowSlot.schedule.Execute(() =>
            {
                float t = Time.realtimeSinceStartup - started;
                glowSlot.style.opacity = 0.75f + 0.25f * Mathf.Sin(t * 9f);
            }).Every(AnimationConfig.CongratsTick);
        }

        void StopGlowPulse()
        {
            glowPulse?.Pause();
            glowPulse = null;
            if (glowSlot != null) glowSlot.style.opacity = 1f;
        }

        async void DoSpin()
        {
            var s = Status;
            if (App.Home == null || !SpinRules.CanSpin(s, Offline, spinning)) return;
            spinning = true;
            result.style.display = DisplayStyle.None;
            spinButton.SetEnabled(false);
            status.text = string.Empty;
            statusPill.style.visibility = Visibility.Hidden;
            var busy = BusyButton.Show(spinButton);
            SpinResult r;
            try { r = await App.Home.Spin(profileId); }   // a retry after a network error sends the same transactionId
            catch (ApiException e)
            {
                busy.Dispose();
                spinning = false;
                if (!e.IsNetwork) Debug.LogWarning($"Wheel: refused ({e.Status} {e.Code})");
                if (e.Code == "PROFILE_NOT_ACTIVE") _ = App.RefreshProfiles();   // who is playing changed elsewhere
                if (!IsDestroyed)
                {
                    App.Shell.Toast(Loc.Get(HomeErrors.KeyFor(e)));
                    Render();
                }
                return;
            }
            catch (Exception e)
            {
                busy.Dispose();
                spinning = false;
                Debug.LogException(e);
                if (!IsDestroyed)
                {
                    App.Shell.Toast(Loc.Get("common.error"));
                    Render();
                }
                return;
            }
            busy.Dispose();
            if (IsDestroyed) { spinning = false; return; }
            int reward = r?.reward ?? 0;
            App.PlaySound(SoundEffect.Spin);
            StartGlowPulse();
            wheel.SpinTo(reward, () =>
            {
                spinning = false;
                StopGlowPulse();
                if (IsDestroyed) return;
                SetText(resultSparks, Plural.Key(SparksText.AddedKey, reward), SparksText.Number(reward));
                result.style.display = DisplayStyle.Flex;
                Motion.PopWin(result);
                winBurst.Play();
                if (!AnimationConfig.ReduceMotion) Motion.Celebrate(hubSlot);   // the burst from the middle of the wheel
                Motion.Celebrate(result);
                App.PlaySound(SoundEffect.Reward);
                LoadWinners();   // this spin may have joined them
                Render();
            });
        }
    }
}
