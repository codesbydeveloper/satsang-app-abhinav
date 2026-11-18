using System;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Congratulations, {name}!" once a new profile is ready (<see cref="Congratulations"/>; client reference
    /// "CONGRATS REFERENCE PAGE", 18 Nov 2026), on the festive background: a cream bubble with a gold border (a small
    /// lotus on top, the name in big orange between little lines), the mascot hopping and waving gently on a glowing
    /// platform with a golden halo ring, an orbit swoosh and twinkling sparkles (<see cref="CongratsArt"/>), a calm petal
    /// burst (twice, softly; reduce motion: no hop, no second burst, no twinkle or pulse), "+100 Sparks" in gold when a
    /// sign-up bonus is shown, "Your profile is ready. Let's begin your journey." in white, a gold lotus divider and a
    /// full-width "Let's start →" with a soft glow. The root screen (Back = Let's start).
    /// </summary>
    public class CongratulationsScreen : AppScreen
    {
        /// <summary>A long name shrinks down to this share of its USS size before it would ever be cut.</summary>
        public const float NameMinScale = 0.55f;

        readonly string name;
        readonly string ageGroup;
        readonly int sparks;
        readonly Action next;
        IDisposable bounce;
        CongratsMotion motion;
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
            CongratsArt.Apply(Root);
            var nameLine = Q<Label>("congrats-name");
            if (string.IsNullOrWhiteSpace(name))
            {
                // No first name known (offline): "Congratulations!" on its own, never "Congratulations, !".
                SetText(Q<Label>("congrats-greeting"), "congrats.alone");
                nameLine.parent.style.display = DisplayStyle.None;   // the name row with its little lines
            }
            else
            {
                SetText(nameLine, "congrats.name_line", name);
                FitName(nameLine);
            }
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
            motion = new CongratsMotion(Root, new[] { Q<VisualElement>("congrats-glow"), Q<VisualElement>("congrats-stage-art") });
            OnClick("start-button", Start);
            Root.RegisterCallback<GeometryChangedEvent>(_ => FitAboveMandir());
        }

        // ---- Everything above the Mandir (client, 18 Nov 2026; 720 x 1280, 1080 x 1920, 1080 x 2400 portrait) ----

        /// <summary>On short phones (compact) the Mandir never takes more than this share of the height here; tall phones
        /// keep the full-width picture (<see cref="SetupBackground.MandirMaxHeightShare"/>).</summary>
        public const float CompactMandirShare = 0.24f;

        public static float MandirShareFor(float screenHeight) =>
            IsCompact(screenHeight) ? CompactMandirShare : SetupBackground.MandirMaxHeightShare;
        /// <summary>Below this height (dp) the page uses its compact sizes (.congrats--compact).</summary>
        public const float CompactBelow = 700f;
        public const string CompactClass = "congrats--compact";
        /// <summary>The mascot's stage: its USS height (the most) and the least it shrinks to; the mascot is 40 smaller.</summary>
        public const float StageMax = 244f, StageMin = 110f, MascotInset = 40f;
        /// <summary>Free space between the button and the top of the Mandir (its glow above the flag).</summary>
        public const float MandirGap = 8f;

        /// <summary>
        /// The stage height that puts the content's bottom (<paramref name="contentBottom"/>, at the current stage height)
        /// <see cref="MandirGap"/> above <paramref name="mandirTop"/>, between <see cref="StageMin"/> and <see cref="StageMax"/>.
        /// </summary>
        public static float StageHeight(float currentStage, float contentBottom, float mandirTop) =>
            Mathf.Clamp(currentStage - (contentBottom - (mandirTop - MandirGap)), StageMin, StageMax);

        public static bool IsCompact(float screenHeight) => screenHeight < CompactBelow;

        static float LayoutTopIn(VisualElement e, VisualElement ancestor)
        {
            float y = 0f;
            for (var v = e; v != null && v != ancestor; v = v.parent) y += v.layout.y;
            return y;
        }

        void FitAboveMandir()
        {
            var background = Root.Q<SetupBackground>();
            if (background == null) return;
            var r = background.contentRect;
            if (float.IsNaN(r.height) || r.width <= 0f || r.height <= 0f) return;
            float share = MandirShareFor(r.height);
            background.MandirMaxShare = share;

            bool compact = IsCompact(r.height);
            if (Root.ClassListContains(CompactClass) != compact)
            {
                Root.EnableInClassList(CompactClass, compact);
                Root.schedule.Execute(FitAboveMandir).ExecuteLater(16);   // measure again once the new sizes are laid out
                return;
            }

            var stage = Q<VisualElement>("congrats-spark");
            var start = Q<Button>("start-button");
            float current = stage.resolvedStyle.height;
            if (float.IsNaN(current) || current <= 0f) return;
            var mandir = SetupBackground.MandirRect(r.width, r.height, SetupBackground.ImageAspect, share);
            // Layout positions in the screen (no transforms: the entrance slide, the stagger and scrolling are ignored).
            float mandirTop = LayoutTopIn(background, Root) + mandir.y;
            float bottom = LayoutTopIn(start, Root) + start.layout.height;
            if (float.IsNaN(bottom)) return;
            float target = StageHeight(current, bottom, mandirTop);
            if (Mathf.Abs(target - current) <= 1f) return;
            stage.style.height = target;
            var mascot = Q<VisualElement>("congrats-mascot");
            float size = Mathf.Min(StageMax, target) - MascotInset;
            mascot.style.width = size;
            mascot.style.height = size;
            var ring = stage.Q(className: "congrats__ring");
            if (ring != null) ring.style.width = Mathf.Min(180f, size * 0.88f);
        }

        /// <summary>
        /// The name fits itself (instead of <see cref="TextFit"/>, which stops at 72 %): its longest word always fits the
        /// row, down to <see cref="NameMinScale"/>; several words may wrap at spaces. Never cut.
        /// </summary>
        static void FitName(Label label)
        {
            label.AddToClassList(TextFit.OptOutClass);
            float baseSize = -1f;
            label.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float available = label.parent.contentRect.width - 2f * 40f;   // the row minus the little lines (24 + 8 each, rounded up)
                float current = label.resolvedStyle.fontSize;
                if (float.IsNaN(available) || available <= 1f || current <= 0f || string.IsNullOrEmpty(label.text)) return;
                if (baseSize < 0f) baseSize = current;
                float target = NameSize(baseSize, LongestWord(label) * baseSize / current, available);
                if (!Mathf.Approximately(target, current)) label.style.fontSize = target;
            });
        }

        /// <summary>The name's font size: the USS size, or smaller (not below <see cref="NameMinScale"/>) so its longest word fits.</summary>
        public static float NameSize(float baseSize, float longestWordAtBase, float available)
        {
            if (longestWordAtBase <= available + 1.5f || longestWordAtBase <= 0f || available <= 0f) return baseSize;
            float size = baseSize * available / longestWordAtBase * 0.98f;
            return Mathf.Floor(Mathf.Max(baseSize * NameMinScale, size) * 2f) / 2f;   // half-px steps
        }

        static float LongestWord(Label label)
        {
            float longest = 0f;
            foreach (var word in label.text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                longest = Mathf.Max(longest, label.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x);
            return longest;
        }

        protected override void OnShow()
        {
            bounce = Motion.Bounce(Q<VisualElement>("congrats-mascot"));
            motion?.Start();
            Root.schedule.Execute(FitAboveMandir).ExecuteLater(16);   // the background exists now (added after OnCreate)
            if (celebrated) return;
            celebrated = true;
            var spark = Q<VisualElement>("congrats-spark");
            Motion.Celebrate(spark);
            if (!AnimationConfig.ReduceMotion)
                Root.schedule.Execute(() => Motion.Celebrate(spark)).ExecuteLater(AnimationConfig.CongratsSecondBurst);
        }

        protected override void OnHide()
        {
            bounce?.Dispose();
            motion?.Stop();
        }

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
