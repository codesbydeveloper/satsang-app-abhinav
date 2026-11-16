using System;
using System.Collections.Generic;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Grid of the avatars from GET /avatars (client mockup, 3 Nov 2026): 4 per row on phones, 6 on tablets / landscape
    /// (from the real width), on a cream card (.avatar-card); small even gaps so the circles fill the panel. Each tile:
    /// the round framed artwork, then a navy pill with the avatar's name (Loc "avatar.&lt;id&gt;", follows the app
    /// language), always on one line: the font shrinks a little if a name would not fit. Exactly one can be selected: an orange
    /// ring + orange glow + a check that blooms in. No tile box or shadow behind the artwork (it has its own gold ring).
    /// Used by Sign Up step 4, Explore setup, Add child and Edit child.
    /// UXML: an empty &lt;ui:VisualElement name="…" class="avatar-grid" /&gt; inside a .card.avatar-card.
    /// </summary>
    public sealed class AvatarPicker
    {
        public const string GridClass = "avatar-grid";
        public const string TileClass = "avatar-tile";
        public const string SelectedClass = "avatar-tile--selected";
        public const string RingClass = "avatar-tile__ring";
        public const string NameClass = "avatar-tile__name";
        public const float WideMinWidth = 440f;   // same breakpoint as the choice-card tiles
        public const float Gap = 6f;              // small even gaps: the circles fill the cream panel (16 Nov 2026)
        public const float RowGap = 12f;          // under each name pill, before the next row of circles

        /// <summary>Name pill font (USS .avatar-tile__name): one line, never wrapped or cut; shrinks to fit if needed.</summary>
        public const float NameFontSize = 10f;
        /// <summary>The pill's horizontal padding + border (USS: 6 px + 1 px on each side).</summary>
        public const float PillChrome = 14f;
        /// <summary>How much wider than the circle a pill may be (shared with its neighbour's gap, 1 px each side kept clear).</summary>
        public const float PillOverhang = Gap - 2f;

        readonly VisualElement grid;
        readonly Dictionary<int, Button> tiles = new Dictionary<int, Button>();
        readonly List<Button> order = new List<Button>();   // server order (animals first)
        readonly Dictionary<int, string> kinds = new Dictionary<int, string>();
        readonly Dictionary<int, Label> names = new Dictionary<int, Label>();

        public int? Selected { get; private set; }
        public int Count => tiles.Count;
        public event Action<int> Changed;

        public static int Columns(float width) => width >= WideMinWidth ? 6 : 4;

        /// <summary>Tile width so that <paramref name="columns"/> tiles and their gaps fill the row.</summary>
        public static float TileWidth(float width, int columns) => Math.Max(0f, (width - Gap * (columns - 1)) / columns);

        /// <summary>
        /// Font size for a name that is <paramref name="textWidthAtBase"/> px wide at <see cref="NameFontSize"/>, on a
        /// tile <paramref name="tileWidth"/> px wide: the base size when the one-line pill fits (it may overhang the
        /// circle by <see cref="PillOverhang"/>), otherwise a little smaller (TextFit: down to 72 %). Never wraps.
        /// </summary>
        public static float NameFontFor(float textWidthAtBase, float tileWidth) =>
            TextFit.TargetSize(NameFontSize, textWidthAtBase, tileWidth + PillOverhang - PillChrome);

        public AvatarPicker(VisualElement grid)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            grid.AddToClassList(GridClass);
            grid.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            grid.RegisterCallback<AttachToPanelEvent>(_ => { Loc.LanguageChanged -= RefreshNames; Loc.LanguageChanged += RefreshNames; RefreshNames(); });
            grid.RegisterCallback<DetachFromPanelEvent>(_ => Loc.LanguageChanged -= RefreshNames);
        }

        /// <summary>The name shown under an avatar, in the app language.</summary>
        public static string NameOf(int id) => Loc.Get(AvatarImage.NameKey(id));

        public string NameShown(int id) => names.TryGetValue(id, out var l) ? l.text : null;

        public string KindOf(int id) => kinds.TryGetValue(id, out var k) ? k : AvatarImage.KindOf(id);

        public void SetAvatars(IEnumerable<AvatarView> avatars)
        {
            grid.Clear();
            tiles.Clear();
            order.Clear();
            kinds.Clear();
            names.Clear();
            foreach (var a in avatars)
            {
                var id = a.id;
                var tile = new Button { focusable = true };
                tile.AddToClassList(TileClass);
                var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                ring.AddToClassList(RingClass);
                ShadowLayer.Attach(ring, ShadowLayer.Kind.Glow);   // selected only; no shadow box behind the framed art
                var image = new AvatarImage();
                image.AddToClassList("avatar-tile__image");
                image.Set(id, a.kind);
                ring.Add(image);
                var check = new ArtElement("check", 0);
                check.AddToClassList("avatar-tile__check");
                ring.Add(check);
                tile.Add(ring);
                var name = new Label(NameOf(id)) { pickingMode = PickingMode.Ignore };
                name.AddToClassList(NameClass);
                tile.Add(name);
                names[id] = name;
                tile.clicked += () => Select(id);
                tiles[id] = tile;
                order.Add(tile);
                kinds[id] = a.kind;
                grid.Add(tile);
            }
            if (Selected.HasValue && !tiles.ContainsKey(Selected.Value)) Selected = null;
            Refresh();
            Layout();
        }

        public void Select(int id, bool notify = true)
        {
            if (!tiles.ContainsKey(id)) return;
            bool changed = Selected != id;
            Selected = id;
            Refresh();
            if (notify && changed) Motion.Bloom(tiles[id].Q(className: "avatar-tile__check"));
            if (notify) Changed?.Invoke(id);
        }

        public bool IsSelected(int id) => tiles.TryGetValue(id, out var t) && t.ClassListContains(SelectedClass);

        void RefreshNames()
        {
            foreach (var pair in names)
            {
                pair.Value.text = NameOf(pair.Key);
                pair.Value.style.fontSize = StyleKeyword.Null;   // new text: start again from the base size
            }
            grid.schedule.Execute(FitNames).ExecuteLater(16);
        }

        /// <summary>Every name on one line inside its pill: shrink the font a little where the pill would not fit.</summary>
        void FitNames()
        {
            if (grid.panel == null || order.Count == 0) return;
            float tile = order[0].resolvedStyle.width;
            if (float.IsNaN(tile) || tile <= 0) return;
            foreach (var label in names.Values)
            {
                if (string.IsNullOrEmpty(label.text)) continue;
                float current = label.resolvedStyle.fontSize;
                if (current <= 0) continue;
                float measured = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (measured <= 0) continue;
                float target = NameFontFor(measured * NameFontSize / current, tile);
                if (Math.Abs(target - NameFontSize) < 0.01f) label.style.fontSize = StyleKeyword.Null;
                else if (Math.Abs(target - current) >= 0.01f) label.style.fontSize = target;
            }
        }

        void Refresh()
        {
            foreach (var pair in tiles) pair.Value.EnableInClassList(SelectedClass, pair.Key == Selected);
        }

        void Layout()
        {
            float width = grid.contentRect.width;
            if (float.IsNaN(width) || width <= 0) return;
            int columns = Columns(width);
            float size = (float)Math.Floor(TileWidth(width, columns));
            int i = 0;
            foreach (var tile in order)
            {
                tile.style.width = size;
                var ring = tile.Q(className: RingClass);
                ring.style.width = size;
                ring.style.height = size;
                tile.style.marginRight = (i % columns) == columns - 1 ? 0 : Gap;
                tile.style.marginBottom = RowGap;
                i++;
            }
            grid.schedule.Execute(FitNames).ExecuteLater(0);   // after the new tile width is applied
        }
    }
}
