using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Username input with a live check (UsernameChecker): ~500 ms after the user stops typing the format is checked
    /// on the device, then GET /usernames/check. Under the field a status line: ✓ "Available", ✗ "Already taken",
    /// ✗ "Not allowed", a format message, "Checking…" (a small orange spinner; a still arc with reduce motion) or
    /// "Couldn't check right now". A name the app fills in (<see cref="Prefill"/>) is checked at once.
    /// UXML: only a &lt;ui:TextField name="…" class="input" /&gt;; the status line is added right after it.
    /// Reused by Profile setup (Part 6) and the parent's Add child screen (Part 8).
    /// </summary>
    public sealed class UsernameField
    {
        public const string StatusClass = "username-status";
        public const string SuccessClass = "input--success";

        public TextField Field { get; }
        public UsernameChecker Checker { get; }

        readonly VisualElement status, icon;
        readonly Label message;
        IVisualElementScheduledItem spin;

        /// <summary>The state or the text changed (enable / disable the screen's button).</summary>
        public event Action Changed;

        /// <summary>Enter / "Done" on the keyboard.</summary>
        public Action Submit { get; set; }

        /// <param name="ownName">Edit child: the current name (counts as available, no request).</param>
        public UsernameField(VisualElement root, string name, Func<string, Task<UsernameCheck>> check, string ownName = null)
        {
            Field = root.Q<TextField>(name) ?? throw new InvalidOperationException($"TextField '{name}' not found.");
            FormField.Configure(Field, FieldKind.Text);
            Field.textEdition.autoCorrection = false;   // names are not words: no autocorrect
            Field.textEdition.maxLength = UsernameRules.Max;
            Checker = new UsernameChecker(check, Delay) { OwnName = ownName };

            status = new VisualElement { pickingMode = PickingMode.Ignore };
            status.AddToClassList(StatusClass);
            icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("username-status__icon");
            icon.generateVisualContent += DrawIcon;
            message = new Label { pickingMode = PickingMode.Ignore };
            message.AddToClassList("username-status__text");
            status.Add(icon);
            status.Add(message);
            var parent = Field.parent;
            parent.Insert(parent.IndexOf(Field) + 1, status);

            Field.RegisterValueChangedCallback(e => Run(Checker.Update(e.newValue)));
            Field.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                Submit?.Invoke();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            Field.RegisterCallback<NavigationSubmitEvent>(_ => Submit?.Invoke());
            Checker.Changed += Render;
            Field.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                Loc.LanguageChanged += Render;
                Render();   // a check that started before the screen was shown gets its spinner now
            });
            Field.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                Loc.LanguageChanged -= Render;
                StopSpinner();
            });
            Render();
        }

        /// <summary>
        /// Fills in a suggested name (Sign Up from Explore: the nickname) and checks it at once: "Checking…" shows
        /// immediately and Continue is enabled as soon as the server says it is available. The user can still edit it.
        /// </summary>
        public void Prefill(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            TextEditing.SetText(Field, name, name.Length);
            Run(Checker.CheckNow(name));
        }

        /// <summary>The cleaned name (trimmed, NFC) — what is sent to the server.</summary>
        public string Value => UsernameRules.Clean(Field.value);

        public bool CanContinue => Checker.CanContinue && Checker.Name == Value;

        public void Focus() => SoftKeyboard.FocusIfShown(Field);

        /// <summary>The server refused the name when the profile was created.</summary>
        public void ShowServerError(UsernameState state, string key) => Checker.Reject(Field.value, state, key);

        // The debounce runs on the UI scheduler (main thread, paused while the field is not on screen).
        Task Delay(int ms)
        {
            var done = new TaskCompletionSource<bool>();
            Field.schedule.Execute(() => done.TrySetResult(true)).ExecuteLater(ms);
            return done.Task;
        }

        static async void Run(Task task)
        {
            try { await task; }
            catch (Exception e) { Debug.LogException(e); }
        }

        void Render()
        {
            var state = Checker.State;
            var key = Checker.MessageKey;
            Field.EnableInClassList("input--error", Checker.IsError);
            Field.EnableInClassList(SuccessClass, state == UsernameState.Available);
            status.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            message.text = key == null ? "" : Loc.Get(key);
            status.EnableInClassList(StatusClass + "--ok", state == UsernameState.Available);
            status.EnableInClassList(StatusClass + "--error", Checker.IsError);
            status.EnableInClassList(StatusClass + "--info", state == UsernameState.Checking || state == UsernameState.Unchecked);
            icon.MarkDirtyRepaint();

            if (state == UsernameState.Checking && icon.panel != null) StartSpinner();
            else StopSpinner();
            Changed?.Invoke();
        }

        /// <summary>One turn per <see cref="AnimationConfig.StatusSpinTurn"/>; with reduce motion the arc stays still.</summary>
        void StartSpinner()
        {
            if (spin != null || AnimationConfig.ReduceMotion) return;
            float start = Time.realtimeSinceStartup;
            spin = icon.schedule.Execute(() =>
            {
                float turns = (Time.realtimeSinceStartup - start) * 1000f / AnimationConfig.StatusSpinTurn;
                icon.style.rotate = new Rotate(new Angle(turns % 1f * 360f, AngleUnit.Degree));
            }).Every(16);
        }

        void StopSpinner()
        {
            spin?.Pause();
            spin = null;
            icon.style.rotate = StyleKeyword.Null;
        }

        void DrawIcon(MeshGenerationContext mgc)
        {
            var r = icon.contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (s <= 0) return;
            var p = mgc.painter2D;
            var c = r.center;
            switch (Checker.State)
            {
                case UsernameState.Available:
                    Disc(p, c, s * 0.5f, AnimationConfig.Success);
                    Stroke(p, s, c + new Vector2(-s * 0.22f, 0), c + new Vector2(-s * 0.05f, s * 0.17f), c + new Vector2(s * 0.24f, -s * 0.16f));
                    break;
                case UsernameState.Invalid:
                case UsernameState.Taken:
                case UsernameState.NotAllowed:
                    Disc(p, c, s * 0.5f, AnimationConfig.Error);
                    Stroke(p, s, c + new Vector2(-s * 0.17f, -s * 0.17f), c + new Vector2(s * 0.17f, s * 0.17f));
                    Stroke(p, s, c + new Vector2(s * 0.17f, -s * 0.17f), c + new Vector2(-s * 0.17f, s * 0.17f));
                    break;
                case UsernameState.Checking:   // a small spinner: a faint ring with an orange arc that turns
                    Ring(p, c, s * 0.38f, s * 0.14f, new Color(AnimationConfig.BrandOrange.r, AnimationConfig.BrandOrange.g, AnimationConfig.BrandOrange.b, 0.2f), 0f, 360f);
                    Ring(p, c, s * 0.38f, s * 0.14f, AnimationConfig.BrandOrange, -90f, 180f);
                    break;
                default:
                    Disc(p, c, s * 0.3f, AnimationConfig.TextSecondary);
                    break;
            }
        }

        static void Disc(Painter2D p, Vector2 c, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(c, radius, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
            p.ClosePath();
            p.Fill();
        }

        static void Ring(Painter2D p, Vector2 c, float radius, float width, Color color, float from, float to)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(c, radius, new Angle(from, AngleUnit.Degree), new Angle(to, AngleUnit.Degree));
            p.Stroke();
        }

        static void Stroke(Painter2D p, float s, params Vector2[] points)
        {
            p.strokeColor = AnimationConfig.Surface;
            p.lineWidth = s * 0.12f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) p.LineTo(points[i]);
            p.Stroke();
        }
    }
}
