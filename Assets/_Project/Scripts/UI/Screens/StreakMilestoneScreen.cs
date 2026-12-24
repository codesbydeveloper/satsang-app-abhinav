using System;
using SatsangSpark.Core;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "30-day streak!" (client, Dec 2026): the full-screen celebration of a paid streak milestone, opened by Home once per
    /// milestone and app session (<see cref="MilestoneCelebrations"/>). The look of the Congratulations page (festive
    /// background, mascot on its glowing stage, "+25 Sparks" in gold) with a small firework of the app's petal bursts and
    /// the celebration sound. "Awesome!" (or Back) confirms it to the server (…/seen); when the answer has another
    /// pending milestone, that one is shown next, else Home returns with a fresh Sparks balance. The Sparks were already
    /// credited by the server: nothing is added here.
    /// </summary>
    public sealed class StreakMilestoneScreen : AppScreen
    {
        readonly long profileId;
        StreakMilestone milestone;
        Label title, sparks;
        VisualElement sparksChip, mascot;
        Button ok;
        CongratsMotion motion;
        IDisposable bounce;
        bool celebrated, confirming;

        public StreakMilestoneScreen(long profileId, StreakMilestone milestone)
        {
            this.profileId = profileId;
            this.milestone = milestone;
        }

        protected override string UxmlPath => "Screens/StreakMilestone";

        public override bool AutoBackArrow => false;   // an end screen like Congratulations: "Awesome!" closes it
        public override bool FestiveBackground => true;
        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnCreate()
        {
            CongratsArt.Apply(Root);
            title = Q<Label>("milestone-title");
            sparksChip = Q<VisualElement>("milestone-sparks");
            sparks = Q<Label>("milestone-sparks-text");
            mascot = Q<VisualElement>("milestone-mascot");
            motion = new CongratsMotion(Root, new[] { Q<VisualElement>("milestone-glow"), Q<VisualElement>("milestone-stage-art") });
            ok = OnClick("ok-button", Confirm);
            ShowMilestone();
        }

        void ShowMilestone()
        {
            SetText(title, "streak.milestone_big", SparksText.Number(milestone.day));
            sparksChip.style.display = milestone.sparks > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(sparks, SatsangSpark.Localization.Plural.Key("congrats.sparks", milestone.sparks), SparksText.Number(milestone.sparks));
        }

        protected override void OnShow()
        {
            bounce = Motion.Bounce(mascot);
            motion.Start();
            if (celebrated) return;
            celebrated = true;
            Root.schedule.Execute(Celebrate).ExecuteLater(AnimationConfig.ScreenOut + AnimationConfig.ScreenIn);   // laid out and visible
        }

        protected override void OnHide()
        {
            bounce?.Dispose();
            motion.Stop();
        }

        /// <summary>The sound and the firework: one burst after the other across the screen (reduce motion: one soft glow).</summary>
        void Celebrate()
        {
            if (IsDestroyed) return;
            // The admin's celebration sound when there is one, else the app's reward sound (both: Sound effects switch).
            if (string.IsNullOrEmpty(App.Audio?.Prefs.CongratsUrl)) App.PlaySound(SoundEffect.Reward);
            else App.Audio.PlayCongrats();

            var bursts = Q<VisualElement>("bursts");
            for (int i = 0; i < bursts.childCount; i++)
            {
                var spot = bursts[i];
                Root.schedule.Execute(() => Motion.Celebrate(spot)).ExecuteLater(i * AnimationConfig.MilestoneBurstGap);
                if (AnimationConfig.ReduceMotion) break;
            }
        }

        public override bool OnBack()
        {
            Confirm();
            return true;
        }

        async void Confirm()
        {
            if (confirming) return;
            confirming = true;
            StreakMilestone next = null;
            var busy = BusyButton.Show(ok);
            try { next = await App.Home.MilestoneSeen(profileId, milestone.day); }   // never throws; offline: sent again later
            finally { busy.Dispose(); }
            if (IsDestroyed) return;
            if (next != null)
            {
                milestone = next;
                ShowMilestone();
                Motion.PopIn(title);
                Celebrate();
                confirming = false;
                return;
            }
            _ = App.RefreshSparks();   // the milestone's Sparks are in the server's balance: Home shows them
            App.Screens.PopWithoutAsking(this);
        }
    }
}
