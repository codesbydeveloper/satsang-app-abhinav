using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Daily time for child profiles (contract 4.1: parents see each child's daily time). While the app is in the
    /// foreground and a child profile is active, every full 60 s of use becomes one beat {at, seconds}. Beats are
    /// kept on the device (they survive a restart) and sent in batches to POST /me/activity/heartbeat; offline they wait
    /// and are sent later, at most ~1 day back (the server ignores older ones). Each beat is sent only while its own
    /// profile is active, because the server credits the active profile. Beats are always ≥ 60 s apart, and the server
    /// counts each minute once, so a retry is never counted twice.
    /// </summary>
    public sealed class ActivityTracker
    {
        public const string StoreKey = "ss_activity_beats";
        public const int BeatSeconds = 60;
        public const int MaxBatch = 500;
        public const double MaxGapSeconds = 5;                       // a longer gap is a pause, not use
        public static readonly TimeSpan MaxAge = TimeSpan.FromHours(23);   // the server accepts 24 h

        sealed class QueuedBeat
        {
            public long profileId;
            public string at;
            public int seconds;
        }

        readonly IKeyValueStore store;
        readonly Func<List<HeartbeatBeat>, Task> send;
        readonly List<QueuedBeat> queue;
        long? tracking;
        double accumulated;
        DateTime? lastTick;
        bool sending;

        public ActivityTracker(IKeyValueStore store, Func<List<HeartbeatBeat>, Task> send)
        {
            this.store = store;
            this.send = send;
            queue = Load(store);
        }

        public int Pending => queue.Count;
        public int PendingFor(long profileId) => queue.Count(b => b.profileId == profileId);

        /// <summary>Call often (every frame is fine) while the app is in the foreground.</summary>
        /// <param name="activeChildId">The active child profile, or null (parent area, adult, logged out).</param>
        public void Tick(DateTime utcNow, long? activeChildId)
        {
            if (activeChildId != tracking)
            {
                tracking = activeChildId;   // a new profile starts from zero (less than a minute may be lost)
                accumulated = 0;
                lastTick = null;
            }
            if (activeChildId == null) return;
            if (lastTick.HasValue)
            {
                double gap = (utcNow - lastTick.Value).TotalSeconds;
                if (gap > 0 && gap <= MaxGapSeconds) accumulated += gap;
            }
            lastTick = utcNow;
            while (accumulated >= BeatSeconds)
            {
                accumulated -= BeatSeconds;
                queue.Add(new QueuedBeat { profileId = activeChildId.Value, at = Iso(utcNow), seconds = BeatSeconds });
                Save();
            }
        }

        /// <summary>The app went to the background: time stops counting (the partial minute is kept).</summary>
        public void Pause() => lastTick = null;

        /// <summary>The account was deleted: every queued beat is dropped from the device.</summary>
        public void Clear()
        {
            queue.Clear();
            tracking = null;
            accumulated = 0;
            lastTick = null;
            Save();
        }

        /// <summary>
        /// Sends the active profile's queued beats. Network / server errors keep them for later; a rejection (4xx)
        /// drops them (retrying would not help). Beats older than <see cref="MaxAge"/> are dropped.
        /// </summary>
        public async Task Flush(DateTime utcNow, long? activeChildId)
        {
            if (Prune(utcNow)) Save();
            if (sending || activeChildId == null) return;
            var batch = queue.Where(b => b.profileId == activeChildId.Value).Take(MaxBatch).ToList();
            if (batch.Count == 0) return;
            sending = true;
            try
            {
                await send(batch.Select(b => new HeartbeatBeat { at = b.at, seconds = b.seconds }).ToList());
                Remove(batch);
            }
            catch (ApiException e) when (!e.IsNetwork && !e.IsServerError && !e.IsTokenProblem)
            {
                Remove(batch);
            }
            catch (ApiException) { /* offline or server trouble: keep for later */ }
            finally { sending = false; }
        }

        void Remove(List<QueuedBeat> sent)
        {
            foreach (var b in sent) queue.Remove(b);
            Save();
        }

        bool Prune(DateTime utcNow)
        {
            int before = queue.Count;
            queue.RemoveAll(b => !ApiTime.TryParseUtc(b.at, out var at) || utcNow.ToUniversalTime() - at > MaxAge);
            return queue.Count != before;
        }

        static string Iso(DateTime utc) => utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        static readonly JsonSerializerSettings NoDates = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };

        void Save()
        {
            if (queue.Count == 0) store.Delete(StoreKey);
            else store.Set(StoreKey, JsonConvert.SerializeObject(queue));
        }

        static List<QueuedBeat> Load(IKeyValueStore store)
        {
            try { return JsonConvert.DeserializeObject<List<QueuedBeat>>(store.Get(StoreKey) ?? "[]", NoDates) ?? new List<QueuedBeat>(); }
            catch (JsonException) { return new List<QueuedBeat>(); }
        }
    }
}
