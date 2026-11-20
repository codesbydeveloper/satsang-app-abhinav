using System;
using System.Globalization;
using System.Threading;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Backend 19 Nov 2026: timestamps come as ISO 8601 UTC with "Z" ("2026-11-19T12:02:37.000Z") instead of
    /// "2026-11-19 12:02:37". Both mean the same UTC instant; dates ("YYYY-MM-DD") stay dates.
    /// </summary>
    public class ApiTimestamps20NovTests
    {
        static readonly DateTime Expected = new DateTime(2026, 11, 19, 12, 2, 37, DateTimeKind.Utc);

        [TestCase("2026-11-19T12:02:37.000Z")]
        [TestCase("2026-11-19T12:02:37Z")]
        [TestCase("2026-11-19 12:02:37")]
        [TestCase("2026-11-19T12:02:37")]
        [TestCase("2026-11-19T17:32:37+05:30")]
        public void BothServerFormats_ParseToTheSameUtcInstant(string value)
        {
            Assert.IsTrue(ApiTime.TryParseUtc(value, out var utc), value);
            Assert.AreEqual(DateTimeKind.Utc, utc.Kind);
            Assert.AreEqual(Expected, utc);
        }

        [Test]
        public void Milliseconds_AreKept()
        {
            Assert.AreEqual(Expected.AddMilliseconds(450), ApiTime.ParseUtc("2026-11-19T12:02:37.450Z"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("yesterday")]
        [TestCase("2026-11-19")]
        public void NotATimestamp_IsRejected(string value)
        {
            Assert.IsFalse(ApiTime.TryParseUtc(value, out _));
            Assert.IsNull(ApiTime.ToLocal(value));
        }

        [Test]
        public void ToLocal_IsTheDeviceTimeOfTheUtcInstant()
        {
            var iso = ApiTime.ToLocal("2026-11-19T12:02:37.000Z");
            var old = ApiTime.ToLocal("2026-11-19 12:02:37");
            Assert.AreEqual(DateTimeKind.Local, iso.Value.Kind);
            Assert.AreEqual(Expected.ToLocalTime(), iso.Value);
            Assert.AreEqual(iso, old);
        }

        [Test]
        public void Parsing_DoesNotDependOnTheDeviceCulture()
        {
            var before = Thread.CurrentThread.CurrentCulture;
            try
            {
                foreach (var name in new[] { "de-DE", "gu-IN", "ar-SA", "th-TH" })
                {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(name);
                    Assert.AreEqual(Expected, ApiTime.ParseUtc("2026-11-19T12:02:37.000Z"), name);
                    Assert.AreEqual(Expected, ApiTime.ParseUtc("2026-11-19 12:02:37"), name);
                    Assert.AreEqual("2026-11-19T12:02:37Z", ApiTime.Format(Expected), name);
                }
            }
            finally { Thread.CurrentThread.CurrentCulture = before; }
        }

        [Test]
        public void Dates_StayCalendarDates()
        {
            Assert.IsTrue(ApiTime.TryParseDate("2014-05-05", out var d));
            Assert.AreEqual(new DateTime(2014, 5, 5), d);
            Assert.AreEqual(DateTimeKind.Unspecified, d.Kind);
            Assert.IsFalse(ApiTime.TryParseDate("2026-11-19T12:02:37.000Z", out _));
        }

        [Test]
        public void ApiResponses_KeepTimestampStringsUnchanged()
        {
            // Typed fields (referral window, server time) and loose values (object / JToken) both keep the raw string.
            var view = ApiClient.Deserialize<ReferralView>("{\"code\":\"ABC234\",\"canApply\":true,\"applyUntil\":\"2026-11-21T12:02:37.000Z\"}");
            Assert.AreEqual("2026-11-21T12:02:37.000Z", view.applyUntil);
            Assert.AreEqual(Expected.AddHours(48), ApiTime.ParseUtc(view.applyUntil));

            var oldView = ApiClient.Deserialize<ReferralView>("{\"applyUntil\":\"2026-11-21 12:02:37\"}");
            Assert.AreEqual(ApiTime.ParseUtc(view.applyUntil), ApiTime.ParseUtc(oldView.applyUntil));

            var config = ApiClient.Deserialize<AppConfig>("{\"gameDay\":\"2026-11-19\",\"serverTimeUtc\":\"2026-11-19T12:02:37.000Z\"}");
            Assert.AreEqual("2026-11-19", config.gameDay);
            Assert.AreEqual(Expected, ApiTime.ParseUtc(config.serverTimeUtc));

            var loose = ApiClient.Deserialize<System.Collections.Generic.Dictionary<string, object>>("{\"at\":\"2026-11-19T12:02:37.000Z\"}");
            Assert.AreEqual("2026-11-19T12:02:37.000Z", loose["at"]);
        }

        [Test]
        public void QueuedBeats_SurviveARestart_InIsoForm()
        {
            var store = new MemoryStore();
            var now = new DateTime(2026, 11, 19, 12, 0, 0, DateTimeKind.Utc);
            store.Set(ActivityTracker.StoreKey,
                "[{\"profileId\":7,\"at\":\"2026-11-19T11:58:00Z\",\"seconds\":60},{\"profileId\":7,\"at\":\"2026-11-19 11:59:00\",\"seconds\":60},"
                + "{\"profileId\":7,\"at\":\"2026-11-17T11:00:00.000Z\",\"seconds\":60}]");
            var sent = new System.Collections.Generic.List<HeartbeatBeat>();
            var tracker = new ActivityTracker(store, beats => { sent.AddRange(beats); return System.Threading.Tasks.Task.CompletedTask; });
            tracker.Flush(now, 7).GetAwaiter().GetResult();
            // Both formats are read as UTC and kept; the beat older than 23 h is dropped; strings go out unchanged.
            CollectionAssert.AreEqual(new[] { "2026-11-19T11:58:00Z", "2026-11-19 11:59:00" }, sent.ConvertAll(b => b.at));
        }
    }
}
