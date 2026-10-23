using System;
using System.Collections.Generic;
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

        /// <summary>Returns false when there is nothing to go back to (the caller then leaves the app on Android).</summary>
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
