using System;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Pure text rules behind <see cref="TextEditing"/> (EditMode tests in TextEditingTests).
    /// </summary>
    public static class TextEditRules
    {
        /// <summary>
        /// <paramref name="text"/> with [start, end) replaced by <paramref name="insert"/>, cut so the result is at
        /// most <paramref name="maxLength"/> long (≤ 0: no limit). <paramref name="caret"/> = just after the insert.
        /// </summary>
        public static string Replace(string text, int start, int end, string insert, int maxLength, out int caret)
        {
            text ??= "";
            insert ??= "";
            Order(ref start, ref end, text.Length);
            if (maxLength > 0)
            {
                int room = Math.Max(0, maxLength - (text.Length - (end - start)));
                if (insert.Length > room) insert = insert.Substring(0, room);
            }
            caret = start + insert.Length;
            return text.Substring(0, start) + insert + text.Substring(end);
        }

        /// <summary>
        /// The keyboard changed <paramref name="before"/> into <paramref name="after"/> at its own cursor, without
        /// knowing that [selStart, selEnd) was selected on screen (Part 8 phone test: select all + Backspace in a
        /// password field removed one letter, not the selection). Returns what the user meant: the selection replaced
        /// by what was typed (or removed, for Backspace). Null when there is nothing to fix.
        /// </summary>
        public static string ApplyToSelection(string before, int selStart, int selEnd, string after, int maxLength, out int caret)
        {
            caret = 0;
            before ??= "";
            after ??= "";
            Order(ref selStart, ref selEnd, before.Length);
            if (selStart == selEnd || before == after) return null;

            // What the keyboard typed: the part of `after` between the common prefix and suffix.
            int max = Math.Min(before.Length, after.Length);
            int prefix = 0;
            while (prefix < max && before[prefix] == after[prefix]) prefix++;
            int suffix = 0;
            while (suffix < max - prefix && before[before.Length - 1 - suffix] == after[after.Length - 1 - suffix]) suffix++;
            string typed = after.Substring(prefix, after.Length - prefix - suffix);
            return Replace(before, selStart, selEnd, typed, maxLength, out caret);
        }

        /// <summary>
        /// True if the keyboard's edit replaced exactly the selection [selStart, selEnd): what is left and right of the
        /// selection is unchanged (after = before[..selStart] + typed + before[selEnd..]).
        /// </summary>
        public static bool HonoursSelection(string before, int selStart, int selEnd, string after)
        {
            before ??= "";
            after ??= "";
            Order(ref selStart, ref selEnd, before.Length);
            int right = before.Length - selEnd;
            return after.Length >= selStart + right
                   && string.CompareOrdinal(after, 0, before, 0, selStart) == 0
                   && string.CompareOrdinal(after, after.Length - right, before, selEnd, right) == 0;
        }

        /// <summary>
        /// The keyboard changed <paramref name="before"/> into <paramref name="after"/> while [selStart, selEnd) was
        /// selected on screen. Returns the text the user meant, or null when the keyboard got it right. Wrong are: an
        /// edit outside the selection (e.g. Samsung Keyboard's Backspace deleting the letter before the selection,
        /// even when it was told about the selection), and any edit by a keyboard that did not know the selection.
        /// </summary>
        public static string FixKeyboardEdit(string before, int selStart, int selEnd, string after, bool keyboardKnewSelection,
            int maxLength, out int caret) =>
            FixKeyboardEdit(before, selStart, selEnd, after, keyboardKnewSelection, false, maxLength, out caret);

        /// <param name="deleteKey">Backspace / Delete was just pressed: the edit was a deletion, so the result is the
        /// text without the selection. This settles the one case the text alone cannot: with the whole text selected,
        /// "Radha" → "Radh" looks like the selection replaced by "Radh", but it was Backspace at the keyboard's own
        /// cursor (Samsung Keyboard in email and password fields).</param>
        public static string FixKeyboardEdit(string before, int selStart, int selEnd, string after, bool keyboardKnewSelection,
            bool deleteKey, int maxLength, out int caret)
        {
            caret = 0;
            if (selStart == selEnd || before == after) return null;
            if (deleteKey && (after ?? "").Length < (before ?? "").Length)
            {
                var deleted = Replace(before, selStart, selEnd, "", 0, out caret);
                return deleted == after ? null : deleted;
            }
            if (keyboardKnewSelection && HonoursSelection(before, selStart, selEnd, after)) return null;
            var meant = ApplyToSelection(before, selStart, selEnd, after, maxLength, out caret);
            return meant == after ? null : meant;
        }

        /// <summary>Backspace / Delete on a selection: the selection is removed. Null when nothing is selected.</summary>
        public static string DeleteSelection(string text, int selStart, int selEnd, out int caret)
        {
            caret = 0;
            if (selStart == selEnd) return null;
            return Replace(text, selStart, selEnd, "", 0, out caret);
        }

        /// <summary>The word around <paramref name="index"/> (letters between spaces), for a long press.</summary>
        public static void WordAt(string text, int index, out int start, out int end)
        {
            text ??= "";
            index = Mathf.Clamp(index, 0, text.Length);
            start = index;
            while (start > 0 && !char.IsWhiteSpace(text[start - 1])) start--;
            end = index;
            while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
            if (start == end && end < text.Length) end++;   // on a space: that space
        }

        /// <summary>Pasted text for a one-line field: line breaks and tabs become nothing (a copied email or password
        /// often ends with a line break).</summary>
        public static string CleanPaste(string text) =>
            string.IsNullOrEmpty(text) ? "" : text.Replace("\r", "").Replace("\n", "").Replace("\t", "");

        static void Order(ref int start, ref int end, int length)
        {
            if (start > end) (start, end) = (end, start);
            start = Mathf.Clamp(start, 0, length);
            end = Mathf.Clamp(end, 0, length);
        }
    }

    /// <summary>
    /// Phone-friendly editing for every TextField (CLAUDE.md "Text fields"; attached by SoftKeyboard.Configure, the one
    /// set-up for every field):
    /// - the placeholder hides as soon as the field is focused (no "|you@example.com");
    /// - focusing puts the cursor at the end of the text (never "select all" on focus or on tap);
    /// - a selection made on screen (double tap, long press, Select all) is handed to the Android/iOS keyboard, so
    ///   Backspace or a typed letter replaces the whole selection; if a keyboard still edits at its own cursor, the
    ///   edit is applied to the selection instead (<see cref="TextEditRules.ApplyToSelection"/>);
    /// - a long press opens <see cref="TextEditMenu"/>: Select all, Copy (never in password fields), Paste.
    /// Unity 6.3 background: UI Toolkit copies the keyboard's selection into the field every 100 ms but never the
    /// other way, and its default select-all-on-tap left a blue selection the keyboard did not know about.
    /// </summary>
    public static class TextEditing
    {
        public const int LongPressMs = 500;
        const float TapSlop = 12f;

        /// <summary>Marks a field these rules are attached to (TextEditingTests: every TextField has it).</summary>
        public const string AttachedClass = "text-editing";

        public static void Attach(TextField field)
        {
            if (field.ClassListContains(AttachedClass)) return;
            field.AddToClassList(AttachedClass);
            field.textEdition.hidePlaceholderOnFocus = true;
            var sel = field.textSelection;
            sel.selectAllOnFocus = false;
            sel.selectAllOnMouseUp = false;
            sel.doubleClickSelectsWord = true;
            sel.tripleClickSelectsLine = true;
            new Editor(field);
        }

        /// <summary>The field's selection as (start, end), start ≤ end.</summary>
        public static (int start, int end) Selection(TextField field)
        {
            var sel = field.textSelection;
            return (Mathf.Min(sel.cursorIndex, sel.selectIndex), Mathf.Max(sel.cursorIndex, sel.selectIndex));
        }

        /// <summary>Marks a password field (FormField, FieldKind.Password); it stays a password field while revealed.</summary>
        public const string PasswordClass = "input--password";

        /// <summary>
        /// A password field, hidden or revealed with the eye: never Copy, and a long press selects the whole text.
        /// (The eye turns textEdition.isPassword off while revealed, so that flag alone is not enough.)
        /// </summary>
        public static bool IsPassword(TextField field) => field.textEdition.isPassword || field.ClassListContains(PasswordClass);

        public static bool IsFocused(TextField field)
        {
            var focused = field.focusController?.focusedElement as VisualElement;
            return focused != null && (focused == field || field.Contains(focused));
        }

        /// <summary>Selects [start, end) on screen and on the keyboard.</summary>
        public static void Select(TextField field, int start, int end)
        {
            int n = field.value?.Length ?? 0;
            start = Mathf.Clamp(start, 0, n);
            end = Mathf.Clamp(end, 0, n);
            field.textSelection.selectIndex = start;
            field.textSelection.cursorIndex = end;
            PushToKeyboard(field, start, end);
        }

        public static void MoveToEnd(TextField field)
        {
            int n = field.value?.Length ?? 0;
            Select(field, n, n);
        }

        /// <summary>Replaces the selection with <paramref name="insert"/> (Paste), on screen and on the keyboard.</summary>
        public static void ReplaceSelection(TextField field, string insert)
        {
            var (start, end) = Selection(field);
            var text = TextEditRules.Replace(field.value, start, end, insert, field.textEdition.maxLength, out int caret);
            SetText(field, text, caret);
        }

        /// <summary>Sets the text (with a change event, so forms validate) and puts the cursor at <paramref name="caret"/>.</summary>
        internal static void SetText(TextField field, string text, int caret)
        {
            field.value = text;
            var keyboard = field.touchScreenKeyboard;
            if (keyboard != null && keyboard.active) keyboard.text = text;
            Select(field, caret, caret);
        }

        /// <summary>
        /// Like <see cref="SetText"/> but without a change event: for a control that handles the new text itself (the code
        /// boxes' Paste, <see cref="CodeInput.Paste"/>). The keyboard's copy follows, so it never writes the old text back.
        /// </summary>
        internal static void SetTextWithoutNotify(TextField field, string text, int caret)
        {
            field.SetValueWithoutNotify(text);
            var keyboard = field.touchScreenKeyboard;
            if (keyboard != null && keyboard.active) keyboard.text = text;
            Select(field, caret, caret);
        }

        static void PushToKeyboard(TextField field, int start, int end)
        {
            var keyboard = field.touchScreenKeyboard;
            if (keyboard == null || !keyboard.active || !keyboard.canSetSelection) return;
            int n = keyboard.text?.Length ?? 0;
            start = Mathf.Clamp(start, 0, n);
            end = Mathf.Clamp(end, 0, n);
            keyboard.selection = new RangeInt(start, end - start);
        }

        /// <summary>The per-field state: what the user saw before the keyboard's last edit, taps and long presses.</summary>
        sealed class Editor
        {
            readonly TextField field;
            readonly IVisualElementScheduledItem watch, longPress;
            string seenText = "";
            int seenStart, seenEnd;
            bool keyboardHadSelection = true;
            bool tapFocusing, pointerDown, applying;
            Vector2 downAt;

            public Editor(TextField field)
            {
                this.field = field;
                watch = field.schedule.Execute(Remember).Every(0);
                watch.Pause();
                longPress = field.schedule.Execute(OnLongPress);
                longPress.Pause();

                field.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
                field.RegisterCallback<PointerMoveEvent>(e =>
                {
                    if (pointerDown && ((Vector2)e.position - downAt).sqrMagnitude > TapSlop * TapSlop) longPress.Pause();
                }, TrickleDown.TrickleDown);
                // Trickle-down: Unity's text element stops PointerUp from bubbling, and this must run before its
                // next keyboard poll reads the keyboard's (older) selection back into the field.
                field.RegisterCallback<PointerUpEvent>(e =>
                {
                    if (!PasswordEye.Owns(e.target as VisualElement)) OnPointerUp();   // the eye moves the cursor itself
                }, TrickleDown.TrickleDown);
                // A tap whose release never reaches the field (the keyboard opening and the screen moving, or a scroll
                // taking the finger) must not turn into a long press: that showed the Paste bubble on a simple tap.
                field.RegisterCallback<PointerCancelEvent>(_ => EndPress(), TrickleDown.TrickleDown);
                field.RegisterCallback<PointerCaptureOutEvent>(_ => EndPress());
                // Backspace / Delete reaching the field as a key (some keyboards and field types send it this way).
                field.RegisterCallback<KeyDownEvent>(e =>
                {
                    if (DeleteKeys.IsDelete(e.keyCode, e.character)) DeleteKeys.Mark();
                }, TrickleDown.TrickleDown);
                field.RegisterCallback<FocusInEvent>(_ => OnFocusIn());
                field.RegisterCallback<FocusOutEvent>(_ =>
                {
                    watch.Pause();
                    longPress.Pause();
                    tapFocusing = pointerDown = false;
                    TextEditMenu.HideFor(field);
                });
                field.RegisterValueChangedCallback(OnChanged);
            }

            void OnPointerDown(PointerDownEvent e)
            {
                if (PasswordEye.Owns(e.target as VisualElement)) return;   // the password eye: not a tap on the text
                pointerDown = true;
                downAt = e.position;
                if (!IsFocused(field)) tapFocusing = true;
                TextEditMenu.HideFor(field);
                longPress.ExecuteLater(LongPressMs);
            }

            void EndPress()
            {
                pointerDown = false;
                longPress.Pause();
            }

            void OnPointerUp()
            {
                EndPress();
                if (tapFocusing)
                {
                    tapFocusing = false;
                    MoveToEnd(field);   // the tap that focuses the field: cursor after the existing text
                }
                else
                {
                    var (start, end) = Selection(field);   // a tap, double tap or drag on the focused field
                    PushToKeyboard(field, start, end);
                }
                Remember();
            }

            void OnFocusIn()
            {
                watch.Resume();
                // Focus from code ("Next", FocusIfShown): cursor to the end once Unity has set up the field.
                // A tap does it on release instead (OnPointerUp), after Unity placed the cursor under the finger.
                if (!tapFocusing) field.schedule.Execute(() => { if (IsFocused(field) && !tapFocusing) MoveToEnd(field); });
            }

            void OnLongPress()
            {
                // Only while the finger really is still down (a lost release must not open the bubble).
                if (!pointerDown || !IsFocused(field) || !PointerStillPressed()) return;
                tapFocusing = false;   // the release keeps the selection
                var text = field.value ?? "";
                var (start, end) = Selection(field);
                if (start == end && text.Length > 0)
                {
                    if (IsPassword(field)) { start = 0; end = text.Length; }   // (hidden) letters: no words
                    else TextEditRules.WordAt(text, start, out start, out end);
                    Select(field, start, end);
                }
                TextEditMenu.Show(field);
            }

            /// <summary>Every frame while focused: the text and selection on screen, and whether the keyboard knows
            /// that selection (read before the keyboard's next edit arrives).</summary>
            void Remember()
            {
                DeleteKeys.Poll();
                if (DeleteKeyOnUnchangedSelection()) return;
                seenText = field.value ?? "";
                (seenStart, seenEnd) = Selection(field);
                var keyboard = field.touchScreenKeyboard;
                if (keyboard == null || !keyboard.active) keyboardHadSelection = true;   // editor, hardware keys
                else if (keyboard.canGetSelection)
                {
                    var k = keyboard.selection;
                    keyboardHadSelection = k.start == seenStart && k.end == seenEnd;
                }
                else keyboardHadSelection = keyboard.canSetSelection;   // we hand it every selection (PushToKeyboard)
            }

            /// <summary>
            /// Backspace / Delete while a selection is on screen, and the keyboard changed nothing: some keyboards
            /// (Samsung) delete the letter *before* the selection, which does nothing when the selection starts at the
            /// beginning (Select all). The key itself still reaches the app: the selection is removed here.
            /// </summary>
            bool DeleteKeyOnUnchangedSelection()
            {
                var keyboard = field.touchScreenKeyboard;
                if (keyboard == null || !keyboard.active || seenStart == seenEnd || (field.value ?? "") != seenText) return false;
                if (!DeleteKeys.JustNow || !DeleteKeys.Take(ref handledDelete)) return false;
                var meant = TextEditRules.DeleteSelection(seenText, seenStart, seenEnd, out int caret);
                if (meant == null) return false;
                Apply(meant, caret);
                seenText = meant;
                seenStart = seenEnd = caret;
                return true;
            }

            int handledDelete = -1;   // the last delete key this field acted on (each key acts once)

            void OnChanged(ChangeEvent<string> e)
            {
                if (applying) return;
                TextEditMenu.HideFor(field);
                var before = e.previousValue ?? "";
                bool hadSelection = seenStart != seenEnd && before == seenText && field.touchScreenKeyboard != null;
                int caret = 0;
                string meant = null;
                if (hadSelection)
                {
                    DeleteKeys.Poll();
                    bool deleteKey = DeleteKeys.Recent && DeleteKeys.Take(ref handledDelete);
                    meant = TextEditRules.FixKeyboardEdit(before, seenStart, seenEnd, e.newValue, keyboardHadSelection, deleteKey,
                        field.textEdition.maxLength, out caret);
                }
                if (meant != null) Apply(meant, caret);
                Remember();
            }

            static bool PointerStillPressed()
            {
#if ENABLE_INPUT_SYSTEM
                var pointer = UnityEngine.InputSystem.Pointer.current;
                return pointer == null || pointer.press.isPressed;
#else
                return true;
#endif
            }

            void Apply(string text, int caret)
            {
                applying = true;
                try { SetText(field, text, caret); }
                finally { applying = false; }
            }
        }
    }

    /// <summary>
    /// Backspace / Delete presses, from every way a phone keyboard may send them: a key on any Input System keyboard
    /// device (not only Keyboard.current: a phone can have several), a '\b' text input, or a UI Toolkit key event on
    /// the field. Phone keyboards differ by field type (Samsung Keyboard: predictive in a text field, plain in email
    /// and password fields), so every field listens to all of them. Each press acts once per field (<see cref="Take"/>).
    /// </summary>
    public static class DeleteKeys
    {
        /// <summary>A text change this soon after the key belongs to it (the keyboard's text reaches the field
        /// up to ~100 ms later).</summary>
        public const float RecentSeconds = 0.5f;

        static int count, lastFrame = -10, polledFrame = -1;
        static float lastTime = float.NegativeInfinity;
        static bool hooked;

        public static bool IsDelete(KeyCode keyCode, char character) =>
            keyCode == KeyCode.Backspace || keyCode == KeyCode.Delete || character == '\b' || character == (char)127;

        public static void Mark()
        {
            if (lastFrame == Time.frameCount) return;   // one press, several sources in the same frame
            count++;
            lastFrame = Time.frameCount;
            lastTime = Time.unscaledTime;
        }

        /// <summary>Pressed in this frame or the one before.</summary>
        public static bool JustNow => count > 0 && Time.frameCount - lastFrame <= 1;

        public static bool Recent => count > 0 && Time.unscaledTime - lastTime <= RecentSeconds;

        /// <summary>The latest press, for one field: true once, then false until the next press.</summary>
        public static bool Take(ref int handled)
        {
            if (count == 0 || handled == count) return false;
            handled = count;
            return true;
        }

        /// <summary>Reads the keyboards once per frame (called while a text field is focused).</summary>
        public static void Poll()
        {
            if (polledFrame == Time.frameCount) return;
            polledFrame = Time.frameCount;
#if ENABLE_INPUT_SYSTEM
            Hook();
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard keys
                    && (keys.backspaceKey.wasPressedThisFrame || keys.deleteKey.wasPressedThisFrame)) Mark();
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard keys) keys.onTextInput += OnText;
            UnityEngine.InputSystem.InputSystem.onDeviceChange += (device, change) =>
            {
                if (change == UnityEngine.InputSystem.InputDeviceChange.Added && device is UnityEngine.InputSystem.Keyboard keys)
                    keys.onTextInput += OnText;
            };
        }

        static void OnText(char c)
        {
            if (IsDelete(KeyCode.None, c)) Mark();
        }
#endif
    }

    /// <summary>
    /// The small bubble a long press opens above a text field: Select all, Copy, Paste (UI Toolkit has no system
    /// text menu on phones). Copy is never offered in password fields (a password is not put on the clipboard, where
    /// other apps can read it); Paste is, so a password manager or a copied password still works. Taps on the bubble
    /// keep the field focused and the keyboard open. The clipboard is read only when Paste is tapped (Android shows a
    /// "pasted from your clipboard" notice on every read).
    /// </summary>
    public static class TextEditMenu
    {
        public const string ClassName = "text-menu";
        public const string BelowClass = "text-menu--below";

        static VisualElement menu;
        static Button selectAll, copy, paste;
        static TextField owner;

        public static bool IsOpen => owner != null;

        /// <summary>True for the bubble and its buttons (SoftKeyboard keeps the keyboard open for taps on it).</summary>
        public static bool Owns(VisualElement element) =>
            menu != null && element != null && (element == menu || menu.Contains(element));

        public static void Show(TextField field)
        {
            var root = field.panel?.visualTree;
            if (root == null) return;
            if (menu == null || menu.panel != field.panel) Build(root);
            owner = field;
            Refresh();
            menu.BringToFront();
            UiFade.In(menu, AnimationConfig.Fade);
            Place();
        }

        /// <summary>Centred above the field's box (under it near the top of the screen), kept inside the screen.
        /// Runs again when the bubble's size is known (GeometryChangedEvent).</summary>
        static void Place()
        {
            if (owner == null || menu?.panel == null) return;
            var box = owner.Q(className: "unity-base-text-field__input")?.worldBound ?? owner.worldBound;
            var screen = menu.panel.visualTree.layout;
            float width = float.IsNaN(menu.layout.width) ? 0f : menu.layout.width;
            float height = float.IsNaN(menu.layout.height) ? 0f : menu.layout.height;
            float gap = 8f;
            bool below = box.yMin - height - gap < SafeTop + gap;   // no room above: open under the field
            menu.EnableInClassList(BelowClass, below);
            menu.style.left = Mathf.Clamp(box.center.x - width / 2f, gap, Mathf.Max(gap, screen.width - width - gap));
            menu.style.top = below ? box.yMax + gap : box.yMin - height - gap;
        }

        static float SafeTop => SafeArea.ComputeInsets(SafeArea.Current, new Vector2(Screen.width, Screen.height),
            menu.panel.visualTree.layout.size).Top;

        public static void HideFor(TextField field)
        {
            if (owner == field) Hide();
        }

        public static void Hide()
        {
            if (owner == null) return;
            owner = null;
            UiFade.Out(menu, AnimationConfig.Fade);
        }

        static void Refresh()
        {
            selectAll.text = Loc.Get("text_menu.select_all");   // the language may have changed since the last time
            copy.text = Loc.Get("text_menu.copy");
            paste.text = Loc.Get("text_menu.paste");
            var (start, end) = TextEditing.Selection(owner);
            int n = owner.value?.Length ?? 0;
            selectAll.style.display = n > 0 && end - start < n ? DisplayStyle.Flex : DisplayStyle.None;
            copy.style.display = start != end && !TextEditing.IsPassword(owner) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void Build(VisualElement root)
        {
            menu?.RemoveFromHierarchy();
            menu = new VisualElement { name = "text-menu" };
            menu.AddToClassList(ClassName);
            menu.AddToClassList(UiFade.HiddenClass);
            menu.style.display = DisplayStyle.None;
            // A tap on the bubble must not take focus from the field (that would close the keyboard).
            menu.RegisterCallback<PointerDownEvent>(e => menu.focusController?.IgnoreEvent(e), TrickleDown.TrickleDown);
            menu.RegisterCallback<GeometryChangedEvent>(_ => Place());
            selectAll = Item(() =>
            {
                TextEditing.Select(owner, 0, owner.value?.Length ?? 0);
                Refresh();
            });
            copy = Item(() =>
            {
                var (start, end) = TextEditing.Selection(owner);
                if (start != end && !TextEditing.IsPassword(owner)) GUIUtility.systemCopyBuffer = owner.value.Substring(start, end - start);
                Hide();
            });
            paste = Item(() =>
            {
                var field = owner;
                Hide();
                var text = TextEditRules.CleanPaste(GUIUtility.systemCopyBuffer);
                if (field == null || text.Length == 0) return;
                if (CodeInput.Paste(field, text)) return;   // code boxes: the code from the text, from the first box
                TextEditing.ReplaceSelection(field, text);
            });
            ShadowLayer.Attach(menu);
            root.Add(menu);
            root.RegisterCallback<PointerDownEvent>(e =>   // a tap anywhere else closes it
            {
                var target = e.target as VisualElement;
                if (target == null || !Owns(target) && !(owner != null && owner.Contains(target))) Hide();
            }, TrickleDown.TrickleDown);
        }

        static Button Item(Action action)
        {
            var button = new Button(() => { if (owner != null) action(); }) { focusable = false };
            button.AddToClassList("text-menu__item");
            menu.Add(button);
            return button;
        }
    }
}
