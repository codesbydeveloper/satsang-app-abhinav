using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The Parent PIN keypad in our theme: four dots that fill in with a small bloom, and big round keys 1–9, 0 and
    /// a backspace key. No system keyboard is ever opened. Raises <see cref="Completed"/> with the 4 digits (kept in
    /// memory only; never stored or logged). A wrong PIN: <see cref="Reject"/> (gentle shake, then the dots clear).
    /// UXML: two empty containers, e.g. &lt;VisualElement name="pin-dots" /&gt; and &lt;VisualElement name="keypad" /&gt;.
    /// </summary>
    public sealed class PinPad
    {
        public const string DotClass = "pin-dot";
        public const string FilledClass = "pin-dot--filled";

        readonly VisualElement dotsRow;
        readonly List<VisualElement> dots = new List<VisualElement>();
        readonly List<Button> keys = new List<Button>();
        readonly PinDraft draft = new PinDraft();
        bool enabled = true;

        public event Action<string> Completed;

        public int Count => draft.Count;

        public bool Enabled
        {
            get => enabled;
            set
            {
                enabled = value;
                foreach (var k in keys) k.SetEnabled(value);
            }
        }

        public PinPad(VisualElement dotsHost, VisualElement keypadHost)
        {
            dotsRow = dotsHost;
            dotsRow.AddToClassList("pin-dots");
            for (int i = 0; i < PinDraft.Length; i++)
            {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList(DotClass);
                dots.Add(dot);
                dotsRow.Add(dot);
            }

            keypadHost.AddToClassList("keypad");
            const string layout = "123456789 0<";
            VisualElement row = null;
            for (int i = 0; i < layout.Length; i++)
            {
                if (i % 3 == 0)
                {
                    row = new VisualElement();
                    row.AddToClassList("keypad__row");
                    keypadHost.Add(row);
                }
                char c = layout[i];
                if (c == ' ')
                {
                    var gap = new VisualElement();
                    gap.AddToClassList("keypad__gap");
                    row.Add(gap);
                    continue;
                }
                var key = new Button { focusable = false };
                key.AddToClassList("keypad__key");
                if (c == '<')
                {
                    key.AddToClassList("keypad__key--back");
                    var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("keypad__back-icon");
                    icon.generateVisualContent += DrawBackspace;
                    key.Add(icon);
                    key.clicked += Backspace;
                }
                else
                {
                    key.text = c.ToString();   // a digit, the same in every language
                    key.clicked += () => Press(c);
                }
                keys.Add(key);
                row.Add(key);
            }
            // Typing digits on a hardware keyboard (Editor) works too.
            keypadHost.RegisterCallback<AttachToPanelEvent>(_ =>
                keypadHost.panel?.visualTree.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown));
            keypadHost.RegisterCallback<DetachFromPanelEvent>(e =>
                e.originPanel?.visualTree.UnregisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown));
            Render();
        }

        void OnKey(KeyDownEvent e)
        {
            if (char.IsDigit(e.character)) Press(e.character);
        }

        public void Press(char digit)
        {
            if (!enabled || draft.IsComplete) return;
            bool complete = draft.Add(digit);
            Render();
            Motion.Bloom(dots[draft.Count - 1]);
            if (complete) Completed?.Invoke(draft.Value);
        }

        public void Backspace()
        {
            if (!enabled) return;
            draft.Backspace();
            Render();
        }

        public void Clear()
        {
            draft.Clear();
            Render();
        }

        /// <summary>Wrong PIN or confirm mismatch: a gentle shake (never red flashing), then the dots empty.</summary>
        public void Reject()
        {
            Motion.GentleShake(dotsRow);
            dotsRow.schedule.Execute(Clear).ExecuteLater(AnimationConfig.FadeMs(AnimationConfig.Shake));
        }

        void Render()
        {
            for (int i = 0; i < dots.Count; i++) dots[i].EnableInClassList(FilledClass, i < draft.Count);
        }

        static void DrawBackspace(MeshGenerationContext mgc)
        {
            var r = mgc.visualElement.contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (s <= 0) return;
            var c = r.center;
            var p = mgc.painter2D;
            p.strokeColor = AnimationConfig.Text;
            p.lineWidth = s * 0.08f;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.BeginPath();   // a left-pointing tag with an ×
            p.MoveTo(c + new Vector2(-s * 0.45f, 0));
            p.LineTo(c + new Vector2(-s * 0.18f, -s * 0.3f));
            p.LineTo(c + new Vector2(s * 0.45f, -s * 0.3f));
            p.LineTo(c + new Vector2(s * 0.45f, s * 0.3f));
            p.LineTo(c + new Vector2(-s * 0.18f, s * 0.3f));
            p.ClosePath();
            p.MoveTo(c + new Vector2(0, -s * 0.12f));
            p.LineTo(c + new Vector2(s * 0.24f, s * 0.12f));
            p.MoveTo(c + new Vector2(s * 0.24f, -s * 0.12f));
            p.LineTo(c + new Vector2(0, s * 0.12f));
            p.Stroke();
        }
    }
}
