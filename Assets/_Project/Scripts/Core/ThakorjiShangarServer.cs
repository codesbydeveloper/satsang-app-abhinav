using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- Thakorji Shangar on the server (part 3, backend migration 043, docs/postman-shangar.md; see /api-docs.json) ----
    // The artwork stays in the app; the server knows each item only by its stable key "<group>:<slug>"
    // (ShangarPart.Key, docs/thakorji-shangar-keys.md). Positions are never sent.

    public class ShangarServerCategory
    {
        public string key;            // headwear, upper_wear, lower_wear, bracelets, accessories, shoes, earrings, backgrounds
        public DressUpName name;
        public int layerOrder;
        public bool locked;
    }

    public class ShangarServerGroup
    {
        public string key;            // head, kalgi, top, … (ThakorjiShangarCatalog.GroupKeys)
        public DressUpName name;
        public string category;
    }

    public class ShangarServerItem
    {
        public string catalogKey;
        public string group;
        public string category;
        public DressUpName name;
        public int price;             // 0 = Free (every profile owns it)
        public bool free;
        public bool active;           // false: hidden from the lists (still drawn in old saved looks)
        public bool locked;           // its category is locked: no buying, no saving
        public int sortOrder;
        public bool owned;
    }

    /// <summary>GET /profiles/{id}/dressup/thakorji-shangar: categories (locks), groups, items with price and owned.</summary>
    public class ThakorjiShangarState
    {
        public string idol;
        public bool active;
        public List<ShangarServerCategory> categories;
        public List<string> lockedCategories;
        public List<ShangarServerGroup> groups;
        public List<ShangarServerItem> items;
        public string catalogVersion;
        public long profileId;
        public int? sparks;
        public int maxShangars;
    }

    public class ThakorjiShangarBuyResult
    {
        public bool duplicate;
        public string catalogKey;
        public long profileId;
        public long itemId;
        public int pricePaid;
        public string acquiredAt;
        public SparksBalance balance;
    }

    /// <summary>A saved Thakorji look: catalog keys only (in the app's group order); no scene = transparent.</summary>
    public class ThakorjiLook
    {
        public long id;
        public string idol;
        public string name;
        public List<string> catalogKeys;
        public string createdAt;
    }

    public class ThakorjiLookList
    {
        public List<ThakorjiLook> looks;
    }

    public class ThakorjiLookRequest
    {
        public string name;           // optional, null is not sent
        public List<string> catalogKeys;
    }

    public class ThakorjiLookResponse
    {
        public ThakorjiLook look;
    }

    public class ThakorjiLookDeleted
    {
        public bool deleted;
        public long id;
    }

    public interface IThakorjiShangarApi
    {
        Task<ThakorjiShangarState> GetThakorjiShangar(long profileId);
        Task<ThakorjiShangarBuyResult> BuyThakorjiShangarItem(long profileId, string catalogKey, string transactionId);
        Task<ThakorjiLookList> GetThakorjiLooks(long profileId);
        Task<ThakorjiLookResponse> SaveThakorjiLook(long profileId, ThakorjiLookRequest request);
        Task<ThakorjiLookDeleted> DeleteThakorjiLook(long profileId, long lookId);
    }

    /// <summary>What an item's card shows.</summary>
    public enum ShangarPriceTag { Free, Price, Owned }

    /// <summary>The screen's catalogue state: loading, failed (error + Retry, never "everything free"), ready.</summary>
    public enum ShangarCatalogState { Loading, Error, Ready }

    /// <summary>Why a look cannot be saved (nothing is sent then).</summary>
    public enum ShangarSaveProblem { None, Empty, NotOwned, Locked, Unknown }

    /// <summary>The pure rules of the server-backed Thakorji Shangar (no Unity, no network).</summary>
    public static class ThakorjiShangarRules
    {
        public const string BackgroundsKey = "backgrounds";

        public static ShangarServerItem Item(ThakorjiShangarState state, string catalogKey)
        {
            if (state?.items == null || catalogKey == null) return null;
            foreach (var i in state.items)
                if (i != null && i.catalogKey == catalogKey) return i;
            return null;
        }

        public static bool IsFree(ShangarServerItem item) => item != null && (item.free || item.price <= 0);

        /// <summary>The profile may wear it without buying: owned, or free.</summary>
        public static bool Owns(ShangarServerItem item) => item != null && (item.owned || IsFree(item));

        public static ShangarPriceTag TagOf(ShangarServerItem item) =>
            IsFree(item) ? ShangarPriceTag.Free : item != null && item.owned ? ShangarPriceTag.Owned : ShangarPriceTag.Price;

        /// <summary>A server category lock (lockedCategories or the category's flag). Unknown state: only Backgrounds locked.</summary>
        public static bool CategoryLocked(ThakorjiShangarState state, string categoryKey)
        {
            if (categoryKey == null) return true;
            if (state == null) return categoryKey == BackgroundsKey;
            if (state.lockedCategories != null && state.lockedCategories.Contains(categoryKey)) return true;
            var c = state.categories?.Find(x => x != null && x.key == categoryKey);
            return c != null && c.locked;
        }

        public static bool ItemLocked(ThakorjiShangarState state, ShangarServerItem item) =>
            item == null || item.locked || CategoryLocked(state, item.category);

        /// <summary>Shown in the item lists: the server knows it and it is active (inactive items are hidden).</summary>
        public static bool Listed(ThakorjiShangarState state, string catalogKey)
        {
            var item = Item(state, catalogKey);
            return item != null && item.active;
        }

        /// <summary>The parts of a group to list, in the app's order (only items the server lists).</summary>
        public static List<ShangarPart> ListedParts(ThakorjiShangarState state, string groupKey)
        {
            var list = new List<ShangarPart>();
            if (state == null || groupKey == null || !ThakorjiShangarCatalog.Groups.TryGetValue(groupKey, out var g)) return list;
            foreach (var p in g.ActiveChoices())
                if (!p.IsNone && Listed(state, p.Key)) list.Add(p);
            return list;
        }

        /// <summary>The worn items' keys in the app's group order (the scene only when one is worn). Never positions.</summary>
        public static List<string> KeysOf(ShangarOutfit outfit)
        {
            var keys = new List<string>();
            if (outfit == null) return keys;
            foreach (var g in ThakorjiShangarCatalog.GroupKeys)
            {
                var key = ThakorjiShangarCatalog.KeyOf(g, outfit.Get(g));
                if (key != null) keys.Add(key);
            }
            return keys;
        }

        /// <summary>
        /// A saved look → an outfit (no scene = transparent). Every known key is drawn (inactive ones too: an old look keeps
        /// its picture); keys this app version does not have are skipped.
        /// </summary>
        public static ShangarOutfit OutfitOf(IEnumerable<string> keys)
        {
            var outfit = new ShangarOutfit();
            foreach (var key in keys ?? Enumerable.Empty<string>())
                if (ThakorjiShangarCatalog.TryFind(key, out var group, out var index)) Set(outfit, group, index);
            return outfit;
        }

        // Head / Kalgi have a coupling in ShangarOutfit.Set (Kalgi needs a Mukut): a look sets the slots directly.
        static void Set(ShangarOutfit outfit, string group, int index)
        {
            if (group == "kalgi") outfit.Kalgi = index;
            else if (group == "head") outfit.Head = index;
            else outfit.Set(group, index);
        }

        /// <summary>
        /// Takes off everything the profile may not wear now: unowned paid items, items of locked categories (Backgrounds
        /// today), and items the server does not know. True when the outfit changed. Never needed for the drawing of a
        /// saved look in Previous Shangars.
        /// </summary>
        public static bool KeepWearable(ThakorjiShangarState state, ShangarOutfit outfit)
        {
            if (state == null || outfit == null) return false;
            bool changed = false;
            foreach (var g in ThakorjiShangarCatalog.GroupKeys)
            {
                var key = ThakorjiShangarCatalog.KeyOf(g, outfit.Get(g));
                if (key == null) continue;
                var item = Item(state, key);
                if (item != null && Owns(item) && !ItemLocked(state, item)) continue;
                outfit.Set(g, g == "scene" ? -1 : 0);
                changed = true;
            }
            return changed;
        }

        /// <summary>What a tap on an item does.</summary>
        public enum TapAction { Wear, Buy, Locked, Unavailable }

        public static TapAction TapOf(ThakorjiShangarState state, string catalogKey)
        {
            var item = Item(state, catalogKey);
            if (item == null || !item.active) return TapAction.Unavailable;
            if (ItemLocked(state, item)) return TapAction.Locked;
            return Owns(item) ? TapAction.Wear : TapAction.Buy;
        }

        public static bool NotEnough(int? balance, ShangarServerItem item) => balance.HasValue && item != null && balance.Value < item.price;

        /// <summary>Only owned / free items of open categories may be saved; the problem is checked before anything is sent.</summary>
        public static ShangarSaveProblem SaveProblem(ThakorjiShangarState state, IReadOnlyCollection<string> keys)
        {
            if (keys == null || keys.Count == 0) return ShangarSaveProblem.Empty;
            foreach (var key in keys)
            {
                var item = Item(state, key);
                if (item == null) return ShangarSaveProblem.Unknown;
                if (ItemLocked(state, item)) return ShangarSaveProblem.Locked;
                if (!Owns(item)) return ShangarSaveProblem.NotOwned;
            }
            return ShangarSaveProblem.None;
        }

        public static string SaveProblemKey(ShangarSaveProblem problem)
        {
            switch (problem)
            {
                case ShangarSaveProblem.Empty: return "dressup.shangar_save_empty";
                case ShangarSaveProblem.NotOwned: return "dressup.item_not_owned";
                case ShangarSaveProblem.Locked: return "dressup.backgrounds_soon";
                case ShangarSaveProblem.Unknown: return "dressup.item_unavailable";
                default: return null;
            }
        }

        /// <summary>One transactionId slot per item and profile (kept after a network error: the retry charges once).</summary>
        public static string BuyAction(string catalogKey) => "shangar_buy_" + catalogKey;

        /// <summary>What a refused buy / save / delete says (the server's 50-look limit included).</summary>
        public static string ErrorKey(ApiException e)
        {
            if (e == null) return "common.error";
            if (e.Code == "CATEGORY_LOCKED") return "dressup.backgrounds_soon";
            if (e.Code == "DUPLICATE_GROUP" || e.Code == "UNKNOWN_CATALOG_KEY") return "dressup.item_unavailable";
            if (e.Code == "SHANGAR_NOT_FOUND") return "dressup.deleted";
            return DressUpRules.ErrorKey(e);
        }

        public static int MaxShangars(ThakorjiShangarState state) =>
            state != null && state.maxShangars > 0 ? state.maxShangars : DressUpConfig.DefaultMaxShangars;

        public static ShangarCatalogState CatalogState(bool loading, bool failed, ThakorjiShangarState state)
        {
            if (failed) return ShangarCatalogState.Error;   // never an older or a made-up "everything free" catalogue
            return state == null ? ShangarCatalogState.Loading : ShangarCatalogState.Ready;
        }
    }

    /// <summary>One row of Previous Shangars: a server Shangar (Krishna, server items) or a Thakorji look (keys).</summary>
    public sealed class SavedShangarEntry
    {
        public Shangar Shangar;
        public ThakorjiLook Look;
        public string CreatedAt => Shangar?.createdAt ?? Look?.createdAt;
        public long Id => Shangar?.id ?? Look?.id ?? 0;

        /// <summary>Both lists in one, newest first (ISO timestamps compare as text).</summary>
        public static List<SavedShangarEntry> Merge(IEnumerable<Shangar> shangars, IEnumerable<ThakorjiLook> looks)
        {
            var all = new List<SavedShangarEntry>();
            foreach (var s in shangars ?? Enumerable.Empty<Shangar>()) if (s != null) all.Add(new SavedShangarEntry { Shangar = s });
            foreach (var l in looks ?? Enumerable.Empty<ThakorjiLook>()) if (l != null) all.Add(new SavedShangarEntry { Look = l });
            return all.OrderByDescending(e => e.CreatedAt ?? "", StringComparer.Ordinal).ToList();
        }
    }

    /// <summary>
    /// The Thakorji Shangar of each profile on the server: the catalogue (prices, owned, active, locks), buying and saved
    /// looks. Nothing is cached on the device: the screen loads it on every open and shows an error with Retry when it
    /// cannot (never a "free" fallback). Spending happens only on the server; <see cref="Spent"/> passes its balance on.
    /// </summary>
    public sealed class ThakorjiShangarService
    {
        readonly IThakorjiShangarApi api;
        readonly Dictionary<long, ThakorjiShangarState> states = new Dictionary<long, ThakorjiShangarState>();
        readonly Dictionary<long, List<ThakorjiLook>> looks = new Dictionary<long, List<ThakorjiLook>>();
        readonly Dictionary<string, Task<ThakorjiShangarBuyResult>> buying = new Dictionary<string, Task<ThakorjiShangarBuyResult>>();

        public ThakorjiShangarService(IThakorjiShangarApi api, RewardAttempts attempts)
        {
            this.api = api;
            Attempts = attempts;
        }

        public RewardAttempts Attempts { get; }

        /// <summary>A profile's catalogue or looks changed.</summary>
        public event Action<long> Changed;

        /// <summary>A purchase answered with the new balance (Sparks takes it).</summary>
        public event Action<SparksBalance> Spent;

        /// <summary>The look Previous Shangars asked to wear again (taken by the Thakorji screen when it shows).</summary>
        public (long profileId, List<string> keys)? PendingWear { get; set; }

        public ThakorjiShangarState State(long profileId) => states.TryGetValue(profileId, out var s) ? s : null;

        /// <summary>The loaded looks (null before the first load in this session).</summary>
        public List<ThakorjiLook> Looks(long profileId) => looks.TryGetValue(profileId, out var l) ? l : null;

        /// <summary>GET …/thakorji-shangar. Throws ApiException (the screen shows the error and Retry).</summary>
        public async Task<ThakorjiShangarState> Load(long profileId)
        {
            var s = await api.GetThakorjiShangar(profileId);
            if (s != null)
            {
                if (s.profileId <= 0) s.profileId = profileId;
                states[profileId] = s;
                Changed?.Invoke(profileId);
            }
            return s;
        }

        /// <summary>GET …/thakorji-shangar/looks (newest first). Throws ApiException.</summary>
        public async Task<List<ThakorjiLook>> LoadLooks(long profileId)
        {
            var r = await api.GetThakorjiLooks(profileId);
            var list = r?.looks?.Where(l => l != null).ToList() ?? new List<ThakorjiLook>();
            looks[profileId] = list;
            Changed?.Invoke(profileId);
            return list;
        }

        /// <summary>
        /// POST …/buy { catalogKey, transactionId }. A second tap while one runs gets the same request (never two buys); a
        /// network error keeps the transactionId so the retry is the same purchase. Success: owned here, balance → Sparks.
        /// Throws ApiException.
        /// </summary>
        public Task<ThakorjiShangarBuyResult> Buy(long profileId, string catalogKey)
        {
            if (string.IsNullOrEmpty(catalogKey)) throw new ArgumentNullException(nameof(catalogKey));
            var slot = profileId.ToString(CultureInfo.InvariantCulture) + ":" + catalogKey;
            if (buying.TryGetValue(slot, out var running)) return running;
            var run = DoBuy(profileId, catalogKey, slot);
            if (!run.IsCompleted) buying[slot] = run;
            return run;
        }

        async Task<ThakorjiShangarBuyResult> DoBuy(long profileId, string catalogKey, string slot)
        {
            var action = ThakorjiShangarRules.BuyAction(catalogKey);
            try
            {
                var id = Attempts.IdFor(action, profileId);
                ThakorjiShangarBuyResult r;
                try { r = await api.BuyThakorjiShangarItem(profileId, catalogKey, id); }
                catch (ApiException e)
                {
                    if (!e.IsNetwork) Attempts.Done(action, profileId);
                    if (e.Code == "ALREADY_OWNED") MarkOwned(profileId, catalogKey);
                    throw;
                }
                Attempts.Done(action, profileId);
                MarkOwned(profileId, catalogKey);
                if (r?.balance != null)
                {
                    if (r.balance.profileId <= 0) r.balance.profileId = profileId;
                    var s = State(profileId);
                    if (s != null) s.sparks = r.balance.balance;
                    Spent?.Invoke(r.balance);
                }
                return r;
            }
            finally { buying.Remove(slot); }
        }

        void MarkOwned(long profileId, string catalogKey)
        {
            var item = ThakorjiShangarRules.Item(State(profileId), catalogKey);
            if (item == null || item.owned) return;
            item.owned = true;
            Changed?.Invoke(profileId);
        }

        /// <summary>
        /// POST …/looks { name, catalogKeys }. Checked first (<see cref="ThakorjiShangarRules.SaveProblem"/>): nothing is
        /// sent for an unowned paid item or a locked category (<see cref="ShangarSaveRefused"/>). Throws ApiException.
        /// </summary>
        public async Task<ThakorjiLook> SaveLook(long profileId, IReadOnlyCollection<string> keys, string name = null)
        {
            var problem = ThakorjiShangarRules.SaveProblem(State(profileId), keys);
            if (problem != ShangarSaveProblem.None) throw new ShangarSaveRefused(problem);
            var r = await api.SaveThakorjiLook(profileId, new ThakorjiLookRequest { name = ShangarNames.Clean(name), catalogKeys = keys.ToList() });
            var saved = r?.look;
            if (saved != null)
            {
                var list = Looks(profileId) ?? new List<ThakorjiLook>();
                list.RemoveAll(l => l.id == saved.id);
                list.Insert(0, saved);
                looks[profileId] = list;
                Changed?.Invoke(profileId);
            }
            return saved;
        }

        /// <summary>DELETE …/looks/{id}. 404 = already gone (removed here too). Throws other ApiExceptions.</summary>
        public async Task DeleteLook(long profileId, long lookId)
        {
            try { await api.DeleteThakorjiLook(profileId, lookId); }
            catch (ApiException e) { if (e.Status != 404) throw; }
            Looks(profileId)?.RemoveAll(l => l.id == lookId);
            Changed?.Invoke(profileId);
        }

        /// <summary>Log out / account deleted: nothing of the old account stays.</summary>
        public void Clear()
        {
            states.Clear();
            looks.Clear();
            PendingWear = null;
        }
    }

    /// <summary>A save the app refused before sending (unowned paid item, locked category, empty look).</summary>
    public sealed class ShangarSaveRefused : Exception
    {
        public ShangarSaveProblem Problem { get; }
        public ShangarSaveRefused(ShangarSaveProblem problem) : base("Shangar save refused: " + problem) { Problem = problem; }
    }
}
