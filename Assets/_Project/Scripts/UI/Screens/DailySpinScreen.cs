using System;
using System.Collections.Generic;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Daily Spark Spin (Milestone 2, chunk 2.3B; contract 6.7 + 8.3), for the profile playing on this device. The wheel
    /// shows the server's segments; Spin → POST /profiles/{id}/spin with a new transactionId (the SAME id again after a
    /// network error, so the server pays once), then the wheel slows down onto the server's segmentIndex and shows "+X
    /// Sparks added"; the balance refreshes. Not available: a countdown to the server's nextAvailableAt (server clock,
    /// never the device's for the rule; at zero the server is asked again). Offline: the saved wheel and "Connect to the
    /// internet". Reduce motion: the wheel does not turn, the result fades in.
    /// </summary>
    public sealed class DailySpinScreen : AppScreen
    {
        readonly long profileId;
        SpinWheel wheel;
        VisualElement loading, stage, result, error;
        Label status, resultSparks;
        Button spinButton;
        IVisualElementScheduledItem ticker;
        bool spinning, loadedOnce, asking;

        public DailySpinScreen(long profileId) { this.profileId = profileId; }

        protected override string UxmlPath => "Screens/DailySpin";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        protected override void OnCreate()
        {
            loading = Q<VisualElement>("loading");
            stage = Q<VisualElement>("stage");
            result = Q<VisualElement>("result");
            error = Q<VisualElement>("error");
            status = Q<Label>("status");
            resultSparks = Q<Label>("result-sparks");
            wheel = new SpinWheel();
            Q<VisualElement>("wheel-slot").Add(wheel);
            Q<VisualElement>("pointer-slot").Add(new SpinPointer());
            Decorations.Apply(stage);   // the Spark logo in the hub
            spinButton = OnClick("spin-button", DoSpin);
            OnClick("retry-button", Load);
            if (App.Home != null) App.Home.Changed += OnChanged;
            Loc.LanguageChanged += Render;
        }

        protected override void OnDestroy()
        {
            if (App.Home != null) App.Home.Changed -= OnChanged;
            Loc.LanguageChanged -= Render;
            ticker?.Pause();
            wheel?.Stop();
        }

        protected override void OnShow()
        {
            Render();   // the saved wheel at once
            Load();
            ticker ??= Root.schedule.Execute(Tick).Every(1000);
            ticker.Resume();
        }

        protected override void OnHide() => ticker?.Pause();

        SpinStatus Status => App.Home?.CachedSpin(profileId);
        bool Offline => App.Home != null && App.Home.IsOffline(profileId);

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
            if (hasWheel && !spinning) wheel.SetSegments(Ordered(s.segments));   // the server's wheel (an admin may change it)

            spinButton.style.display = hasWheel ? DisplayStyle.Flex : DisplayStyle.None;
            spinButton.SetEnabled(SpinRules.CanSpin(s, Offline, spinning));
            ShowStatus();
        }

        static List<SpinSegment> Ordered(List<SpinSegment> segments) =>
            segments.Where(x => x != null).OrderBy(x => x.index).ToList();

        void ShowStatus()
        {
            var s = Status;
            if (spinning || s == null) { status.text = string.Empty; return; }
            if (s.available)
            {
                if (Offline) SetText(status, "home.connect");
                else status.text = string.Empty;
                return;
            }
            var left = SpinRules.Remaining(s.nextAvailableAt, App.Home.ServerNow);
            if (left <= TimeSpan.Zero)
            {
                status.text = string.Empty;
                if (!Offline && !asking) Load();   // the server decides that a new spin is available
                return;
            }
            SetText(status, "spin.next", SpinRules.Countdown(left));
        }

        void Tick()
        {
            if (IsDestroyed || Root?.panel == null || spinning) return;
            var s = Status;
            if (s != null && !s.available) ShowStatus();
        }

        async void DoSpin()
        {
            var s = Status;
            if (App.Home == null || !SpinRules.CanSpin(s, Offline, spinning)) return;
            spinning = true;
            result.style.display = DisplayStyle.None;
            spinButton.SetEnabled(false);
            status.text = string.Empty;
            var busy = BusyButton.Show(spinButton);
            SpinResult r;
            try { r = await App.Home.Spin(profileId); }   // a retry after a network error sends the same transactionId
            catch (ApiException e)
            {
                busy.Dispose();
                spinning = false;
                if (!e.IsNetwork) Debug.LogWarning($"DailySpin: refused ({e.Status} {e.Code})");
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
            int index = r?.segmentIndex ?? 0;
            int reward = r?.reward ?? 0;
            App.PlaySound(SoundEffect.Spin);
            wheel.SpinTo(index, () =>
            {
                spinning = false;
                if (IsDestroyed) return;
                SetText(resultSparks, SparksText.AddedKey, SparksText.Number(reward));
                result.style.display = DisplayStyle.Flex;
                Motion.FadeIn(result);
                Motion.Celebrate(result);
                App.PlaySound(SoundEffect.Reward);
                Render();
            });
        }
    }
}
