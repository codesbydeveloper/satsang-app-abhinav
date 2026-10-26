using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The on-screen keyboard, in one place for every screen (CLAUDE.md "Keyboard"):
    /// - every TextField goes through <see cref="Configure"/> (the only place): it hides Unity's mobile input box (the
    ///   small dark bar/oval that showed the typed text, e.g. "P I") and closes the field's keyboard when the field
    ///   leaves the screen. UXML fields are configured by Decorations, fields made in code with <see cref="CreateField"/>,
    ///   and the shell's guard (<see cref="Install"/>) configures any other field before its keyboard opens;
    /// - the keyboard closes (the focused text field is blurred and its OS keyboard closed) when a screen, step or
    ///   popup hides, when a form's main button is tapped, and when the user taps outside a text field (not when they
    ///   scroll). Each frame <see cref="Tick"/> also closes a keyboard whose field is no longer focused or shown: UI
    ///   Toolkit stops watching a keyboard once its field leaves the panel, which left the dark oval on the next screen;
    /// - the Android back button only closes the keyboard while it is open (ScreenManager.HandleBackButton);
    /// - a field is focused from code only while it is really on screen, so screens without text fields (or a hidden
    ///   step) never open the keyboard.
    /// </summary>
    public static class SoftKeyboard
    {
        /// <summary>Back presses this soon after the keyboard was visible still count as "keyboard open": Android
        /// hides the keyboard itself on Back before Unity sees the press.</summary>
        public const float RecentlyVisibleSeconds = 0.5f;

        /// <summary>Marks a field that went through <see cref="Configure"/>.</summary>
        public const string ConfiguredClass = "soft-keyboard-field";

        const float TapSlop = 12f;   // px a finger may move and still count as a tap (more = scrolling)

        static float lastVisibleTime = float.NegativeInfinity;
        static readonly HashSet<TextField> OnPanel = new HashSet<TextField>();   // configured fields now on a panel
        static readonly List<TextField> Scratch = new List<TextField>();

        /// <summary>
        /// Each frame (AppBootstrap.Update): remembers when the keyboard was last on screen, and closes any keyboard
        /// whose field is no longer focused or no longer shown.
        /// </summary>
        public static void Tick()
        {
            if (!TouchScreenKeyboard.isSupported) return;
            if (TouchScreenKeyboard.visible) lastVisibleTime = Time.unscaledTime;
            TouchScreenKeyboard.hideInput = true;
            CloseStale();
        }

        static bool RecentlyVisible => Time.unscaledTime - lastVisibleTime <= RecentlyVisibleSeconds;

        /// <summary>
        /// The one set-up for every TextField: no Unity mobile input box (the keyboard alone is enough), and the
        /// keyboard closes when the field leaves the panel. Safe to call more than once.
        /// </summary>
        public static void Configure(TextField field)
        {
            if (field == null) return;
            field.textEdition.hideMobileInput = true;
            if (field.ClassListContains(ConfiguredClass)) return;
            field.AddToClassList(ConfiguredClass);
            field.RegisterCallback<AttachToPanelEvent>(_ => OnPanel.Add(field));
            field.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                Close(field);
                OnPanel.Remove(field);
            });
            if (field.panel != null) OnPanel.Add(field);
        }

        /// <summary>Every TextField under <paramref name="root"/> (Decorations does this for each screen).</summary>
        public static void ConfigureAll(VisualElement root) => root?.Query<TextField>().ForEach(Configure);

        /// <summary>A TextField made in code: the only way to create one (KeyboardTests enforce it).</summary>
        public static TextField CreateField(string label = null)
        {
            var field = new TextField(label);
            Configure(field);
            return field;
        }

        /// <summary>
        /// Shell root, once: a field that reached the panel some other way is configured before its keyboard opens
        /// (trickle-down runs before the field's own handlers), and taps outside a text field close the keyboard.
        /// </summary>
        public static void Install(VisualElement root)
        {
            root.RegisterCallback<PointerDownEvent>(e => ConfigureOwnerOf(e.target as VisualElement), TrickleDown.TrickleDown);
            root.RegisterCallback<FocusInEvent>(e => ConfigureOwnerOf(e.target as VisualElement), TrickleDown.TrickleDown);
            CloseOnTapOutside(root);
        }

        /// <summary>Configures the TextField that <paramref name="element"/> is (or is inside of).</summary>
        public static void ConfigureOwnerOf(VisualElement element)
        {
            if (element == null) return;
            Configure(element as TextField ?? element.GetFirstAncestorOfType<TextField>());
        }

        static bool IsFocused(TextField field)
        {
            var focused = field.focusController?.focusedElement as VisualElement;
            return focused != null && (focused == field || field.Contains(focused));
        }

        /// <summary>Blurs the field if it has focus and closes its OS keyboard (even if UI Toolkit stopped watching it).</summary>
        public static void Close(TextField field)
        {
            if (field == null) return;
            var keyboard = field.touchScreenKeyboard;
            if (IsFocused(field)) field.Blur();
            if (keyboard != null && keyboard.active) keyboard.active = false;
        }

        /// <summary>Closes the keyboard of every field under <paramref name="root"/> (a screen, step or popup that hides).</summary>
        public static void CloseIn(VisualElement root) => root?.Query<TextField>().ForEach(Close);

        static void CloseStale()
        {
            Scratch.Clear();
            foreach (var field in OnPanel)
                if (field.touchScreenKeyboard != null && !(IsFocused(field) && IsShown(field))) Scratch.Add(field);
            foreach (var field in Scratch) Close(field);
        }

        /// <summary>True for a TextField or anything inside one (its text input, the password eye …).</summary>
        public static bool IsTextInput(VisualElement element) =>
            element != null && (element is TextField || element.GetFirstAncestorOfType<TextField>() != null);

        /// <summary>The focused text field's element in this panel, or null.</summary>
        public static VisualElement FocusedTextInput(VisualElement anyInPanel)
        {
            var focused = anyInPanel?.focusController?.focusedElement as VisualElement;
            return IsTextInput(focused) ? focused : null;
        }

        /// <summary>Closes the keyboard by blurring the focused text field. True if one was focused.</summary>
        public static bool Dismiss(VisualElement anyInPanel)
        {
            var focused = FocusedTextInput(anyInPanel);
            if (focused == null) return false;
            focused.Blur();
            Close(focused as TextField ?? focused.GetFirstAncestorOfType<TextField>());
            return true;
        }

        /// <summary>
        /// Back button: if the keyboard is open (a text field has focus, or the keyboard was visible a moment ago),
        /// close it and return true: Back then does nothing else. Otherwise false (normal Back).
        /// </summary>
        public static bool CloseForBack(VisualElement anyInPanel)
        {
            bool closed = Dismiss(anyInPanel);
            bool wasOpen = closed || RecentlyVisible;
            lastVisibleTime = float.NegativeInfinity;   // the next Back navigates
            return wasOpen;
        }

        /// <summary>Focuses a field only if it is on screen (attached, displayed, not fading out).</summary>
        public static void FocusIfShown(Focusable field)
        {
            if (field is VisualElement el) el.schedule.Execute(() => { if (IsShown(el)) el.Focus(); });
        }

        public static bool IsShown(VisualElement el)
        {
            if (el?.panel == null) return false;
            for (var e = el; e != null; e = e.parent)
            {
                // An inline display (UiFade sets it) wins over the resolved one, which lags one style pass behind.
                var display = e.style.display.keyword == StyleKeyword.Undefined ? e.style.display.value : e.resolvedStyle.display;
                if (display == DisplayStyle.None) return false;
                // Hidden or fading out; a screen that is fading *in* (UiFade.IsShown) counts as shown.
                if (e.ClassListContains(UiFade.HiddenClass) && !UiFade.IsShown(e)) return false;
            }
            return true;
        }

        /// <summary>Taps outside a text field close the keyboard (drags, i.e. scrolling, do not). Via <see cref="Install"/>.</summary>
        static void CloseOnTapOutside(VisualElement root)
        {
            Vector2 downAt = default;
            bool down = false;
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                down = true;
                downAt = e.position;
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!down) return;
                down = false;
                if (((Vector2)e.position - downAt).sqrMagnitude > TapSlop * TapSlop) return;
                if (!IsTextInput(e.target as VisualElement)) Dismiss(root);
            }, TrickleDown.TrickleDown);
        }
    }
}
