using System;
using SatsangSpark.Core;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Congratulations, {name}!" once a new profile is ready (<see cref="Congratulations"/>): a big glowing, breathing
    /// Spark, a calm petal burst (twice, softly; reduce motion: the glow only), "Your profile is ready. Let's begin your
    /// journey." and "Let's start". Navy brand, the root screen (Back = Let's start).
    /// </summary>
    public class CongratulationsScreen : AppScreen
    {
        readonly string name;
        readonly string ageGroup;
        readonly Action next;
        IDisposable breathing;
        bool celebrated, leaving;

        /// <param name="name">First name or username (the user's own text, not translated).</param>
        /// <param name="next">"Let's start": Home, or Set Parent PIN after a parent's first child.</param>
        /// <param name="ageGroup">A child: the age group the server worked out (server key), shown as a badge; else null.</param>
        public CongratulationsScreen(string name, Action next, string ageGroup = null)
        {
            this.name = name;
            this.next = next;
            this.ageGroup = ageGroup;
        }

        protected override string UxmlPath => "Screens/Congratulations";

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnCreate()
        {
            SetText(Q<Label>("congrats-title"), "congrats.title", name);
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
            breathing = Motion.Breathe(Q<VisualElement>("congrats-spark-art"));
            if (celebrated) return;
            celebrated = true;
            var spark = Q<VisualElement>("congrats-spark");
            Motion.Celebrate(spark);
            if (!AnimationConfig.ReduceMotion)
                Root.schedule.Execute(() => Motion.Celebrate(spark)).ExecuteLater(AnimationConfig.CongratsSecondBurst);
        }

        protected override void OnHide() => breathing?.Dispose();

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
