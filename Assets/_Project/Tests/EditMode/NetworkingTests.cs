using System;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Networking;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SatsangSpark.Tests
{
    public class NetworkingTests
    {
        [Test]
        public void ParseError_ReadsCodeAndMessage()
        {
            var e = ApiClient.ParseError(401, "{\"error\":{\"code\":\"INVALID_CREDENTIALS\",\"message\":\"Email or password is incorrect\"}}");
            Assert.AreEqual(401, e.Status);
            Assert.AreEqual("INVALID_CREDENTIALS", e.Code);
            Assert.AreEqual("Email or password is incorrect", e.Message);
            Assert.IsTrue(e.IsUnauthorized);
        }

        [Test]
        public void ParseError_HandlesNonJson()
        {
            var e = ApiClient.ParseError(502, "<html>Bad gateway</html>");
            Assert.AreEqual("ERROR", e.Code);
            Assert.AreEqual(502, e.Status);
        }

        [Test]
        public void AuthResponse_Parses()
        {
            const string json = "{\"accessToken\":\"a\",\"refreshToken\":\"r\",\"account\":{\"id\":1,\"email\":\"x@y.z\",\"accountType\":\"parent\"},\"profiles\":[{\"id\":5,\"username\":\"Kid1\",\"avatarId\":3,\"ageGroup\":\"Bals/Balikas A\",\"isChild\":true}],\"activeProfileId\":null}";
            var r = JsonConvert.DeserializeObject<AuthResponse>(json);
            Assert.AreEqual("a", r.accessToken);
            Assert.AreEqual("parent", r.account.accountType);
            Assert.AreEqual(1, r.profiles.Count);
            Assert.IsNull(r.activeProfileId);
        }

        [Test]
        public void Register_ParentRequestOmitsProfile()
        {
            var req = new RegisterRequest { email = "p@x.org", password = "pw-pw-pw-pw", accountType = "parent", acceptPrivacyPolicy = true, confirmAdult = true };
            var json = JsonConvert.SerializeObject(req, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
            StringAssert.DoesNotContain("\"profile\"", json);
            StringAssert.Contains("\"confirmAdult\":true", json);
        }

        [TestCase("1.0.0", "1.0.0", false)]
        [TestCase("1.0.0", "1.0.1", true)]
        [TestCase("1.2", "1.10", true)]
        [TestCase("2.0.0", "1.9.9", false)]
        public void UpdateRequired_ComparesVersions(string installed, string minimum, bool expected)
        {
            Assert.AreEqual(expected, AuthService.IsUpdateRequired(installed, minimum));
        }

        [TestCase(ApiEnvironment.Development, "http://localhost:3000/api/v1")]
        [TestCase(ApiEnvironment.Staging, "https://staging.example/api/v1")]
        [TestCase(ApiEnvironment.Production, "https://api.example/api/v1")]
        public void ApiSettings_PicksUrlForEnvironment(ApiEnvironment env, string expected)
        {
            var s = ScriptableObject.CreateInstance<ApiSettings>();
            try
            {
                s.stagingUrl = "https://staging.example/api/v1/";
                s.productionUrl = "https://api.example/api/v1";
                s.environment = env;
                Assert.AreEqual(expected, s.BaseUrl);
            }
            finally { Object.DestroyImmediate(s); }
        }

        [Test]
        public void ApiSettings_EmptyUrlThrows()
        {
            var s = ScriptableObject.CreateInstance<ApiSettings>();
            try
            {
                s.environment = ApiEnvironment.Production;
                Assert.Throws<InvalidOperationException>(() => _ = s.BaseUrl);
            }
            finally { Object.DestroyImmediate(s); }
        }

        [Test]
        public void ApiConfig_LoadsSettingsAssetFromResources()
        {
            ApiConfig.Settings = null;
            Assert.IsNotNull(ApiConfig.Settings);
            StringAssert.StartsWith("http", ApiConfig.BaseUrl);
        }
    }
}
