using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Milestone 2, chunk 2.5B: the Dress Up tab in the app (backend 2.5A, docs/postman-dressup.md). Home card → Dress Up
    /// (festive); Thakorji / Krishna Shangar + greyed Coming Soon tiles; the layered preview (server layer order, offsets);
    /// owned / free items worn with a tap, locked items bought with Sparks (transactionId kept for a network retry);
    /// Save Shangar, Previous Shangars (Download at full canvas size, Delete); offline = saved catalogue and pictures.
    /// </summary>
    public class DressUp25BTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        /// <summary>Gujarati texts of this chunk: written by us, marked for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "home.section_dressup", "home.dressup_hint", "dressup.title", "dressup.subtitle", "dressup.choose",
            "dressup.idol_title", "dressup.more_soon", "dressup.soon_shorts",
            "dressup.soon_abhishek", "dressup.soon_dhyan", "dressup.previous", "dressup.load_error", "dressup.offline_empty",
            "dressup.offline", "dressup.connect", "dressup.missing", "dressup.hint", "dressup.free", "dressup.owned",
            "dressup.empty_category", "dressup.buy_title", "dressup.buy_message", "dressup.buy_ok", "dressup.bought",
            "dressup.already_owned", "dressup.not_enough_title", "dressup.not_enough", "dressup.earn", "dressup.close",
            "dressup.item_unavailable", "dressup.item_not_owned", "dressup.limit", "dressup.save", "dressup.saved",
            "dressup.gallery_title", "dressup.gallery_subtitle", "dressup.gallery_count", "dressup.gallery_empty",
            "dressup.saved_on", "dressup.download", "dressup.delete", "dressup.delete_title", "dressup.delete_message",
            "dressup.deleted", "dressup.downloaded", "dressup.download_failed", "dressup.download_offline",
            "dressup.gallery_offline", "dressup.share_title",
        };

        // The shape the backend sends (utils/dressup.js appCatalog / services/dressup.js profileState).
        const string SampleCatalog = @"{ ""catalogVersion"": ""c0ffee0123456789"", ""idols"": [
  { ""key"": ""krishna"", ""name"": { ""en"": ""Krishna"", ""gu"": ""કૃષ્ણ"" }, ""canvas"": { ""width"": 1536, ""height"": 2048 },
    ""base"": { ""url"": ""http://x/media/dressup/base/bb.png"", ""version"": ""bbbbbbbbbbbbbbbb"",
              ""thumbnail"": { ""url"": ""http://x/media/dressup/thumbs/bt.png"", ""version"": ""b7b7b7b7b7b7b7b7"" }, ""placeholder"": true },
    ""categories"": [
      { ""key"": ""headwear"", ""name"": { ""en"": ""Headwear"", ""gu"": ""મુગટ"" }, ""layerOrder"": 7, ""items"": [
        { ""id"": 31, ""name"": { ""en"": ""Mukut"", ""gu"": null }, ""price"": 40, ""sortOrder"": 2, ""offset"": { ""x"": -6, ""y"": 4 }, ""placeholder"": true,
          ""image"": { ""url"": ""http://x/media/dressup/items/31.png"", ""version"": ""3131313131313131"", ""width"": 1536, ""height"": 2048, ""size"": 5000 },
          ""thumbnail"": { ""url"": ""http://x/media/dressup/thumbs/31.png"", ""version"": ""t31t31t31t31t31t"" } },
        { ""id"": 30, ""name"": { ""en"": ""Crown"", ""gu"": ""મુકુટ"" }, ""price"": 0, ""sortOrder"": 1, ""offset"": { ""x"": 0, ""y"": 0 }, ""placeholder"": true,
          ""image"": { ""url"": ""http://x/media/dressup/items/30.png"", ""version"": ""3030303030303030"", ""width"": 1536, ""height"": 2048, ""size"": 4000 },
          ""thumbnail"": { ""url"": ""http://x/media/dressup/thumbs/30.png"", ""version"": ""t30t30t30t30t30t"" } } ] },
      { ""key"": ""lower_wear"", ""name"": { ""en"": ""Lower Wear"", ""gu"": null }, ""layerOrder"": 1, ""items"": [
        { ""id"": 10, ""name"": { ""en"": ""Pitambar"" }, ""price"": 0, ""sortOrder"": 1, ""offset"": { ""x"": 0, ""y"": 0 }, ""placeholder"": false,
          ""image"": { ""url"": ""http://x/media/dressup/items/10.png"", ""version"": ""1010101010101010"", ""width"": 1536, ""height"": 2048, ""size"": 3000 },
          ""thumbnail"": { ""url"": ""http://x/media/dressup/thumbs/10.png"", ""version"": ""t10t10t10t10t10t"" } } ] },
      { ""key"": ""flute"", ""name"": { ""en"": ""Flute"", ""gu"": ""વાંસળી"" }, ""layerOrder"": 8, ""items"": [
        { ""id"": 40, ""name"": { ""en"": ""Gold Flute"" }, ""price"": 80, ""sortOrder"": 1, ""offset"": { ""x"": 12, ""y"": -8 }, ""placeholder"": true,
          ""image"": { ""url"": ""http://x/media/dressup/items/40.png"", ""version"": ""4040404040404040"", ""width"": 1536, ""height"": 2048, ""size"": 2000 },
          ""thumbnail"": { ""url"": ""http://x/media/dressup/thumbs/40.png"", ""version"": ""t40t40t40t40t40t"" } } ] }
    ] },
  { ""key"": ""thakorji"", ""name"": { ""en"": ""Thakorji"", ""gu"": ""ઠાકોરજી"" }, ""canvas"": { ""width"": 2048, ""height"": 2048 }, ""base"": null, ""categories"": [] } ] }";

        static DressUpCatalog Catalog() => ApiClient.Deserialize<DressUpCatalog>(SampleCatalog);
        static DressUpIdol Krishna() => DressUpRules.Idol(Catalog(), "krishna");

        // ---- Fake server ----

        sealed class FakeApi : IDressUpApi
        {
            public Func<Task<DressUpCatalog>> CatalogWith = () => Task.FromResult(Catalog());
            public Func<long, Task<DressUpState>> StateWith = id => Task.FromResult(new DressUpState
                { profileId = id, sparks = 100, ownedItemIds = new List<long> { 10, 30 }, purchasedItemIds = new List<long>(), shangars = new List<Shangar>(), maxShangars = 50 });
            public Func<long, long, string, Task<DressUpBuyResult>> BuyWith;
            public Func<long, ShangarRequest, Task<ShangarResponse>> SaveWith;
            public Func<long, long, Task<ShangarDeleted>> DeleteWith = (p, s) => Task.FromResult(new ShangarDeleted { deleted = true, id = s });
            public readonly List<string> BuyIds = new List<string>();
            public readonly List<ShangarRequest> Saved = new List<ShangarRequest>();

            public Task<DressUpCatalog> GetDressUpCatalog() => CatalogWith();
            public Task<DressUpState> GetDressUp(long profileId) => StateWith(profileId);
            public Task<DressUpBuyResult> BuyDressUpItem(long profileId, long itemId, string transactionId)
            {
                BuyIds.Add(transactionId);
                return BuyWith(profileId, itemId, transactionId);
            }
            public Task<ShangarResponse> SaveShangar(long profileId, ShangarRequest request)
            {
                Saved.Add(request);
                return SaveWith(profileId, request);
            }
            public Task<ShangarDeleted> DeleteShangar(long profileId, long shangarId) => DeleteWith(profileId, shangarId);
        }

        static Task<T> Fails<T>(long status, string code = "ERROR") =>
            Task.FromException<T>(new ApiException(status, status == 0 ? "NETWORK" : code, "x"));

        static int ids;
        static DressUpService Service(FakeApi api, MemoryStore plain = null, MemoryStore secure = null)
        {
            plain ??= new MemoryStore();
            secure ??= new MemoryStore();
            return new DressUpService(api, plain, new DressUpCache(secure), new RewardAttempts(secure, () => "tx-" + (++ids)));
        }

        static DressUpBuyResult Bought(long profile, long item, int balance, bool duplicate = false) => new DressUpBuyResult
        {
            duplicate = duplicate, profileId = profile, itemId = item, pricePaid = 40,
            balance = new SparksBalance { profileId = profile, balance = balance, lifetimeEarned = 200 },
        };

        // ---- API ----

        [Test]
        public void ApiModels_ReadTheBackendShapes()
        {
            var c = Catalog();
            Assert.AreEqual("c0ffee0123456789", c.catalogVersion);
            var k = DressUpRules.Idol(c, "krishna");
            Assert.AreEqual(1536, k.canvas.width);
            Assert.AreEqual("http://x/media/dressup/base/bb.png", k.baseImage.url, "\"base\" (a C# keyword) is read into baseImage");
            Assert.AreEqual("b7b7b7b7b7b7b7b7", k.baseImage.thumbnail.version);
            Assert.AreEqual(-6, k.categories[0].items[0].offset.x);
            Assert.AreEqual(5000, k.categories[0].items[0].image.size);
            Assert.IsNull(DressUpRules.Idol(c, "thakorji").baseImage, "no base uploaded yet");

            var s = ApiClient.Deserialize<DressUpState>("{\"profileId\":7,\"sparks\":120,\"ownedItemIds\":[10,30,31],\"purchasedItemIds\":[31]," +
                "\"shangars\":[{\"id\":5,\"idol\":\"krishna\",\"items\":{\"lower_wear\":10,\"headwear\":31},\"createdAt\":\"2026-12-01T10:00:00.000Z\"}],\"maxShangars\":50}");
            Assert.AreEqual(120, s.sparks);
            Assert.AreEqual(31L, s.shangars[0].items["headwear"]);
            Assert.AreEqual("2026-12-01T10:00:00.000Z", s.shangars[0].createdAt, "timestamps stay the server's strings");

            var b = ApiClient.Deserialize<DressUpBuyResult>("{\"duplicate\":true,\"profileId\":7,\"itemId\":31,\"pricePaid\":40,\"acquiredAt\":\"2026-12-01T10:00:00.000Z\"," +
                "\"transaction\":{\"type\":\"purchase\",\"amount\":-40},\"balance\":{\"balance\":80,\"lifetimeEarned\":200,\"lifetimeSpent\":40,\"pending\":0}}");
            Assert.IsTrue(b.duplicate);
            Assert.AreEqual(80, b.balance.balance);
            Assert.AreEqual(31L, ApiClient.Deserialize<ShangarResponse>("{\"shangar\":{\"id\":9,\"idol\":\"krishna\",\"items\":{\"headwear\":31}}}").shangar.items["headwear"]);
        }

        [Test]
        public void AuthService_CallsTheDressUpEndpoints()
        {
            var auth = Source("Scripts/Networking/AuthService.cs");
            StringAssert.Contains("SatsangSpark.Core.IDressUpApi", auth);
            StringAssert.Contains("(\"/dressup/idols\", false)", auth, "the catalogue is public");
            StringAssert.Contains("$\"/profiles/{profileId}/dressup\"", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/dressup/items/{itemId}/buy\", new { transactionId }", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/dressup/shangars\", request", auth);
            StringAssert.Contains("api.Delete<SatsangSpark.Core.ShangarDeleted>($\"/profiles/{profileId}/dressup/shangars/{shangarId}\")", auth);
        }

        // ---- Layers and offsets ----

        [Test]
        public void Layers_BaseFirst_ThenTheServersLayerOrder()
        {
            var k = Krishna();
            CollectionAssert.AreEqual(new[] { "lower_wear", "headwear", "flute" }, DressUpRules.Categories(k).Select(c => c.key).ToArray(),
                "layerOrder 1, 7, 8 (the JSON lists them in another order)");
            var look = new Dictionary<string, long> { ["flute"] = 40, ["headwear"] = 31, ["lower_wear"] = 10 };
            var layers = DressUpRules.Layers(k, look);
            CollectionAssert.AreEqual(new[] { "base:0", "lower_wear:10", "headwear:31", "flute:40" }, layers.Select(l => l.ToString()).ToArray());
            Assert.AreEqual(DressUpImageKind.Base, layers[0].Kind);
            Assert.AreEqual("http://x/media/dressup/items/31.png", layers[2].Url);

            var thumbs = DressUpRules.Layers(k, look, thumbnails: true);
            Assert.AreEqual("http://x/media/dressup/thumbs/bt.png", thumbs[0].Url, "gallery cards stack the thumbnails the same way");
            Assert.AreEqual(DressUpImageKind.ItemThumb, thumbs[1].Kind);

            var odd = new Dictionary<string, long> { ["headwear"] = 10, ["shoes"] = 1, ["flute"] = 999 };
            CollectionAssert.AreEqual(new[] { "base:0" }, DressUpRules.Layers(k, odd).Select(l => l.ToString()).ToArray(),
                "an item of another category, a category the idol lacks and an unknown item are left out");
            Assert.IsEmpty(DressUpRules.Layers(DressUpRules.Idol(Catalog(), "thakorji"), look), "no base, no categories: nothing to draw");
            Assert.AreEqual(4, Items(DressUpRules.Categories(k)).Count);
            CollectionAssert.AreEqual(new long[] { 30, 31 }, DressUpRules.Items(DressUpRules.Categories(k)[1]).Select(i => i.id).ToArray(), "sortOrder");
        }

        static List<DressUpItem> Items(List<DressUpCategory> cats) => cats.SelectMany(DressUpRules.Items).ToList();

        [Test]
        public void Offsets_ScaleWithThePreview_AndAreAppliedToTheirLayer()
        {
            var k = Krishna();
            var head = DressUpRules.Layers(k, new Dictionary<string, long> { ["headwear"] = 31 })[1];
            Assert.AreEqual(-6, head.OffsetX);
            Assert.AreEqual(4, head.OffsetY);
            var r = DressUpRules.Place(1536, 2048, head.OffsetX, head.OffsetY, 384, 512);   // a quarter of the canvas
            Assert.AreEqual(-1.5f, r.X, 0.001f);
            Assert.AreEqual(1f, r.Y, 0.001f);
            Assert.AreEqual(384f, r.Width);
            Assert.AreEqual(512f, r.Height, "every layer is canvas-sized: it fills the preview");
            var (left, top) = DressUpRules.OffsetPercent(1536, 2048, 12, -8);
            Assert.AreEqual(0.78125f, left, 0.0001f);
            Assert.AreEqual(-0.390625f, top, 0.0001f);
            Assert.AreEqual(0f, DressUpRules.Place(0, 0, 10, 10, 100, 100).X, "no canvas: no nudge (never a division by zero)");
            StringAssert.Contains("DressUpRules.OffsetPercent(canvasWidth, canvasHeight, layer.OffsetX, layer.OffsetY)", Source("Scripts/UI/DressUp/ShangarPreview.cs"));
        }

        static Color32 Px(byte r, byte g, byte b, byte a) => new Color32(r, g, b, a);

        [Test]
        public void Compositor_LaterLayersOnTop_OffsetsInImageCoordinates_AlphaBlended()
        {
            const int w = 3, h = 3;   // Unity's order: row 0 is the BOTTOM row
            var canvas = new Color32[w * h];
            var baseLayer = Enumerable.Repeat(Px(0, 0, 255, 255), w * h).ToArray();   // opaque blue
            ShangarCompositor.Blend(canvas, w, h, baseLayer, w, h, 0, 0);
            Assert.IsTrue(canvas.All(p => p.Equals(Px(0, 0, 255, 255))));

            var item = new Color32[w * h];
            item[2 * w + 0] = Px(255, 0, 0, 255);   // top-left pixel (bottom-up row 2), opaque red
            ShangarCompositor.Blend(canvas, w, h, item, w, h, 1, 1);   // nudged right 1 and DOWN 1
            Assert.AreEqual(Px(255, 0, 0, 255), canvas[1 * w + 1], "lands in the middle (top-down row 1 = bottom-up row 1)");
            Assert.AreEqual(Px(0, 0, 255, 255), canvas[2 * w + 0], "the old place shows the layer below");

            var half = new Color32[w * h];
            half[0] = Px(255, 255, 255, 128);   // half-transparent white, bottom-left
            ShangarCompositor.Blend(canvas, w, h, half, w, h, 0, 0);
            Assert.AreEqual(255, canvas[0].a);
            Assert.AreEqual(128, canvas[0].r, 1);
            Assert.AreEqual(255, canvas[0].b);

            var edge = new Color32[w * h];
            for (int i = 0; i < edge.Length; i++) edge[i] = Px(0, 255, 0, 255);
            Assert.DoesNotThrow(() => ShangarCompositor.Blend(canvas, w, h, edge, w, h, 2, -2), "parts moved off the canvas are cut, never wrapped");
            Assert.AreEqual(Px(0, 255, 0, 255), canvas[2 * w + 2], "right 2, UP 2: the source's bottom-left lands top-right");
            Assert.AreEqual(Px(0, 0, 255, 255), canvas[0 * w + 2], "the rest of the moved layer is off the canvas");
            var empty = new Color32[w * h];
            ShangarCompositor.Blend(empty, w, h, edge, w, h, 5, 0);
            Assert.IsTrue(empty.All(p => p.a == 0), "completely off the canvas: nothing drawn");
            Assert.AreEqual(Px(0, 0, 0, 0), ShangarCompositor.Over(Px(9, 9, 9, 0), Px(0, 0, 0, 0)));
        }

        // ---- Wearing, owned / locked ----

        [Test]
        public void Wear_TapToWear_TapAgainToRemove_OneItemPerCategory()
        {
            var look = DressUpRules.Toggle(null, "headwear", 30);
            Assert.AreEqual(30L, look["headwear"]);
            look = DressUpRules.Toggle(look, "headwear", 31);
            Assert.AreEqual(31L, look["headwear"], "another item of the same category replaces it");
            Assert.AreEqual(1, look.Count);
            var same = look;
            look = DressUpRules.Toggle(look, "headwear", 31);
            Assert.IsFalse(look.ContainsKey("headwear"), "the same item again: taken off");
            Assert.AreEqual(31L, same["headwear"], "a new dictionary: the old look is not changed");
        }

        [Test]
        public void LockedState_FreeIsOwned_PaidNeedsBuying_WornWins()
        {
            var k = Krishna();
            var crown = DressUpRules.FindItem(k, "headwear", 30);
            var mukut = DressUpRules.FindItem(k, "headwear", 31);
            var state = new DressUpState { ownedItemIds = new List<long>() };
            Assert.IsTrue(DressUpRules.IsFree(crown));
            Assert.AreEqual(DressUpItemState.Owned, DressUpRules.StateOf(crown, state, null, "headwear"), "free items belong to everyone");
            Assert.AreEqual(DressUpItemState.Locked, DressUpRules.StateOf(mukut, state, null, "headwear"));
            Assert.AreEqual(DressUpItemState.Locked, DressUpRules.StateOf(mukut, null, null, "headwear"), "unknown state: locked");
            state.ownedItemIds.Add(31);
            Assert.AreEqual(DressUpItemState.Owned, DressUpRules.StateOf(mukut, state, null, "headwear"));
            var look = new Dictionary<string, long> { ["headwear"] = 31 };
            Assert.AreEqual(DressUpItemState.Worn, DressUpRules.StateOf(mukut, state, look, "headwear"));

            var none = new DressUpState { ownedItemIds = new List<long>() };
            Assert.IsTrue(DressUpRules.CanBuy(mukut, none, offline: false, busy: false));
            Assert.IsFalse(DressUpRules.CanBuy(mukut, none, offline: true, busy: false), "buying needs the internet");
            Assert.IsFalse(DressUpRules.CanBuy(mukut, none, false, busy: true), "no double purchase");
            Assert.IsFalse(DressUpRules.CanBuy(crown, none, false, false), "free: nothing to buy");
            Assert.IsTrue(DressUpRules.NotEnough(39, mukut));
            Assert.IsFalse(DressUpRules.NotEnough(40, mukut));
            Assert.IsFalse(DressUpRules.NotEnough(null, mukut), "unknown balance: the server decides");
        }

        // ---- Buying ----

        [Test]
        public void Buy_Success_OwnsTheItem_UpdatesTheBalance()
        {
            var api = new FakeApi { BuyWith = (p, i, tx) => Task.FromResult(Bought(p, i, 60)) };
            var dress = Service(api);
            SparksBalance spent = null;
            dress.Spent += b => spent = b;
            var r = dress.Buy(7, DressUpRules.FindItem(Krishna(), "headwear", 31)).Result;
            Assert.AreEqual(60, r.balance.balance);
            Assert.AreEqual(60, spent.balance, "Sparks takes the new balance at once");
            Assert.AreEqual(7, spent.profileId);
            CollectionAssert.Contains(dress.CachedState(7).ownedItemIds, 31L, "owned (cached): wearable offline");
            Assert.AreEqual(60, dress.CachedState(7).sparks);
            Assert.IsNull(dress.Attempts.Pending(DressUpRules.BuyAction(31), 7), "the attempt is over");
            StringAssert.Contains("Context.DressUp.Spent += b =>", Source("Scripts/Core/AppBootstrap.cs"));
            StringAssert.Contains("Context.Sparks.Accept(b);", Source("Scripts/Core/AppBootstrap.cs"));
        }

        [Test]
        public void Buy_NetworkError_RetriesWithTheSameTransactionId_ChargedOnce()
        {
            int calls = 0;
            var api = new FakeApi { BuyWith = (p, i, tx) => ++calls == 1 ? Fails<DressUpBuyResult>(0) : Task.FromResult(Bought(p, i, 60, duplicate: calls > 2)) };
            var secure = new MemoryStore();
            var dress = Service(api, secure: secure);
            var mukut = DressUpRules.FindItem(Krishna(), "headwear", 31);

            var e = Assert.Throws<AggregateException>(() => dress.Buy(7, mukut).Wait()).InnerException as ApiException;
            Assert.IsTrue(e.IsNetwork);
            Assert.IsTrue(dress.IsOffline(7));
            Assert.AreEqual(api.BuyIds[0], new RewardAttempts(secure).Pending(DressUpRules.BuyAction(31), 7), "kept in secure storage (restart safe)");

            dress.Buy(7, mukut).Wait();
            Assert.AreEqual(api.BuyIds[0], api.BuyIds[1], "the retry is the SAME request: the server charges once");
            Assert.IsFalse(dress.IsOffline(7));

            var flute = DressUpRules.FindItem(Krishna(), "flute", 40);
            dress.Buy(7, flute).Wait();
            Assert.AreNotEqual(api.BuyIds[1], api.BuyIds[2], "the next purchase gets a new id");
            Assert.AreNotEqual(dress.Attempts.IdFor(DressUpRules.BuyAction(31), 7), dress.Attempts.IdFor(DressUpRules.BuyAction(40), 7),
                "one id per item");
        }

        [Test]
        public void Buy_ServerRefusals_EndTheAttempt_AndSayWhy()
        {
            var api = new FakeApi { BuyWith = (p, i, tx) => Fails<DressUpBuyResult>(409, "INSUFFICIENT_SPARKS") };
            var dress = Service(api);
            var mukut = DressUpRules.FindItem(Krishna(), "headwear", 31);
            var e = Assert.Throws<AggregateException>(() => dress.Buy(7, mukut).Wait()).InnerException as ApiException;
            Assert.AreEqual("dressup.not_enough_title", DressUpRules.ErrorKey(e));
            Assert.IsFalse(dress.IsOffline(7), "a server answer is not offline");
            Assert.IsNull(dress.Attempts.Pending(DressUpRules.BuyAction(31), 7), "any server answer ends the attempt");
            CollectionAssert.DoesNotContain(dress.CachedState(7)?.ownedItemIds ?? new List<long>(), 31L);

            Assert.AreEqual("dressup.already_owned", DressUpRules.ErrorKey(new ApiException(409, "ALREADY_OWNED", "x")));
            Assert.AreEqual("home.not_active", DressUpRules.ErrorKey(new ApiException(403, "PROFILE_NOT_ACTIVE", "x")), "only the active profile can buy");
            Assert.AreEqual("dressup.item_unavailable", DressUpRules.ErrorKey(new ApiException(409, "ITEM_UNAVAILABLE", "x")));
            Assert.AreEqual("dressup.limit", DressUpRules.ErrorKey(new ApiException(409, "SHANGAR_LIMIT", "x")));
            Assert.AreEqual("dressup.connect", DressUpRules.ErrorKey(new ApiException(0, "NETWORK", "x")));

            var screen = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("case \"INSUFFICIENT_SPARKS\":", screen);
            StringAssert.Contains("NotEnough(name, item.price);", screen, "the balance and how to earn Sparks");
            StringAssert.Contains("new DailySpinScreen(profileId)", screen, "Earn Sparks → the Daily Spin");
            StringAssert.Contains("case \"ALREADY_OWNED\":", screen);
            StringAssert.Contains("case \"PROFILE_NOT_ACTIVE\":", screen);
            StringAssert.Contains("Loc.Count(\"dressup.buy_message\", item.price, name, SparksText.Number(item.price))", screen, "\"Buy X for N Sparks?\" first");
        }

        // ---- Saving and deleting ----

        [Test]
        public void Save_SendsOneItemPerCategory_AndAddsItToTheGallery_DeleteRemovesIt()
        {
            var api = new FakeApi
            {
                SaveWith = (p, req) => Task.FromResult(new ShangarResponse { shangar = new Shangar { id = 12, idol = req.idol, items = req.items, createdAt = "2026-12-01T10:00:00.000Z" } }),
            };
            var dress = Service(api);
            dress.RefreshState(7).Wait();
            var k = Krishna();
            var look = new Dictionary<string, long> { ["headwear"] = 30, ["shoes"] = 5, ["lower_wear"] = 10 };
            var items = DressUpRules.SaveItems(k, look);
            CollectionAssert.AreEquivalent(new[] { "headwear", "lower_wear" }, items.Keys, "a category the idol lacks is not sent");

            var saved = dress.Save(7, "krishna", items).Result;
            Assert.AreEqual(12, saved.id);
            Assert.AreEqual("krishna", api.Saved[0].idol);
            Assert.AreEqual(10L, api.Saved[0].items["lower_wear"]);
            Assert.AreEqual(12, DressUpRules.Gallery(dress.CachedState(7))[0].id, "newest first");

            dress.Delete(7, 12).Wait();
            Assert.IsEmpty(DressUpRules.Gallery(dress.CachedState(7)));

            Assert.IsFalse(DressUpRules.CanSave(k, new Dictionary<string, long>(), offline: false, busy: false), "nothing worn: nothing to save");
            Assert.IsFalse(DressUpRules.CanSave(k, look, offline: true, busy: false), "saving needs the internet");
            Assert.IsTrue(DressUpRules.CanSave(k, look, false, false));
            Assert.AreEqual(50, DressUpRules.MaxShangars(null));
        }

        [Test]
        public void SaveAndDelete_Offline_KeepTheGallery_AndSayConnect()
        {
            var api = new FakeApi
            {
                SaveWith = (p, r) => Fails<ShangarResponse>(0),
                DeleteWith = (p, s) => Fails<ShangarDeleted>(0),
            };
            var dress = Service(api);
            dress.Cache.Put(7, new DressUpState { profileId = 7, shangars = new List<Shangar> { new Shangar { id = 3, idol = "krishna" } } });
            Assert.Throws<AggregateException>(() => dress.Save(7, "krishna", new Dictionary<string, long> { ["headwear"] = 30 }).Wait());
            Assert.IsTrue(dress.IsOffline(7));
            Assert.Throws<AggregateException>(() => dress.Delete(7, 3).Wait());
            Assert.AreEqual(1, DressUpRules.Gallery(dress.CachedState(7)).Count, "not deleted while offline");

            var gone = new FakeApi { DeleteWith = (p, s) => Fails<ShangarDeleted>(404, "SHANGAR_NOT_FOUND") };
            var other = Service(gone);
            other.Cache.Put(7, new DressUpState { profileId = 7, shangars = new List<Shangar> { new Shangar { id = 3 } } });
            other.Delete(7, 3).Wait();
            Assert.IsEmpty(DressUpRules.Gallery(other.CachedState(7)), "already deleted elsewhere: removed here too");

            var gallery = Source("Scripts/UI/Screens/ShangarGalleryScreen.cs");
            StringAssert.Contains("await App.Shell.Confirm(Loc.Get(\"dressup.delete_title\")", gallery, "Delete asks first");
        }

        // ---- Download ----

        [Test]
        public void Download_RendersTheFullCanvas_NotThePreviewSize()
        {
            var k = Krishna();
            Assert.AreEqual((1536, 2048), DressUpRules.ExportSize(k));
            Assert.AreEqual((2048, 2048), DressUpRules.ExportSize(new DressUpIdol()), "the backend's default canvas");
            Assert.AreEqual((1024, 1024), DressUpRules.LoadSize(2048, 2048, DressUpConfig.PreviewMaxPixels), "the preview loads smaller copies");
            Assert.AreEqual((768, 1024), DressUpRules.LoadSize(1536, 2048, 1024));
            Assert.AreEqual((200, 100), DressUpRules.LoadSize(200, 100, 1024), "never enlarged");
            var (fw, fh) = DressUpRules.Fit(360, 400, 1536, 2048);
            Assert.AreEqual(300f, fw, 0.01f, "the preview keeps the canvas' shape within its height");
            Assert.AreEqual(400f, fh, 0.01f);
            var (sw, sh) = DressUpRules.Fit(360, 0, 2048, 2048);
            Assert.AreEqual(360f, sw, 0.01f);
            Assert.AreEqual(360f, sh, 0.01f);
            Assert.AreEqual("SatsangSpark_Shangar_12.png", DressUpRules.ExportFileName(12), "no personal data in the file name");

            var renderer = Source("Scripts/UI/DressUp/DressUpImages.cs");
            StringAssert.Contains("var (w, h) = DressUpRules.ExportSize(idol);", renderer);
            StringAssert.Contains("ShangarCompositor.Blend(canvas, w, h, pixels, w, h, ox, oy)", renderer, "every layer at full size with its offset");
            StringAssert.Contains("EncodeToPNG()", renderer);
            StringAssert.Contains("PhotoGallery.Save(result.Png, DressUpRules.ExportFileName(s.id), Loc.Get(\"dressup.share_title\"))", Source("Scripts/UI/Screens/ShangarGalleryScreen.cs"));
        }

        [Test]
        public void Download_SavesToTheGallery_WithoutExtraPermissions()
        {
            var gallery = Source("Scripts/UI/DressUp/PhotoGallery.cs");
            StringAssert.Contains("android.provider.MediaStore$Images$Media", gallery);
            StringAssert.Contains("\"relative_path\"", gallery, "Android 10+: MediaStore, no storage permission");
            StringAssert.Contains("_SatsangSpark_SaveImageToPhotos", gallery);
            StringAssert.Contains("_SatsangSpark_SaveImageToPhotos", File.ReadAllText(Path.Combine(Application.dataPath, "Plugins/iOS/PhotoSaver.mm")));
            StringAssert.Contains("NSPhotoLibraryAddUsageDescription", Source("Editor/IosPhotoPermission.cs"), "iOS needs the add-only usage text");
            StringAssert.Contains("\"Assets/Plugins/iOS/PhotoSaver.mm\"", Source("Tests/EditMode/SecurityTests.cs"), "the new native plugin was reviewed");
        }

        // ---- Offline ----

        [Test]
        public void Offline_TheSavedCatalogueAndStateAreUsed_NothingThrows()
        {
            var plain = new MemoryStore();
            var secure = new MemoryStore();
            var online = Service(new FakeApi(), plain, secure);
            online.RefreshCatalog().Wait();
            online.RefreshState(7).Wait();
            Assert.IsTrue(online.CatalogFetched);

            var offlineApi = new FakeApi { CatalogWith = () => Fails<DressUpCatalog>(0), StateWith = id => Fails<DressUpState>(0) };
            var restarted = Service(offlineApi, plain, secure);
            Assert.AreEqual("c0ffee0123456789", restarted.Catalog.catalogVersion, "the catalogue is read from the device at start");
            Assert.AreEqual("c0ffee0123456789", restarted.RefreshCatalog().Result.catalogVersion, "offline: the saved one, no exception");
            Assert.IsTrue(restarted.CatalogOffline);
            Assert.IsFalse(restarted.CatalogFetched, "no fresh list: no picture is deleted");
            Assert.IsNull(restarted.RefreshState(7).Result);
            Assert.IsTrue(restarted.IsOffline(7));
            CollectionAssert.Contains(restarted.CachedState(7).ownedItemIds, 30L, "owned items stay usable offline");

            restarted.KeepLook(7, "krishna", new Dictionary<string, long> { ["headwear"] = 30 });
            Assert.AreEqual(30L, Service(offlineApi, plain, secure).Look(7, "krishna")["headwear"], "the look being dressed survives a restart");
            Assert.IsNull(secure.Get(DressUpService.CatalogKey));
            Assert.IsNull(plain.Get(DressUpCache.Key), "owned items and looks are never in plain storage");

            restarted.Clear();
            Assert.IsNull(restarted.CachedState(7), "log out: nothing of the account stays");
            Assert.AreEqual("c0ffee0123456789", restarted.Catalog.catalogVersion, "the public catalogue may stay");
            StringAssert.Contains("DressUp?.Clear();", Source("Scripts/Core/AppServices.cs"));

            var dressing = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("if (DressUpRules.Owns(State, item))", dressing, "an owned item is worn before any network check");
            StringAssert.Contains("App.Shell.Toast(Loc.Get(\"dressup.connect\"));", dressing, "buying offline says why");
            StringAssert.Contains("saveButton.SetEnabled(DressUpRules.CanSave(idol, look, Offline, busy));", dressing, "Save disabled offline");
        }

        [Test]
        public void Pictures_CachedByIdAndVersion_OldVersionsPrunedAfterAFreshCatalogue()
        {
            var k = Krishna();
            var layer = DressUpRules.Layers(k, new Dictionary<string, long> { ["headwear"] = 31 })[1];
            Assert.AreEqual("item_31_3131313131313131.png", DressUpRules.FileName(layer, k.key));
            Assert.AreEqual("base_krishna_bbbbbbbbbbbbbbbb.png", DressUpRules.FileName(DressUpRules.Layers(k, null)[0], k.key));
            Assert.AreNotEqual(DressUpRules.FileName(DressUpImageKind.Item, "31", "v1", "u"), DressUpRules.FileName(DressUpImageKind.Item, "31", "v2", "u"),
                "a new version is a new file");
            Assert.IsNull(DressUpRules.FileName(DressUpImageKind.Item, "31", "v1", null));

            var keep = DressUpRules.WantedFiles(Catalog());
            CollectionAssert.IsSupersetOf(keep, new[] { "item_31_3131313131313131.png", "thumb_31_t31t31t31t31t31t.png", "basethumb_krishna_b7b7b7b7b7b7b7b7.png" });
            Assert.AreEqual(2 + 4 * 2, keep.Count, "one base + its thumbnail, four items + their thumbnails");

            var folder = Path.Combine(Application.temporaryCachePath, "dressup-test");
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.CreateDirectory(folder);
                foreach (var n in new[] { "item_31_3131313131313131.png", "item_31_old0000000000000.png", "thumb_99_x.png" })
                    File.WriteAllText(Path.Combine(folder, n), "x");
                var images = new DressUpImages(folder);
                Assert.AreEqual(2, images.Prune(Catalog()));
                Assert.IsTrue(images.Has("item_31_3131313131313131.png"));
                Assert.IsFalse(File.Exists(Path.Combine(folder, "item_31_old0000000000000.png")));
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

            StringAssert.Contains("if (dress.CatalogFetched && catalog != null) App.DressUpImages?.Prune(catalog);", Source("Scripts/UI/Screens/DressUpScreen.cs"));
        }

        [Test]
        public void PlaceholderArt_IsJustAnotherPicture_NoSpecialCode()
        {
            foreach (var file in new[] { "Scripts/Core/DressUp.cs", "Scripts/UI/DressUp/DressUpImages.cs", "Scripts/UI/DressUp/ShangarPreview.cs",
                         "Scripts/UI/Screens/DressingScreen.cs", "Scripts/UI/Screens/DressUpScreen.cs", "Scripts/UI/Screens/ShangarGalleryScreen.cs" })
            {
                var code = string.Join("\n", Source(file).Split('\n').Where(l => !l.TrimStart().StartsWith("//") && !l.TrimStart().StartsWith("///")));
                // Only exception (client's Shangar port, PR #1, 22 Dec 2026): DressingScreen.UseLocalShangar switches Thakorji
                // to the local atlases while the server has only placeholder items. Drawing still never looks at the flag.
                if (file.EndsWith("DressingScreen.cs")) code = code.Replace("if (!item.placeholder) return false;", "");
                StringAssert.DoesNotContain(".placeholder", code, file + " reads the placeholder flag");
            }
        }

        // ---- Screens, texts ----

        [Test]
        public void Screens_HomeCard_ComingSoonTiles()
        {
            // Since the game-style Home (2 Dec 2026) Dress Up is the "Dressup" tab of the bottom bar (HomeIcons.Nav).
            Assert.IsTrue(HomeIcons.Nav.Any(i => i.Name == "nav-dressup" && !i.ComingSoon), "the Dressup tab opens Dress Up");
            var home = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("new DressUpScreen()", home);
            StringAssert.Contains("if (PlayingId <= 0) return;", home, "only for the profile playing (never the parent area)");

            var hub = Load("Screens/DressUp");
            // Since 14 Dec 2026 the client's picture tiles, four since 15 Dec 2026 (DressUpShringarArt14DecTests).
            foreach (var key in ShringarPage.SoonKeys)
                Assert.IsNotNull(hub.Q<Button>(ShringarPage.SoonButton(key)), key);
            Assert.IsNotNull(hub.Q<VisualElement>("idol-grid"));
            Assert.IsNotNull(hub.Q<Button>("previous-button"));
            Assert.IsNotNull(Load("Screens/Dressing").Q<Button>("save-button"));
            Assert.IsNotNull(Load("Screens/Dressing").Q<VisualElement>("preview-slot"));
            Assert.IsNotNull(Load("Screens/ShangarGallery").Q<VisualElement>("list"));
            // Coming Soon tiles: the client's pictures show the lock themselves (14 Dec 2026), so they are no longer greyed.
            // Redesign 5 Dec 2026 (contract mockups): the warm cream pages of the mockups, no festive night sky; the
            // categories are a vertical column and the items one sideways strip (DressUpRedesign5DecTests).
            foreach (var s in new[] { "DressUp", "Dressing", "ShangarGallery" })
                StringAssert.Contains("public override bool FestiveBackground => false;", Source($"Scripts/UI/Screens/{s}Screen.cs"), s);
        }

        [Test]
        public void Names_InTheAppLanguage_GujaratiFallsBackToEnglish()
        {
            var k = Krishna();
            Assert.AreEqual("કૃષ્ણ", DressUpRules.Text(k.name, "gu"));
            Assert.AreEqual("Krishna", DressUpRules.Text(k.name, "en"));
            var lower = DressUpRules.Categories(k)[0];
            Assert.AreEqual("Lower Wear", DressUpRules.Text(lower.name, "gu"), "no Gujarati name yet: English");
            Assert.AreEqual("મુગટ", DressUpRules.Text(DressUpRules.Categories(k)[1].name, "gu"), "category tabs have Gujarati names");
            Assert.AreEqual("", DressUpRules.Text(null, "gu"));
        }

        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsTrue(en.ContainsKey(key), "en: " + key);
                Assert.IsTrue(gu.ContainsKey(key), "gu: " + key);
                Assert.AreNotEqual(en[key], gu[key], key + ": translated");
            }
            Assert.AreEqual("{0} Shangar", en["dressup.idol_title"]);
            Assert.AreEqual("Previous Shangars", en["dressup.previous"]);
            StringAssert.Contains("{2}", en["dressup.not_enough"], "shows the balance");
        }

        // ---- Android 8–9: share fallback (no storage permission) ----

        [TestCase(26, false)]
        [TestCase(28, false)]
        [TestCase(29, true)]
        [TestCase(36, true)]
        public void Download_Android8To9_NeverTheGallery_AlwaysTheShareSheet(int sdk, bool gallery)
        {
            Assert.AreEqual(gallery, GalleryRules.TriesGallery(sdk), "MediaStore without a permission only from Android 10");
            Assert.IsTrue(GalleryRules.NeedsShare(sdk, gallerySaved: false), "gallery impossible or failed: share sheet");
            Assert.IsFalse(GalleryRules.NeedsShare(sdk, gallerySaved: true), "saved: no share sheet");
        }

        [Test]
        public void Download_Result_SavedSharedOrFailed_AndWhatItSays()
        {
            Assert.AreEqual(GallerySaveResult.Saved, GalleryRules.Result(gallerySaved: true, shareOpened: false));
            Assert.AreEqual(GallerySaveResult.Shared, GalleryRules.Result(false, true), "the gallery failed on Android 10+: shared instead");
            Assert.AreEqual(GallerySaveResult.Failed, GalleryRules.Result(false, false));
            Assert.AreEqual("dressup.downloaded", GalleryRules.MessageKey(GallerySaveResult.Saved));
            Assert.IsNull(GalleryRules.MessageKey(GallerySaveResult.Shared), "the share sheet is on screen: no toast over it");
            Assert.AreEqual("dressup.download_failed", GalleryRules.MessageKey(GallerySaveResult.Failed));
            Assert.AreEqual("org.loyadham.satsangspark.satsangshare", GalleryRules.Authority("org.loyadham.satsangspark"));
        }

        [Test]
        public void ShareFallback_UsesOurFileProvider_ForTheCacheFolderOnly_NoPermission()
        {
            var lib = Path.Combine(Application.dataPath, "Plugins/Android/SatsangShare.androidlib");
            var manifest = File.ReadAllText(Path.Combine(lib, "AndroidManifest.xml"));
            StringAssert.Contains("android:name=\"" + GalleryRules.ProviderClass + "\"", manifest);
            StringAssert.Contains("android:authorities=\"${applicationId}" + GalleryRules.AuthoritySuffix + "\"", manifest);
            StringAssert.Contains("android:exported=\"false\"", manifest, "never open to other apps");
            StringAssert.Contains("android:grantUriPermissions=\"true\"", manifest, "read access per share only");
            StringAssert.DoesNotContain("uses-permission", manifest, "no storage permission");
            var paths = File.ReadAllText(Path.Combine(lib, "res/xml/satsang_share_paths.xml"));
            StringAssert.Contains("<cache-path name=\"shangars\" path=\"" + GalleryRules.ShareFolder + "/\" />", paths);
            StringAssert.DoesNotContain("external", paths, "only the app's own cache");
            StringAssert.Contains("class SatsangShareProvider extends FileProvider",
                File.ReadAllText(Path.Combine(lib, "src/org/loyadham/satsangspark/share/SatsangShareProvider.java")));
            StringAssert.Contains("apply plugin: 'com.android.library'", File.ReadAllText(Path.Combine(lib, "build.gradle")));

            var code = Source("Scripts/UI/DressUp/PhotoGallery.cs");
            StringAssert.Contains("if (GalleryRules.TriesGallery(sdk))", code);
            StringAssert.Contains("if (GalleryRules.NeedsShare(sdk, saved))", code, "also after a failed gallery save");
            StringAssert.Contains("\"ACTION_SEND\"", code);
            StringAssert.Contains("\"EXTRA_STREAM\"", code);
            StringAssert.Contains("\"FLAG_GRANT_READ_URI_PERMISSION\"", code);
            StringAssert.Contains("\"getUriForFile\"", code);
            StringAssert.Contains("\"getCacheDir\"", code, "written to cache/shangars, the provider's folder");
            StringAssert.DoesNotContain("insertImage", code, "the old path needed the storage permission");
            StringAssert.DoesNotContain("RequestUserPermission", code);
            StringAssert.DoesNotContain("WRITE_EXTERNAL_STORAGE", code);
            Assert.AreEqual(0, ProjectSettingsWritePermission(), "Player Settings: Write Permission stays Internal");
        }

        static int ProjectSettingsWritePermission()
        {
            var settings = File.ReadAllText(Path.Combine(Application.dataPath, "../ProjectSettings/ProjectSettings.asset"));
            var m = System.Text.RegularExpressions.Regex.Match(settings, @"forceSDCardPermission:\s*(\d)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }
    }
}
