using System;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Pull down to refresh (News, Home): a drag that starts with the list at its top and moves down at least
    /// <see cref="Threshold"/> dp runs the refresh when the finger lifts. While pulled far enough the optional hint shows.
    /// It only listens (TrickleDown, never stops events), so scrolling and taps behave as before.
    /// </summary>
    public sealed class PullToRefresh
    {
        public const float Threshold = 72f;

        /// <summary>Pure rule: started at the top, pulled down far enough.</summary>
        public static bool Pulled(bool startedAtTop, float dragDown) => startedAtTop && dragDown >= Threshold;

        readonly ScrollView scroll;
        readonly Action refresh;
        readonly VisualElement hint;
        bool tracking, atTop, armed;
        float startY;
        int pointerId = -1;

        public PullToRefresh(ScrollView scroll, Action refresh, VisualElement hint = null)
        {
            this.scroll = scroll;
            this.refresh = refresh;
            this.hint = hint;
            ShowHint(false);
            scroll.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerCancelEvent>(_ => Reset(), TrickleDown.TrickleDown);
        }

        public static PullToRefresh Attach(ScrollView scroll, Action refresh, VisualElement hint = null) =>
            scroll == null ? null : new PullToRefresh(scroll, refresh, hint);

        void OnDown(PointerDownEvent e)
        {
            tracking = true;
            pointerId = e.pointerId;
            startY = e.position.y;
            atTop = scroll.scrollOffset.y <= 1f;
            armed = false;
        }

        void OnMove(PointerMoveEvent e)
        {
            if (!tracking || e.pointerId != pointerId) return;
            bool now = Pulled(atTop, e.position.y - startY);
            if (now == armed) return;
            armed = now;
            ShowHint(armed);
        }

        void OnUp(PointerUpEvent e)
        {
            if (!tracking || e.pointerId != pointerId) return;
            bool run = armed;
            Reset();
            if (run) refresh?.Invoke();
        }

        void Reset()
        {
            tracking = false;
            armed = false;
            pointerId = -1;
            ShowHint(false);
        }

        void ShowHint(bool show)
        {
            if (hint != null) hint.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
