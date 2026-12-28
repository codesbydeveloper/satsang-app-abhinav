using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Sabhas per age group (28 Dec 2026; backend migration 048): the Sabha calls send the current session's token (a
    /// parent session playing as a child, or a child's own login), Explore mode sends none; the copies saved on the device
    /// are kept apart per playing profile; 404 → "This Sabha is not available."
    /// </summary>
    public class SabhaToken28DecTests
    {
        const string Json = ".json", Cs = ".cs";

        static string Source(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative)).Replace("\r\n", "\n");
        static JObject Strings(string language) => JObject.Parse(Source("Localization/" + language + Json));

        static Sabha Item(long id, bool locked = false) =>
            new Sabha { id = id, number = (int)id, hasQuiz = true, quizLocked = locked, blocks = new List<SabhaBlock>() };

        sealed class FakeSource : ISabhaSource
        {
            public List<Sabha> List = new List<Sabha>();
            public Exception Error;
            public Action BeforeAnswer;

            public Task<SabhaList> Load()
            {
                BeforeAnswer?.Invoke();
                return Error != null ? Task.FromException<SabhaList>(Error) : Task.FromResult(new SabhaList { sabhas = List });
            }

            public Task<Sabha> LoadOne(long id)
            {
                BeforeAnswer?.Invoke();
                return Error != null ? Task.FromException<Sabha>(Error) : Task.FromResult(List.First(s => s.id == id));
            }
        }

        static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

        static long[] Ids(List<Sabha> list) => list?.Select(s => s.id).ToArray();

        // ---- the token ----

        [Test]
        public void Header_TheSessionsToken_NoneInExplore()
        {
            Assert.AreEqual("Bearer abc", ApiClient.AuthorizationHeader(true, "abc"));
            Assert.IsNull(ApiClient.AuthorizationHeader(true, null), "Explore mode: no session, no token");
            Assert.IsNull(ApiClient.AuthorizationHeader(true, ""));
            Assert.IsNull(ApiClient.AuthorizationHeader(false, "abc"), "a public call");
            StringAssert.Contains("AuthorizationHeader(auth, Tokens.AccessToken)", Source("Scripts/Networking/ApiClient" + Cs));
        }

        [Test]
        public void EverySabhaCall_IsSentWithTheSession()
        {
            var code = Source("Scripts/Networking/AuthService" + Cs);
            foreach (var name in new[] { "GetSabhas", "GetSabha", "ReportSabhaProgress", "GetLearnProgress" })
            {
                var call = Regex.Match(code, @"> " + name + @"\([^\n]*=>\s*(api\.[^;]*);");
                Assert.IsTrue(call.Success, name);
                StringAssert.DoesNotContain("false", call.Groups[1].Value, name + ": never a call without the token");
            }
            StringAssert.Contains("\"/learn/sabhas\"", code);
            StringAssert.Contains("\"/progress\", new { blockIndex }", code);
            StringAssert.Contains("\"/me/learn-progress\"", code);
            Assert.AreEqual("{}", ApiClient.Serialize(new { blockIndex = (int?)null }), "only opened");
            Assert.AreEqual("{\"blockIndex\":4}", ApiClient.Serialize(new { blockIndex = (int?)4 }));
        }

        [Test]
        public void Viewer_ThePlayingProfile_ParentOrChildSession_ElseZero()
        {
            var parent = new AuthResponse { account = new AccountView { id = 1, accountType = "parent" }, activeProfileId = 12 };
            var child = new AuthResponse { account = new AccountView { accountType = "child" }, activeProfileId = 12 };
            var area = new AuthResponse { account = new AccountView { id = 1, accountType = "parent" } };
            Assert.AreEqual(12, AuthService.SabhaViewerOf(parent, "t"));
            Assert.AreEqual(12, AuthService.SabhaViewerOf(child, "t"));
            Assert.AreEqual(0, AuthService.SabhaViewerOf(area, "t"), "the parent area sees all Sabhas");
            Assert.AreEqual(0, AuthService.SabhaViewerOf(parent, null), "the session ended: no token, the Explore list");
            Assert.AreEqual(0, new AuthService(new ApiClient(new MemoryTokenStore())).SabhaViewer, "Explore");
        }

        [Test]
        public void ServerAnswers_QuizLockedAndProgress_AreRead()
        {
            var list = SabhaMapping.List(ApiClient.Deserialize<SabhaListJson>(
                @"{ ""sabhas"": [ { ""id"": 1, ""hasQuiz"": true, ""quizLocked"": true }, { ""id"": 2, ""hasQuiz"": true } ] }"));
            Assert.IsTrue(list.sabhas[0].quizLocked);
            Assert.IsFalse(list.sabhas[1].quizLocked);

            var report = ApiClient.Deserialize<SabhaProgressAnswer>(@"{ ""sabhaId"": 1,
                ""progress"": { ""lastBlockIndex"": 4, ""maxBlockIndex"": 4, ""blockCount"": 5, ""finished"": true },
                ""finishedNow"": true, ""sparksEarned"": 10, ""reason"": ""FULL"", ""quizLocked"": false,
                ""balance"": { ""balance"": 155, ""lifetimeEarned"": 155, ""lifetimeSpent"": 0, ""pending"": 0 } }");
            Assert.IsTrue(report.progress.finished);
            Assert.AreEqual(10, report.sparksEarned);

            var mine = ApiClient.Deserialize<LearnProgressAnswer>(@"{ ""profileId"": 7, ""pdfs"": [],
                ""sabhas"": [ { ""sabhaId"": 1, ""lastBlockIndex"": null, ""maxBlockIndex"": null, ""blockCount"": 5, ""finished"": false, ""quizLocked"": true } ] }");
            Assert.AreEqual(7, mine.profileId);
            Assert.IsNull(mine.sabhas[0].lastBlockIndex, "only opened");
            Assert.IsTrue(mine.sabhas[0].quizLocked);
        }

        // ---- saved copies: one profile never sees another's ----

        [Test]
        public void SavedCopies_AreKeptApartPerPlayingProfile()
        {
            long playing = 12;
            var store = new MemoryStore();
            var source = new FakeSource { List = { Item(1, locked: true) } };
            var service = new SabhaService(source, null, store, () => playing);
            Wait(service.Load());
            Wait(service.LoadSabha(1));

            playing = 13;   // a brother or sister in another age group
            Assert.IsNull(service.Last, "this session's list too");
            Assert.IsNull(service.LastOrSaved);
            Assert.IsNull(service.SavedSabha(1));
            source.List = new List<Sabha> { Item(2) };
            Wait(service.Load());
            CollectionAssert.AreEqual(new long[] { 2 }, Ids(service.LastOrSaved));

            playing = 0;    // Explore after log out
            Assert.IsNull(service.LastOrSaved);

            playing = 12;   // back: its own copies, not deleted by the other profile's fresh list
            CollectionAssert.AreEqual(new long[] { 1 }, Ids(service.LastOrSaved));
            Assert.IsTrue(service.SavedSabha(1).quizLocked);

            var restarted = new SabhaService(new FakeSource(), null, store, () => 13);
            CollectionAssert.AreEqual(new long[] { 2 }, Ids(restarted.LastOrSaved), "after a restart too");
            Assert.AreEqual(SabhaService.SavedListKey, SabhaService.ListKeyFor(0));
            Assert.AreNotEqual(SabhaService.SabhaKeyFor(1, 23), SabhaService.SabhaKeyFor(12, 3));
        }

        [Test]
        public void LateAnswer_AfterTheProfileChanged_IsNotKept()
        {
            long playing = 12;
            var store = new MemoryStore();
            var source = new FakeSource { List = { Item(1) }, BeforeAnswer = () => playing = 13 };
            var service = new SabhaService(source, null, store, () => playing);
            Wait(service.Load());
            Assert.IsNull(service.LastOrSaved);
            playing = 12;
            Wait(service.LoadSabha(1));
            Assert.IsNull(service.SavedSabha(1));
            playing = 12;
            Assert.IsNull(service.LastOrSaved);
            Assert.IsNull(service.SavedSabha(1));
        }

        [Test]
        public void LearnPage_DropsTheOldProfilesList()
        {
            var learn = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("if (sabhaViewer != App.Sabhas.Viewer)", learn);
        }

        // ---- 404 ----

        [Test]
        public void NotFound_SaysNotAvailable_AndDeletesOnlyThisProfilesCopy()
        {
            long playing = 12;
            var store = new MemoryStore();
            var source = new FakeSource { List = { Item(1) } };
            var service = new SabhaService(source, null, store, () => playing);
            Wait(service.LoadSabha(1));
            playing = 13;
            Wait(service.LoadSabha(1));
            source.Error = new ApiException(404, "SABHA_NOT_FOUND", "not found");
            ApiException error = null;
            try { Wait(service.LoadSabha(1)); }
            catch (ApiException e) { error = e; }
            Assert.AreEqual(404, error?.Status);
            Assert.IsNull(service.SavedSabha(1));
            playing = 12;
            Assert.IsNotNull(service.SavedSabha(1));

            Assert.AreEqual("learn.sabha_gone", SabhaRules.DetailErrorKey(true));
            Assert.AreEqual("This Sabha is not available.", (string)Strings("en")["learn.sabha_gone"]);
            Assert.AreEqual("આ સભા ઉપલબ્ધ નથી.", (string)Strings("gu")["learn.sabha_gone"]);
            StringAssert.Contains("if (e.Status == 404)", Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs));
        }
    }
}
