using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>Rotates an element (styled as a ring with class "spinner") while it is on screen.</summary>
    public static class Spinner
    {
        public static void Attach(VisualElement el, float degreesPerSecond = 300f)
        {
            float angle = 0;
            IVisualElementScheduledItem item = null;

            void Start()
            {
                item ??= el.schedule.Execute(t =>
                {
                    if (!IsDisplayed(el)) return;   // no repaint work while hidden
                    angle = (angle + degreesPerSecond * t.deltaTime / 1000f) % 360f;
                    el.style.rotate = new StyleRotate(new Rotate(new Angle(angle, AngleUnit.Degree)));
                }).Every(16);
                item.Resume();
            }

            el.RegisterCallback<AttachToPanelEvent>(_ => Start());
            el.RegisterCallback<DetachFromPanelEvent>(_ => item?.Pause());
            if (el.panel != null) Start();
        }

        static bool IsDisplayed(VisualElement el)
        {
            for (var e = el; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }
    }
}
