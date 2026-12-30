using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Core
{
    // ---- API models (Learn tab part 1, backend docs/postman-learn.md, GET /learn/sanatan-pdfs; see /api-docs.json) ----

    /// <summary>A text in both languages; gu (or a description's en) is null when Loyadham wrote none.</summary>
    public class LearnText
    {
        public string en;
        public string gu;
    }

    /// <summary>A PDF's cover picture (null when the admin uploaded none). The URL never changes content.</summary>
    public class LearnCover
    {
        public string url;
        public string version;
        public int width;
        public int height;
    }

    /// <summary>One PDF file of an entry (English or Gujarati). Every field is null / 0 for a missing Gujarati file.</summary>
    public class LearnFile
    {
        public string url;
        public string version;
        public string mimeType;
        public long size;
        public int pageCount;
    }

    /// <summary>The entry's files: <c>en</c> always (= the top-level fields), <c>gu</c> optional (its url null when none).</summary>
    public class LearnFiles
    {
        public LearnFile en;
        public LearnFile gu;
    }

    /// <summary>
    /// One published Sanatan PDF. <c>size</c> in bytes; <c>url</c> opens without a login and never changes content. The
    /// top-level url / version / size / pageCount are the English file (kept for older builds); <c>files</c> has both.
    /// Never open one of these directly: <see cref="LearnRules.FileFor"/> picks the file of the content language.
    /// </summary>
    public class SanatanPdf
    {
        public long id;
        public LearnText title;
        public LearnText description;
        public LearnCover cover;
        public string url;
        public string version;
        public string mimeType;
        public long size;
        public int pageCount;
        public LearnFiles files;
    }

    /// <summary>
    /// The one file of a PDF that opens (from <see cref="LearnRules.FileFor"/>): its own cache file and its own last page,
    /// per PDF id AND file language, so the English and Gujarati files never mix.
    /// </summary>
    public sealed class PdfFile
    {
        public long id;
        /// <summary>
        /// Null for a Sanatan PDF; "sabha" for a Sabha's PDF block (Learn part 2): its id is the block's, so its cache file
        /// and last page get their own names and never mix with a Sanatan PDF of the same id.
        /// </summary>
        public string scope;
        /// <summary>"en" or "gu": the language of this file (not of the menus).</summary>
        public string language;
        public string url;
        public string version;
        public long size;
        public int pageCount;
    }

    /// <summary>GET /learn/sanatan-pdfs (public: Explore mode too): the published PDFs in display order.</summary>
    public class SanatanPdfList
    {
        public List<SanatanPdf> pdfs;
    }

    public static class LearnConfig
    {
        /// <summary>Folders under Application.persistentDataPath: the downloaded PDFs and covers stay between app starts.</summary>
        public const string PdfFolderName = "learn/pdfs";
        public const string CoverFolderName = "learn/covers";

        /// <summary>A PDF is at most 25 MB (backend limit): allow a slow connection.</summary>
        public const int DownloadTimeoutSeconds = 300;

        /// <summary>Covers are shown about 96 × 128 dp: a sharp copy at most this many pixels on its long side.</summary>
        public const int CoverMaxPixels = 384;

        /// <summary>
        /// The most pixels of one rendered page, or of the sharp part of a zoomed one (4 bytes each: 16 MB; a slide on a
        /// 1080 px phone needs about 2.6 MB upright and 8 MB sideways).
        /// </summary>
        public const int PageMaxPixels = 4000000;

        /// <summary>The longest side of a rendered page (texture limit of older phones).</summary>
        public const int MaxTextureSide = 4096;

        /// <summary>The zoomed page is rendered sharp this long after the fingers left it.</summary>
        public const int SharpenDelayMs = 200;

        /// <summary>A touch that moved less than this (dp) is a tap: it shows / hides the bars in landscape.</summary>
        public const float TapMaxDp = 12f;

        /// <summary>In landscape the bars lie over the page and hide by themselves after this time.</summary>
        public const int BarsHideMs = 3000;

        /// <summary>How long the "turn your phone" hint stays.</summary>
        public const int TurnHintMs = 5000;

        /// <summary>Rendered pages kept in memory (the one shown and its neighbours).</summary>
        public const int PagesKept = 3;

        /// <summary>A swipe turns the page when the finger moved at least this far sideways (dp) and more sideways than up/down.</summary>
        public const float SwipeMinDp = 60f;

        /// <summary>Pinch zoom range (1 = the whole page fits).</summary>
        public const float MinZoom = 1f;
        public const float MaxZoom = 4f;
    }

    public enum LearnListState { Loading, Error, Empty, Ready }

    /// <summary>How a PDF opens: our own reader (Android: PdfRenderer) or the system's viewer (Editor and other platforms).</summary>
    public enum PdfOpenMode { InApp, External }

    /// <summary>A PDF file's reading state on this device (polish, 24 Dec 2026): never opened, being read, last page reached.</summary>
    public enum ReadingState { NotOpened, Reading, Finished }

    /// <summary>
    /// What a card shows about the reading of its file: <see cref="Page"/> from 1 (0 while not opened), <see cref="Total"/>
    /// (0 = unknown) and <see cref="Fraction"/> 0 – 1 for the thin bar (Finished = 1).
    /// </summary>
    public readonly struct ReadingProgress
    {
        public readonly ReadingState State;
        public readonly int Page;
        public readonly int Total;

        public ReadingProgress(ReadingState state, int page, int total)
        {
            State = state;
            Page = page;
            Total = total;
        }

        public float Fraction =>
            State == ReadingState.Finished ? 1f
                : State == ReadingState.NotOpened || Total <= 0 ? 0f
                : Mathf.Clamp01(Page / (float)Total);

        /// <summary>The thin bar shows only while reading with a known page count.</summary>
        public bool ShowsBar => State == ReadingState.Reading && Total > 0;

        public static readonly ReadingProgress None = new ReadingProgress(ReadingState.NotOpened, 0, 0);
    }

    /// <summary>The pure rules of the Learn tab (no Unity, no network): texts, states, names, page numbers.</summary>
    public static class LearnRules
    {
        /// <summary>
        /// The text in the content language: Gujarati when it is the content language and Loyadham wrote it, else English
        /// (and Gujarati when there is no English). Null when both are empty.
        /// </summary>
        public static string Text(LearnText text, string language)
        {
            if (text == null) return null;
            bool gu = string.Equals(language, "gu", StringComparison.OrdinalIgnoreCase);
            if (gu && !string.IsNullOrWhiteSpace(text.gu)) return text.gu.Trim();
            if (!string.IsNullOrWhiteSpace(text.en)) return text.en.Trim();
            return string.IsNullOrWhiteSpace(text.gu) ? null : text.gu.Trim();
        }

        public static string Title(SanatanPdf pdf, string language) => Text(pdf?.title, language) ?? string.Empty;

        public static string Description(SanatanPdf pdf, string language) => Text(pdf?.description, language);

        /// <summary>Only PDFs the app can open (an English file), in the server's order (never sorted here).</summary>
        public static List<SanatanPdf> Shown(SanatanPdfList list) =>
            (list?.pdfs ?? new List<SanatanPdf>()).Where(p => p != null && FileFor(p, "en") != null).ToList();

        /// <summary>
        /// The file that opens, by the same rule as the titles: in Gujarati (content language) <c>files.gu</c> when it has a
        /// URL, else the English file; in English always the English file (<c>files.en</c>, or the top-level fields of an
        /// older server). Null when there is nothing to open.
        /// </summary>
        public static PdfFile FileFor(SanatanPdf pdf, string language)
        {
            if (pdf == null) return null;
            bool gu = string.Equals(language, "gu", StringComparison.OrdinalIgnoreCase);
            var guFile = pdf.files?.gu;
            if (gu && guFile != null && !string.IsNullOrWhiteSpace(guFile.url)) return From(pdf.id, "gu", guFile);
            var enFile = pdf.files?.en;
            if (enFile != null && !string.IsNullOrWhiteSpace(enFile.url)) return From(pdf.id, "en", enFile);
            if (string.IsNullOrWhiteSpace(pdf.url)) return null;
            return new PdfFile { id = pdf.id, language = "en", url = pdf.url, version = pdf.version, size = pdf.size, pageCount = pdf.pageCount };
        }

        static PdfFile From(long id, string language, LearnFile file) => new PdfFile
        {
            id = id, language = language, url = file.url, version = file.version, size = file.size, pageCount = file.pageCount,
        };

        /// <summary>The page count the card shows: the one of the file that will open (0 = unknown).</summary>
        public static int PageCount(SanatanPdf pdf, string language) => FileFor(pdf, language)?.pageCount ?? 0;

        /// <summary>"en" or "gu" (anything else = English): part of file names and prefs keys.</summary>
        public static string FileLanguage(string language) =>
            string.Equals(language, "gu", StringComparison.OrdinalIgnoreCase) ? "gu" : "en";

        /// <summary>
        /// What the list shows: the loaded list wins (also while a new one loads or after a failed refresh); without one,
        /// Loading while it loads, else Error after a failure.
        /// </summary>
        public static LearnListState State(bool loading, bool failed, IReadOnlyCollection<SanatanPdf> shown)
        {
            if (shown != null) return shown.Count == 0 ? LearnListState.Empty : LearnListState.Ready;
            if (loading) return LearnListState.Loading;
            return failed ? LearnListState.Error : LearnListState.Loading;
        }

        /// <summary>The page count's text key: "1 page" / "{0} pages" (<see cref="SatsangSpark.Localization.Plural"/>); null when the server does not know it.</summary>
        public static string PagesKey(int pageCount) => pageCount <= 0 ? null : SatsangSpark.Localization.Plural.Key("learn.pages", pageCount);

        /// <summary>
        /// The reading state from what the device saved: never opened → NotOpened; the last page reached once (or the
        /// saved page is the last one) → Finished; else Reading at the saved page (0-based → shown from 1).
        /// </summary>
        public static ReadingProgress Progress(bool opened, int savedPage, bool reachedEnd, int total)
        {
            if (!opened) return ReadingProgress.None;
            total = Math.Max(0, total);
            int page = total > 0 ? ClampPage(savedPage, total) : Math.Max(0, savedPage);
            if (reachedEnd || (total > 0 && page == total - 1)) return new ReadingProgress(ReadingState.Finished, total, total);
            return new ReadingProgress(ReadingState.Reading, page + 1, total);
        }

        /// <summary>
        /// The card's reading line: null while not opened (the card shows the page count); "Continue: page X of Y"
        /// (or "Continue: page X" while the count is unknown); "Finished" (the tick is drawn beside it: no font has ✓).
        /// </summary>
        public static string ProgressText(ReadingProgress progress)
        {
            switch (progress.State)
            {
                case ReadingState.Finished: return Loc.Get("learn.finished");
                case ReadingState.Reading:
                    return progress.Total > 0
                        ? Loc.Get("learn.continue", progress.Page, progress.Total)
                        : Loc.Get("learn.continue_page", progress.Page);
                default: return null;
            }
        }

        /// <summary>The bar's fill in whole percent (0 – 100).</summary>
        public static int BarPercent(ReadingProgress progress) => Percent(progress.Fraction);

        /// <summary>
        /// Why a PDF cannot open now (a text key), or null when it can: a file on the device opens offline too (our
        /// reader); one that is not cached needs the internet the first time; the system's viewer (Editor) always
        /// needs it (it opens the URL).
        /// </summary>
        public static string OpenProblem(PdfOpenMode mode, bool cached, bool online)
        {
            if (online) return null;
            if (mode == PdfOpenMode.InApp && cached) return null;
            return "learn.needs_internet";
        }

        /// <summary>The reader's message after a failed download: offline → "needs internet the first time", else the general one.</summary>
        public static string DownloadFailedKey(bool online) => online ? "learn.download_failed" : "learn.needs_internet";

        /// <summary>The small "Offline" note: the list on screen is an older one because the newest load failed.</summary>
        public static bool ShowsOfflineNote(bool failed, IReadOnlyCollection<SanatanPdf> shown) => failed && shown != null;

        /// <summary>"3 / 12" (page numbers from 1). Empty while the count is unknown.</summary>
        public static string PageIndicator(int index, int count) =>
            count <= 0 ? string.Empty
                : (Mathf.Clamp(index, 0, count - 1) + 1).ToString(CultureInfo.InvariantCulture) + " / " + count.ToString(CultureInfo.InvariantCulture);

        public static int ClampPage(int index, int count) => count <= 0 ? 0 : Mathf.Clamp(index, 0, count - 1);

        public static bool HasPrevious(int index, int count) => count > 0 && index > 0;

        public static bool HasNext(int index, int count) => count > 0 && index < count - 1;

        /// <summary>A whole percentage for the download text (0 – 100).</summary>
        public static int Percent(float progress) => Mathf.Clamp(Mathf.FloorToInt(progress * 100f + 0.0001f), 0, 100);

        /// <summary>
        /// Our reader on every phone and tablet (Android: PdfRenderer; iPhone and iPad: PDFKit, 30 Dec 2026); only the
        /// Unity Editor (whatever its build target) opens the URL outside the app.
        /// </summary>
        public static PdfOpenMode OpenMode(RuntimePlatform platform)
        {
            switch (platform)
            {
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.OSXEditor:
                case RuntimePlatform.LinuxEditor:
                    return PdfOpenMode.External;
                default:
                    return PdfOpenMode.InApp;
            }
        }

        /// <summary>This build (<see cref="OpenMode"/>).</summary>
        public static PdfOpenMode OpenModeHere => OpenMode(Application.platform);

        /// <summary>Letters and digits of a server version only (it becomes part of a file name), at most 40.</summary>
        public static string SafeVersion(string version)
        {
            var sb = new StringBuilder();
            foreach (char c in version ?? "")
            {
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) sb.Append(c);
                if (sb.Length == 40) break;
            }
            return sb.Length == 0 ? "0" : sb.ToString();
        }

        /// <summary>
        /// Every cached file of one PDF in one language starts with this (an older version of that file is deleted after a
        /// new download; the other language's file is never touched).
        /// </summary>
        public static string PdfPrefix(long id, string language) =>
            "pdf_" + id.ToString(CultureInfo.InvariantCulture) + "_" + FileLanguage(language) + "_";

        /// <summary>The cached file of this version: a changed file on the server = a new version = a new name.</summary>
        public static string PdfFileName(PdfFile file) => PdfPrefix(file) + SafeVersion(file.version) + ".pdf";

        /// <summary>The prefix of this file: a Sanatan PDF's as before; a Sabha PDF block's "pdf_sabha_&lt;id&gt;_&lt;language&gt;_".</summary>
        public static string PdfPrefix(PdfFile file) => "pdf_" + FileId(file) + "_" + FileLanguage(file?.language) + "_";

        /// <summary>The id part of a file's names and prefs keys: "12" for a Sanatan PDF, "sabha_12" for a Sabha's PDF block.</summary>
        public static string FileId(PdfFile file)
        {
            var id = (file?.id ?? 0).ToString(CultureInfo.InvariantCulture);
            return string.IsNullOrEmpty(file?.scope) ? id : SafeVersion(file.scope) + "_" + id;
        }

        /// <summary>The cached cover of this PDF (null without a cover).</summary>
        public static string CoverFileName(SanatanPdf pdf)
        {
            if (pdf?.cover == null || string.IsNullOrWhiteSpace(pdf.cover.url)) return null;
            var ext = pdf.cover.url.Split('?')[0].EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || pdf.cover.url.Split('?')[0].EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg" : ".png";
            return "cover_" + pdf.id.ToString(CultureInfo.InvariantCulture) + "_" + SafeVersion(pdf.cover.version) + ext;
        }
    }

    /// <summary>Downloads one URL into a file (the ".part" file of <see cref="PdfLibrary"/>). True when complete.</summary>
    public interface IPdfDownloader
    {
        Task<bool> Download(string url, string path, Action<float> progress);
    }

    /// <summary>
    /// The downloaded PDFs on this device (Application.persistentDataPath/learn/pdfs). A PDF is downloaded once per
    /// version and reused; a new version (the admin replaced the file) or a file of the wrong size is downloaded again,
    /// and then the older versions of that PDF are deleted. A download goes to a ".part" file first, so a half PDF is
    /// never opened. Calls for a PDF that is already downloading share that download.
    /// </summary>
    public sealed class PdfLibrary
    {
        readonly AudioFileCache files;
        readonly IPdfDownloader downloader;
        readonly Dictionary<string, Task<string>> running = new Dictionary<string, Task<string>>();
        readonly Dictionary<string, Action<float>> listeners = new Dictionary<string, Action<float>>();

        public PdfLibrary(string folder, IPdfDownloader downloader)
        {
            files = new AudioFileCache(folder);
            this.downloader = downloader;
        }

        public string Folder => files.Folder;

        /// <summary>The complete file of exactly this version (and the size the server announced) is on the device.</summary>
        public bool IsCached(PdfFile pdf)
        {
            if (pdf == null) return false;
            var name = LearnRules.PdfFileName(pdf);
            if (!files.Has(name)) return false;
            if (pdf.size <= 0) return true;
            try { return new FileInfo(files.PathFor(name)).Length == pdf.size; }
            catch (Exception) { return false; }
        }

        public string PathFor(PdfFile pdf) => files.PathFor(LearnRules.PdfFileName(pdf));

        /// <summary>
        /// The PDF's file on the device: the cached one, else downloaded now (<paramref name="progress"/> 0 – 1).
        /// Null when the download failed (offline, server error, wrong size). Never throws.
        /// </summary>
        public Task<string> Ensure(PdfFile pdf, Action<float> progress = null)
        {
            if (pdf == null || string.IsNullOrWhiteSpace(pdf.url)) return Task.FromResult<string>(null);
            if (IsCached(pdf)) return Task.FromResult(PathFor(pdf));
            var name = LearnRules.PdfFileName(pdf);
            if (progress != null)
            {
                listeners.TryGetValue(name, out var before);
                listeners[name] = before + progress;
            }
            if (running.TryGetValue(name, out var run)) return run;
            run = Download(pdf, name);
            if (!run.IsCompleted) running[name] = run;
            return run;
        }

        async Task<string> Download(PdfFile pdf, string name)
        {
            try
            {
                files.EnsureFolder();
                files.Discard(name);
                bool ok = await downloader.Download(pdf.url, files.PartPathFor(name), p =>
                {
                    if (listeners.TryGetValue(name, out var report)) report?.Invoke(Mathf.Clamp01(p));
                });
                if (!ok || !files.Commit(name, pdf.size))
                {
                    files.Discard(name);
                    return null;
                }
                files.Prune(LearnRules.PdfPrefix(pdf), new[] { name });   // older versions of this file only
                return files.PathFor(name);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: PDF download failed (" + e.GetType().Name + ")");
                files.Discard(name);
                return null;
            }
            finally
            {
                running.Remove(name);
                listeners.Remove(name);
            }
        }
    }

    /// <summary>
    /// The last page read of each PDF file, on this device (plain prefs: a page number is no personal data), kept apart
    /// for the English and the Gujarati file (their pages differ). Page numbers from 0; the stored page is clamped to the
    /// file's pages (a replaced, shorter file opens on its last page).
    /// </summary>
    public sealed class ReadingPositions
    {
        readonly IKeyValueStore store;

        public ReadingPositions(IKeyValueStore store) { this.store = store; }

        /// <summary>
        /// Who reads: the playing profile's id, 0 = Explore / parent area. Each profile has its own pages: opening on a
        /// brother's or sister's last page would report the PDF as finished for the wrong child.
        /// </summary>
        public Func<long> Viewer { get; set; }

        string Suffix
        {
            get
            {
                long profile = Viewer?.Invoke() ?? 0;
                return profile > 0 ? "_p" + profile.ToString(CultureInfo.InvariantCulture) : string.Empty;
            }
        }

        public static string Key(long pdfId, string language) =>
            "ss_learn_page_" + pdfId.ToString(CultureInfo.InvariantCulture) + "_" + LearnRules.FileLanguage(language);

        // The keys of one file: the same as Key / CountKey / FinishedKey for a Sanatan PDF; a Sabha's PDF block has its
        // own (LearnRules.FileId: "sabha_<block id>").
        string KeyOf(PdfFile file) => "ss_learn_page_" + LearnRules.FileId(file) + "_" + LearnRules.FileLanguage(file.language) + Suffix;
        string CountKeyOf(PdfFile file) => "ss_learn_pages_" + LearnRules.FileId(file) + "_" + LearnRules.FileLanguage(file.language) + Suffix;
        string FinishedKeyOf(PdfFile file) => "ss_learn_done_" + LearnRules.FileId(file) + "_" + LearnRules.FileLanguage(file.language) + Suffix;

        /// <summary>The page to open (0 when never read); <paramref name="pageCount"/> ≤ 0 = unknown, not clamped.</summary>
        public int Get(PdfFile file, int pageCount = 0)
        {
            if (file == null) return 0;
            var raw = store?.Get(KeyOf(file));
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) || page < 0) page = 0;
            return pageCount > 0 ? LearnRules.ClampPage(page, pageCount) : page;
        }

        public void Set(PdfFile file, int page)
        {
            if (file != null) store?.Set(KeyOf(file), Math.Max(0, page).ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>The page count the reader found in the file (the card uses it when the server sent none).</summary>
        public static string CountKey(long pdfId, string language) =>
            "ss_learn_pages_" + pdfId.ToString(CultureInfo.InvariantCulture) + "_" + LearnRules.FileLanguage(language);

        /// <summary>Set once the last page was shown: the card then says Finished, also after paging back.</summary>
        public static string FinishedKey(long pdfId, string language) =>
            "ss_learn_done_" + pdfId.ToString(CultureInfo.InvariantCulture) + "_" + LearnRules.FileLanguage(language);

        /// <summary>
        /// The reader showed <paramref name="page"/> of <paramref name="pageCount"/>: saves the page, the count and, on
        /// the last page, that the file was finished.
        /// </summary>
        public void Set(PdfFile file, int page, int pageCount)
        {
            if (file == null) return;
            Set(file, page);
            if (pageCount <= 0) return;
            store?.Set(CountKeyOf(file), pageCount.ToString(CultureInfo.InvariantCulture));
            if (page >= pageCount - 1) store?.Set(FinishedKeyOf(file), "1");
        }

        /// <summary>The file was opened in the reader on this device (a page was saved).</summary>
        public bool Opened(PdfFile file) => file != null && store?.Get(KeyOf(file)) != null;

        /// <summary>
        /// The card's reading state of this file: the server's page count (<paramref name="serverPages"/>), else the one
        /// the reader found.
        /// </summary>
        public ReadingProgress ProgressOf(PdfFile file, int serverPages)
        {
            if (!Opened(file)) return ReadingProgress.None;
            int total = serverPages;
            if (total <= 0
                && int.TryParse(store?.Get(CountKeyOf(file)), NumberStyles.Integer, CultureInfo.InvariantCulture, out var saved))
                total = Math.Max(0, saved);
            bool finished = store?.Get(FinishedKeyOf(file)) == "1";
            return LearnRules.Progress(true, Get(file), finished, total);
        }
    }

    /// <summary>
    /// GET /learn/sanatan-pdfs (public). <see cref="Load"/> throws <see cref="ApiException"/> (network: Status 0); the
    /// last list of this app session stays in <see cref="Last"/> so a failed refresh keeps showing it. Every loaded list
    /// is also saved on the device (<see cref="SavedKey"/>, plain prefs: public content, nothing personal), so offline,
    /// even after a restart, <see cref="LastOrSaved"/> still lists the PDFs and the cached ones open.
    /// </summary>
    public sealed class LearnService
    {
        /// <summary>The last list the server sent, as JSON (titles, files, covers: the public list).</summary>
        public const string SavedKey = "ss_learn_pdfs";

        readonly Func<Task<SanatanPdfList>> fetch;
        readonly IKeyValueStore saved;

        public LearnService(Func<Task<SanatanPdfList>> fetch, PdfLibrary pdfs, ReadingPositions positions, IKeyValueStore saved = null)
        {
            this.fetch = fetch;
            Pdfs = pdfs;
            Positions = positions;
            this.saved = saved;
            TurnHint = new TurnPhoneHint(saved);
        }

        public PdfLibrary Pdfs { get; }

        public ReadingPositions Positions { get; }

        /// <summary>The reader's one-time "turn your phone sideways" hint.</summary>
        public TurnPhoneHint TurnHint { get; }

        /// <summary>The PDFs of the last successful load (null before one arrived).</summary>
        public List<SanatanPdf> Last { get; private set; }

        public async Task<List<SanatanPdf>> Load()
        {
            var list = await fetch();
            Last = LearnRules.Shown(list);
            Save(list);
            return Last;
        }

        /// <summary>This session's list, else the one saved on the device by an earlier load (null when there is none).</summary>
        public List<SanatanPdf> LastOrSaved => Last ?? Saved();

        /// <summary>The list saved on the device; null when none or damaged (never throws).</summary>
        public List<SanatanPdf> Saved()
        {
            var json = saved?.Get(SavedKey);
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var list = JsonConvert.DeserializeObject<SanatanPdfList>(json);
                return list?.pdfs == null ? null : LearnRules.Shown(list);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: saved list unreadable (" + e.GetType().Name + ")");
                return null;
            }
        }

        void Save(SanatanPdfList list)
        {
            if (saved == null || list == null) return;
            try { saved.Set(SavedKey, JsonConvert.SerializeObject(new SanatanPdfList { pdfs = LearnRules.Shown(list) })); }
            catch (Exception e) { Debug.LogWarning("Learn: list not saved (" + e.GetType().Name + ")"); }
        }
    }

    /// <summary>
    /// The reader's touch rules (pure): one finger = swipe to turn the page (while not zoomed) or move the zoomed page;
    /// two fingers = pinch zoom (<see cref="LearnConfig.MinZoom"/> – <see cref="LearnConfig.MaxZoom"/>); a double tap goes
    /// back to the whole page. Positions in dp; the frame is <see cref="Width"/> × <see cref="Height"/>, the page in it
    /// <see cref="PageWidth"/> × <see cref="PageHeight"/> (0 = as large as the frame).
    /// </summary>
    public sealed class PdfGesture
    {
        public enum Turn { None, Next, Previous }

        readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
        Vector2 swipeStart;
        bool swipeValid, tapValid;
        float pinchStartDistance, pinchStartZoom;
        Vector2 lastSingle;
        float lastTapTime = -10f;

        public float Zoom { get; private set; } = 1f;
        public Vector2 Pan { get; private set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public float PageWidth { get; set; }
        public float PageHeight { get; set; }

        /// <summary>The last finger that left was a tap (not a swipe, pinch, move or the double tap that ends the zoom).</summary>
        public bool Tapped { get; private set; }

        /// <summary>No finger is on the page.</summary>
        public bool IsIdle => fingers.Count == 0;

        public bool IsZoomed => Zoom > LearnConfig.MinZoom + 0.01f;

        public void Reset()
        {
            fingers.Clear();
            Zoom = 1f;
            Pan = Vector2.zero;
            swipeValid = tapValid = false;
        }

        public void Down(int id, Vector2 position, float time)
        {
            fingers[id] = position;
            Tapped = false;
            tapValid = fingers.Count == 1;
            if (fingers.Count == 1)
            {
                swipeStart = position;
                lastSingle = position;
                swipeValid = true;
                if (time - lastTapTime < 0.3f && IsZoomed)
                {
                    Zoom = 1f;
                    Pan = Vector2.zero;
                    swipeValid = tapValid = false;
                }
                lastTapTime = time;
            }
            else if (fingers.Count == 2)
            {
                swipeValid = false;   // a pinch never turns the page
                var two = fingers.Values.Take(2).ToArray();
                pinchStartDistance = Mathf.Max(1f, Vector2.Distance(two[0], two[1]));
                pinchStartZoom = Zoom;
            }
        }

        public void Move(int id, Vector2 position)
        {
            if (!fingers.ContainsKey(id)) return;
            fingers[id] = position;
            if (fingers.Count >= 2)
            {
                var two = fingers.Values.Take(2).ToArray();
                float d = Vector2.Distance(two[0], two[1]);
                Zoom = Mathf.Clamp(pinchStartZoom * d / pinchStartDistance, LearnConfig.MinZoom, LearnConfig.MaxZoom);
                Pan = ClampPan(Pan);
                return;
            }
            if (IsZoomed)
            {
                Pan = ClampPan(Pan + (position - lastSingle));
                swipeValid = false;
            }
            lastSingle = position;
        }

        /// <summary>A finger left: a sideways swipe (not zoomed, one finger) turns the page.</summary>
        public Turn Up(int id, Vector2 position)
        {
            Tapped = false;
            if (!fingers.Remove(id)) return Turn.None;
            Tapped = tapValid && fingers.Count == 0 && Vector2.Distance(position, swipeStart) < LearnConfig.TapMaxDp;
            if (fingers.Count == 1) lastSingle = fingers.Values.First();
            if (!IsZoomed && Zoom != 1f) { Zoom = 1f; Pan = Vector2.zero; }
            if (fingers.Count > 0 || !swipeValid) return Turn.None;
            swipeValid = false;
            return SwipeOf(position - swipeStart);
        }

        public void Cancel(int id)
        {
            Tapped = false;
            if (fingers.Remove(id)) swipeValid = tapValid = false;
        }

        /// <summary>Left = the next page, right = the previous one; too short or mostly up/down = nothing.</summary>
        public static Turn SwipeOf(Vector2 delta)
        {
            if (Mathf.Abs(delta.x) < LearnConfig.SwipeMinDp || Mathf.Abs(delta.x) <= Mathf.Abs(delta.y)) return Turn.None;
            return delta.x < 0 ? Turn.Next : Turn.Previous;
        }

        /// <summary>
        /// The zoomed page never leaves the frame: at most half of what is larger than the frame each way (a slide that is
        /// still lower than the frame does not move up or down).
        /// </summary>
        public Vector2 ClampPan(Vector2 pan)
        {
            float pageW = PageWidth > 0f ? PageWidth : Width, pageH = PageHeight > 0f ? PageHeight : Height;
            float maxX = Mathf.Max(0f, (Zoom * pageW - Width) / 2f), maxY = Mathf.Max(0f, (Zoom * pageH - Height) / 2f);
            return new Vector2(Mathf.Clamp(pan.x, -maxX, maxX), Mathf.Clamp(pan.y, -maxY, maxY));
        }
    }

    /// <summary>Renders the pages of one PDF file (through our plugins: PdfRenderer on Android, PDFKit on iOS). Not thread-safe.</summary>
    public interface IPdfPages : IDisposable
    {
        /// <summary>Opens the file: its page count, or ≤ 0 when it cannot be opened.</summary>
        int Open(string path);

        /// <summary>The page's size in points (only its ratio matters); zero when unknown.</summary>
        Vector2 PageSize(int index);

        /// <summary>One page, <paramref name="width"/> pixels wide (white background); null on failure.</summary>
        Texture2D Render(int index, int width);

        /// <summary>Only a part of a page (the sharp picture of what is on screen while zoomed); null on failure.</summary>
        Texture2D RenderPart(int index, PdfPart part);
    }
}
