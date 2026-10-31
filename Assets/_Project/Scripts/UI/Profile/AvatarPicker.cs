using System;
using System.Collections.Generic;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Grid of the avatars from GET /avatars: 4 per row on phones, 6 on tablets / landscape (from the real width).
    /// Exactly one can be selected: a round gold ring + gold glow + a check that blooms in. No tile box or shadow behind
    /// the avatars (the artwork has its own round frame).
    /// Reused by Profile setup (Part 6) and the parent's Add child screen (Part 8).
    /// UXML: an empty &lt;ui:VisualElement name="…" class="avatar-grid" /&gt;; the tiles are built here.
    /// </summary>
    public sealed class AvatarPicker
    {
        public const string GridClass = "avatar-grid";
        public const string TileClass = "avatar-tile";
        public const string SelectedClass = "avatar-tile--selected";
        public const float WideMinWidth = 440f;   // same breakpoint as the choice-card tiles
        public const float Gap = 8f;

        readonly VisualElement grid;
        readonly Dictionary<int, Button> tiles = new Dictionary<int, Button>();
        readonly List<Button> order = new List<Button>();   // server order (animals first)
        readonly Dictionary<int, string> kinds = new Dictionary<int, string>();

        public int? Selected { get; private set; }
        public int Count => tiles.Count;
        public event Action<int> Changed;

        public static int Columns(float width) => width >= WideMinWidth ? 6 : 4;

        /// <summary>Tile width so that <paramref name="columns"/> tiles and their gaps fill the row.</summary>
        public static float TileWidth(float width, int columns) => Math.Max(0f, (width - Gap * (columns - 1)) / columns);

        public AvatarPicker(VisualElement grid)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            grid.AddToClassList(GridClass);
            grid.RegisterCallback<GeometryChangedEvent>(_ => Layout());
        }

        public string KindOf(int id) => kinds.TryGetValue(id, out var k) ? k : AvatarImage.KindOf(id);

        public void SetAvatars(IEnumerable<AvatarView> avatars)
        {
            grid.Clear();
            tiles.Clear();
            order.Clear();
            kinds.Clear();
            foreach (var a in avatars)
            {
                var id = a.id;
                var tile = new Button { focusable = true };
                tile.AddToClassList(TileClass);
                ShadowLayer.Attach(tile, ShadowLayer.Kind.Glow);   // selected only; no shadow box behind the framed art
                var image = new AvatarImage();
                image.AddToClassList("avatar-tile__image");
                image.Set(id, a.kind);
                tile.Add(image);
                var check = new ArtElement("check", 0);
                check.AddToClassList("avatar-tile__check");
                tile.Add(check);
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
                tile.style.height = size;
                tile.style.marginRight = (i % columns) == columns - 1 ? 0 : Gap;
                tile.style.marginBottom = Gap;
                i++;
            }
        }
    }
}
