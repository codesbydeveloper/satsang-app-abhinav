using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- API models (backend chunk 2.5A, docs/postman-dressup.md; see /api-docs.json) ----

    /// <summary>A name in both languages; gu is null when Loyadham wrote none (the app then shows English).</summary>
    public class DressUpName
    {
        public string en;
        public string gu;
    }

    /// <summary>The idol's canvas: the base and every item PNG are exactly this size, already aligned.</summary>
    public class DressUpCanvas
    {
        public int width;
        public int height;
    }

    /// <summary>A small nudge in canvas pixels (default 0, at most ±512). x → right, y → down (image coordinates).</summary>
    public class DressUpOffset
    {
        public int x;
        public int y;
    }

    /// <summary>One file on the server. Its url contains the SHA-256; version (16 characters) changes with the file.</summary>
    public class DressUpImage
    {
        public string url;
        public string version;
        public int width;
        public int height;
        public long size;
    }

    public class DressUpBase
    {
        public string url;
        public string version;
        public DressUpImage thumbnail;
        public bool placeholder;
    }

    public class DressUpItem
    {
        public long id;
        public DressUpName name;
        public int price;            // 0 = free (every profile owns it)
        public int sortOrder;
        public DressUpOffset offset;
        public bool placeholder;
        public DressUpImage image;   // full canvas size, transparent
        public DressUpImage thumbnail;
    }

    public class DressUpCategory
    {
        public string key;           // lower_wear, upper_wear, shoes, bracelets, earrings, accessories, headwear, flute
        public DressUpName name;
        public int layerOrder;       // first = drawn first (lowest)
        public List<DressUpItem> items;
    }

    public class DressUpIdol
    {
        public string key;           // thakorji, krishna
        public DressUpName name;
        public DressUpCanvas canvas;
        [JsonProperty("base")] public DressUpBase baseImage;   // null until an admin uploads one
        public List<DressUpCategory> categories;
    }

    /// <summary>GET /dressup/idols (public): active idols → categories in layer order → active items.</summary>
    public class DressUpCatalog
    {
        public string catalogVersion;
        public List<DressUpIdol> idols;
    }

    /// <summary>A saved look: one idol + at most one item per category ({ categoryKey: itemId }).</summary>
    public class Shangar
    {
        public long id;
        public string idol;
        public Dictionary<string, long> items;
        public string name;          // the player's name for it (server, since backend b95b38a); null = unnamed
        public string createdAt;
    }

    /// <summary>GET /profiles/{id}/dressup: owned items (every free item included), saved looks, the balance.</summary>
    public class DressUpState
    {
        public long profileId;
        public int? sparks;
        public List<long> ownedItemIds;
        public List<long> purchasedItemIds;
        public List<Shangar> shangars;
        public int maxShangars;
    }

    /// <summary>POST /profiles/{id}/dressup/items/{itemId}/buy (201, or 200 with duplicate: true for the same id).</summary>
    public class DressUpBuyResult
    {
        public bool duplicate;
        public long profileId;
        public long itemId;
        public int pricePaid;
        public string acquiredAt;
        public SparksBalance balance;
    }

    public class ShangarRequest
    {
        public string idol;
        public Dictionary<string, long> items;
        public string name;          // optional (backend b95b38a): ≤ 40, null = unnamed (null is not sent: ApiClient ignores nulls)
    }

    public class ShangarResponse
    {
        public Shangar shangar;
    }

    public class ShangarDeleted
    {
        public bool deleted;
        public long id;
    }

    public interface IDressUpApi
    {
        Task<DressUpCatalog> GetDressUpCatalog();
        Task<DressUpState> GetDressUp(long profileId);
        Task<DressUpBuyResult> BuyDressUpItem(long profileId, long itemId, string transactionId);
        Task<ShangarResponse> SaveShangar(long profileId, ShangarRequest request);
        Task<ShangarDeleted> DeleteShangar(long profileId, long shangarId);
    }

    /// <summary>Sizes and limits of Dress Up (one place, like AudioConfig).</summary>
    public static class DressUpConfig
    {
        public const int DefaultCanvas = 2048;          // the backend's default when an idol says nothing
        public const int PreviewMaxPixels = 1024;       // the big preview loads each layer at most this large (memory)
        public const int ThumbMaxPixels = 256;          // the server's thumbnails fit inside 256 × 256
        public const int DefaultMaxShangars = 50;
        public const int DownloadTimeoutSeconds = 60;
        public const string CacheFolderName = "dressup";   // under Application.persistentDataPath
        public const string ExportPrefix = "SatsangSpark_Shangar_";
        public const string GalleryFolder = "Satsang Spark";   // Pictures/Satsang Spark on Android
    }

    /// <summary>What a tile in the item grid shows.</summary>
    public enum DressUpItemState { Locked, Owned, Worn }

    /// <summary>Which copy of a file: the big layer (full canvas) or the small thumbnail.</summary>
    public enum DressUpImageKind { Base, BaseThumb, Item, ItemThumb }

    /// <summary>One layer of a look, bottom first: the base, then one item per category in layer order.</summary>
    public struct DressUpLayer
    {
        public string Category;      // null for the base
        public DressUpItem Item;     // null for the base
        public DressUpImageKind Kind;
        public long Id;              // item id (0 for the base)
        public string Url;
        public string Version;
        public long Size;
        public int OffsetX;
        public int OffsetY;

        public override string ToString() => (Category ?? "base") + ":" + Id.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A rectangle in output pixels, top-left origin.</summary>
    public struct LayerRect
    {
        public float X, Y, Width, Height;
        public LayerRect(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
    }

    // ---- Rules (pure, EditMode-tested) ----

    public static class DressUpRules
    {
        /// <summary>Gujarati when the app language is Gujarati and Loyadham wrote it, else English.</summary>
        public static string Text(DressUpName n, string language)
        {
            if (n == null) return string.Empty;
            bool gujarati = language != null && language.StartsWith("gu", StringComparison.OrdinalIgnoreCase);
            if (gujarati && !string.IsNullOrWhiteSpace(n.gu)) return n.gu.Trim();
            return (n.en ?? n.gu ?? string.Empty).Trim();
        }

        public static DressUpIdol Idol(DressUpCatalog catalog, string key) =>
            catalog?.idols?.FirstOrDefault(i => i != null && i.key == key);

        /// <summary>The idol's canvas (the backend's default 2048 × 2048 when unknown or broken).</summary>
        public static (int width, int height) Canvas(DressUpIdol idol)
        {
            int w = idol?.canvas?.width ?? 0, h = idol?.canvas?.height ?? 0;
            return (w > 0 ? w : DressUpConfig.DefaultCanvas, h > 0 ? h : DressUpConfig.DefaultCanvas);
        }

        /// <summary>The categories bottom → top (the server's layer order; key as a tie-break).</summary>
        public static List<DressUpCategory> Categories(DressUpIdol idol) =>
            (idol?.categories ?? new List<DressUpCategory>())
            .Where(c => c != null && !string.IsNullOrEmpty(c.key))
            .OrderBy(c => c.layerOrder).ThenBy(c => c.key, StringComparer.Ordinal)
            .ToList();

        /// <summary>A category's items in the admin's order.</summary>
        public static List<DressUpItem> Items(DressUpCategory category) =>
            (category?.items ?? new List<DressUpItem>())
            .Where(i => i != null && i.id > 0)
            .OrderBy(i => i.sortOrder).ThenBy(i => i.id)
            .ToList();

        public static bool IsFree(DressUpItem item) => item != null && item.price <= 0;

        /// <summary>Free items belong to every profile; others only once bought (the server's ownedItemIds).</summary>
        public static bool Owns(DressUpState state, DressUpItem item) =>
            item != null && (IsFree(item) || (state?.ownedItemIds != null && state.ownedItemIds.Contains(item.id)));

        public static DressUpItemState StateOf(DressUpItem item, DressUpState state, IReadOnlyDictionary<string, long> worn, string category)
        {
            if (item == null) return DressUpItemState.Locked;
            if (worn != null && category != null && worn.TryGetValue(category, out var id) && id == item.id) return DressUpItemState.Worn;
            return Owns(state, item) ? DressUpItemState.Owned : DressUpItemState.Locked;
        }

        /// <summary>Tap on an owned item: wear it (replacing the category's item), tap it again: take it off.</summary>
        public static Dictionary<string, long> Toggle(IReadOnlyDictionary<string, long> worn, string category, long itemId)
        {
            var next = worn == null ? new Dictionary<string, long>() : new Dictionary<string, long>(worn.ToDictionary(p => p.Key, p => p.Value));
            if (string.IsNullOrEmpty(category) || itemId <= 0) return next;
            if (next.TryGetValue(category, out var current) && current == itemId) next.Remove(category);
            else next[category] = itemId;
            return next;
        }

        public static DressUpItem FindItem(DressUpIdol idol, string category, long itemId) =>
            Categories(idol).FirstOrDefault(c => c.key == category)?.items?.FirstOrDefault(i => i != null && i.id == itemId);

        /// <summary>
        /// The layers of a look, bottom first: the base (if uploaded), then for each category in layer order the worn
        /// item of that category. Items the catalogue no longer has (or of another category) are left out.
        /// </summary>
        public static List<DressUpLayer> Layers(DressUpIdol idol, IReadOnlyDictionary<string, long> worn, bool thumbnails = false)
        {
            var layers = new List<DressUpLayer>();
            if (idol == null) return layers;
            var b = idol.baseImage;
            if (b != null)
            {
                var url = thumbnails ? b.thumbnail?.url : b.url;
                var version = thumbnails ? b.thumbnail?.version : b.version;
                if (!string.IsNullOrWhiteSpace(url))
                    layers.Add(new DressUpLayer { Kind = thumbnails ? DressUpImageKind.BaseThumb : DressUpImageKind.Base, Url = url, Version = version });
            }
            if (worn == null) return layers;
            foreach (var c in Categories(idol))
            {
                if (!worn.TryGetValue(c.key, out var id)) continue;
                var item = c.items?.FirstOrDefault(i => i != null && i.id == id);
                var file = thumbnails ? item?.thumbnail : item?.image;
                if (item == null || string.IsNullOrWhiteSpace(file?.url)) continue;
                layers.Add(new DressUpLayer
                {
                    Category = c.key, Item = item, Id = item.id, Kind = thumbnails ? DressUpImageKind.ItemThumb : DressUpImageKind.Item,
                    Url = file.url, Version = file.version, Size = thumbnails ? 0 : file.size,
                    OffsetX = item.offset?.x ?? 0, OffsetY = item.offset?.y ?? 0,
                });
            }
            return layers;
        }

        /// <summary>
        /// Where a layer is drawn in an output of <paramref name="outWidth"/> × <paramref name="outHeight"/>: the whole
        /// output (every layer is canvas-sized), moved by the offset scaled from canvas pixels.
        /// </summary>
        public static LayerRect Place(int canvasWidth, int canvasHeight, int offsetX, int offsetY, float outWidth, float outHeight)
        {
            float sx = canvasWidth > 0 ? outWidth / canvasWidth : 0f;
            float sy = canvasHeight > 0 ? outHeight / canvasHeight : 0f;
            return new LayerRect(offsetX * sx, offsetY * sy, outWidth, outHeight);
        }

        /// <summary>The offset as a percentage of the canvas (UI Toolkit left / top in %; the layers scale together).</summary>
        public static (float left, float top) OffsetPercent(int canvasWidth, int canvasHeight, int offsetX, int offsetY) =>
            (canvasWidth > 0 ? offsetX * 100f / canvasWidth : 0f, canvasHeight > 0 ? offsetY * 100f / canvasHeight : 0f);

        /// <summary>The preview's size: the canvas' shape, as wide as possible, never taller than <paramref name="maxHeight"/>.</summary>
        public static (float width, float height) Fit(float availableWidth, float maxHeight, int canvasWidth, int canvasHeight)
        {
            if (availableWidth <= 0 || canvasWidth <= 0 || canvasHeight <= 0) return (0f, 0f);
            float ratio = (float)canvasHeight / canvasWidth;
            float w = availableWidth, h = w * ratio;
            if (maxHeight > 0 && h > maxHeight) { h = maxHeight; w = h / ratio; }
            return (w, h);
        }

        /// <summary>The size a layer is loaded at: the file's size, at most <paramref name="max"/> on the long side (aspect kept).</summary>
        public static (int width, int height) LoadSize(int width, int height, int max)
        {
            if (width <= 0 || height <= 0) return (0, 0);
            if (max <= 0 || (width <= max && height <= max)) return (width, height);
            float s = (float)max / Math.Max(width, height);
            return (Math.Max(1, (int)Math.Round(width * s)), Math.Max(1, (int)Math.Round(height * s)));
        }

        /// <summary>A Download is the full canvas (never the preview's size).</summary>
        public static (int width, int height) ExportSize(DressUpIdol idol) => Canvas(idol);

        /// <summary>What Save sends: the worn items of this idol's categories (at least one, else nothing to save).</summary>
        public static Dictionary<string, long> SaveItems(DressUpIdol idol, IReadOnlyDictionary<string, long> worn)
        {
            var keys = new HashSet<string>(Categories(idol).Select(c => c.key));
            return (worn ?? new Dictionary<string, long>()).Where(p => keys.Contains(p.Key) && p.Value > 0).ToDictionary(p => p.Key, p => p.Value);
        }

        public static bool CanSave(DressUpIdol idol, IReadOnlyDictionary<string, long> worn, bool offline, bool busy) =>
            !offline && !busy && SaveItems(idol, worn).Count > 0;

        /// <summary>Buying needs the internet and a playing profile; the server decides the rest.</summary>
        public static bool CanBuy(DressUpItem item, DressUpState state, bool offline, bool busy) =>
            item != null && !IsFree(item) && !Owns(state, item) && !offline && !busy;

        /// <summary>The known balance is below the price: say so at once (no call; the server stays the judge).</summary>
        public static bool NotEnough(int? balance, DressUpItem item) => balance.HasValue && item != null && balance.Value < item.price;

        public static int MaxShangars(DressUpState state) => state != null && state.maxShangars > 0 ? state.maxShangars : DressUpConfig.DefaultMaxShangars;

        /// <summary>Saved looks newest first (the server's order: id descending).</summary>
        public static List<Shangar> Gallery(DressUpState state) =>
            (state?.shangars ?? new List<Shangar>()).Where(s => s != null && s.id > 0).OrderByDescending(s => s.id).ToList();

        /// <summary>The export prefix, the Shangar id, then .png (no personal data in the file name).</summary>
        public static string ExportFileName(long shangarId) =>
            DressUpConfig.ExportPrefix + shangarId.ToString(CultureInfo.InvariantCulture) + ".png";

        /// <summary>The attempt slot of one purchase (RewardAttempts: one transactionId per item and profile).</summary>
        public static string BuyAction(long itemId) => "dressup_buy_" + itemId.ToString(CultureInfo.InvariantCulture);

        // ---- the offline cache (file names by id + version) ----

        public static string Prefix(DressUpImageKind kind)
        {
            switch (kind)
            {
                case DressUpImageKind.Base: return "base_";
                case DressUpImageKind.BaseThumb: return "basethumb_";
                case DressUpImageKind.ItemThumb: return "thumb_";
                default: return "item_";
            }
        }

        /// <summary>The kind's prefix, the owner (item id or idol key), the version, then .png: a new version is a new file;
        /// the old one is pruned.</summary>
        public static string FileName(DressUpImageKind kind, string owner, string version, string url) =>
            string.IsNullOrWhiteSpace(url) ? null : Prefix(kind) + SafeOwner(owner) + "_" + MusicRules.SafeVersion(version, url) + ".png";

        public static string FileName(DressUpLayer layer, string idolKey) =>
            FileName(layer.Kind, layer.Item == null ? idolKey : layer.Id.ToString(CultureInfo.InvariantCulture), layer.Version, layer.Url);

        static string SafeOwner(string s)
        {
            var clean = new string((s ?? string.Empty).Where(c => c < 128 && (char.IsLetterOrDigit(c) || c == '-')).Take(32).ToArray());
            return clean.Length > 0 ? clean : "x";
        }

        /// <summary>Every file the catalogue uses (bases, items, thumbnails): the rest is deleted after a fresh catalogue.</summary>
        public static HashSet<string> WantedFiles(DressUpCatalog catalog)
        {
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var idol in catalog?.idols ?? new List<DressUpIdol>())
            {
                if (idol == null) continue;
                var b = idol.baseImage;
                if (b != null)
                {
                    Add(keep, FileName(DressUpImageKind.Base, idol.key, b.version, b.url));
                    Add(keep, FileName(DressUpImageKind.BaseThumb, idol.key, b.thumbnail?.version, b.thumbnail?.url));
                }
                foreach (var c in Categories(idol))
                foreach (var i in Items(c))
                {
                    var id = i.id.ToString(CultureInfo.InvariantCulture);
                    Add(keep, FileName(DressUpImageKind.Item, id, i.image?.version, i.image?.url));
                    Add(keep, FileName(DressUpImageKind.ItemThumb, id, i.thumbnail?.version, i.thumbnail?.url));
                }
            }
            return keep;
        }

        static void Add(HashSet<string> set, string name) { if (name != null) set.Add(name); }

        public static readonly string[] Prefixes = { "base_", "basethumb_", "item_", "thumb_" };

        /// <summary>What a refused purchase / save / delete says (toast or popup text key).</summary>
        public static string ErrorKey(ApiException e)
        {
            if (e == null) return "common.error";
            if (e.IsNetwork) return "dressup.connect";
            switch (e.Code)
            {
                case "PROFILE_NOT_ACTIVE": return "home.not_active";
                case "ALREADY_OWNED": return "dressup.already_owned";
                case "INSUFFICIENT_SPARKS": return "dressup.not_enough_title";
                case "ITEM_UNAVAILABLE":
                case "ITEM_NOT_FOUND": return "dressup.item_unavailable";
                case "ITEM_NOT_OWNED": return "dressup.item_not_owned";
                case "SHANGAR_LIMIT": return "dressup.limit";
                case "SHANGAR_NAME_BLOCKED": return "dressup.name_blocked";
                case "IDOL_NOT_FOUND":
                case "CATEGORY_NOT_FOUND":
                case "ITEM_CATEGORY_MISMATCH": return "dressup.item_unavailable";
                default: return "common.error";
            }
        }
    }

    // ---- Compositing (pure: the Download renders the look at full canvas size) ----

    /// <summary>
    /// Draws one layer over another, "source over" with straight alpha, on Unity's pixel arrays (rows bottom → top, as
    /// Texture2D.GetPixels32 gives them). The offset is in image coordinates: x → right, y → down.
    /// </summary>
    public static class ShangarCompositor
    {
        public static void Blend(UnityEngine.Color32[] dest, int destWidth, int destHeight,
            UnityEngine.Color32[] src, int srcWidth, int srcHeight, int offsetX, int offsetY)
        {
            if (dest == null || src == null || destWidth <= 0 || destHeight <= 0 || srcWidth <= 0 || srcHeight <= 0) return;
            if (dest.Length < destWidth * destHeight || src.Length < srcWidth * srcHeight) return;
            // Source row sy (bottom-up) lands on destination row dy (bottom-up): top-aligned, then moved down by offsetY.
            int rowShift = destHeight - srcHeight - offsetY;
            for (int sy = 0; sy < srcHeight; sy++)
            {
                int dy = sy + rowShift;
                if (dy < 0 || dy >= destHeight) continue;
                int srcRow = sy * srcWidth, destRow = dy * destWidth;
                int x0 = Math.Max(0, -offsetX), x1 = Math.Min(srcWidth, destWidth - offsetX);
                for (int sx = x0; sx < x1; sx++)
                {
                    var s = src[srcRow + sx];
                    if (s.a == 0) continue;
                    int di = destRow + sx + offsetX;
                    if (s.a == 255) { dest[di] = s; continue; }
                    dest[di] = Over(s, dest[di]);
                }
            }
        }

        /// <summary>One pixel: <paramref name="s"/> over <paramref name="d"/> (straight alpha, rounded).</summary>
        public static UnityEngine.Color32 Over(UnityEngine.Color32 s, UnityEngine.Color32 d)
        {
            int sa = s.a, da = d.a * (255 - sa) / 255;
            int oa = sa + da;
            if (oa <= 0) return new UnityEngine.Color32(0, 0, 0, 0);
            byte C(byte sc, byte dc) => (byte)((sc * sa + dc * da + oa / 2) / oa);
            return new UnityEngine.Color32(C(s.r, d.r), C(s.g, d.g), C(s.b, d.b), (byte)oa);
        }
    }

    // ---- Caches ----

    /// <summary>
    /// Per playable profile: the last GET /profiles/{id}/dressup (owned items, saved looks) and the look being dressed
    /// per idol, in secure storage (account data, like the Sparks cache). Cleared at log out / account deletion.
    /// </summary>
    public sealed class DressUpCache
    {
        public const string Key = "ss_dressup_cache";

        public sealed class Data
        {
            public Dictionary<long, DressUpState> states = new Dictionary<long, DressUpState>();
            public Dictionary<string, Dictionary<string, long>> looks = new Dictionary<string, Dictionary<string, long>>();
            public Dictionary<string, string> names = new Dictionary<string, string>();   // "profileId:shangarId" → the name given at Save (device only)
        }

        readonly IKeyValueStore store;
        Data data;

        public DressUpCache(IKeyValueStore store) { this.store = store; }

        Data D
        {
            get
            {
                if (data != null) return data;
                try { data = JsonConvert.DeserializeObject<Data>(store?.Get(Key) ?? ""); }
                catch (Exception) { data = null; }
                data ??= new Data();
                data.states ??= new Dictionary<long, DressUpState>();
                data.looks ??= new Dictionary<string, Dictionary<string, long>>();
                data.names ??= new Dictionary<string, string>();
                return data;
            }
        }

        static string LookKey(long profileId, string idol) => profileId.ToString(CultureInfo.InvariantCulture) + ":" + idol;

        public DressUpState State(long profileId) => D.states.TryGetValue(profileId, out var s) ? s : null;

        public void Put(long profileId, DressUpState s)
        {
            if (s == null || profileId <= 0) return;
            D.states[profileId] = s;
            Save();
        }

        public Dictionary<string, long> Look(long profileId, string idol) =>
            D.looks.TryGetValue(LookKey(profileId, idol), out var l) && l != null ? new Dictionary<string, long>(l) : new Dictionary<string, long>();

        public void PutLook(long profileId, string idol, IReadOnlyDictionary<string, long> look)
        {
            if (profileId <= 0 || string.IsNullOrEmpty(idol)) return;
            D.looks[LookKey(profileId, idol)] = look == null ? new Dictionary<string, long>() : look.ToDictionary(p => p.Key, p => p.Value);
            Save();
        }

        static string NameKey(long profileId, long shangarId) =>
            profileId.ToString(CultureInfo.InvariantCulture) + ":" + shangarId.ToString(CultureInfo.InvariantCulture);

        /// <summary>The name given to a saved Shangar on this device (null: none; the row then says "{Idol} Shangar").</summary>
        public string Name(long profileId, long shangarId) =>
            D.names.TryGetValue(NameKey(profileId, shangarId), out var n) ? n : null;

        public void PutName(long profileId, long shangarId, string name)
        {
            if (profileId <= 0 || shangarId <= 0) return;
            name = ShangarNames.Clean(name);
            if (name == null) { RemoveName(profileId, shangarId); return; }
            D.names[NameKey(profileId, shangarId)] = name;
            Save();
        }

        public void RemoveName(long profileId, long shangarId)
        {
            if (D.names.Remove(NameKey(profileId, shangarId))) Save();
        }

        public void Clear()
        {
            data = new Data();
            store?.Delete(Key);
        }

        void Save() => store?.Set(Key, JsonConvert.SerializeObject(D));
    }

    // ---- Service ----

    /// <summary>
    /// Dress Up (Milestone 2, chunk 2.5B; contract 6.1). The catalogue is public (plain device storage: names, prices and
    /// urls, nothing personal); each profile's owned items and saved looks are in secure storage. Refreshes never throw
    /// (offline keeps the saved data and sets the offline flag); Buy / Save / Delete throw <see cref="ApiException"/> for
    /// the screen to explain. A purchase sends one transactionId per item and profile, kept after a network error so the
    /// retry is the SAME request (the server answers duplicate: true and charges once).
    /// </summary>
    public sealed class DressUpService
    {
        public const string CatalogKey = "ss_dressup_catalog";

        readonly IDressUpApi api;
        readonly IKeyValueStore plain;
        readonly HashSet<long> offline = new HashSet<long>();
        readonly Dictionary<long, Task<DressUpState>> runningStates = new Dictionary<long, Task<DressUpState>>();
        Task<DressUpCatalog> runningCatalog;

        public DressUpCache Cache { get; }
        public RewardAttempts Attempts { get; }

        public DressUpCatalog Catalog { get; private set; }

        /// <summary>The last catalogue refresh could not reach the server (the saved one is shown).</summary>
        public bool CatalogOffline { get; private set; }

        /// <summary>A catalogue from the server arrived in this app session (only then are old image files deleted).</summary>
        public bool CatalogFetched { get; private set; }

        public event Action CatalogChanged;

        /// <summary>A profile's owned items / saved looks (or its offline flag) changed.</summary>
        public event Action<long> StateChanged;

        /// <summary>A purchase answered with the new balance (Sparks takes it; then a fresh GET).</summary>
        public event Action<SparksBalance> Spent;

        public DressUpService(IDressUpApi api, IKeyValueStore plain, DressUpCache cache, RewardAttempts attempts)
        {
            this.api = api;
            this.plain = plain;
            Cache = cache;
            Attempts = attempts;
            try { Catalog = JsonConvert.DeserializeObject<DressUpCatalog>(plain?.Get(CatalogKey) ?? ""); }
            catch (Exception) { Catalog = null; }
        }

        public DressUpState CachedState(long profileId) => Cache.State(profileId);

        /// <summary>The last call for this profile could not reach the server: Buy / Save / Delete wait for the internet.</summary>
        public bool IsOffline(long profileId) => offline.Contains(profileId);

        void Reached(long profileId) { if (offline.Remove(profileId)) StateChanged?.Invoke(profileId); }

        void Failed(long profileId, ApiException e)
        {
            if (e.IsNetwork) { if (offline.Add(profileId)) StateChanged?.Invoke(profileId); }
            else Reached(profileId);
        }

        /// <summary>GET /dressup/idols → saved on the device. Never throws; calls while one runs share it.</summary>
        public Task<DressUpCatalog> RefreshCatalog()
        {
            if (runningCatalog != null) return runningCatalog;
            var run = DoRefreshCatalog();
            if (!run.IsCompleted) runningCatalog = run;
            return run;
        }

        async Task<DressUpCatalog> DoRefreshCatalog()
        {
            try
            {
                var c = await api.GetDressUpCatalog();
                if (c != null)
                {
                    Catalog = c;
                    plain?.Set(CatalogKey, JsonConvert.SerializeObject(c));
                }
                CatalogOffline = false;
                CatalogFetched = true;
            }
            catch (ApiException e) { CatalogOffline = e.IsNetwork; }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
                CatalogOffline = true;
            }
            finally { runningCatalog = null; }
            CatalogChanged?.Invoke();
            return Catalog;
        }

        /// <summary>GET /profiles/{id}/dressup → cache. Never throws (offline / errors keep the saved state).</summary>
        public Task<DressUpState> RefreshState(long profileId)
        {
            if (profileId <= 0) return Task.FromResult<DressUpState>(null);
            if (runningStates.TryGetValue(profileId, out var r)) return r;
            var run = DoRefreshState(profileId);
            if (!run.IsCompleted) runningStates[profileId] = run;
            return run;
        }

        async Task<DressUpState> DoRefreshState(long profileId)
        {
            try
            {
                var s = await api.GetDressUp(profileId);
                Reached(profileId);
                if (s != null)
                {
                    if (s.profileId <= 0) s.profileId = profileId;
                    Cache.Put(profileId, s);
                    StateChanged?.Invoke(profileId);
                }
                return s;
            }
            catch (ApiException e) { Failed(profileId, e); return null; }
            catch (Exception e) { UnityEngine.Debug.LogException(e); return null; }
            finally { runningStates.Remove(profileId); }
        }

        /// <summary>
        /// POST …/dressup/items/{itemId}/buy with the pending transactionId of this item (a new one unless a network error
        /// left one). Success: the item is owned (cached), the new balance goes to Sparks. Throws ApiException; a network
        /// error keeps the id for the retry, any server answer ends the attempt.
        /// </summary>
        public async Task<DressUpBuyResult> Buy(long profileId, DressUpItem item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            var action = DressUpRules.BuyAction(item.id);
            var id = Attempts.IdFor(action, profileId);
            DressUpBuyResult r;
            try { r = await api.BuyDressUpItem(profileId, item.id, id); }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Attempts.Done(action, profileId);
                Failed(profileId, e);
                if (e.Code == "ALREADY_OWNED" || e.Code == "INSUFFICIENT_SPARKS") _ = RefreshState(profileId);
                if (e.Code == "ITEM_UNAVAILABLE" || e.Code == "ITEM_NOT_FOUND") _ = RefreshCatalog();
                throw;
            }
            Attempts.Done(action, profileId);
            Reached(profileId);
            MarkOwned(profileId, item.id, r?.balance?.balance);
            if (r?.balance != null)
            {
                if (r.balance.profileId <= 0) r.balance.profileId = profileId;
                Spent?.Invoke(r.balance);
            }
            return r;
        }

        void MarkOwned(long profileId, long itemId, int? balance)
        {
            var s = CachedState(profileId) ?? new DressUpState { profileId = profileId };
            s.ownedItemIds ??= new List<long>();
            s.purchasedItemIds ??= new List<long>();
            if (!s.ownedItemIds.Contains(itemId)) s.ownedItemIds.Add(itemId);
            if (!s.purchasedItemIds.Contains(itemId)) s.purchasedItemIds.Add(itemId);
            if (balance.HasValue) s.sparks = balance;
            Cache.Put(profileId, s);
            StateChanged?.Invoke(profileId);
        }

        /// <summary>
        /// POST …/dressup/shangars: saves the look (online only). Throws ApiException. The optional <paramref name="name"/>
        /// (redesign, 5 Dec 2026) is kept on this device only (the backend stores no name yet).
        /// </summary>
        public async Task<Shangar> Save(long profileId, string idol, IReadOnlyDictionary<string, long> items, string name = null)
        {
            ShangarResponse r;
            name = ShangarNames.Clean(name);   // sent to the server (null: unnamed, not sent)
            try { r = await api.SaveShangar(profileId, new ShangarRequest { idol = idol, items = items.ToDictionary(p => p.Key, p => p.Value), name = name }); }
            catch (ApiException e)
            {
                Failed(profileId, e);
                if (e.Code == "ITEM_NOT_OWNED") _ = RefreshState(profileId);
                throw;
            }
            Reached(profileId);
            var saved = r?.shangar;
            if (saved != null)
            {
                var s = CachedState(profileId) ?? new DressUpState { profileId = profileId };
                s.shangars ??= new List<Shangar>();
                s.shangars.RemoveAll(x => x == null || x.id == saved.id);
                s.shangars.Insert(0, saved);
                Cache.Put(profileId, s);
                // The server's name is the one shown (kept in the cached state, so offline too). The device copy is only a
                // fallback for a server that answered without it.
                if (string.IsNullOrWhiteSpace(saved.name)) Cache.PutName(profileId, saved.id, name);
                else Cache.RemoveName(profileId, saved.id);
                StateChanged?.Invoke(profileId);
            }
            return saved;
        }

        /// <summary>DELETE …/dressup/shangars/{id} (online only). Throws ApiException.</summary>
        public async Task Delete(long profileId, long shangarId)
        {
            try { await api.DeleteShangar(profileId, shangarId); }
            catch (ApiException e)
            {
                Failed(profileId, e);
                if (e.Status != 404) throw;   // already gone: remove it here too
            }
            Reached(profileId);
            var s = CachedState(profileId);
            if (s?.shangars != null && s.shangars.RemoveAll(x => x == null || x.id == shangarId) > 0) Cache.Put(profileId, s);
            Cache.RemoveName(profileId, shangarId);
            StateChanged?.Invoke(profileId);
        }

        /// <summary>The look being dressed (kept on the device per profile and idol, so it comes back offline too).</summary>
        public Dictionary<string, long> Look(long profileId, string idol) => Cache.Look(profileId, idol);

        /// <summary>The name given to a saved Shangar on this device, or null.</summary>
        public string ShangarName(long profileId, long shangarId) => Cache.Name(profileId, shangarId);

        public void KeepLook(long profileId, string idol, IReadOnlyDictionary<string, long> look) => Cache.PutLook(profileId, idol, look);

        /// <summary>Log out / account deleted: nothing of the old account stays (the public catalogue may).</summary>
        public void Clear()
        {
            Cache.Clear();
            offline.Clear();
        }
    }
}
