using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>POST /me/explore-import. Null fields are not sent.</summary>
    public sealed class ExploreImportRequest
    {
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public long? profileId;   // a parent's child
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public int? avatarId;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string mode;
        public List<ExploreSparks> sparks = new List<ExploreSparks>();
        public List<ExplorePurchase> purchases = new List<ExplorePurchase>();
        public List<ExploreScore> scores = new List<ExploreScore>();
        public List<ExploreStep> progress = new List<ExploreStep>();

        [JsonIgnore] public int Count => sparks.Count + purchases.Count + scores.Count + progress.Count;
    }

    public sealed class ExploreImportPending
    {
        public int sparks, purchases, scores, progress;
    }

    public sealed class ExploreImportResponse
    {
        public long profileId;
        public bool firstImport;
        public int imported, duplicates;
        public ExploreImportPending pending;
    }

    /// <summary>The server call (AuthService implements it; a fake in tests).</summary>
    public interface IExploreImportApi
    {
        Task<ExploreImportResponse> ImportExplore(ExploreImportRequest request);
    }

    public enum ExploreImportResult
    {
        /// <summary>Everything is on the server: the local Explore record is deleted.</summary>
        Done,
        /// <summary>Offline, a server error or not possible right now (e.g. a parent playing as a child): kept, tried again later.</summary>
        Retry,
        /// <summary>The server can never take it (already imported elsewhere, profile gone, invalid): the record stays on
        /// the device as a plain Explore profile, without an import target.</summary>
        Refused,
    }

    /// <summary>
    /// Explore → account (client, 30 Oct 2026). After the new profile exists, the Explore record is uploaded to
    /// POST /me/explore-import in batches (the server takes at most <see cref="MaxPerRequest"/> entries per call) and
    /// deleted from the device <b>only after every batch succeeded</b>. Each entry keeps its transaction id, so a retry
    /// (next launch, a lost answer) never counts twice. The import target (account, profile) is stored in the record
    /// first (<see cref="ExploreStore.MarkImport"/>), so a failed import is retried on the next launch
    /// (AppServices.RetryExploreImport). The server stays the final authority: it credits nothing before Milestone 2/3.
    /// </summary>
    public static class ExploreImporter
    {
        public const int MaxPerRequest = 200;

        /// <summary>
        /// The record as requests of at most <see cref="MaxPerRequest"/> entries. The first one carries the avatar and the
        /// path (the server applies them on the first import only); there is always at least one request.
        /// </summary>
        public static List<ExploreImportRequest> Batches(ExploreProgress p, long? profileId)
        {
            var list = new List<ExploreImportRequest>();
            if (p == null) return list;
            var current = New(p, profileId, first: true);
            list.Add(current);
            void Room()
            {
                if (current.Count < MaxPerRequest) return;
                current = New(p, profileId, first: false);
                list.Add(current);
            }
            foreach (var e in p.sparks) { Room(); current.sparks.Add(e); }
            foreach (var e in p.purchases) { Room(); current.purchases.Add(e); }
            foreach (var e in p.scores) { Room(); current.scores.Add(e); }
            foreach (var e in p.progress) { Room(); current.progress.Add(e); }
            return list;
        }

        static ExploreImportRequest New(ExploreProgress p, long? profileId, bool first) => new ExploreImportRequest
        {
            profileId = profileId,
            avatarId = first && p.avatarId > 0 ? p.avatarId : (int?)null,
            mode = first && UserSettings.IsValidMode(p.mode) ? p.mode : null,
        };

        /// <summary>Sends the record (target already marked in it) and deletes it on success. Never throws for API errors.</summary>
        public static async Task<ExploreImportResult> Run(IExploreImportApi api, ExploreStore store)
        {
            var p = store?.Current;
            if (api == null || p == null || p.importAccountId == null) return ExploreImportResult.Retry;
            try
            {
                foreach (var request in Batches(p, p.importProfileId)) await api.ImportExplore(request);
            }
            catch (ApiException e)
            {
                var result = Classify(e);
                if (result == ExploreImportResult.Refused) store.ClearImport();
                return result;
            }
            store.Clear();
            return ExploreImportResult.Done;
        }

        /// <summary>Network, 5xx, token problems, 429 and "switch to the parent area first" → try again later; any
        /// other refusal (409 EXPLORE_ALREADY_IMPORTED / PROFILE_REQUIRED, 404, 400) will not change by retrying.</summary>
        public static ExploreImportResult Classify(ApiException e)
        {
            if (e.IsNetwork || e.Status >= 500 || e.Status == 401 || e.Status == 429) return ExploreImportResult.Retry;
            if (e.Code == "PARENT_MODE_REQUIRED") return ExploreImportResult.Retry;
            return ExploreImportResult.Refused;
        }

        /// <summary>Whether a stored import target belongs to this signed-in account (then it is retried).</summary>
        public static bool IsPendingFor(ExploreProgress p, long? accountId) =>
            p != null && accountId.HasValue && p.importAccountId == accountId;
    }
}
