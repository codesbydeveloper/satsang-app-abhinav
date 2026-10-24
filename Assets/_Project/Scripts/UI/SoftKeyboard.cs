using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The on-screen keyboard, in one place for every screen (CLAUDE.md "Keyboard"):
    /// - every TextField hides Unity's mobile input box (the small dark bar/oval above or below the keyboard that showed
    ///   the typed text, e.g. "t e"); applied by Decorations, plus TouchScreenKeyboard.hideInput at start-up;
    /// - the keyboard closes (the focused text field is blurred) when the screen or step changes, when a form's main
    ///   button is tapped, and when the user taps anywhere outside a text field (not when they scroll);
    /// - the Android back button only closes the keyboard while it is open (ScreenManager.HandleBackButton);
    /// - a field is focused from code only while it is really on screen, so screens without text fields (or a hidden
    ///   step) never open the keyboard.
    /// </summary>
    public static class SoftKeyboard
    {
        /// <summary>Back presses this soon after the keyboard was visible still count as "keyboard open": Android
        /// hides the keyboard itself on Back before Unity sees the press.</summary>
        public const float RecentlyVisibleSeconds = 0.5f;

        const float TapSlop = 12f;   // px a finger may move and still count as a tap (more = scrolling)

        static float lastVisibleTime = float.NegativeInfinity;

        /// <summary>Each frame (AppBootstrap.Update): remembers when the keyboard was last on screen.</summary>
        public static void Tick()
        {
            if (TouchScreenKeyboard.isSupported && TouchScreenKeyboard.visible) lastVisibleTime = Time.unscaledTime;
        }

        static bool RecentlyVisible => Time.unscaledTime - lastVisibleTime <= RecentlyVisibleSeconds;

        /// <summary>Hides Unity's mobile input box for this field (the keyboard alone is enough).</summary>
        public static void Configure(TextField field) => field.textEdition.hideMobileInput = true;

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
            (focused as TextField ?? focused.GetFirstAncestorOfType<TextField>())?.Blur();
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

        /// <summary>Taps outside a text field close the keyboard (drags, i.e. scrolling, do not). Shell root only.</summary>
        public static void CloseOnTapOutside(VisualElement root)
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
