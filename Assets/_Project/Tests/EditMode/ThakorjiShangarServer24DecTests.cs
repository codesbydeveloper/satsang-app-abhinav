using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Thakorji Shangar part 3 (24 Dec 2026; backend migration 043, docs/postman-shangar and docs/thakorji-shangar-keys):
    /// the stable catalog keys, the server catalogue (Free / price / owned, inactive items hidden, the server's category
    /// locks, an error with Retry and never a free fallback), buying (enough / not enough Sparks, one purchase per double
    /// tap), Save Shangar with keys only (refused for unowned or locked items), Previous Shangars (list, wear again, delete).
    /// </summary>
    public class ThakorjiShangarServer24DecTests
    {
        const string Cs = ".cs", Uxml = ".uxml", Json = ".json";
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- The server's key list (docs/thakorji-shangar-keys.md, 24 Dec 2026), in group order ----

        const string ServerKeys =
            "head:suvarna head:ruby head:lotus head:rose head:sky head:kesar head:white head:mayur head:violet head:red-dots head:emerald head:saffron head:kutch head:patola head:pearl " +
            "kalgi:peacock kalgi:fan " +
            "top:suvarna top:ruby top:lotus top:rose top:sky top:kesar top:white top:mayur top:violet top:red-dots top:emerald top:saffron top:kutch top:patola top:pearl " +
            "skirt:suvarna skirt:ruby skirt:lotus skirt:rose skirt:sky skirt:kesar skirt:white skirt:mayur skirt:violet skirt:red-dots skirt:emerald skirt:saffron skirt:kutch skirt:patola skirt:pearl " +
            "lengha:suvarna lengha:ruby lengha:lotus lengha:rose lengha:sky lengha:kesar lengha:white lengha:mayur lengha:violet " +
            "khes:suvarna khes:ruby khes:rose " +
            "haar:sun haar:ruby haar:turquoise haar:pearls haar:emerald haar:ruby-pearls " +
            "flowers:rose-jasmine flowers:marigold flowers:lotus flowers:jasmine flowers:rose flowers:mixed " +
            "hand:rose hand:lotus hand:gold-staff hand:daisy hand:sunflower hand:bouquet hand:peacock-staff hand:silver-staff hand:ruby-staff " +
            "jewelry:hathphool jewelry:gold-belt jewelry:turquoise-belt jewelry:pink-belt " +
            "shoes:suvarna shoes:ruby shoes:turquoise shoes:white shoes:lotus shoes:rose " +
            "earrings:jhumka earrings:mayur earrings:lotus earrings:ruby earrings:jasmine earrings:rose " +
            "scene:mandir scene:vrindavan scene:himalayas scene:sharad-purnima scene:waterfall scene:diwali scene:emerald scene:magenta scene:pink " +
            "gadi:ruby gadi:emerald gadi:blue";

        [Test]
        public void Keys_MatchTheServerList_ExactlyAndInOrder()
        {
            var expected = ServerKeys.Split(' ');
            Assert.AreEqual(108, expected.Length);
            CollectionAssert.AreEqual(expected, ThakorjiShangarCatalog.AllKeys().ToList(), "every item has the server's key");
            CollectionAssert.AllItemsAreUnique(expected);
        }

        [Test]
        public void Keys_FollowTheSlugRule_AndMapBackToTheItem()
        {
            Assert.AreEqual("rose-jasmine", ThakorjiShangarCatalog.Slug("Rose & jasmine"));
            Assert.AreEqual("red-dots", ThakorjiShangarCatalog.Slug("Red dots"));
            foreach (var groupKey in ThakorjiShangarCatalog.GroupKeys)
            foreach (var part in ThakorjiShangarCatalog.Groups[groupKey].Parts)
            {
                if (part.IsNone || part.Retired)
                {
                    Assert.IsNull(part.Key, groupKey + ": None / retired are no items");
                    continue;
                }
                Assert.AreEqual(groupKey + ":" + ThakorjiShangarCatalog.Slug(part.En), part.Key, "the key from the English name");
                Assert.IsTrue(ThakorjiShangarCatalog.TryFind(part.Key, out var g, out var i));
                Assert.AreEqual(groupKey, g);
                Assert.AreEqual(part.Index, i);
                Assert.AreEqual(part.Key, ThakorjiShangarCatalog.KeyOf(groupKey, part.Index));
            }
            Assert.IsFalse(ThakorjiShangarCatalog.TryFind("top:unknown", out _, out _), "an item this app does not have");
            Assert.IsFalse(ThakorjiShangarCatalog.TryFind("top 5", out _, out _));
            Assert.IsNull(ThakorjiShangarCatalog.KeyOf("jewelry", 1), "the retired slot");
            Assert.IsNull(ThakorjiShangarCatalog.KeyOf("scene", -1), "no scene");
        }

        // ---- A fake server ----

        static ShangarServerItem Item(string key, int price = 0, bool owned = false, bool active = true, string category = null)
        {
            ThakorjiShangarCatalog.TryFind(key, out var group, out _);
            category ??= ThakorjiShangarCatalog.AppCategoryGroups.First(p => p.Value.Contains(group)).Key;
            return new ShangarServerItem
            {
                catalogKey = key, group = group, category = category, price = price, free = price <= 0,
                active = active, owned = owned || price <= 0, locked = category == "backgrounds",
                name = new DressUpName { en = key, gu = key },
            };
        }

        /// <summary>Every item Free and active, Backgrounds locked (the server's start), then the given changes.</summary>
        static ThakorjiShangarState Catalogue(params ShangarServerItem[] changed)
        {
            var items = ThakorjiShangarCatalog.AllKeys().Select(k => Item(k)).ToList();
            foreach (var c in changed) items[items.FindIndex(i => i.catalogKey == c.catalogKey)] = c;
            return new ThakorjiShangarState
            {
                idol = "thakorji",
                active = true,
                categories = ThakorjiShangarCatalog.AppCategoryGroups.Keys
                    .Select(k => new ShangarServerCategory { key = k, locked = k == "backgrounds" }).ToList(),
                lockedCategories = new List<string> { "backgrounds" },
                items = items,
                sparks = 40,
                maxShangars = 50,
            };
        }

        sealed class FakeApi : IThakorjiShangarApi
        {
            public ThakorjiShangarState State = Catalogue(Item("top:sky", price: 50));
            public Exception LoadError, BuyError, SaveError, DeleteError;
            public TaskCompletionSource<ThakorjiShangarBuyResult> BuyGate;
            public int Loads, Buys, Saves, Deletes;
            public readonly List<string> TransactionIds = new List<string>();
            public ThakorjiLookRequest LastSave;
            public List<ThakorjiLook> Saved = new List<ThakorjiLook>();
            public int Balance = 100;

            public Task<ThakorjiShangarState> GetThakorjiShangar(long profileId)
            {
                Loads++;
                if (LoadError != null) throw LoadError;
                return Task.FromResult(State);
            }

            public Task<ThakorjiShangarBuyResult> BuyThakorjiShangarItem(long profileId, string catalogKey, string transactionId)
            {
                Buys++;
                TransactionIds.Add(transactionId);
                if (BuyError != null) throw BuyError;
                var price = ThakorjiShangarRules.Item(State, catalogKey)?.price ?? 0;
                var result = new ThakorjiShangarBuyResult
                {
                    catalogKey = catalogKey, profileId = profileId, pricePaid = price,
                    balance = new SparksBalance { balance = Balance - price },
                };
                return BuyGate != null ? BuyGate.Task : Task.FromResult(result);
            }

            public Task<ThakorjiLookList> GetThakorjiLooks(long profileId) =>
                Task.FromResult(new ThakorjiLookList { looks = Saved.ToList() });

            public Task<ThakorjiLookResponse> SaveThakorjiLook(long profileId, ThakorjiLookRequest request)
            {
                Saves++;
                LastSave = request;
                if (SaveError != null) throw SaveError;
                var look = new ThakorjiLook { id = 100 + Saves, idol = "thakorji", name = request.name, catalogKeys = request.catalogKeys, createdAt = "2026-12-24T10:00:0" + Saves + "Z" };
                Saved.Insert(0, look);
                return Task.FromResult(new ThakorjiLookResponse { look = look });
            }

            public Task<ThakorjiLookDeleted> DeleteThakorjiLook(long profileId, long lookId)
            {
                Deletes++;
                if (DeleteError != null) throw DeleteError;
                Saved.RemoveAll(l => l.id == lookId);
                return Task.FromResult(new ThakorjiLookDeleted { deleted = true, id = lookId });
            }
        }

        static T Run<T>(Task<T> task) => task.GetAwaiter().GetResult();
        static void Run(Task task) => task.GetAwaiter().GetResult();

        static ThakorjiShangarService Service(FakeApi api, out List<SparksBalance> spent)
        {
            var service = new ThakorjiShangarService(api, new RewardAttempts(new MemoryStore()));
            var list = new List<SparksBalance>();
            service.Spent += list.Add;
            spent = list;
            return service;
        }

        // ---- The catalogue: Free / price / owned ----

        [Test]
        public void Catalogue_ParsedFromTheServerAnswer()
        {
            var json = "{\"idol\":\"thakorji\",\"active\":true,\"categories\":[{\"key\":\"backgrounds\",\"name\":{\"en\":\"Backgrounds\",\"gu\":null},\"layerOrder\":0,\"locked\":true}]," +
                "\"lockedCategories\":[\"backgrounds\"],\"groups\":[{\"key\":\"head\",\"name\":{\"en\":\"Mukut\",\"gu\":null},\"category\":\"headwear\"}]," +
                "\"items\":[{\"catalogKey\":\"head:suvarna\",\"group\":\"head\",\"category\":\"headwear\",\"name\":{\"en\":\"Suvarna\",\"gu\":null},\"price\":0,\"free\":true,\"active\":true,\"locked\":false,\"sortOrder\":1,\"owned\":true}," +
                "{\"catalogKey\":\"top:sky\",\"group\":\"top\",\"category\":\"upper_wear\",\"name\":{\"en\":\"Sky\",\"gu\":null},\"price\":50,\"free\":false,\"active\":true,\"locked\":false,\"sortOrder\":5,\"owned\":false}]," +
                "\"catalogVersion\":\"v1\",\"profileId\":7,\"sparks\":30,\"maxShangars\":50}";
            var state = ApiClient.Deserialize<ThakorjiShangarState>(json);
            Assert.AreEqual(2, state.items.Count);
            Assert.AreEqual(ShangarPriceTag.Free, ThakorjiShangarRules.TagOf(ThakorjiShangarRules.Item(state, "head:suvarna")));
            Assert.AreEqual(ShangarPriceTag.Price, ThakorjiShangarRules.TagOf(ThakorjiShangarRules.Item(state, "top:sky")));
            Assert.IsTrue(ThakorjiShangarRules.CategoryLocked(state, "backgrounds"));
            Assert.AreEqual(50, ThakorjiShangarRules.MaxShangars(state));
        }

        [Test]
        public void Display_Free_Price_OwnedWithTick()
        {
            Loc.Load(Loc.English, Source("Localization/en" + Json));
            Loc.SetLanguage(Loc.English);
            var free = Item("top:suvarna");
            var paid = Item("top:sky", price: 50);
            var bought = Item("top:ruby", price: 30, owned: true);
            Assert.AreEqual(ShangarPriceTag.Free, ThakorjiShangarRules.TagOf(free));
            Assert.AreEqual(ShangarPriceTag.Price, ThakorjiShangarRules.TagOf(paid));
            Assert.AreEqual(ShangarPriceTag.Owned, ThakorjiShangarRules.TagOf(bought));

            string TagText(ShangarServerItem i) => DressingScreen.PriceTag(i).Q<Label>(className: "dressup-item__price").text;
            Assert.AreEqual("Free", TagText(free));
            Assert.AreEqual(SparksText.Number(50), TagText(paid), "the price in Sparks");
            Assert.IsNotNull(DressingScreen.PriceTag(paid).Q(className: "dressup-item__spark"), "with the Spark");
            Assert.AreEqual(Loc.Get("dressup.owned"), TagText(bought));
            Assert.IsNotNull(DressingScreen.PriceTag(bought).Q(className: DressingScreen.OwnedTickClass), "a tick when owned");
            Assert.IsNull(DressingScreen.PriceTag(paid).Q(className: DressingScreen.OwnedTickClass));
            StringAssert.Contains(".dressup-item__owned-tick {", Source("UI/Resources/Screens/DressUp.uss"));
        }

        [Test]
        public void InactiveItems_HiddenFromTheList_ButDrawnInOldLooks()
        {
            var state = Catalogue(Item("top:ruby", active: false));
            var listed = ThakorjiShangarRules.ListedParts(state, "top").Select(p => p.Key).ToList();
            CollectionAssert.DoesNotContain(listed, "top:ruby");
            Assert.AreEqual(14, listed.Count);
            Assert.AreEqual(ThakorjiShangarRules.TapAction.Unavailable, ThakorjiShangarRules.TapOf(state, "top:ruby"));

            var oldLook = ThakorjiShangarRules.OutfitOf(new[] { "top:ruby", "head:lotus" });
            Assert.AreEqual("top:ruby", ThakorjiShangarCatalog.KeyOf("top", oldLook.Top), "an old saved look still draws it");
            Assert.AreEqual("head:lotus", ThakorjiShangarCatalog.KeyOf("head", oldLook.Head));

            var noServer = new ThakorjiShangarState { items = new List<ShangarServerItem>() };
            Assert.IsEmpty(ThakorjiShangarRules.ListedParts(noServer, "top"), "unknown to the server: never listed (and never free)");
            Assert.IsEmpty(ThakorjiShangarRules.ListedParts(null, "top"));
        }

        [Test]
        public void CategoryLocks_ComeFromTheServer()
        {
            var state = Catalogue();
            Assert.IsTrue(ThakorjiShangarRules.CategoryLocked(state, "backgrounds"), "Backgrounds locked now");
            Assert.IsFalse(ThakorjiShangarRules.CategoryLocked(state, "upper_wear"));
            Assert.AreEqual(ThakorjiShangarRules.TapAction.Locked, ThakorjiShangarRules.TapOf(state, "scene:mandir"));
            Assert.AreEqual(ShangarBackgrounds.SoonKey, ShangarBackgrounds.LockedToastKey("backgrounds"), "the same toast as before");

            state.lockedCategories = new List<string> { "upper_wear" };   // the admin locks another category
            state.categories.ForEach(c => c.locked = c.key == "upper_wear");
            state.items.ForEach(i => i.locked = i.category == "upper_wear");
            Assert.AreEqual(ThakorjiShangarRules.TapAction.Locked, ThakorjiShangarRules.TapOf(state, "top:suvarna"));
            Assert.AreEqual(ThakorjiShangarRules.TapAction.Wear, ThakorjiShangarRules.TapOf(state, "scene:mandir"), "Backgrounds unlocked by the admin");
            Assert.IsTrue(ShangarBackgrounds.IsOpen(state));

            var outfit = new ShangarOutfit { Top = 1, Scene = 0 };
            Assert.IsTrue(ThakorjiShangarRules.KeepWearable(Catalogue(), outfit), "a scene while Backgrounds are locked comes off");
            Assert.AreEqual(-1, outfit.Scene);
            Assert.AreEqual(1, outfit.Top);
        }

        [Test]
        public void CatalogueError_ShowsRetry_NeverAFreeFallback()
        {
            Assert.AreEqual(ShangarCatalogState.Error, ThakorjiShangarRules.CatalogState(false, true, null));
            Assert.AreEqual(ShangarCatalogState.Error, ThakorjiShangarRules.CatalogState(false, true, Catalogue()), "not even an older catalogue");
            Assert.AreEqual(ShangarCatalogState.Loading, ThakorjiShangarRules.CatalogState(true, false, null));
            Assert.AreEqual(ShangarCatalogState.Ready, ThakorjiShangarRules.CatalogState(false, false, Catalogue()));
            Assert.AreEqual(ShangarPriceTag.Price, ThakorjiShangarRules.TagOf(null), "an item without a server answer is never Free");
            Assert.IsFalse(ThakorjiShangarRules.Owns(null));

            var api = new FakeApi { LoadError = new ApiException(0, null, "offline") };
            var service = Service(api, out _);
            Assert.Throws<ApiException>(() => Run(service.Load(7)));
            Assert.IsNull(service.State(7), "nothing made up");

            var code = Source("Scripts/UI/Screens/DressingScreen" + Cs);
            StringAssert.Contains("if (catalogState == ShangarCatalogState.Ready)", code, "items only from the server's catalogue");
            StringAssert.Contains("OnClick(ShangarRetryName, LoadShangar);", code);
            StringAssert.Contains("if (localShangar) LoadShangar();", code, "loaded on every open");
            var uxml = Source("UI/Resources/Screens/Dressing" + Uxml);
            StringAssert.Contains("name=\"shangar-error\"", uxml);
            StringAssert.Contains("name=\"shangar-retry\" text=\"#common.try_again\"", uxml);
        }

        // ---- Buying ----

        [Test]
        public void Buy_EnoughSparks_ServerSpends_OwnedAndBalanceToTheSparksPill()
        {
            var api = new FakeApi();
            var service = Service(api, out var spent);
            Run(service.Load(7));
            var item = ThakorjiShangarRules.Item(service.State(7), "top:sky");
            Assert.AreEqual(ThakorjiShangarRules.TapAction.Buy, ThakorjiShangarRules.TapOf(service.State(7), "top:sky"), "asks before it can be worn");
            Assert.IsFalse(ThakorjiShangarRules.NotEnough(100, item));

            var result = Run(service.Buy(7, "top:sky"));
            Assert.AreEqual(50, result.pricePaid);
            Assert.AreEqual(1, api.Buys);
            Assert.IsNotEmpty(api.TransactionIds[0]);
            Assert.IsTrue(ThakorjiShangarRules.Item(service.State(7), "top:sky").owned);
            Assert.AreEqual(ThakorjiShangarRules.TapAction.Wear, ThakorjiShangarRules.TapOf(service.State(7), "top:sky"));
            Assert.AreEqual(1, spent.Count, "the server's balance goes to Sparks");
            Assert.AreEqual(50, spent[0].balance);
            Assert.AreEqual(7, spent[0].profileId);

            var code = Source("Scripts/UI/Screens/DressingScreen" + Cs);
            StringAssert.Contains("Loc.Count(\"dressup.buy_message\", item.price, name, SparksText.Number(item.price))", code, "Buy for N Sparks?");
            StringAssert.Contains("await App.ThakorjiShangar.Buy(profileId, part.Key);", code, "by key, never a position");
        }

        [Test]
        public void Buy_NotEnoughSparks_ClearMessage_NothingOwned()
        {
            var item = Item("top:sky", price: 50);
            Assert.IsTrue(ThakorjiShangarRules.NotEnough(20, item), "checked before asking");
            Assert.IsFalse(ThakorjiShangarRules.NotEnough(null, item), "unknown balance: the server decides");

            var api = new FakeApi { BuyError = new ApiException(409, "INSUFFICIENT_SPARKS", "not enough") };
            var service = Service(api, out var spent);
            Run(service.Load(7));
            var e = Assert.Throws<ApiException>(() => Run(service.Buy(7, "top:sky")));
            Assert.AreEqual("INSUFFICIENT_SPARKS", e.Code);
            Assert.IsFalse(ThakorjiShangarRules.Item(service.State(7), "top:sky").owned);
            Assert.IsEmpty(spent);
            Assert.AreEqual("dressup.not_enough_title", ThakorjiShangarRules.ErrorKey(e));
            Assert.IsNull(service.Attempts.Pending(ThakorjiShangarRules.BuyAction("top:sky"), 7), "a server answer ends the attempt");

            var code = Source("Scripts/UI/Screens/DressingScreen" + Cs);
            StringAssert.Contains("case \"INSUFFICIENT_SPARKS\":\n                        _ = App.RefreshSparks();\n                        NotEnough(name, item.price);", code);
        }

        [Test]
        public void Buy_DoubleTap_OnePurchase_NetworkRetrySameTransaction()
        {
            // The gated purchase finishes on this thread (Unity's context would wait for the next editor frame).
            var context = System.Threading.SynchronizationContext.Current;
            System.Threading.SynchronizationContext.SetSynchronizationContext(null);
            try { DoubleTap(); }
            finally { System.Threading.SynchronizationContext.SetSynchronizationContext(context); }
        }

        static void DoubleTap()
        {
            var api = new FakeApi { BuyGate = new TaskCompletionSource<ThakorjiShangarBuyResult>() };
            var service = Service(api, out _);
            Run(service.Load(7));
            var first = service.Buy(7, "top:sky");
            var second = service.Buy(7, "top:sky");
            Assert.AreSame(first, second, "the second tap waits for the same purchase");
            Assert.AreEqual(1, api.Buys);
            api.BuyGate.SetResult(new ThakorjiShangarBuyResult { catalogKey = "top:sky", balance = new SparksBalance { balance = 50 } });
            Run(first);
            Assert.AreEqual(1, api.Buys, "never two buys");

            var flaky = new FakeApi { BuyError = new ApiException(0, null, "offline") };
            var again = Service(flaky, out _);
            Run(again.Load(7));
            Assert.Throws<ApiException>(() => Run(again.Buy(7, "top:sky")));
            flaky.BuyError = null;
            Run(again.Buy(7, "top:sky"));
            Assert.AreEqual(flaky.TransactionIds[0], flaky.TransactionIds[1], "a retry after a network error is the same purchase");

            var code = Source("Scripts/UI/Screens/DressingScreen" + Cs);
            StringAssert.Contains("if (busy || buyAsking || App.ThakorjiShangar == null || item == null) return;", code, "no second dialog");
            StringAssert.Contains("if (!yes || IsDestroyed || busy) return;", code);
        }

        // ---- Save Shangar ----

        [Test]
        public void Save_SendsTheLooksKeys_InGroupOrder_NeverPositions()
        {
            var api = new FakeApi();
            var service = Service(api, out _);
            Run(service.Load(7));
            var outfit = new ShangarOutfit { Head = 3, Kalgi = 1, Top = 5, Shoes = 1, Scene = -1 };
            var keys = ThakorjiShangarRules.KeysOf(outfit);
            CollectionAssert.AreEqual(new[] { "head:lotus", "kalgi:peacock", "top:sky", "shoes:suvarna" }, keys);

            Run(service.Buy(7, "top:sky"));   // the paid one is owned now
            var saved = Run(service.SaveLook(7, keys, "Utsav look"));
            CollectionAssert.AreEqual(keys, api.LastSave.catalogKeys);
            Assert.AreEqual("Utsav look", api.LastSave.name);
            Assert.IsTrue(api.LastSave.catalogKeys.All(k => k.Contains(":")), "keys, never numbers");
            Assert.AreEqual(saved.id, service.Looks(7)[0].id, "the new look is first in Previous Shangars");

            var code = Source("Scripts/UI/Screens/DressingScreen" + Cs);
            StringAssert.Contains("localSaveButton = OnClick(LocalSaveButtonName, SaveLocal);", code);
            StringAssert.Contains("await App.ThakorjiShangar.SaveLook(profileId, ThakorjiShangarRules.KeysOf(localOutfit), name);", code);
            StringAssert.Contains("App.Shell.Toast(Loc.Get(\"dressup.saved\"));", code, "success");
            StringAssert.DoesNotContain("dressup.save_soon", code, "no coming soon toast");
        }

        [Test]
        public void Save_RefusedForUnownedOrLockedItems_NothingSent()
        {
            var api = new FakeApi();
            var service = Service(api, out _);
            Run(service.Load(7));
            var unowned = Assert.Throws<ShangarSaveRefused>(() => Run(service.SaveLook(7, new[] { "head:lotus", "top:sky" })));
            Assert.AreEqual(ShangarSaveProblem.NotOwned, unowned.Problem);
            var locked = Assert.Throws<ShangarSaveRefused>(() => Run(service.SaveLook(7, new[] { "head:lotus", "scene:mandir" })));
            Assert.AreEqual(ShangarSaveProblem.Locked, locked.Problem);
            Assert.AreEqual(ShangarSaveProblem.Empty, ThakorjiShangarRules.SaveProblem(service.State(7), new string[0]));
            Assert.AreEqual(0, api.Saves, "nothing reached the server");
            Assert.AreEqual("dressup.item_not_owned", ThakorjiShangarRules.SaveProblemKey(ShangarSaveProblem.NotOwned));
            Assert.AreEqual(ShangarBackgrounds.SoonKey, ThakorjiShangarRules.SaveProblemKey(ShangarSaveProblem.Locked));
        }

        [Test]
        public void Save_LimitMessage_FromTheServer()
        {
            var api = new FakeApi { SaveError = new ApiException(409, "SHANGAR_LIMIT", "limit") };
            var service = Service(api, out _);
            Run(service.Load(7));
            var e = Assert.Throws<ApiException>(() => Run(service.SaveLook(7, new[] { "head:lotus" })));
            Assert.AreEqual("dressup.limit", ThakorjiShangarRules.ErrorKey(e));
            Loc.Load(Loc.English, Source("Localization/en" + Json));
            Loc.SetLanguage(Loc.English);
            StringAssert.Contains("50", Loc.Get(ThakorjiShangarRules.ErrorKey(e), ThakorjiShangarRules.MaxShangars(service.State(7))));
            Assert.AreEqual(ShangarBackgrounds.SoonKey, ThakorjiShangarRules.ErrorKey(new ApiException(409, "CATEGORY_LOCKED", "locked")));
        }

        // ---- Previous Shangars ----

        [Test]
        public void PreviousShangars_ThakorjiLooksListedWithTheOthers_NewestFirst()
        {
            var api = new FakeApi();
            api.Saved.Add(new ThakorjiLook { id = 2, idol = "thakorji", catalogKeys = new List<string> { "head:lotus" }, createdAt = "2026-12-24T09:00:00Z" });
            var service = Service(api, out _);
            var looks = Run(service.LoadLooks(7));
            Assert.AreEqual(1, looks.Count);
            var krishna = new List<Shangar>
            {
                new Shangar { id = 5, idol = "krishna", createdAt = "2026-12-24T10:00:00Z" },
                new Shangar { id = 4, idol = "krishna", createdAt = "2026-12-23T10:00:00Z" },
            };
            var merged = SavedShangarEntry.Merge(krishna, looks);
            CollectionAssert.AreEqual(new long[] { 5, 2, 4 }, merged.Select(m => m.Id).ToList());
            Assert.IsNotNull(merged[1].Look, "the Thakorji look");
            Assert.IsNotNull(merged[0].Shangar, "Krishna keeps working");

            var gallery = Source("Scripts/UI/Screens/ShangarGalleryScreen" + Cs);
            StringAssert.Contains("SavedShangarEntry.Merge(DressUpRules.Gallery(state), App.ThakorjiShangar?.Looks(profileId))", gallery);
            StringAssert.Contains("atlas.RenderPreview(outfit, null, LookPictureWidth, LookPictureHeight, includeScene: true)", gallery,
                "the small picture by the client's compositor");
            StringAssert.Contains("Row(e.Shangar, DressUpRules.Idol(catalog, e.Shangar.idol))", gallery, "Krishna rows unchanged");
        }

        [Test]
        public void PreviousShangars_WearAgain_DropsWhatIsNotOwnedAnyMore()
        {
            var keys = new[] { "head:lotus", "kalgi:peacock", "top:sky", "scene:mandir" };
            var outfit = ThakorjiShangarRules.OutfitOf(keys);
            Assert.AreEqual(3, outfit.Head);
            Assert.AreEqual(1, outfit.Kalgi);
            Assert.AreEqual(5, outfit.Top);
            Assert.AreEqual(0, outfit.Scene);
            Assert.AreEqual(0, outfit.Skirt, "not in the look: nothing");

            Assert.IsTrue(ThakorjiShangarRules.KeepWearable(Catalogue(Item("top:sky", price: 50)), outfit), "unowned paid + locked scene come off");
            Assert.AreEqual(0, outfit.Top);
            Assert.AreEqual(-1, outfit.Scene);
            Assert.AreEqual(3, outfit.Head, "owned items stay");

            var owned = ThakorjiShangarRules.OutfitOf(new[] { "head:lotus", "top:sky" });
            Assert.IsFalse(ThakorjiShangarRules.KeepWearable(Catalogue(Item("top:sky", price: 50, owned: true)), owned));

            var gallery = Source("Scripts/UI/Screens/ShangarGalleryScreen" + Cs);
            StringAssert.Contains("App.ThakorjiShangar.PendingWear = (profileId,", gallery);
            StringAssert.Contains("if (App.Screens.Previous is DressingScreen dressing && dressing.IsThakorjiOf(profileId)) App.Screens.Back();", gallery);
            var code = Source("Scripts/UI/Screens/DressingScreen" + Cs);
            StringAssert.Contains("TakePendingWear();", code);
            StringAssert.Contains("bool dropped = ThakorjiShangarRules.KeepWearable(shangarState, outfit);", code);
        }

        [Test]
        public void PreviousShangars_Delete_AfterConfirm()
        {
            var api = new FakeApi();
            api.Saved.Add(new ThakorjiLook { id = 2, catalogKeys = new List<string> { "head:lotus" }, createdAt = "2026-12-24T09:00:00Z" });
            api.Saved.Add(new ThakorjiLook { id = 3, catalogKeys = new List<string> { "top:suvarna" }, createdAt = "2026-12-24T08:00:00Z" });
            var service = Service(api, out _);
            Run(service.LoadLooks(7));
            Run(service.DeleteLook(7, 2));
            Assert.AreEqual(1, api.Deletes);
            CollectionAssert.AreEqual(new long[] { 3 }, service.Looks(7).Select(l => l.id).ToList());

            api.DeleteError = new ApiException(404, "SHANGAR_NOT_FOUND", "gone");
            Run(service.DeleteLook(7, 3));
            Assert.IsEmpty(service.Looks(7), "already gone on the server: removed here too");

            api.DeleteError = new ApiException(403, "PROFILE_NOT_ACTIVE", "not active");
            Assert.Throws<ApiException>(() => Run(service.DeleteLook(7, 9)));

            var gallery = Source("Scripts/UI/Screens/ShangarGalleryScreen" + Cs);
            int confirm = gallery.IndexOf("async void DeleteLook(", StringComparison.Ordinal);
            Assert.Greater(confirm, 0);
            var body = gallery.Substring(confirm, gallery.IndexOf("/// <summary>An outlined square icon button", confirm, StringComparison.Ordinal) - confirm);
            Assert.Less(body.IndexOf("App.Shell.Confirm(Loc.Get(\"dressup.delete_title\")", StringComparison.Ordinal),
                body.IndexOf("await App.ThakorjiShangar.DeleteLook(profileId, look.id);", StringComparison.Ordinal), "asks first");
        }

        // ---- Wiring, texts, logging ----

        [Test]
        public void Endpoints_ByProfileAndKey()
        {
            var auth = Source("Scripts/Networking/AuthService" + Cs);
            StringAssert.Contains("$\"/profiles/{profileId}/dressup/thakorji-shangar\"", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/dressup/thakorji-shangar/buy\", new { catalogKey, transactionId }", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/dressup/thakorji-shangar/looks\", request", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/dressup/thakorji-shangar/looks/{lookId}\"", auth);
            var boot = Source("Scripts/Core/AppBootstrap" + Cs);
            StringAssert.Contains("Context.ThakorjiShangar = new ThakorjiShangarService(auth, Context.Home.Attempts);", boot);
            StringAssert.Contains("Context.ThakorjiShangar.Spent += b =>", boot);
            StringAssert.Contains("ThakorjiShangar?.Clear();", Source("Scripts/Core/AppServices" + Cs), "nothing stays after log out");
        }

        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = JObject.Parse(Source("Localization/en" + Json));
            var gu = JObject.Parse(Source("Localization/gu" + Json));
            foreach (var key in new[] { "dressup.shangar_loading", "dressup.shangar_error", "dressup.shangar_save_empty", "dressup.look_worn",
                         "dressup.look_partly", "dressup.wear_again", "dressup.thakorji_shangar" })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace((string)en[key]), key);
                Assert.IsFalse(string.IsNullOrWhiteSpace((string)gu[key]), key);
            }
        }

        [Test]
        public void Logging_OnlyStatusAndCode()
        {
            foreach (var file in new[] { "Scripts/Core/ThakorjiShangarServer" + Cs, "Scripts/UI/Screens/DressingScreen" + Cs, "Scripts/UI/Screens/ShangarGalleryScreen" + Cs })
            foreach (var line in Source(file).Split('\n').Where(l => l.Contains("Debug.Log") || l.Contains("BootLog.")))
            {
                foreach (var risky in new[] { "catalogKey", "keys", "request", "name)", "look.", "url" })
                    StringAssert.DoesNotContain(risky, line, file);
            }
        }
    }
}
