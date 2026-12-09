using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    public enum FieldKind { Text, Email, Password, Phone, Number, Identifier }

    /// <summary>
    /// A themed text field (TextField class="input") with its error label below (a Label named "&lt;field&gt;-error",
    /// class="input__error"). Sets the mobile keyboard for the kind of field, "Next" moves to the following field,
    /// and errors are shown only once the user has left the field (or pressed the submit button).
    /// </summary>
    public sealed class FormField
    {
        public TextField Field { get; }
        readonly Label error;
        readonly Func<string, string> validate;
        string serverErrorKey;

        /// <summary>True once the user left the field or tried to submit: from then on errors show live.</summary>
        public bool Touched { get; private set; }

        /// <summary>The field "Next" moves to (null: the keyboard's Enter runs <see cref="Submit"/>).</summary>
        public FormField Next { get; set; }
        public Action Submit { get; set; }
        public event Action Changed;

        public FormField(VisualElement root, string name, FieldKind kind, Func<string, string> validate = null)
        {
            Field = root.Q<TextField>(name) ?? throw new InvalidOperationException($"TextField '{name}' not found.");
            error = root.Q<Label>(name + "-error");
            this.validate = validate;
            Configure(Field, kind);

            Field.RegisterValueChangedCallback(_ =>
            {
                serverErrorKey = null;   // typing clears a server message for this field
                Refresh();
                Changed?.Invoke();
            });
            Field.RegisterCallback<FocusOutEvent>(_ =>
            {
                if (!string.IsNullOrEmpty(Field.value)) Touched = true;
                Refresh();
            });
            Field.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                MoveOn();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            Field.RegisterCallback<NavigationSubmitEvent>(_ => MoveOn());
            if (kind == FieldKind.Password) PasswordEye.Attach(Field);
            Refresh();   // error label hidden until there is something to say
        }

        public static void Configure(TextField field, FieldKind kind)
        {
            SoftKeyboard.Configure(field);   // no Unity mobile input box (the one shared helper)
            var edit = field.textEdition;
            edit.autoCorrection = kind == FieldKind.Text;
            switch (kind)
            {
                case FieldKind.Email: edit.keyboardType = TouchScreenKeyboardType.EmailAddress; edit.maxLength = 254; break;
                // Login: an email or a username, so the normal keyboard (no autocorrect, no email-only keyboard).
                case FieldKind.Identifier: edit.keyboardType = TouchScreenKeyboardType.Default; edit.maxLength = AuthValidation.IdentifierMax; break;
                case FieldKind.Phone: edit.keyboardType = TouchScreenKeyboardType.PhonePad; edit.maxLength = 20; break;
                case FieldKind.Number: edit.keyboardType = TouchScreenKeyboardType.NumberPad; edit.maxLength = 4; break;
                case FieldKind.Password:
                    edit.keyboardType = TouchScreenKeyboardType.Default;
                    edit.isPassword = true;
                    edit.maxLength = AuthValidation.PasswordMax;
                    field.AddToClassList(TextEditing.PasswordClass);   // stays a password field while revealed (no Copy)
                    break;
                default: edit.keyboardType = TouchScreenKeyboardType.Default; break;
            }
        }

        void MoveOn()
        {
            Touched = true;
            Refresh();
            if (Next != null) SoftKeyboard.FocusIfShown(Next.Field);
            else Submit?.Invoke();
        }

        public string Value => Field.value ?? "";
        public string Trimmed => Value.Trim();
        public bool IsValid => validate == null || validate(Value) == null;

        /// <summary>Show errors from now on (called when the user presses the form's button).</summary>
        public void Touch()
        {
            Touched = true;
            Refresh();
        }

        /// <summary>A message from the server for this field (e.g. "An account with this email already exists").</summary>
        public void ShowServerError(string key)
        {
            serverErrorKey = key;
            Touched = true;
            Refresh();
        }

        public void Refresh()
        {
            string key = serverErrorKey ?? (Touched ? validate?.Invoke(Value) : null);
            bool show = key != null;
            Field.EnableInClassList("input--error", show);
            if (error == null) return;
            error.text = show ? Loc.Get(key) : "";
            error.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetValue(string value) => Field.SetValueWithoutNotify(value ?? "");
    }

    /// <summary>
    /// The show/hide eye inside every password field (FieldKind.Password): an eye while the password is hidden (tap to
    /// show), an eye with a slash while it is shown (tap to hide). Icon 24 dp (navy-grey on light fields, light on
    /// navy), tap area 44 dp. Showing the password never makes Copy available (TextEditing.IsPassword).
    /// The eye is a child of the TextField laid over the right end of its input box, not a child of Unity's input
    /// element: Unity clips that element to its content box (the eye sat in its right padding: tappable but never
    /// drawn) and clears its children when it rebuilds the single-line text (SetSingleLine).
    /// A tap toggles once, on the press (a second pointer stream within <see cref="RepeatGuardMs"/> is ignored: that
    /// showed the password and hid it again, a "blink"), never moves focus (the keyboard stays open, or stays closed),
    /// and puts the cursor at the end. The two icons are stacked and only their visibility changes.
    /// </summary>
    public static class PasswordEye
    {
        public const string ClassName = "input__eye";
        public const string IconClass = "input__eye-icon";
        public const string ShownClass = "input__eye--shown";   // on the field's eye while the password is shown
        public const int RepeatGuardMs = 250;   // one tap delivered twice (touch + simulated pointer) toggles once
        const float RightInset = 4f;   // px between the eye's tap area and the box's right edge

        /// <summary>True for the eye or anything in it (TextEditing ignores taps on it).</summary>
        public static bool Owns(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e.ClassListContains(ClassName)) return true;
            return false;
        }

        public static bool IsShown(TextField field) => !field.textEdition.isPassword;

        /// <summary>A tap on the eye toggles once: a second press within <see cref="RepeatGuardMs"/> is the same tap.</summary>
        public static bool AcceptTap(ref long lastTapMs, long nowMs)
        {
            if (lastTapMs != long.MinValue && nowMs - lastTapMs < RepeatGuardMs) return false;
            lastTapMs = nowMs;
            return true;
        }

        public static void Attach(TextField field)
        {
            var input = field.Q(className: "unity-base-text-field__input");
            if (input == null || field.Q(className: ClassName) != null) return;
            var eye = new VisualElement { name = "password-eye", pickingMode = PickingMode.Position };
            eye.AddToClassList(ClassName);
            // Both icons are drawn once and stacked; a toggle only flips their visibility (no layout, no redraw: no blink).
            var show = new ArtElement("eye", 0);
            show.AddToClassList(IconClass);
            var hide = new ArtElement("eye-off", 0);
            hide.AddToClassList(IconClass);
            eye.Add(show);
            eye.Add(hide);
            field.hierarchy.Add(eye);
            ShowIcon(eye, show, hide, IsShown(field));
            eye.style.visibility = Visibility.Hidden;   // until it sits over the box (no jump on the first frame)

            // Over the input box, whatever the label above it or the box's height (Gujarati, error state).
            void Place()
            {
                var box = input.layout;
                if (float.IsNaN(box.height) || box.height <= 0) return;
                eye.style.top = box.y;
                eye.style.height = box.height;
                eye.style.right = Mathf.Max(0f, field.layout.width - box.xMax) + RightInset;
                eye.style.visibility = StyleKeyword.Null;
            }
            input.RegisterCallback<GeometryChangedEvent>(_ => Place());
            field.RegisterCallback<GeometryChangedEvent>(_ => Place());

            // Toggles on the press, not the release: on phones the release can be lost when the keyboard or the
            // screen moves under the finger (Samsung phone test, Oct 2026), and the press gives instant feedback.
            long lastTap = long.MinValue;
            eye.RegisterCallback<PointerDownEvent>(e =>
            {
                eye.focusController?.IgnoreEvent(e);   // focus stays where it is: no blur, no keyboard close/open
                eye.CapturePointer(e.pointerId);       // the release and moves never reach the text under it
                e.StopPropagation();
                if (AcceptTap(ref lastTap, (long)(Time.realtimeSinceStartupAsDouble * 1000.0))) Toggle(field, eye, show, hide);
            });
            eye.RegisterCallback<PointerUpEvent>(e =>
            {
                if (eye.HasPointerCapture(e.pointerId)) eye.ReleasePointer(e.pointerId);
                e.StopPropagation();
            });
            eye.RegisterCallback<PointerMoveEvent>(e => e.StopPropagation());
        }

        /// <summary>Shows or hides the password: the text is redrawn in the same frame, the cursor goes to the end.</summary>
        public static void Toggle(TextField field)
        {
            var eye = field.Q(className: ClassName);
            if (eye == null) return;
            Toggle(field, eye, eye.Q(className: "art--eye"), eye.Q(className: "art--eye-off"));
        }

        static void Toggle(TextField field, VisualElement eye, VisualElement show, VisualElement hide)
        {
            bool shown = !IsShown(field);
            field.textEdition.isPassword = !shown;
            ShowIcon(eye, show, hide, shown);
            field.Q<TextElement>(className: "unity-text-element--inner-input-field-component")?.MarkDirtyRepaint();
            TextEditing.MoveToEnd(field);   // cursor after the text, on screen and on the keyboard
        }

        static void ShowIcon(VisualElement eye, VisualElement show, VisualElement hide, bool shown)
        {
            eye.EnableInClassList(ShownClass, shown);
            // The visible one inherits (so it stays hidden while the eye itself waits for its place).
            show.style.visibility = shown ? new StyleEnum<Visibility>(Visibility.Hidden) : StyleKeyword.Null;
            hide.style.visibility = shown ? StyleKeyword.Null : new StyleEnum<Visibility>(Visibility.Hidden);
        }
    }

    /// <summary>The themed switch (Button class="switch-row" with a label and .switch &gt; .switch__knob). Never Unity's Toggle.</summary>
    public sealed class SwitchControl
    {
        public const string OnClass = "switch-row--on";
        public Button Button { get; }
        public bool Value { get; private set; }
        public event Action<bool> Changed;

        public SwitchControl(VisualElement root, string name, bool initial = false)
        {
            Button = root.Q<Button>(name) ?? throw new InvalidOperationException($"Switch '{name}' not found.");
            Set(initial, notify: false);
            Button.clicked += () => Set(!Value);
        }

        public void Set(bool value, bool notify = true)
        {
            Value = value;
            Button.EnableInClassList(OnClass, value);
            if (notify) Changed?.Invoke(value);
        }
    }

    /// <summary>
    /// Six code boxes over one invisible numeric TextField: typing fills the boxes one after another, Backspace goes
    /// back. Paste (16 Nov 2026): a long press on any box (TextEditMenu → <see cref="Paste"/>), the keyboard's
    /// clipboard suggestion or a code suggestion: the code is taken out of the text ("Your code is 573049"), fills
    /// the boxes from the first one and is sent like typing the 6th digit. Raises <see cref="Completed"/> when 6
    /// digits are in. UXML: &lt;ui:VisualElement name="code" class="code-input"&gt; with six .code-box Labels and a
    /// TextField class="code-input__field".
    /// </summary>
    public sealed class CodeInput
    {
        public const string FieldClass = "code-input__field";
        public const int PasteMaxLength = 256;   // a whole pasted email/SMS line still reaches the code in it

        /// <summary>
        /// The long-press Paste in a code field: the boxes get the code in <paramref name="pasted"/> (from the first
        /// box, whatever was typed before). False for other fields (they paste at the cursor as usual).
        /// </summary>
        public static bool Paste(TextField field, string pasted)
        {
            if (field == null || !field.ClassListContains(FieldClass)) return false;
            var code = AuthValidation.ExtractCode(pasted);
            if (code.Length == 0 || field.isReadOnly) return true;   // no digits, or the code is being checked
            if (Inputs.TryGetValue(field, out var input))
            {
                // Handled directly, not through the change event: a change event is not sent when the value is the same
                // (the same 6 digits pasted again after a failed check) or when the field is not on a panel, and then
                // the code would fill the boxes without being sent.
                TextEditing.SetTextWithoutNotify(field, code, code.Length);
                input.Apply(code);   // boxes, Changed, auto-submit at 6 digits: exactly like typing the 6th digit
            }
            else TextEditing.SetText(field, code, code.Length);
            return true;
        }

        /// <summary>The CodeInput of each code field (for <see cref="Paste"/>; weak, so a closed screen is not kept).</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextField, CodeInput> Inputs =
            new System.Runtime.CompilerServices.ConditionalWeakTable<TextField, CodeInput>();

        public VisualElement Root { get; }
        readonly TextField field;
        readonly List<Label> boxes = new List<Label>();
        public event Action<string> Completed;
        public event Action Changed;

        public CodeInput(VisualElement root, string name)
        {
            Root = root.Q(name) ?? throw new InvalidOperationException($"Code input '{name}' not found.");
            field = Root.Q<TextField>(className: "code-input__field");
            Root.Query<Label>(className: "code-box").ForEach(boxes.Add);
            field.AddToClassList(FieldClass);
            SoftKeyboard.Configure(field);
            // Numeric keys; on iOS the keyboard also offers the code from Mail/Messages (Unity's one-time-code type).
            // UI Toolkit has no way to set Android's autofill hint, so Android gets the numeric keyboard + paste.
            field.textEdition.keyboardType = TouchScreenKeyboardType.OneTimeCode;
            field.textEdition.maxLength = PasteMaxLength;   // room for a whole pasted message; cleaned to 6 digits
            field.textEdition.autoCorrection = false;
            field.RegisterValueChangedCallback(e =>
            {
                // Paste ("Your code is 573049"), the keyboard's clipboard suggestion or typing: see CodeAfterEdit.
                var clean = AuthValidation.CodeAfterEdit(e.previousValue, e.newValue);
                if (clean != e.newValue)
                {
                    field.SetValueWithoutNotify(clean);
                    TextEditing.MoveToEnd(field);   // cursor after the last digit, on screen and on the keyboard
                }
                Apply(clean);
            });
            field.RegisterCallback<FocusInEvent>(_ => Render());
            field.RegisterCallback<FocusOutEvent>(_ => Render());
            Inputs.Remove(field);
            Inputs.Add(field, this);
            Render();
        }

        /// <summary>The field now holds <paramref name="clean"/>: boxes, Changed, and the auto-submit at 6 digits.</summary>
        void Apply(string clean)
        {
            Render();
            Changed?.Invoke();
            if (clean.Length == AuthValidation.CodeLength) Completed?.Invoke(clean);   // auto-submit
        }

        public string Value => field.value ?? "";
        public void Focus() => SoftKeyboard.FocusIfShown(field);

        public void Clear()
        {
            field.SetValueWithoutNotify("");
            Render();
        }

        public void SetError(bool error) => Root.EnableInClassList("code-input--error", error);

        /// <summary>While the code is being checked: no typing or pasting (the keyboard stays where it is).</summary>
        public void SetBusy(bool busy) => field.isReadOnly = busy;

        void Render()
        {
            var v = Value;
            bool focused = field.focusController?.focusedElement == field;
            for (int i = 0; i < boxes.Count; i++)
            {
                boxes[i].text = i < v.Length ? v[i].ToString() : "";
                boxes[i].EnableInClassList("code-box--active", focused && i == Math.Min(v.Length, boxes.Count - 1));
                boxes[i].EnableInClassList("code-box--filled", i < v.Length);
            }
        }
    }

    /// <summary>
    /// Loading state for a button: the small breathing Spark (in a navy badge, so it shows on the orange button)
    /// replaces the label and taps are ignored until done (no double submit). using (BusyButton.Show(button)) { await … }
    /// </summary>
    public static class BusyButton
    {
        public const string BusyClass = "btn--busy";

        public static IDisposable Show(Button button)
        {
            button.AddToClassList(BusyClass);
            button.pickingMode = PickingMode.Ignore;
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("spark-badge");
            badge.AddToClassList("spark-badge--small");
            badge.AddToClassList("btn__busy");
            var spark = new ArtElement("spark", 0);
            spark.AddToClassList("spark-badge__art");
            badge.Add(spark);
            button.Add(badge);
            var breathing = Motion.Breathe(badge, scale: 1.12f, minOpacity: 0.7f, periodMs: 1600);
            return new Done(() =>
            {
                breathing.Dispose();
                badge.RemoveFromHierarchy();
                button.RemoveFromClassList(BusyClass);
                button.pickingMode = PickingMode.Position;
            });
        }

        public static bool IsBusy(Button button) => button.ClassListContains(BusyClass);

        sealed class Done : IDisposable
        {
            Action action;
            public Done(Action action) { this.action = action; }
            public void Dispose() { action?.Invoke(); action = null; }
        }
    }

    /// <summary>
    /// "Continue →" / "Let's start →" (client, 3 Nov 2026). Noto Sans has no arrow glyph, so the arrow is the art slot
    /// "arrow" (white, <see cref="Size"/> dp) placed <see cref="Gap"/> dp right of the centred label; the button gets
    /// that much extra right padding, so label + arrow are centred together. UXML: class="btn btn--arrow" (attached by
    /// Decorations). The label stays a normal localized button text (TextFit, LocBinder, BusyButton all unchanged).
    /// </summary>
    public static class ButtonArrow
    {
        public const string ClassName = "btn--arrow";
        public const string ArrowClass = "btn__arrow";
        public const float Size = 20f, Gap = 8f;

        /// <summary>Left edge of the arrow: just after the label, which is centred in the content box.</summary>
        public static float ArrowLeft(float contentLeft, float contentWidth, float textWidth) =>
            contentLeft + (contentWidth + Math.Min(textWidth, contentWidth)) / 2f + Gap;

        public static void Attach(Button button)
        {
            if (button.Q(className: ArrowClass) != null) return;
            var arrow = new ArtElement("arrow", Size) { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList(ArrowClass);
            button.Add(arrow);
            void Place()
            {
                var basePadding = button.resolvedStyle.paddingLeft;
                if (float.IsNaN(basePadding)) return;
                button.style.paddingRight = basePadding + Size + Gap;
                var r = button.contentRect;
                if (r.width <= 0 || float.IsNaN(r.width)) return;
                var text = button.MeasureTextSize(button.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                arrow.style.left = ArrowLeft(r.x, r.width, text.x);
            }
            void Later() => button.schedule.Execute(Place);
            button.RegisterCallback<GeometryChangedEvent>(_ => Place());
            button.RegisterCallback<AttachToPanelEvent>(_ => { Loc.LanguageChanged -= Later; Loc.LanguageChanged += Later; Later(); });
            button.RegisterCallback<DetachFromPanelEvent>(_ => Loc.LanguageChanged -= Later);
            if (button.panel != null) { Loc.LanguageChanged += Later; Later(); }
        }
    }

    /// <summary>
    /// Keeps the focused text field visible above the on-screen keyboard: while a field inside the ScrollView has
    /// focus, the content gets bottom padding for the part of the screen the keyboard covers, decorative hero art
    /// steps aside (<see cref="OpenClass"/>, Theme.uss) and the view scrolls only as far as needed to show the field
    /// (<see cref="ScrollTarget"/>), so the screen title stays in view whenever the field fits below it
    /// (Part 8 phone test: Change password's title was cut off). Applied by the form screens to their ScrollView.
    /// </summary>
    public static class KeyboardAvoider
    {
        public const string OpenClass = "keyboard-open";
        const float FallbackKeyboardShare = 0.42f;   // when the OS does not report the keyboard height
        const float Margin = 16f;                    // space kept above and below the field

        /// <param name="keepInView">Optional: the last element that must stay visible above the keyboard together with
        /// the focused field (Verify email: the code boxes, the resend text and "Change email" below them).</param>
        public static void Attach(ScrollView scroll, VisualElement keepInView = null)
        {
            var content = scroll.contentContainer;
            IVisualElementScheduledItem release = null;

            scroll.RegisterCallback<FocusInEvent>(e =>
            {
                var target = e.target as VisualElement;
                var field = target as TextField ?? target?.GetFirstAncestorOfType<TextField>();
                if (field == null) return;
                release?.Pause();
                scroll.AddToClassList(OpenClass);
                // Wait for the keyboard to open (it animates in), then make room and scroll.
                scroll.schedule.Execute(() => Reveal(scroll, content, field, keepInView)).ExecuteLater(250);
            }, TrickleDown.TrickleDown);

            scroll.RegisterCallback<FocusOutEvent>(_ =>
            {
                release ??= scroll.schedule.Execute(() =>
                {
                    if (SoftKeyboard.FocusedTextInput(scroll) != null) return;   // focus moved to the next field
                    content.style.paddingBottom = StyleKeyword.Null;
                    scroll.RemoveFromClassList(OpenClass);
                });
                release.ExecuteLater(300);
            }, TrickleDown.TrickleDown);
        }

        static void Reveal(ScrollView scroll, VisualElement content, TextField field, VisualElement keepInView)
        {
            var panelRoot = scroll.panel?.visualTree;
            if (panelRoot == null || field.panel == null) return;
            // The viewport already ends above the navigation bar (safe area): pad only for the rest of the keyboard.
            float safeBottom = SafeArea.ComputeInsets(SafeArea.Current, new Vector2(Screen.width, Screen.height), panelRoot.layout.size).Bottom;
            float covered = Mathf.Max(0f, KeyboardHeight(panelRoot) - safeBottom);
            content.style.paddingBottom = covered;
            // One frame later the padding (and the hidden hero art) are laid out, so the scroll range is right.
            scroll.schedule.Execute(() =>
            {
                if (field.panel == null) return;
                float visible = Mathf.Max(80f, scroll.contentViewport.layout.height - covered);
                float top = field.ChangeCoordinatesTo(content, Vector2.zero).y;
                float bottom = top + field.layout.height;
                var error = field.parent?.Q<Label>(field.name + "-error");   // keep a shown error line in view too
                if (error != null && error.resolvedStyle.display == DisplayStyle.Flex)
                    bottom = Mathf.Max(bottom, error.ChangeCoordinatesTo(content, Vector2.zero).y + error.layout.height);
                if (keepInView != null && keepInView.panel != null && keepInView.resolvedStyle.display == DisplayStyle.Flex)
                    bottom = Mathf.Max(bottom, keepInView.ChangeCoordinatesTo(content, Vector2.zero).y + keepInView.layout.height);
                scroll.scrollOffset = new Vector2(0, ScrollTarget(scroll.scrollOffset.y, top, bottom, visible, Margin));
            });
        }

        static float KeyboardHeight(VisualElement panelRoot)
        {
            float px = SystemInsets.Keyboard;                  // Android reports it exactly
            if (px <= 1f) px = TouchScreenKeyboard.area.height;  // iOS
            if (px > 1f) return SafeArea.ToPanel(panelRoot, px);
            return Application.isMobilePlatform ? panelRoot.layout.height * FallbackKeyboardShare : 0f;
        }

        /// <summary>
        /// The scroll offset that shows a field spanning [top, bottom] (content coordinates) in a viewport of
        /// <paramref name="visible"/> height above the keyboard, moving as little as possible from
        /// <paramref name="current"/>: no move when it is already in view; a field taller than the view shows its top.
        /// </summary>
        public static float ScrollTarget(float current, float top, float bottom, float visible, float margin)
        {
            float lowest = bottom + margin - visible;   // smallest offset that shows the field's bottom
            float highest = top - margin;               // largest offset that still shows its top
            if (current >= lowest && current <= highest) return current;
            return Mathf.Max(0f, current < lowest ? Mathf.Min(lowest, highest) : highest);
        }
    }
}
