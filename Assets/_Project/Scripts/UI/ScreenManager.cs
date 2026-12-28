using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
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
        public int FadeMs { get; set; } = AnimationConfig.ScreenIn;    // incoming screen
        public int FadeOutMs { get; set; } = AnimationConfig.ScreenOut; // outgoing screen (the incoming one waits for it)
        public AppScreen Current => stack.Count == 0 ? null : stack[stack.Count - 1];
        /// <summary>The screen Back returns to (null on the root screen).</summary>
        public AppScreen Previous => stack.Count < 2 ? null : stack[stack.Count - 2];
        public int Count => stack.Count;
        public event Action<AppScreen> ScreenChanged;

        public ScreenManager(VisualElement layer, AppServices context)
        {
            this.layer = layer;
            Context = context;
            CloseKeyboard = () => SoftKeyboard.CloseForBack(layer);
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
            Switch(top, Current, destroyFrom: true, back: true);
            return true;
        }

        /// <summary>
        /// Leaves a whole flow in one step: removes the top screens while <paramref name="drop"/> says they belong to the
        /// flow (e.g. the sign-up steps), then opens <paramref name="screen"/>. Back then skips the flow.
        /// </summary>
        public void ReplaceWhile(Func<AppScreen, bool> drop, AppScreen screen)
        {
            var from = Current;
            while (stack.Count > 1 && drop(Current))
            {
                var removed = Current;
                stack.RemoveAt(stack.Count - 1);
                if (removed != from) removed.Destroy();
            }
            bool fromRemoved = !stack.Contains(from);
            stack.Add(screen);
            Switch(from, screen, destroyFrom: fromRemoved);
        }

        /// <summary>
        /// Goes back from <paramref name="screen"/> without asking its OnBack (e.g. after the user confirmed
        /// "Leave without verifying?", or tapped "Change email"). Does nothing if it is not the top screen or the root.
        /// </summary>
        public void PopWithoutAsking(AppScreen screen)
        {
            if (Current != screen || stack.Count <= 1) return;
            stack.RemoveAt(stack.Count - 1);
            Switch(screen, Current, destroyFrom: true, back: true);
        }

        /// <summary>Asks "Exit Satsang Spark?"; resolves true for Exit. Set by AppBootstrap (tests set a fake).</summary>
        public Func<Task<bool>> ConfirmExit { get; set; }

        /// <summary>Leaves the app after the user confirmed.</summary>
        public Action ExitApp { get; set; }

        public bool IsExitPromptOpen { get; private set; }

        /// <summary>
        /// First step of every Back press: closes the keyboard if it is open and returns true (Back then does nothing
        /// else). Default: <see cref="SoftKeyboard.CloseForBack"/>; tests set a fake.
        /// </summary>
        public Func<bool> CloseKeyboard { get; set; }

        /// <summary>
        /// Android back button / Escape: an open popup closes (as Cancel) and loading swallows it; otherwise go back
        /// one screen; on the root screen ask whether to exit. The back stack is never left empty.
        /// </summary>
        public void HandleBackButton()
        {
            if (CloseKeyboard()) return;   // keyboard open: Back only closes it, never navigates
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

        /// <summary>
        /// Sequential, never overlapping: the old screen fades out first (drifting up; down on Back), then the new one
        /// fades in rising 16 px (falling on Back). A screen's first appearance also staggers its content in (60 ms apart).
        /// </summary>
        void Switch(AppScreen from, AppScreen to, bool destroyFrom, bool back = false)
        {
            if (from == to)
            {
                ScreenChanged?.Invoke(to);
                return;
            }
            float slide = AnimationConfig.ScreenSlide;
            // A field left focused on the old screen would keep the keyboard (and Unity's input box) open.
            SoftKeyboard.Dismiss(layer);
            if (from != null)
            {
                from.Hide();   // also closes the keyboard of every field on it (SoftKeyboard.CloseIn)
                if (destroyFrom) from.Destroy();
                var old = from.Root;
                old.pickingMode = PickingMode.Ignore;
                UiFade.Out(old, FadeOutMs, () => { if (!UiFade.IsShown(old)) old.RemoveFromHierarchy(); },
                    to: new Vector2(0, back ? slide : -slide / 2f));
            }

            ScreenRotation.Set(to.AllowsRotation);   // portrait again as soon as the reader is left, however it was left
            bool firstTime = to.Create(Context);
            to.SetCanGoBack(stack.Count > 1 && Current == to);   // inner screens: the back arrow (root screens: never)
            to.Root.pickingMode = PickingMode.Position;
            layer.Add(to.Root);   // always last, so the incoming screen is on top and takes the taps
            int wait = from != null ? AnimationConfig.FadeMs(FadeOutMs) : 0;
            UiFade.In(to.Root, FadeMs, from: new Vector2(0, back ? -slide / 2f : slide), delayMs: wait);
            if (firstTime) Motion.Stagger(Motion.StaggerTargets(to.Root), wait);
            to.Show();
            Context?.Audio?.ScreenShown(to.Onboarding);   // the onboarding loop plays, fades out or stays (per screen)
            ScreenChanged?.Invoke(to);
        }
    }
}
