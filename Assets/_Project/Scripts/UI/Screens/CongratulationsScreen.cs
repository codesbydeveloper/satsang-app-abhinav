using System;
using SatsangSpark.Core;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Congratulations, {name}!" once a new profile is ready (<see cref="Congratulations"/>; client mockup, 3 Nov 2026):
    /// a cream speech bubble (the name in orange), the mascot below it hopping and waving gently on a soft gold ring,
    /// a calm petal burst (twice, softly; reduce motion: no hop, no second burst), "+100 Sparks" with the Spark when a
    /// sign-up bonus is shown, "Your profile is ready. Let's begin your journey." and "Let's start →". Navy brand, the
    /// root screen (Back = Let's start).
    /// </summary>
    public class CongratulationsScreen : AppScreen
    {
        readonly string name;
        readonly string ageGroup;
        readonly int sparks;
        readonly Action next;
        IDisposable bounce;
        bool celebrated, leaving;

        /// <param name="name">First name or username (the user's own text, not translated).</param>
        /// <param name="next">"Let's start": Home, or Set Parent PIN after a parent's first child.</param>
        /// <param name="ageGroup">A child: the age group the server worked out (server key), shown as a badge; else null.</param>
        /// <param name="sparks">"+N Sparks" under the mascot (the sign-up bonus, <see cref="SignupBonus.Sparks"/>); 0 hides it.</param>
        public CongratulationsScreen(string name, Action next, string ageGroup = null, int sparks = 0)
        {
            this.name = name;
            this.next = next;
            this.ageGroup = ageGroup;
            this.sparks = sparks;
        }

        protected override string UxmlPath => "Screens/Congratulations";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)
        public override bool FestiveBackground => true;   // the client's festive picture with the Mandir (Part 5b, 18 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnCreate()
        {
            var nameLine = Q<Label>("congrats-name");
            if (string.IsNullOrWhiteSpace(name))
            {
                // No first name known (offline): "Congratulations!" on its own, never "Congratulations, !".
                SetText(Q<Label>("congrats-greeting"), "congrats.alone");
                nameLine.style.display = DisplayStyle.None;
            }
            else SetText(nameLine, "congrats.name_line", name);
            var chip = Q<VisualElement>("congrats-sparks");
            if (sparks > 0) SetText(Q<Label>("congrats-sparks-text"), "congrats.sparks", sparks);
            else chip.style.display = DisplayStyle.None;
            var slot = Q<VisualElement>("congrats-badge-slot");
            if (AgeGroups.LocKey(ageGroup) != null)
            {
                var badge = new AgeGroupBadge();
                badge.SetGroup(ageGroup);
                slot.Add(badge);
            }
            else slot.style.display = DisplayStyle.None;
            OnClick("start-button", Start);
        }

        protected override void OnShow()
        {
            bounce = Motion.Bounce(Q<VisualElement>("congrats-mascot"));
            if (celebrated) return;
            celebrated = true;
            var spark = Q<VisualElement>("congrats-spark");
            Motion.Celebrate(spark);
            if (!AnimationConfig.ReduceMotion)
                Root.schedule.Execute(() => Motion.Celebrate(spark)).ExecuteLater(AnimationConfig.CongratsSecondBurst);
        }

        protected override void OnHide() => bounce?.Dispose();

        public override bool OnBack()
        {
            Start();
            return true;
        }

        void Start()
        {
            if (leaving) return;
            leaving = true;
            next();
        }
    }
}
