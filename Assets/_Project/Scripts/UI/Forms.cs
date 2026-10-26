using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    public enum FieldKind { Text, Email, Password, Phone, Number }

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
                case FieldKind.Phone: edit.keyboardType = TouchScreenKeyboardType.PhonePad; edit.maxLength = 20; break;
                case FieldKind.Number: edit.keyboardType = TouchScreenKeyboardType.NumberPad; edit.maxLength = 4; break;
                case FieldKind.Password:
                    edit.keyboardType = TouchScreenKeyboardType.Default;
                    edit.isPassword = true;
                    edit.maxLength = AuthValidation.PasswordMax;
                    field.AddToClassList("input--password");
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

    /// <summary>The show/hide eye inside a password field.</summary>
    public static class PasswordEye
    {
        public static void Attach(TextField field)
        {
            var input = field.Q(className: "unity-base-text-field__input");
            if (input == null || input.Q(className: "input__eye") != null) return;
            var eye = new Button { focusable = false };
            eye.AddToClassList("input__eye");
            var icon = new ArtElement("eye", 0);
            icon.AddToClassList("input__eye-icon");
            eye.Add(icon);
            eye.clicked += () =>
            {
                bool hidden = !field.textEdition.isPassword;
                field.textEdition.isPassword = hidden;
                icon.EnableInClassList("input__eye-icon--shown", !hidden);
                icon.MarkDirtyRepaint();
            };
            input.Add(eye);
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
    /// Six code boxes over one invisible numeric TextField: typing fills the boxes one after another, paste works
    /// ("123456", "123 456", "Code: 123456"), Backspace goes back. Raises <see cref="Completed"/> when 6 digits are in.
    /// UXML: &lt;ui:VisualElement name="code" class="code-input"&gt; with six .code-box Labels and a TextField
    /// class="code-input__field".
    /// </summary>
    public sealed class CodeInput
    {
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
            SoftKeyboard.Configure(field);
            field.textEdition.keyboardType = TouchScreenKeyboardType.NumberPad;
            field.textEdition.maxLength = 32;   // room for a pasted sentence; cleaned to 6 digits
            field.textEdition.autoCorrection = false;
            field.RegisterValueChangedCallback(e =>
            {
                var clean = AuthValidation.CleanCode(e.newValue);
                if (clean != e.newValue) field.SetValueWithoutNotify(clean);
                Render();
                Changed?.Invoke();
                if (clean.Length == AuthValidation.CodeLength) Completed?.Invoke(clean);
            });
            field.RegisterCallback<FocusInEvent>(_ => Render());
            field.RegisterCallback<FocusOutEvent>(_ => Render());
            Render();
        }

        public string Value => field.value ?? "";
        public void Focus() => SoftKeyboard.FocusIfShown(field);

        public void Clear()
        {
            field.SetValueWithoutNotify("");
            Render();
        }

        public void SetError(bool error) => Root.EnableInClassList("code-input--error", error);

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
    /// Loading state for a button: a small breathing diya replaces the label and taps are ignored until done
    /// (no double submit). using (BusyButton.Show(button)) { await … }
    /// </summary>
    public static class BusyButton
    {
        public const string BusyClass = "btn--busy";

        public static IDisposable Show(Button button)
        {
            button.AddToClassList(BusyClass);
            button.pickingMode = PickingMode.Ignore;
            var diya = new ArtElement("diya", 0);
            diya.AddToClassList("btn__busy");
            button.Add(diya);
            var breathing = Motion.Breathe(diya, scale: 1.12f, minOpacity: 0.7f, periodMs: 1600);
            return new Done(() =>
            {
                breathing.Dispose();
                diya.RemoveFromHierarchy();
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
    /// Keeps the focused text field visible above the on-screen keyboard: while a field inside the ScrollView has
    /// focus, the content gets bottom padding the height of the keyboard and is scrolled so the field sits in the
    /// upper part of the visible area. Applied by the auth screens to their ScrollView.
    /// </summary>
    public static class KeyboardAvoider
    {
        const float FallbackKeyboardShare = 0.42f;   // when the OS does not report the keyboard height

        public static void Attach(ScrollView scroll)
        {
            var content = scroll.contentContainer;
            IVisualElementScheduledItem release = null;

            scroll.RegisterCallback<FocusInEvent>(e =>
            {
                if (!(e.target is VisualElement target) || target.GetFirstAncestorOfType<TextField>() == null && !(target is TextField)) return;
                release?.Pause();
                var field = target as TextField ?? target.GetFirstAncestorOfType<TextField>();
                // Wait for the keyboard to open (it animates in), then make room and scroll.
                scroll.schedule.Execute(() => Reveal(scroll, content, field)).ExecuteLater(250);
            }, TrickleDown.TrickleDown);

            scroll.RegisterCallback<FocusOutEvent>(_ =>
            {
                release ??= scroll.schedule.Execute(() =>
                {
                    if (TouchScreenKeyboard.visible) return;
                    content.style.paddingBottom = StyleKeyword.Null;
                });
                release.ExecuteLater(300);
            }, TrickleDown.TrickleDown);
        }

        static void Reveal(ScrollView scroll, VisualElement content, VisualElement field)
        {
            var panelRoot = scroll.panel?.visualTree;
            if (panelRoot == null || field.panel == null) return;
            float panelHeight = panelRoot.layout.height;
            float pxToPanel = Screen.height > 0 ? panelHeight / Screen.height : 1f;
            float keyboard = TouchScreenKeyboard.area.height * pxToPanel;
            if (keyboard <= 1f) keyboard = Application.isMobilePlatform ? panelHeight * FallbackKeyboardShare : 0f;
            content.style.paddingBottom = keyboard;

            // Put the field about a third of the way down the part of the viewport that the keyboard leaves free.
            float visible = Mathf.Max(80f, scroll.contentViewport.layout.height - keyboard);
            float fieldTop = field.ChangeCoordinatesTo(content, Vector2.zero).y;
            float target = Mathf.Max(0f, fieldTop - visible * 0.3f);
            scroll.scrollOffset = new Vector2(0, target);
        }
    }
}
