using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Core
{
    // ---- Learn tab part 3 (29 Dec 2026; backend migration 046, docs/postman-learn.md and docs/postman-sabhas.md): reading
    // progress goes to the server for the playing profile. The server decides what is finished, pays the Sparks and locks
    // the quizzes; the app only reports the page / block shown. The Sabha answers are in Sabhas.cs. ----

    /// <summary>A PDF file's progress (one language). Pages from 1.</summary>
    public class PdfProgressJson
    {
        public int lastPage;
        public int maxPage;
        public int? pageCount;
        public bool finished;
    }

    /// <summary>POST /learn/sanatan-pdfs/{id}/progress.</summary>
    public class PdfProgressAnswer
    {
        public long pdfId;
        public string language;
        public PdfProgressJson progress;
        public bool finishedNow;
        public int sparksEarned;
        public string reason;   // only when this report finished the PDF
        public SparksBalance balance;
    }

    public class PdfLanguagesJson
    {
        public PdfProgressJson en;
        public PdfProgressJson gu;
    }

    /// <summary>One opened PDF in GET /me/learn-progress.</summary>
    public class PdfProgressEntry
    {
        public long pdfId;
        public bool finished;
        public PdfLanguagesJson languages;
    }

    public interface ILearnProgressApi
    {
        Task<PdfProgressAnswer> ReportPdfProgress(long id, string language, int page);
        Task<SabhaProgressAnswer> ReportSabhaProgress(long id, int? blockIndex);
        Task<LearnProgressAnswer> GetLearnProgress();
    }

    /// <summary>What a report's answer shows: nothing, the Sparks message, or the small daily-limit note.</summary>
    public enum LearnNote { None, Sparks, DailyCap }

    public static class LearnProgressRules
    {
        /// <summary>
        /// FULL with Sparks → the Sparks message; DAILY_CAP → the note; ALREADY_EARNED, NO_REWARD_SET, no or an unknown
        /// reason → nothing.
        /// </summary>
        public static LearnNote NoteOf(string reason, int sparksEarned)
        {
            if (reason == "FULL" && sparksEarned > 0) return LearnNote.Sparks;
            return reason == "DAILY_CAP" ? LearnNote.DailyCap : LearnNote.None;
        }

        /// <summary>A refused report is dropped; this one can still arrive later (offline, server trouble, session, no profile yet).</summary>
        public static bool KeepsReport(ApiException e) =>
            e.IsNetwork || e.IsServerError || e.IsRateLimited || e.IsUnauthorized || e.Code == "PROFILE_NOT_ACTIVE";

        /// <summary>
        /// The last of the shown blocks (in order) that was read: its end is on screen. <paramref name="bottoms"/> and
        /// <paramref name="viewBottom"/> in the same coordinates; −1 = none. The first block not reached ends it.
        /// </summary>
        public static int FurthestShown(IReadOnlyList<float> bottoms, float viewBottom)
        {
            int furthest = -1;
            for (int i = 0; i < (bottoms?.Count ?? 0); i++)
            {
                if (!(bottoms[i] <= viewBottom + 8f)) break;   // also NaN: not laid out yet
                furthest = i;
            }
            return furthest;
        }

        /// <summary>
        /// The server's index (in ALL blocks) of the shown block <paramref name="shownIndex"/>. Blocks this app does not
        /// show (unknown type, empty) count as passed with the one before them, so the last shown block always finishes.
        /// </summary>
        public static int ServerIndex(IReadOnlyList<SabhaBlock> all, IReadOnlyList<SabhaBlock> shown, int shownIndex)
        {
            if (all == null || shown == null || shownIndex < 0 || shownIndex >= shown.Count) return -1;
            if (shownIndex == shown.Count - 1) return all.Count - 1;
            for (int i = 0; i < all.Count; i++)
                if (ReferenceEquals(all[i], shown[shownIndex + 1])) return i - 1;
            return -1;
        }
    }

    /// <summary>One visit of a Sabha page: only a block further than before is reported.</summary>
    public sealed class SabhaReading
    {
        public int Furthest { get; private set; } = -1;

        public bool Reach(int index)
        {
            if (index <= Furthest) return false;
            Furthest = index;
            return true;
        }
    }

    /// <summary>
    /// A report waiting to be sent: one per profile and PDF file / Sabha, always the newest. <c>last</c> = the page now shown
    /// (from 1), <c>max</c> = the furthest page not sent yet (a last page reached for a moment still counts); a Sabha:
    /// the furthest block (−1 = only opened).
    /// </summary>
    public sealed class LearnReport
    {
        public long profileId;
        public bool sabha;
        public long id;
        public string language;   // PDFs: "en" / "gu"
        public int last;
        public int max;
        public int total;         // pages / blocks
    }

    /// <summary>
    /// Reading progress on the server (<c>App.LearnProgress</c>). Reports go to a queue kept on the device (secure storage):
    /// <see cref="Tick"/> (once a second) sends it at most every <see cref="SendEverySeconds"/>; <see cref="Flush"/> sends at
    /// once (Sabha opened, reader or page closed, app to the background). Offline they wait, also over a restart; repeats
    /// are safe (the server ignores them). The server credits the profile that plays, so a report is only sent while its own
    /// profile plays. Explore and the parent area (viewer 0) send and keep nothing.
    /// </summary>
    public sealed class LearnProgressService
    {
        public const string QueueKey = "ss_learn_reports";
        public const string CacheKey = "ss_learn_progress";
        public const int SendEverySeconds = 4;
        public const int RetrySeconds = 30;

        readonly ILearnProgressApi api;
        readonly IKeyValueStore store;
        readonly Func<long> viewer;
        readonly Func<DateTime> clock;
        readonly List<LearnReport> queue;
        readonly Dictionary<long, LearnProgressAnswer> known;   // the server's last state per profile
        readonly HashSet<long> capShown = new HashSet<long>();  // the daily-limit note: once per profile and app start
        Task running;
        bool again, held;
        DateTime lastSent = DateTime.MinValue, retryAt = DateTime.MinValue;
        int session;   // changes at log out: a late answer of the old account is dropped
        int answers;   // counts report answers (a GET that overlapped one is asked again)

        public LearnProgressService(ILearnProgressApi api, IKeyValueStore store, Func<long> viewer, Func<DateTime> clock = null)
        {
            this.api = api;
            this.store = store;
            this.viewer = viewer;
            this.clock = clock ?? (() => DateTime.UtcNow);
            queue = Read<List<LearnReport>>(QueueKey) ?? new List<LearnReport>();
            queue.RemoveAll(r => r == null);
            known = Read<Dictionary<long, LearnProgressAnswer>>(CacheKey) ?? new Dictionary<long, LearnProgressAnswer>();
        }

        /// <summary>A report's answer carried the profile's balance.</summary>
        public event Action<SparksBalance> BalanceChanged;

        /// <summary>Sparks given now (the server's number), or the daily limit reached.</summary>
        public event Action<LearnNote, int> Rewarded;

        /// <summary>A Sabha report was answered (profile id, answer): its page updates the quiz lock.</summary>
        public event Action<long, SabhaProgressAnswer> SabhaReported;

        public int Pending => queue.Count;

        long Viewer => viewer?.Invoke() ?? 0;

        // ---- reports ----

        /// <summary>The reader shows this page (from 0). A Sabha's own PDF is part of the Sabha: never reported here.</summary>
        public void PdfPage(PdfFile file, int pageIndex, int pageCount)
        {
            long profile = Viewer;
            if (profile <= 0 || file == null || !string.IsNullOrEmpty(file.scope) || pageCount <= 0) return;
            int page = LearnRules.ClampPage(pageIndex, pageCount) + 1;
            var language = LearnRules.FileLanguage(file.language);
            var report = Waiting(profile, false, file.id, language);
            if (report == null)
                queue.Add(report = new LearnReport { profileId = profile, id = file.id, language = language, max = page });
            report.last = page;
            report.max = Math.Max(report.max, page);
            report.total = pageCount;
            SaveQueue();
        }

        /// <summary>A Sabha page opened: sent at once.</summary>
        public void SabhaOpened(long sabhaId)
        {
            if (AddSabha(sabhaId, -1, 0)) _ = Flush();
        }

        /// <summary>The furthest block read so far (index in all blocks).</summary>
        public void SabhaRead(long sabhaId, int blockIndex, int blockCount)
        {
            if (blockIndex >= 0) AddSabha(sabhaId, blockIndex, blockCount);
        }

        bool AddSabha(long sabhaId, int blockIndex, int blockCount)
        {
            long profile = Viewer;
            if (profile <= 0 || sabhaId <= 0) return false;
            var report = Waiting(profile, true, sabhaId, null);
            if (report == null) queue.Add(report = new LearnReport { profileId = profile, sabha = true, id = sabhaId, max = -1 });
            report.max = report.last = Math.Max(report.max, blockIndex);
            if (blockCount > 0) report.total = blockCount;
            SaveQueue();
            return true;
        }

        LearnReport Waiting(long profile, bool sabha, long id, string language) =>
            queue.Find(r => r.profileId == profile && r.sabha == sabha && r.id == id && r.language == language);

        // ---- sending ----

        /// <summary>About once a second: sends what waits when it is time. Back online = at once.</summary>
        public void Tick(bool online)
        {
            if (!online)
            {
                retryAt = DateTime.MinValue;
                return;
            }
            if (running != null || held) return;
            var now = clock();
            // A device clock set back never blocks the queue: only a wait of the right length counts.
            var since = now - lastSent;
            if (since >= TimeSpan.Zero && since < TimeSpan.FromSeconds(SendEverySeconds)) return;
            if (retryAt > now && retryAt - now <= TimeSpan.FromSeconds(RetrySeconds)) return;
            long profile = Viewer;
            if (profile > 0 && queue.Exists(r => r.profileId == profile)) _ = Flush();
        }

        /// <summary>Sends every waiting report of the playing profile now. Never throws.</summary>
        public Task Flush()
        {
            if (running != null)
            {
                again = true;   // what was added meanwhile goes out right after
                return running;
            }
            var run = Send();
            if (!run.IsCompleted) running = run;
            return run;
        }

        async Task Send()
        {
            try
            {
                do
                {
                    again = false;
                    long profile = Viewer;
                    if (profile <= 0) return;
                    foreach (var report in queue.Where(r => r.profileId == profile).ToList())
                    {
                        if (held || Viewer != profile) return;
                        lastSent = clock();
                        if (await SendOne(report)) continue;
                        retryAt = clock().AddSeconds(RetrySeconds);
                        return;
                    }
                    retryAt = DateTime.MinValue;
                } while (again);
            }
            finally { running = null; }
        }

        /// <summary>False = keep it and try later.</summary>
        async Task<bool> SendOne(LearnReport report)
        {
            int mine = session, last = report.last, max = report.max;
            try
            {
                if (report.sabha)
                {
                    var answer = await api.ReportSabhaProgress(report.id, max >= 0 ? max : (int?)null);
                    if (mine != session) return false;
                    Take(report, answer);
                }
                else
                {
                    if (max > last)   // the furthest page first, then the page to continue from
                    {
                        var furthest = await api.ReportPdfProgress(report.id, report.language, max);
                        if (mine != session) return false;
                        Take(report, furthest);
                        if (report.max == max) report.max = report.last;
                        max = last;
                        SaveQueue();
                        if (held || Viewer != report.profileId) return false;
                    }
                    var answer = await api.ReportPdfProgress(report.id, report.language, last);
                    if (mine != session) return false;
                    Take(report, answer);
                }
            }
            catch (ApiException e)
            {
                if (mine != session || LearnProgressRules.KeepsReport(e)) return false;
                Debug.LogWarning($"Learn: progress refused ({e.Status} {e.Code})");   // e.g. unpublished: retrying never helps
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: progress failed (" + e.GetType().Name + ")");
                if (mine != session) return false;
            }
            if (report.last == last && report.max == max) queue.Remove(report);
            else if (report.max == max) report.max = report.last;   // only the page changed while it was sent
            SaveQueue();
            return true;
        }

        void Take(LearnReport report, PdfProgressAnswer answer)
        {
            if (answer == null) return;
            if (answer.progress != null)
            {
                var state = StateOf(report.profileId);
                var entry = state.pdfs.Find(p => p.pdfId == report.id);
                if (entry == null) state.pdfs.Add(entry = new PdfProgressEntry { pdfId = report.id });
                entry.languages = entry.languages ?? new PdfLanguagesJson();
                if (report.language == "gu") entry.languages.gu = answer.progress;
                else entry.languages.en = answer.progress;
                entry.finished |= answer.progress.finished;
                SaveKnown();
            }
            Announce(report.profileId, answer.reason, answer.sparksEarned, answer.balance);
        }

        void Take(LearnReport report, SabhaProgressAnswer answer)
        {
            if (answer == null) return;
            if (answer.progress != null)
            {
                var state = StateOf(report.profileId);
                state.sabhas.RemoveAll(s => s.sabhaId == report.id);
                answer.progress.sabhaId = report.id;
                answer.progress.quizLocked = answer.quizLocked;
                state.sabhas.Add(answer.progress);
                SaveKnown();
            }
            answer.sabhaId = report.id;
            SabhaReported?.Invoke(report.profileId, answer);
            Announce(report.profileId, answer.reason, answer.sparksEarned, answer.balance);
        }

        void Announce(long profile, string reason, int sparksEarned, SparksBalance balance)
        {
            answers++;
            if (balance != null)
            {
                if (balance.profileId <= 0) balance.profileId = profile;
                BalanceChanged?.Invoke(balance);
            }
            if (profile != Viewer) return;   // someone else plays now
            var note = LearnProgressRules.NoteOf(reason, sparksEarned);
            if (note == LearnNote.None || (note == LearnNote.DailyCap && !capShown.Add(profile))) return;
            Rewarded?.Invoke(note, sparksEarned);
        }

        // ---- switching player, log out ----

        /// <summary>
        /// Before another profile is made active: sends this one's reports, then holds the queue until
        /// <see cref="EndSwitch"/>, so nothing is credited to the wrong profile.
        /// </summary>
        public async Task BeginSwitch()
        {
            await Flush();
            held = true;
        }

        public void EndSwitch() => held = false;

        /// <summary>Log out / account deleted: nothing of it stays on the device.</summary>
        public void Clear()
        {
            session++;
            queue.Clear();
            known.Clear();
            capShown.Clear();
            SaveQueue();
            store?.Delete(CacheKey);
        }

        // ---- the server's state on screen ----

        /// <summary>
        /// GET /me/learn-progress for the playing profile (what waits is sent first). False when there is nothing new
        /// (Explore, offline, error): the last copy stays. Never throws.
        /// </summary>
        public async Task<bool> Load()
        {
            long asked = Viewer;
            if (asked <= 0) return false;
            int mine = session;
            await Flush();
            try
            {
                LearnProgressAnswer answer;
                int before, tries = 0;
                do
                {
                    before = answers;
                    answer = await api.GetLearnProgress();
                } while (before != answers && ++tries < 3);   // a report answered meanwhile: this copy may be older
                if (answer == null || mine != session || Viewer != asked || (answer.profileId > 0 && answer.profileId != asked)) return false;
                known[asked] = Clean(answer);
                SaveKnown();
                return true;
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Learn: progress failed ({e.Status} {e.Code})");
                return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: progress failed (" + e.GetType().Name + ")");
                return false;
            }
        }

        /// <summary>
        /// The PDF card's state: a report still waiting (newer than the server), else the server's, else
        /// <paramref name="local"/> (this device).
        /// </summary>
        public ReadingProgress PdfState(PdfFile file, ReadingProgress local)
        {
            var server = ServerPdf(file);
            var waiting = WaitingPdf(file);
            if (server == null && waiting == null) return local;
            int total = file.pageCount > 0 ? file.pageCount : waiting?.total ?? server?.pageCount ?? 0;
            if (server?.finished == true || (waiting != null && waiting.max >= waiting.total))
                return new ReadingProgress(ReadingState.Finished, total, total);
            int page = Math.Max(1, waiting?.last ?? server.lastPage);
            return new ReadingProgress(ReadingState.Reading, total > 0 ? Math.Min(page, total) : page, total);
        }

        /// <summary>The page the reader opens on (from 0); null = the server knows none: this device's page.</summary>
        public int? PageToOpen(PdfFile file)
        {
            int? page = WaitingPdf(file)?.last ?? ServerPdf(file)?.lastPage;
            return page == null ? (int?)null : Math.Max(0, page.Value - 1);
        }

        /// <summary>The Sabha card's state, by the same rule as <see cref="PdfState"/>.</summary>
        public SabhaProgress SabhaState(long sabhaId, SabhaProgress local)
        {
            long profile = Viewer;
            if (profile <= 0) return local;
            var server = known.TryGetValue(profile, out var state) ? state.sabhas?.Find(s => s.sabhaId == sabhaId) : null;
            var waiting = Waiting(profile, true, sabhaId, null);
            if (server == null && waiting == null) return local;
            bool finished = server?.finished == true || (waiting != null && waiting.total > 0 && waiting.max >= waiting.total - 1);
            return finished ? SabhaProgress.Finished : SabhaProgress.InProgress;
        }

        LearnReport WaitingPdf(PdfFile file)
        {
            long profile = Viewer;
            return profile <= 0 || file == null || !string.IsNullOrEmpty(file.scope) ? null
                : Waiting(profile, false, file.id, LearnRules.FileLanguage(file.language));
        }

        PdfProgressJson ServerPdf(PdfFile file)
        {
            long profile = Viewer;
            if (profile <= 0 || file == null || !string.IsNullOrEmpty(file.scope) || !known.TryGetValue(profile, out var state)) return null;
            var languages = state.pdfs?.Find(p => p.pdfId == file.id)?.languages;
            return LearnRules.FileLanguage(file.language) == "gu" ? languages?.gu : languages?.en;
        }

        // ---- storage ----

        LearnProgressAnswer StateOf(long profile)
        {
            known.TryGetValue(profile, out var state);
            return known[profile] = Clean(state ?? new LearnProgressAnswer { profileId = profile });
        }

        static LearnProgressAnswer Clean(LearnProgressAnswer state)
        {
            state.pdfs = state.pdfs?.Where(p => p != null).ToList() ?? new List<PdfProgressEntry>();
            state.sabhas = state.sabhas?.Where(s => s != null).ToList() ?? new List<SabhaProgressJson>();
            return state;
        }

        void SaveQueue()
        {
            if (queue.Count == 0) store?.Delete(QueueKey);
            else store?.Set(QueueKey, JsonConvert.SerializeObject(queue));
        }

        void SaveKnown() => store?.Set(CacheKey, JsonConvert.SerializeObject(known));

        T Read<T>(string key) where T : class
        {
            var json = store?.Get(key);
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonConvert.DeserializeObject<T>(json); }
            catch (JsonException) { return null; }   // damaged: start empty
        }
    }
}
