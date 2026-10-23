using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SatsangSpark.Core;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Shows one screen at a time inside the shell's screen layer, with a short fade, and keeps a back stack.
    /// Screens lower in the stack are removed from the UI tree but keep their state until they are popped.
    /// </summary>
    public class ScreenManager
    {
        readonly VisualElement layer;
        readonly List<AppScreen> stack = new List<AppScreen>();

        public AppServices Context { get; }
        public int FadeMs { get; set; } = 180;
        public AppScreen Current => stack.Count == 0 ? null : stack[stack.Count - 1];
        public int Count => stack.Count;
        public event Action<AppScreen> ScreenChanged;

        public ScreenManager(VisualElement layer, AppServices context)
        {
            this.layer = layer;
            Context = context;
        }

        /// <summary>Opens a screen on top; Back returns to the current one.</summary>
        public void Push(AppScreen screen)
        {
            var from = Current;
            stack.Add(screen);
            Switch(from, screen, destroyFrom: false);
        }

        /// <summary>Swaps the top screen (the replaced one is not kept for Back).</summary>
        public void Replace(AppScreen screen)
        {
            var from = Current;
            if (from != null) stack.RemoveAt(stack.Count - 1);
            stack.Add(screen);
            Switch(from, screen, destroyFrom: true);
        }

        /// <summary>Clears the back stack and shows a new root screen (for example after login or logout).</summary>
        public void ResetTo(AppScreen screen)
        {
            var from = Current;
            foreach (var s in stack)
                if (s != from && s != screen) s.Destroy();
            stack.Clear();
            stack.Add(screen);
            Switch(from, screen, destroyFrom: true);
        }

        /// <summary>
        /// Goes back one screen. Never pops the root screen: returns false when the current screen is the last one.
        /// </summary>
        public bool Back()
        {
            var top = Current;
            if (top == null) return false;
            if (top.OnBack()) return true;
            if (stack.Count <= 1) return false;
            stack.RemoveAt(stack.Count - 1);
            Switch(top, Current, destroyFrom: true);
            return true;
        }

        /// <summary>Asks "Exit Satsang Spark?"; resolves true for Exit. Set by AppBootstrap (tests set a fake).</summary>
        public Func<Task<bool>> ConfirmExit { get; set; }

        /// <summary>Leaves the app after the user confirmed.</summary>
        public Action ExitApp { get; set; }

        public bool IsExitPromptOpen { get; private set; }

        /// <summary>
        /// Android back button / Escape: an open popup closes (as Cancel) and loading swallows it; otherwise go back
        /// one screen; on the root screen ask whether to exit. The back stack is never left empty.
        /// </summary>
        public void HandleBackButton()
        {
            var shell = Context?.Shell;
            if (shell != null && shell.HandleBack()) return;
            if (IsExitPromptOpen) return;
            if (Back()) return;
            PromptExit();
        }

        async void PromptExit()
        {
            if (ConfirmExit == null) return;
            IsExitPromptOpen = true;
            bool exit;
            try { exit = await ConfirmExit(); }
            finally { IsExitPromptOpen = false; }
            if (exit) ExitApp?.Invoke();
        }

        void Switch(AppScreen from, AppScreen to, bool destroyFrom)
        {
            if (from == to)
            {
                ScreenChanged?.Invoke(to);
                return;
            }
            if (from != null)
            {
                from.Hide();
                if (destroyFrom) from.Destroy();
                var old = from.Root;
                old.pickingMode = PickingMode.Ignore;
                UiFade.Out(old, FadeMs, () => { if (!UiFade.IsShown(old)) old.RemoveFromHierarchy(); });
            }

            to.Create(Context);
            to.Root.pickingMode = PickingMode.Position;
            layer.Add(to.Root);   // always last, so the incoming screen is on top and takes the taps
            UiFade.In(to.Root, FadeMs);
            to.Show();
            ScreenChanged?.Invoke(to);
        }
    }
}
