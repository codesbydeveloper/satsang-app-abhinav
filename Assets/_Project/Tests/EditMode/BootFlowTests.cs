using System;
using System.Threading.Tasks;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    public class BootFlowTests
    {
        static Func<Task<AppConfig>> Config(string minAppVersion) =>
            () => Task.FromResult(new AppConfig { minAppVersion = minAppVersion });

        static Func<Task<T>> Fails<T>(long status) =>
            () => Task.FromException<T>(new ApiException(status, status == 0 ? "NETWORK" : "ERROR", "failed"));

        static Func<Task<AuthResponse>> Resume(bool loggedIn) =>
            () => Task.FromResult(loggedIn ? new AuthResponse { accessToken = "a", refreshToken = "r" } : null);

        // The fakes complete synchronously, so waiting on the task cannot deadlock.
        static BootResult Run(string version, Func<Task<AppConfig>> config, Func<Task<AuthResponse>> resume) =>
            BootFlow.Run(version, config, resume).GetAwaiter().GetResult();

        [Test]
        public void OlderThanMinimum_RequiresUpdate_AndDoesNotResume()
        {
            bool resumed = false;
            var r = Run("0.1.0", Config("0.2.0"), () => { resumed = true; return Task.FromResult<AuthResponse>(null); });
            Assert.AreEqual(BootOutcome.UpdateRequired, r.Outcome);
            Assert.AreEqual("0.2.0", r.Config.minAppVersion);
            Assert.IsFalse(resumed);
        }

        [TestCase("0.1.0", "0.1.0")]
        [TestCase("0.2.0", "0.1.9")]
        [TestCase("0.1.0", null)]
        [TestCase("0.1.0", "")]
        public void SameOrNewer_OrNoMinimum_DoesNotBlock(string installed, string minimum)
        {
            Assert.AreEqual(BootOutcome.LoggedOut, Run(installed, Config(minimum), Resume(false)).Outcome);
        }

        [Test]
        public void StoredSession_GoesToHome()
        {
            Assert.AreEqual(BootOutcome.LoggedIn, Run("0.1.0", Config("0.1.0"), Resume(true)).Outcome);
        }

        [Test]
        public void NoStoredSession_GoesToWelcome()
        {
            Assert.AreEqual(BootOutcome.LoggedOut, Run("0.1.0", Config("0.1.0"), Resume(false)).Outcome);
        }

        [TestCase(0L)]     // no network / timeout
        [TestCase(502L)]   // server or proxy down
        public void ConfigFails_GoesOffline(long status)
        {
            var r = Run("0.1.0", Fails<AppConfig>(status), Resume(true));
            Assert.AreEqual(BootOutcome.Offline, r.Outcome);
            Assert.IsNull(r.Config);
        }

        [Test]
        public void NullConfig_GoesOffline()
        {
            Assert.AreEqual(BootOutcome.Offline, Run("0.1.0", () => Task.FromResult<AppConfig>(null), Resume(true)).Outcome);
        }

        [Test]
        public void ResumeNetworkError_GoesOffline()
        {
            Assert.AreEqual(BootOutcome.Offline, Run("0.1.0", Config("0.1.0"), Fails<AuthResponse>(0)).Outcome);
        }

        [TestCase("1.0", "1.0.0", false)]
        [TestCase("0.1.0", "0.2", true)]
        [TestCase("1.0.0", "1.0.0.1", true)]
        [TestCase("1.9.0", "1.10.0", true)]
        [TestCase("10.0.0", "9.9.9", false)]
        [TestCase("0.1.0", null, false)]
        public void IsUpdateRequired_MoreCases(string installed, string minimum, bool expected)
        {
            Assert.AreEqual(expected, AuthService.IsUpdateRequired(installed, minimum));
        }

        [Test]
        public void StoreLinks_PerPlatform()
        {
            Assert.AreEqual("https://play.google.com/store/apps/details?id=org.loyadham.satsangspark",
                StoreLinks.For(RuntimePlatform.Android, "org.loyadham.satsangspark", ""));
            Assert.AreEqual("https://apps.apple.com/app/id123456789",
                StoreLinks.For(RuntimePlatform.IPhonePlayer, "org.loyadham.satsangspark", " 123456789 "));
            Assert.IsNull(StoreLinks.For(RuntimePlatform.IPhonePlayer, "org.loyadham.satsangspark", ""),
                "no App Store ID yet: no link");
        }
    }
}
