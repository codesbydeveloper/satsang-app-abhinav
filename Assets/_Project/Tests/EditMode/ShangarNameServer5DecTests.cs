using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Shangar names on the server (backend b95b38a, 5 Dec 2026): POST …/dressup/shangars takes an optional
    /// <c>name</c> (≤ 40, "" / null = unnamed, 400 SHANGAR_NAME_BLOCKED for a blocked word) and every Shangar carries
    /// <c>name</c>. The app sends the cleaned name, Previous Shangars shows the server's name (fallback "{Idol} Shangar");
    /// the device-only copy is kept only when the server's Shangar has no name.
    /// </summary>
    public class ShangarNameServer5DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        public static readonly string[] GujaratiNeedsClientReview = { "dressup.name_blocked", "dressup.save_name_note" };

        sealed class Api : IDressUpApi
        {
            public readonly List<ShangarRequest> Saved = new List<ShangarRequest>();
            public Func<ShangarRequest, string> NameBack = r => r.name;   // what the server stores
            public ApiException Fail;
            long next = 40;
            public Task<DressUpCatalog> GetDressUpCatalog() => Task.FromResult(new DressUpCatalog { idols = new List<DressUpIdol>() });
            public Task<DressUpState> GetDressUp(long profileId) => Task.FromResult(new DressUpState { profileId = profileId });
            public Task<DressUpBuyResult> BuyDressUpItem(long profileId, long itemId, string transactionId) => throw new NotSupportedException();
            public Task<ShangarResponse> SaveShangar(long profileId, ShangarRequest request)
            {
                Saved.Add(request);
                if (Fail != null) return Task.FromException<ShangarResponse>(Fail);
                return Task.FromResult(new ShangarResponse
                {
                    shangar = new Shangar { id = ++next, idol = request.idol, items = request.items, name = NameBack(request), createdAt = "2026-12-05T10:00:00.000Z" },
                });
            }
            public Task<ShangarDeleted> DeleteShangar(long profileId, long shangarId) => Task.FromResult(new ShangarDeleted { deleted = true, id = shangarId });
        }

        static (DressUpService dress, MemoryStore secure) Service(Api api)
        {
            var secure = new MemoryStore();
            return (new DressUpService(api, new MemoryStore(), new DressUpCache(secure), new RewardAttempts(secure)), secure);
        }

        static readonly Dictionary<string, long> Items = new Dictionary<string, long> { ["headwear"] = 30 };

        [Test]
        public void Save_SendsTheCleanedName_NullWhenEmpty_NotInTheJson()
        {
            var api = new Api();
            var (dress, _) = Service(api);
            dress.Save(7, "krishna", Items, "  Janmashtami \n Special ").Wait();
            dress.Save(7, "krishna", Items, "   ").Wait();
            dress.Save(7, "krishna", Items).Wait();
            Assert.AreEqual("Janmashtami Special", api.Saved[0].name);
            Assert.IsNull(api.Saved[1].name, "blank = unnamed");
            Assert.IsNull(api.Saved[2].name);
            var json = ApiClient.Serialize(api.Saved[2]);
            StringAssert.DoesNotContain("\"name\"", json, "an unnamed save sends no name field");
            StringAssert.Contains("\"name\":\"Janmashtami Special\"", ApiClient.Serialize(api.Saved[0]));
        }

        [Test]
        public void Gallery_ShowsTheServersName_DeviceCopyOnlyAsFallback()
        {
            var api = new Api();
            var (dress, secure) = Service(api);
            var saved = dress.Save(7, "krishna", Items, "Diwali Look").Result;
            Assert.AreEqual("Diwali Look", saved.name);
            Assert.IsNull(dress.ShangarName(7, saved.id), "the server has it: no device copy");
            Assert.AreEqual("Diwali Look", ShangarNames.Shown(DressUpRules.Gallery(dress.CachedState(7))[0], null),
                "kept in the cached state: shown offline too");

            api.NameBack = _ => null;   // a server that answered without the name
            var old = dress.Save(7, "krishna", Items, "Holi").Result;
            Assert.AreEqual("Holi", dress.ShangarName(7, old.id), "device fallback");
            Assert.AreEqual("Holi", ShangarNames.Shown(old, dress.ShangarName(7, old.id)));

            Assert.AreEqual("Server", ShangarNames.Shown(new Shangar { name = "Server" }, "Device"), "the server wins");
            Assert.AreEqual("Device", ShangarNames.Shown(new Shangar { name = " " }, "Device"));
            Assert.IsNull(ShangarNames.Shown(new Shangar(), null), "no name: \"{Idol} Shangar\"");
            Assert.IsNull(ShangarNames.Shown(null, null));
        }

        [Test]
        public void StateFromTheServer_ReadsTheName()
        {
            var state = ApiClient.Deserialize<DressUpState>(
                @"{ ""profileId"": 7, ""shangars"": [ { ""id"": 3, ""idol"": ""krishna"", ""name"": ""Ekadashi Look"", ""items"": { ""flute"": 40 }, ""createdAt"": ""2026-12-05T10:00:00.000Z"" },
                                                   { ""id"": 2, ""idol"": ""thakorji"", ""name"": null, ""items"": {}, ""createdAt"": ""2026-12-04T10:00:00.000Z"" } ] }");
            Assert.AreEqual("Ekadashi Look", state.shangars[0].name);
            Assert.IsNull(state.shangars[1].name);
        }

        [Test]
        public void BlockedName_SaysWhy_AndTheSheetOpensAgainWithTheName()
        {
            var api = new Api { Fail = new ApiException(400, "SHANGAR_NAME_BLOCKED", "x") };
            var (dress, _) = Service(api);
            Assert.Throws<AggregateException>(() => dress.Save(7, "krishna", Items, "bad").Wait());
            Assert.IsEmpty(DressUpRules.Gallery(dress.CachedState(7)), "nothing saved");
            Assert.AreEqual("dressup.name_blocked", DressUpRules.ErrorKey(new ApiException(400, "SHANGAR_NAME_BLOCKED", "x")));
            var screen = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("if (!IsDestroyed && e.Code == \"SHANGAR_NAME_BLOCKED\") reopenWith = name ?? \"\";", screen);
            StringAssert.Contains("nameField.SetValue(reopenWith);", screen);
        }

        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = JObject.Parse(Source("Localization/en.json"));
            var gu = JObject.Parse(Source("Localization/gu.json"));
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsNotNull(en[key], "en: " + key);
                Assert.IsNotNull(gu[key], "gu: " + key);
                Assert.AreNotEqual((string)en[key], (string)gu[key], key);
            }
            StringAssert.DoesNotContain("this device", (string)en["dressup.save_name_note"], "the name is on the server now");
        }
    }
}
