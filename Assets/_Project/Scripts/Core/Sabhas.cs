using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Core
{
    // ---- Learn tab part 2: Sabhas (24 Dec 2026; connected to the server 26 Dec 2026: backend docs/postman-sabhas.md,
    // GET /learn/sabhas and GET /learn/sabhas/{id}, Explore mode too). The server's JSON (SabhaJson …, below) is
    // mapped onto the app's models (Sabha, SabhaBlock, SabhaMedia) by SabhaMapping, so the screens only know the app's
    // models. The local sample (SampleSabhaSource) is kept for tests only. ----

    /// <summary>A file of a block (picture, audio or PDF). <c>url</c> "resource:&lt;path&gt;" = a file inside the app (sample only).</summary>
    public class SabhaMedia
    {
        public string url;
        public string version;
        public string mimeType;
        public long size;
        public int width;            // pictures (0 = unknown: 16 : 9 until it is loaded)
        public int height;
        public int durationSeconds;  // audio (0 = unknown until it plays)
        public int pageCount;        // PDFs (0 = unknown)
    }

    /// <summary>
    /// One content block of a Sabha, shown in the list's order. <c>type</c>: text | image | audio | video_link | pdf
    /// (anything else is skipped: an older app never shows half a block). <c>text</c> = the paragraphs of a text block;
    /// <c>title</c> = the name of an audio / video / PDF block; <c>caption</c> = under a picture; <c>url</c> = the video
    /// link (opens outside the app); <c>media</c> = the file (<c>mediaGu</c> = its Gujarati copy, optional).
    /// </summary>
    public class SabhaBlock
    {
        public long id;
        public string type;
        public LearnText text;
        public LearnText title;
        public LearnText caption;
        public string url;
        /// <summary>The video's site ("youtube" / "vimeo"; the server sends it with the link).</summary>
        public string provider;
        public SabhaMedia media;
        public SabhaMedia mediaGu;
    }

    /// <summary>The quiz group of a Sabha (a Satsang "sabha_range" group of the Question Bank); null = no quiz.</summary>
    public class SabhaQuiz
    {
        public long groupId;
        public LearnText name;
        public string mode;   // "satsang" (null: satsang)
        public string type;   // "sabha_range" (null: sabha_range)
    }

    /// <summary>
    /// One Sabha: its number ("Sabha 3"), title and short description in both languages, its blocks and its quiz. In the
    /// list (GET /learn/sabhas) <c>blocks</c> is null (only <c>blockCount</c> and <c>hasQuiz</c>); one Sabha
    /// (GET /learn/sabhas/{id}) has its blocks and its quiz group (<c>quiz</c>, null when none is active).
    /// </summary>
    public class Sabha
    {
        public long id;
        public int number;
        public LearnText title;
        public LearnText description;
        public LearnCover cover;
        public int blockCount;
        public bool hasQuiz;
        /// <summary>The server's answer for the playing profile: finish the Sabha first (<see cref="SabhaRules.QuizLocked"/>).</summary>
        public bool quizLocked;
        public SabhaQuiz quiz;
        public List<SabhaBlock> blocks;
    }

    public class SabhaList
    {
        public List<Sabha> sabhas;
    }

    public enum SabhaBlockType { Text, Image, Audio, VideoLink, Pdf }

    /// <summary>The small line of an audio row: its time, loading, failed, or it needs the internet.</summary>
    public enum SabhaAudioNote { Time, Loading, Failed, NeedsInternet }

    /// <summary>A Sabha on this device: never opened, opened (in progress), read to the end (finished).</summary>
    public enum SabhaProgress { NotOpened, InProgress, Finished }

    /// <summary>
    /// Where the Sabhas come from: the server in the app (<see cref="ServerSabhaSource"/>), the local sample in tests
    /// (<see cref="SampleSabhaSource"/>). Throws when a call fails.
    /// </summary>
    public interface ISabhaSource
    {
        /// <summary>The list (from the server: the Sabhas without their blocks).</summary>
        Task<SabhaList> Load();

        /// <summary>One Sabha with its blocks and its quiz group.</summary>
        Task<Sabha> LoadOne(long id);
    }

    // ---- The server's answer (backend docs/postman-sabhas.md; /api-docs.json SabhaSummary / Sabha) ----

    /// <summary>GET /learn/sabhas: the published Sabhas in display order (no blocks).</summary>
    public class SabhaListJson
    {
        public List<SabhaJson> sabhas;
    }

    /// <summary>GET /learn/sabhas/{id}: one Sabha with its blocks (404 SABHA_NOT_FOUND when not published or not for the profile's age group).</summary>
    public class SabhaDetailJson
    {
        public SabhaJson sabha;
    }

    public class SabhaJson
    {
        public long id;
        public int number;
        public LearnText title;
        public LearnText description;
        public LearnCover cover;
        public int blockCount;
        public bool hasQuiz;
        public bool quizLocked;
        /// <summary>The linked quiz group while it is active, else null (then hasQuiz is false).</summary>
        public SabhaQuizGroupJson quizGroup;
        /// <summary>Only in GET /learn/sabhas/{id}.</summary>
        public List<SabhaBlockJson> blocks;
    }

    public class SabhaQuizGroupJson
    {
        public long id;
        public string mode;
        public LearnText name;
        public string type;
    }

    /// <summary>
    /// One block: text → <c>text</c>; image → <c>caption</c> + <c>image</c>; audio → <c>title</c> + <c>audio</c>;
    /// video_link → <c>title</c> + <c>video</c>; pdf → <c>title</c> + <c>files</c> { en, gu } (gu fields null when none).
    /// </summary>
    public class SabhaBlockJson
    {
        public long id;
        public string type;
        public LearnText text;
        public LearnText caption;
        public LearnText title;
        public SabhaFileJson image;
        public SabhaFileJson audio;
        public SabhaVideoJson video;
        public SabhaFilesJson files;
    }

    /// <summary>A file (never changes content: cache by block id + version). Numbers are null for a missing Gujarati PDF.</summary>
    public class SabhaFileJson
    {
        public string url;
        public string version;
        public string mimeType;
        public long? size;
        public int? width;
        public int? height;
        public double? duration;   // audio, seconds
        public int? pageCount;     // PDFs
    }

    public class SabhaFilesJson
    {
        public SabhaFileJson en;
        public SabhaFileJson gu;
    }

    public class SabhaVideoJson
    {
        public string url;
        public string provider;
        public string videoId;
    }

    /// <summary>POST /learn/sabhas/{id}/progress (backend docs/postman-sabhas.md, "Report progress").</summary>
    public class SabhaProgressAnswer
    {
        public long sabhaId;
        public SabhaProgressJson progress;
        public bool finishedNow;
        public int sparksEarned;
        public string reason;   // only when this report finished the Sabha
        public bool quizLocked;
        public SparksBalance balance;
    }

    public class SabhaProgressJson
    {
        public long sabhaId;    // only in GET /me/learn-progress
        public int? lastBlockIndex;
        public int? maxBlockIndex;
        public int blockCount;
        public bool finished;
        public int sparksEarned;
        public bool quizLocked;
    }

    /// <summary>GET /me/learn-progress: the PDFs and Sabhas the playing profile opened (<see cref="LearnProgressService"/>).</summary>
    public class LearnProgressAnswer
    {
        public long profileId;
        public List<PdfProgressEntry> pdfs;
        public List<SabhaProgressJson> sabhas;
    }

    /// <summary>The server's JSON → the app's models (pure; nothing logged).</summary>
    public static class SabhaMapping
    {
        public static SabhaList List(SabhaListJson json) => new SabhaList
        {
            sabhas = (json?.sabhas ?? new List<SabhaJson>()).Where(s => s != null).Select(One).ToList(),
        };

        public static Sabha One(SabhaJson json)
        {
            if (json == null) return null;
            var group = json.quizGroup;
            return new Sabha
            {
                id = json.id,
                number = json.number,
                title = json.title,
                description = json.description,
                cover = json.cover,
                blockCount = json.blockCount,
                hasQuiz = json.hasQuiz,
                quizLocked = json.quizLocked,
                quiz = group != null && group.id > 0
                    ? new SabhaQuiz { groupId = group.id, name = group.name, mode = group.mode, type = group.type }
                    : null,
                blocks = json.blocks?.Where(b => b != null).Select(Block).ToList(),
            };
        }

        public static SabhaBlock Block(SabhaBlockJson json)
        {
            var block = new SabhaBlock { id = json.id, type = json.type };
            switch (SabhaRules.TypeOf(json.type))
            {
                case SabhaBlockType.Text:
                    block.text = json.text;
                    break;
                case SabhaBlockType.Image:
                    block.caption = json.caption;
                    block.media = Media(json.image);
                    break;
                case SabhaBlockType.Audio:
                    block.title = json.title;
                    block.media = Media(json.audio);
                    break;
                case SabhaBlockType.VideoLink:
                    block.title = json.title;
                    block.url = json.video?.url;
                    block.provider = json.video?.provider;
                    break;
                case SabhaBlockType.Pdf:
                    block.title = json.title;
                    block.media = Media(json.files?.en);
                    block.mediaGu = Media(json.files?.gu);   // null when the admin uploaded no Gujarati PDF
                    break;
            }
            return block;
        }

        /// <summary>A file with a URL, else null (a missing Gujarati PDF has every field null).</summary>
        public static SabhaMedia Media(SabhaFileJson file)
        {
            if (file == null || string.IsNullOrWhiteSpace(file.url)) return null;
            return new SabhaMedia
            {
                url = file.url,
                version = file.version,
                mimeType = file.mimeType,
                size = file.size ?? 0,
                width = file.width ?? 0,
                height = file.height ?? 0,
                durationSeconds = file.duration.HasValue && file.duration.Value > 0 ? (int)Math.Round(file.duration.Value) : 0,
                pageCount = file.pageCount ?? 0,
            };
        }
    }

    /// <summary>The Sabhas from the server, with the session's token (Explore mode: without one). Throws ApiException when a call fails.</summary>
    public sealed class ServerSabhaSource : ISabhaSource
    {
        readonly Func<Task<SabhaListJson>> list;
        readonly Func<long, Task<SabhaDetailJson>> one;

        public ServerSabhaSource(Func<Task<SabhaListJson>> list, Func<long, Task<SabhaDetailJson>> one)
        {
            this.list = list;
            this.one = one;
        }

        public async Task<SabhaList> Load() => SabhaMapping.List(await list());

        public async Task<Sabha> LoadOne(long id)
        {
            var sabha = SabhaMapping.One((await one(id))?.sabha);
            if (sabha != null && sabha.blocks == null) sabha.blocks = new List<SabhaBlock>();   // a Sabha without blocks yet
            return sabha;
        }
    }

    /// <summary>The pure rules of the Sabhas (no Unity, no network): order, texts, blocks, quiz, progress, times.</summary>
    public static class SabhaRules
    {
        /// <summary>A file inside the app (the sample's pictures and sounds, loaded from Resources): never downloaded.</summary>
        public const string ResourceScheme = "resource:";

        /// <summary>The scope of a Sabha PDF's cache file and last page (<see cref="PdfFile.scope"/>).</summary>
        public const string PdfScope = "sabha";

        public static SabhaBlockType? TypeOf(string type)
        {
            switch ((type ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "text": return SabhaBlockType.Text;
                case "image": return SabhaBlockType.Image;
                case "audio": return SabhaBlockType.Audio;
                case "video_link": return SabhaBlockType.VideoLink;
                case "pdf": return SabhaBlockType.Pdf;
                default: return null;
            }
        }

        /// <summary>
        /// The Sabhas in the server's display order (the admin orders them; never sorted here, like the PDFs). Null
        /// entries are dropped.
        /// </summary>
        public static List<Sabha> Shown(SabhaList list) =>
            (list?.sabhas ?? new List<Sabha>()).Where(s => s != null).ToList();

        /// <summary>The same rule as the PDFs: loading / error without a list; a list (also an older one) wins.</summary>
        public static LearnListState State(bool loading, bool failed, IReadOnlyCollection<Sabha> shown)
        {
            if (shown != null) return shown.Count == 0 ? LearnListState.Empty : LearnListState.Ready;
            if (loading) return LearnListState.Loading;
            return failed ? LearnListState.Error : LearnListState.Loading;
        }

        /// <summary>Gujarati when it is the content language and written, else English (<see cref="LearnRules.Text"/>).</summary>
        /// <summary>
        /// The one language a Sabha page or list is drawn in ("en" / "gu", the content language); the title, the
        /// description, every block and the PDF / audio a tap opens all use it, so they can never differ.
        /// </summary>
        public static string DrawLanguage(string contentLanguage) => LearnRules.FileLanguage(contentLanguage);

        /// <summary>True when a screen drawn in <paramref name="drawn"/> must redraw for the content language now (it can
        /// change without an event: GET /me refreshed, another profile plays, a choice synced later).</summary>
        public static bool NeedsRedraw(string drawn, string contentLanguage) =>
            drawn == null || drawn != DrawLanguage(contentLanguage);

        public static string Title(Sabha sabha, string language) => LearnRules.Text(sabha?.title, language) ?? string.Empty;

        public static string Description(Sabha sabha, string language) => LearnRules.Text(sabha?.description, language);

        /// <summary>"Sabha 3" / "સભા 3" (app language); null without a number.</summary>
        public static string NumberText(Sabha sabha) =>
            sabha == null || sabha.number <= 0 ? null : Loc.Get("learn.sabha_number", sabha.number.ToString(CultureInfo.InvariantCulture));

        /// <summary>The blocks shown, in the list's order: a known type with something to show (empty ones are skipped).</summary>
        public static List<SabhaBlock> Blocks(Sabha sabha, string language) =>
            (sabha?.blocks ?? new List<SabhaBlock>()).Where(b => HasContent(b, language)).ToList();

        public static bool HasContent(SabhaBlock block, string language)
        {
            var type = TypeOf(block?.type);
            switch (type)
            {
                case SabhaBlockType.Text: return Paragraphs(block, language).Count > 0;
                case SabhaBlockType.Image:
                case SabhaBlockType.Audio:
                    return !string.IsNullOrWhiteSpace(MediaFor(block, language)?.url);
                // A video / PDF card shows with its title; a missing link or file says so on a tap.
                case SabhaBlockType.VideoLink:
                case SabhaBlockType.Pdf:
                    return true;
                default: return false;
            }
        }

        /// <summary>
        /// "N parts" on the card (<see cref="Plural"/>: "1 part"): the blocks shown when they are known, else the server's
        /// <c>blockCount</c> (the list has no blocks).
        /// </summary>
        public static string PartsText(Sabha sabha, string language)
        {
            int count = sabha?.blocks != null ? Blocks(sabha, language).Count : Math.Max(0, sabha?.blockCount ?? 0);
            return count <= 0 ? null : Loc.Count("learn.sabha_parts", count);
        }

        /// <summary>
        /// The Sabha page: its blocks (from the server, saved on the device, or the sample) win; without them Loading
        /// while it loads, else Error. Never Empty (a Sabha without blocks shows its title and description).
        /// </summary>
        public static LearnListState DetailState(bool loading, bool failed, Sabha detail)
        {
            if (detail?.blocks != null) return LearnListState.Ready;
            if (loading) return LearnListState.Loading;
            return failed ? LearnListState.Error : LearnListState.Loading;
        }

        /// <summary>The same rule as the PDFs: the newest load failed and an older copy (saved on the device) is shown.</summary>
        public static bool ShowsOfflineNote(bool failed, object shown) => failed && shown != null;

        /// <summary>The page's error text: 404 (not for this age group, unpublished or deleted) says so; anything else = check the internet.</summary>
        public static string DetailErrorKey(bool gone) => gone ? "learn.sabha_gone" : "learn.sabha_error";

        /// <summary>Two copies of a Sabha show the same (the page is redrawn only when the server sent something new).</summary>
        public static bool SameContent(Sabha a, Sabha b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            return JsonConvert.SerializeObject(a) == JsonConvert.SerializeObject(b);
        }

        /// <summary>A text block's paragraphs (split at line breaks, empty lines dropped), in the content language.</summary>
        public static List<string> Paragraphs(SabhaBlock block, string language)
        {
            var text = LearnRules.Text(block?.text, language);
            if (text == null) return new List<string>();
            return text.Replace("\r\n", "\n").Split('\n').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        }

        /// <summary>The block's name; for audio / video / PDF without one: "Audio" / "Video" / "PDF".</summary>
        public static string BlockTitle(SabhaBlock block, string language)
        {
            var title = LearnRules.Text(block?.title, language);
            if (title != null) return title;
            switch (TypeOf(block?.type))
            {
                case SabhaBlockType.Audio: return Loc.Get("learn.sabha_audio");
                case SabhaBlockType.VideoLink: return Loc.Get("learn.sabha_video");
                case SabhaBlockType.Pdf: return Loc.Get("learn.pdf_label");
                default: return null;
            }
        }

        public static string Caption(SabhaBlock block, string language) => LearnRules.Text(block?.caption, language);

        /// <summary>The file in the content language: Gujarati when there is a Gujarati copy, else the main one.</summary>
        public static SabhaMedia MediaFor(SabhaBlock block, string language)
        {
            if (block == null) return null;
            bool gu = LearnRules.FileLanguage(language) == "gu";
            if (gu && !string.IsNullOrWhiteSpace(block.mediaGu?.url)) return block.mediaGu;
            return block.media;
        }

        /// <summary>
        /// A PDF block's file for our PDF reader (its own cache file and last page: scope "sabha" + the block's id), or
        /// null when there is no file yet.
        /// </summary>
        public static PdfFile PdfFileFor(SabhaBlock block, string language)
        {
            if (TypeOf(block?.type) != SabhaBlockType.Pdf) return null;
            bool gu = LearnRules.FileLanguage(language) == "gu" && !string.IsNullOrWhiteSpace(block.mediaGu?.url);
            var media = gu ? block.mediaGu : block.media;
            if (string.IsNullOrWhiteSpace(media?.url) || IsResource(media.url)) return null;
            return new PdfFile
            {
                id = block.id, scope = PdfScope, language = gu ? "gu" : "en",
                url = media.url, version = media.version, size = media.size, pageCount = media.pageCount,
            };
        }

        /// <summary>"Opens Vimeo" for a Vimeo link, else "Opens YouTube" (the server allows only these two sites). The
        /// server's provider wins; without one the link's host decides (<see cref="VideoHosts"/>, Uri.Host).</summary>
        public static string VideoNoteKey(SabhaBlock block)
        {
            bool vimeo = string.Equals(block?.provider, "vimeo", StringComparison.OrdinalIgnoreCase)
                || (string.IsNullOrEmpty(block?.provider) && VideoHosts.IsVimeo(block?.url));
            return vimeo ? "learn.sabha_opens_vimeo" : "learn.sabha_opens_youtube";
        }

        /// <summary>The video link (http / https only), else null; a YouTube start time is kept (<see cref="VideoHosts.WithStartTime"/>).</summary>
        public static string VideoUrl(SabhaBlock block)
        {
            var url = block?.url?.Trim();
            if (string.IsNullOrEmpty(url)) return null;
            return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                ? VideoHosts.WithStartTime(url) : null;
        }

        /// <summary>
        /// A link that leaves the app (the video) asks a grown-up first in Explore mode and while a child plays (store
        /// rules for children's apps), like the web links in Explore Settings. An independent player opens it directly.
        /// </summary>
        public static bool VideoNeedsGate(bool explore, bool childPlaying) => explore || childPlaying;

        public static bool IsResource(string url) => url != null && url.StartsWith(ResourceScheme, StringComparison.Ordinal);

        /// <summary>The Resources path of a "resource:" file (null for anything else).</summary>
        public static string ResourcePath(string url) => IsResource(url) ? url.Substring(ResourceScheme.Length) : null;

        /// <summary>
        /// The quiz button shows only when the server sent the Sabha's active quiz group (GET /learn/sabhas/{id}
        /// <c>quizGroup</c>, null when the group is not active or none is linked).
        /// </summary>
        public static bool HasQuiz(Sabha sabha) => sabha?.quiz != null && sabha.quiz.groupId > 0;

        /// <summary>
        /// The quiz button is locked ("Finish this Sabha to unlock the quiz"): the newest report's answer
        /// (<paramref name="answered"/>, null = none yet) wins over the copy that was loaded. Explore: never locked, the
        /// button leads to sign-up there (finishing could not unlock it).
        /// </summary>
        public static bool QuizLocked(Sabha sabha, bool explore, bool? answered) =>
            HasQuiz(sabha) && !explore && (answered ?? sabha.quizLocked);

        /// <summary>The card's "Quiz" badge: the list's <c>hasQuiz</c> (the list has no quiz group), or a known quiz group.</summary>
        public static bool ShowsQuizBadge(Sabha sabha) => sabha != null && (sabha.hasQuiz || HasQuiz(sabha));

        /// <summary>The quiz group the button opens (the quiz screen shows its name in the app language).</summary>
        public static QuizGroup QuizGroupOf(Sabha sabha)
        {
            if (!HasQuiz(sabha)) return null;
            var name = sabha.quiz.name ?? sabha.title;
            return new QuizGroup
            {
                id = sabha.quiz.groupId,
                mode = string.IsNullOrWhiteSpace(sabha.quiz.mode) ? "satsang" : sabha.quiz.mode,
                type = string.IsNullOrWhiteSpace(sabha.quiz.type) ? "sabha_range" : sabha.quiz.type,
                name = new QuizText { en = name?.en ?? name?.gu, gu = name?.gu },
            };
        }

        /// <summary>The card's progress chip: none while not opened, "In progress", "Finished".</summary>
        public static string ProgressKey(SabhaProgress progress) =>
            progress == SabhaProgress.InProgress ? "learn.sabha_in_progress"
                : progress == SabhaProgress.Finished ? "learn.finished"
                : null;

        /// <summary>"0:05", "12:40", "1:02:03" (never negative).</summary>
        public static string TimeText(double seconds)
        {
            int total = (int)Math.Max(0, Math.Floor(double.IsNaN(seconds) ? 0 : seconds));
            int h = total / 3600, m = total / 60 % 60, s = total % 60;
            return h > 0
                ? h.ToString(CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture) + ":" + s.ToString("00", CultureInfo.InvariantCulture)
                : m.ToString(CultureInfo.InvariantCulture) + ":" + s.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>"0:12 / 3:05"; just the time played while the length is unknown.</summary>
        public static string AudioTimeText(double time, double length) =>
            length > 0 ? TimeText(time) + " / " + TimeText(length) : TimeText(time);

        /// <summary>
        /// A server audio needs a connection to start (it is streamed from its URL, never kept on the device); one that
        /// already plays or is paused keeps working, and the app's own sample sounds never need one.
        /// </summary>
        public static bool AudioNeedsInternet(string url, bool online, SabhaAudioState state) =>
            !online && !string.IsNullOrWhiteSpace(url) && !IsResource(url)
            && state != SabhaAudioState.Playing && state != SabhaAudioState.Paused;

        /// <summary>What the row's small line says: the time, "Loading audio…", the error, or "needs the internet".</summary>
        public static SabhaAudioNote AudioNote(SabhaAudioState state, bool needsInternet) =>
            needsInternet ? SabhaAudioNote.NeedsInternet
                : state == SabhaAudioState.Loading ? SabhaAudioNote.Loading
                : state == SabhaAudioState.Failed ? SabhaAudioNote.Failed
                : SabhaAudioNote.Time;

        /// <summary>The text key of a note (null = show the time).</summary>
        public static string AudioNoteKey(SabhaAudioNote note)
        {
            switch (note)
            {
                case SabhaAudioNote.Loading: return "learn.sabha_audio_loading";
                case SabhaAudioNote.Failed: return "learn.sabha_audio_failed";
                case SabhaAudioNote.NeedsInternet: return "learn.sabha_audio_needs_internet";
                default: return null;
            }
        }

        /// <summary>"Try again" shows under an audio that failed or needs the internet.</summary>
        public static bool ShowsAudioRetry(SabhaAudioNote note) => note == SabhaAudioNote.Failed || note == SabhaAudioNote.NeedsInternet;

        /// <summary>The bar's fill 0 – 1.</summary>
        public static float AudioFraction(double time, double length) =>
            length <= 0 ? 0f : (float)Math.Max(0, Math.Min(1, time / length));

        /// <summary>A picture is shown at most the column's width (520 dp): a sharp copy at most this many pixels on its long side.</summary>
        public const int ImageMaxPixels = 1280;

        /// <summary>The cached picture of this block and version ("sabha_&lt;block id&gt;_&lt;version&gt;.png|.jpg").</summary>
        public static string ImageFileName(SabhaBlock block, SabhaMedia media)
        {
            if (block == null || string.IsNullOrWhiteSpace(media?.url) || IsResource(media.url)) return null;
            var path = media.url.Split('?')[0];
            bool jpg = path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
            return "sabha_" + block.id.ToString(CultureInfo.InvariantCulture) + "_" + LearnRules.SafeVersion(media.version) + (jpg ? ".jpg" : ".png");
        }

        /// <summary>The picture's height for the full width (16 : 9 while its size is unknown).</summary>
        public static float ImageHeight(float width, SabhaMedia media)
        {
            if (width <= 0) return 0f;
            return media != null && media.width > 0 && media.height > 0 ? width * media.height / media.width : width * 9f / 16f;
        }
    }

    /// <summary>
    /// The Sabhas for the Learn tab (<c>App.Sabhas</c>): the list and each Sabha from <see cref="Source"/> (the server in
    /// the app). Like the Sanatan PDFs, the last list loaded and every Sabha opened are saved on the device (plain prefs:
    /// public content, nothing personal), so offline, even after a restart, they still show (with the Offline note) and
    /// their cached PDFs open. Saved Sabhas that are no longer in a fresh list are deleted; a 404 deletes that Sabha.
    /// The server filters by the playing profile's age group, so every copy belongs to its viewer (the playing profile;
    /// 0 = Explore / parent area): one profile never sees the Sabhas saved for another.
    /// </summary>
    public sealed class SabhaService
    {
        /// <summary>The last list as JSON (the app's models).</summary>
        public const string SavedListKey = "ss_learn_sabhas";

        /// <summary>One opened Sabha as JSON (+ its id).</summary>
        public const string SavedSabhaPrefix = "ss_learn_sabha_";

        /// <summary>The ids of the saved Sabhas ("1,4,7"), so old ones can be deleted.</summary>
        public const string SavedIdsKey = "ss_learn_sabhas_saved";

        readonly IKeyValueStore saved;
        readonly Func<long> viewer;
        readonly Dictionary<long, Sabha> opened = new Dictionary<long, Sabha>();
        List<Sabha> last;
        long sessionViewer;   // whose copies `last` and `opened` are

        public SabhaService(ISabhaSource source, SabhaProgressStore progress = null, IKeyValueStore saved = null, Func<long> viewer = null)
        {
            this.viewer = viewer;
            Source = source;
            Progress = progress;
            this.saved = saved;
        }

        public ISabhaSource Source { get; set; }

        /// <summary>Opened / finished per playing profile on this device (null in tests that do not need it).</summary>
        public SabhaProgressStore Progress { get; }

        /// <summary>Whose Sabhas these are now: the playing profile's id, 0 = Explore / parent area. A change drops this session's copies.</summary>
        public long Viewer
        {
            get
            {
                long now = viewer?.Invoke() ?? 0;
                if (now != sessionViewer)
                {
                    sessionViewer = now;
                    last = null;
                    opened.Clear();
                }
                return now;
            }
        }

        public static string ListKeyFor(long viewer) => SavedListKey + (viewer == 0 ? "" : "_p" + Number(viewer));

        public static string SabhaKeyFor(long viewer, long id) => SavedSabhaPrefix + (viewer == 0 ? "" : "p" + Number(viewer) + "_") + Number(id);

        public static string IdsKeyFor(long viewer) => SavedIdsKey + (viewer == 0 ? "" : "_p" + Number(viewer));

        static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>The last list loaded in this session for the viewer (null before).</summary>
        public List<Sabha> Last
        {
            get
            {
                _ = Viewer;   // drops another viewer's list first
                return last;
            }
        }

        /// <summary>This session's list, else the one saved on the device (null when there is none).</summary>
        public List<Sabha> LastOrSaved => Last ?? Saved();

        public async Task<List<Sabha>> Load()
        {
            if (Source == null) throw new InvalidOperationException("No Sabha source");
            long asked = Viewer;
            var shown = SabhaRules.Shown(await Source.Load());
            if (Viewer != asked) return shown;   // another profile plays now: a late answer is never kept as its list
            last = shown;
            SaveList(shown);
            Prune(shown);
            return shown;
        }

        public Sabha Find(long id) => Last?.FirstOrDefault(s => s.id == id);

        /// <summary>
        /// One Sabha with its blocks from the source; saved on the device. Throws when it cannot load (the screen then
        /// shows <see cref="SavedSabha"/> with the Offline note); a 404 (unpublished / deleted) also deletes the saved copy.
        /// </summary>
        public async Task<Sabha> LoadSabha(long id)
        {
            if (Source == null) throw new InvalidOperationException("No Sabha source");
            long asked = Viewer;
            Sabha sabha;
            try { sabha = await Source.LoadOne(id); }
            catch (ApiException e) when (e.Status == 404)
            {
                if (Viewer == asked) Forget(id);
                throw;
            }
            if (sabha == null) throw new InvalidOperationException("No Sabha");
            if (sabha.blocks == null) sabha.blocks = new List<SabhaBlock>();
            if (Viewer != asked) return sabha;   // as in Load
            opened[id] = sabha;
            SaveSabha(sabha);
            return sabha;
        }

        /// <summary>The list saved on the device; null when none or damaged (never throws).</summary>
        public List<Sabha> Saved()
        {
            var list = Read<SabhaList>(ListKeyFor(Viewer));
            return list?.sabhas == null ? null : SabhaRules.Shown(list);
        }

        /// <summary>This session's copy of one Sabha, else the one saved on the device; null when none (never throws).</summary>
        public Sabha SavedSabha(long id)
        {
            var key = SabhaKeyFor(Viewer, id);   // first: a new viewer drops the session's copies
            if (opened.TryGetValue(id, out var sabha)) return sabha;
            sabha = Read<Sabha>(key);
            return sabha?.blocks == null || sabha.id != id ? null : sabha;
        }

        /// <summary>A progress report's answer: the copies of this Sabha (list, page, device) take the new quiz lock.</summary>
        public void SetQuizLocked(long profileId, long id, bool locked)
        {
            if (Viewer != profileId) return;
            var item = Find(id);
            if (item != null && item.quizLocked != locked)
            {
                item.quizLocked = locked;
                SaveList(last);
            }
            var sabha = SavedSabha(id);
            if (sabha == null || sabha.quizLocked == locked) return;
            sabha.quizLocked = locked;
            SaveSabha(sabha);
        }

        /// <summary>Deletes one saved Sabha (the server no longer has it).</summary>
        public void Forget(long id)
        {
            var key = SabhaKeyFor(Viewer, id);
            opened.Remove(id);
            if (saved == null) return;
            saved.Delete(key);
            var ids = SavedIds();
            if (ids.Remove(id)) WriteIds(ids);
        }

        void SaveList(List<Sabha> shown)
        {
            if (saved == null) return;
            try { saved.Set(ListKeyFor(Viewer), JsonConvert.SerializeObject(new SabhaList { sabhas = shown })); }
            catch (Exception e) { Debug.LogWarning("Learn: Sabhas not saved (" + e.GetType().Name + ")"); }
        }

        void SaveSabha(Sabha sabha)
        {
            if (saved == null) return;
            try
            {
                saved.Set(SabhaKeyFor(Viewer, sabha.id), JsonConvert.SerializeObject(sabha));
                var ids = SavedIds();
                if (!ids.Contains(sabha.id))
                {
                    ids.Add(sabha.id);
                    WriteIds(ids);
                }
            }
            catch (Exception e) { Debug.LogWarning("Learn: Sabha not saved (" + e.GetType().Name + ")"); }
        }

        /// <summary>A fresh list: every saved Sabha that is no longer in it is deleted (it was unpublished or deleted).</summary>
        void Prune(List<Sabha> shown)
        {
            if (saved == null) return;
            var keep = new HashSet<long>(shown.Select(s => s.id));
            foreach (var id in SavedIds().Where(id => !keep.Contains(id)).ToList()) Forget(id);
        }

        List<long> SavedIds()
        {
            var ids = new List<long>();
            foreach (var part in (saved?.Get(IdsKeyFor(Viewer)) ?? "").Split(','))
                if (long.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && !ids.Contains(id)) ids.Add(id);
            return ids;
        }

        void WriteIds(List<long> ids)
        {
            if (ids.Count == 0) saved.Delete(IdsKeyFor(Viewer));
            else saved.Set(IdsKeyFor(Viewer), string.Join(",", ids.Select(i => i.ToString(CultureInfo.InvariantCulture))));
        }

        T Read<T>(string key) where T : class
        {
            var json = saved?.Get(key);
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonConvert.DeserializeObject<T>(json); }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: saved Sabhas unreadable (" + e.GetType().Name + ")");
                return null;
            }
        }
    }

    /// <summary>
    /// A Sabha's progress on this device, per playing profile (player data belongs to the profile; Explore = profile 0):
    /// opened → In progress; read to the end of its page → Finished (never goes back). Plain prefs: no personal data.
    /// The server's state wins where it has one (<see cref="LearnProgressService.SabhaState"/>).
    /// </summary>
    public sealed class SabhaProgressStore
    {
        readonly IKeyValueStore store;

        public SabhaProgressStore(IKeyValueStore store) { this.store = store; }

        public static string Key(long profileId, long sabhaId) =>
            "ss_sabha_" + profileId.ToString(CultureInfo.InvariantCulture) + "_" + sabhaId.ToString(CultureInfo.InvariantCulture);

        public SabhaProgress Get(long profileId, long sabhaId)
        {
            switch (store?.Get(Key(profileId, sabhaId)))
            {
                case "1": return SabhaProgress.InProgress;
                case "2": return SabhaProgress.Finished;
                default: return SabhaProgress.NotOpened;
            }
        }

        public void MarkOpened(long profileId, long sabhaId)
        {
            if (Get(profileId, sabhaId) == SabhaProgress.NotOpened) store?.Set(Key(profileId, sabhaId), "1");
        }

        public void MarkFinished(long profileId, long sabhaId) => store?.Set(Key(profileId, sabhaId), "2");
    }

    // ---- Audio blocks: one at a time ----

    public enum SabhaAudioState { Stopped, Loading, Playing, Paused, Failed }

    /// <summary>The one sound output for Sabha audio (the app's AudioManager in the app, a fake in tests).</summary>
    public interface ISabhaAudioOutput
    {
        /// <summary>Loads <paramref name="url"/> and plays it from the start (anything playing stops first).</summary>
        void Start(string url);
        void Pause();
        void Resume();
        void Stop();
        SabhaAudioState State { get; }
        /// <summary>Seconds played and the length (0 = unknown).</summary>
        double Time { get; }
        double Length { get; }
    }

    /// <summary>
    /// The audio rows of a Sabha page share ONE output: starting a block stops the one that played; tapping the playing
    /// block pauses it, again resumes it; <see cref="Stop"/> when the page is left. Each row asks for its own state.
    /// </summary>
    public sealed class SabhaAudioPlayer
    {
        readonly ISabhaAudioOutput output;

        public SabhaAudioPlayer(ISabhaAudioOutput output) { this.output = output; }

        /// <summary>The block that plays / is paused / loads (0 = none).</summary>
        public long Current { get; private set; }

        /// <summary>The URL that block plays. The server names a file by its content hash, so a replaced file has a new
        /// URL: a block whose URL changed is a new audio and starts fresh (never the old clip resumed).</summary>
        public string CurrentUrl { get; private set; }

        /// <summary>A block started, paused, resumed or stopped (the rows redraw).</summary>
        public event Action Changed;

        public void Toggle(long blockId, string url)
        {
            if (output == null || string.IsNullOrWhiteSpace(url)) return;
            if (blockId == Current && url == CurrentUrl)
            {
                switch (output.State)
                {
                    case SabhaAudioState.Playing: output.Pause(); break;
                    case SabhaAudioState.Paused: output.Resume(); break;
                    case SabhaAudioState.Loading: break;   // a second tap while it loads changes nothing
                    default: output.Start(url); break;     // ended or failed: from the start
                }
            }
            else
            {
                if (Current != 0) output.Stop();
                Current = blockId;
                CurrentUrl = url;
                output.Start(url);
            }
            Changed?.Invoke();
        }

        public void Stop()
        {
            if (Current == 0) return;
            output?.Stop();
            Current = 0;
            CurrentUrl = null;
            Changed?.Invoke();
        }

        /// <summary>
        /// After the page got a fresh copy of the Sabha: the playing / paused audio stops when its block is gone or now
        /// has another URL (the file was replaced on the server), so the old clip never keeps playing as the new one.
        /// <paramref name="urlOf"/> = the block's URL in the new copy (null = no such block).
        /// </summary>
        public void StopIfChanged(Func<long, string> urlOf)
        {
            if (Current == 0 || urlOf == null) return;
            if (urlOf(Current) != CurrentUrl) Stop();
        }

        public SabhaAudioState StateOf(long blockId) =>
            blockId != 0 && blockId == Current && output != null ? output.State : SabhaAudioState.Stopped;

        public double TimeOf(long blockId) => blockId != 0 && blockId == Current && output != null ? output.Time : 0;

        public double LengthOf(long blockId) => blockId != 0 && blockId == Current && output != null ? output.Length : 0;
    }

    /// <summary>
    /// Three sample Sabhas (texts in English and Gujarati, every block type), for tests only since the server is connected
    /// (26 Dec 2026; the app uses <see cref="ServerSabhaSource"/>). Pictures and sounds are files inside the app
    /// ("resource:"); the PDF block has no file. Nothing is sent anywhere.
    /// </summary>
    public sealed class SampleSabhaSource : ISabhaSource
    {
        public Task<SabhaList> Load() => Task.FromResult(Sample());

        public Task<Sabha> LoadOne(long id)
        {
            var sabha = Sample().sabhas.FirstOrDefault(s => s.id == id);
            return sabha != null ? Task.FromResult(sabha) : Task.FromException<Sabha>(new InvalidOperationException("No such sample Sabha"));
        }

        static LearnText T(string en, string gu) => new LearnText { en = en, gu = gu };

        static SabhaBlock Text(long id, string en, string gu) => new SabhaBlock { id = id, type = "text", text = T(en, gu) };

        public static SabhaList Sample() => new SabhaList
        {
            // In display order (the server's order is kept, never sorted by number).
            sabhas = new List<Sabha>
            {
                new Sabha
                {
                    id = 101, number = 1,
                    title = T("Introduction to Satsang", "સત્સંગનો પરિચય"),
                    description = T("What Satsang means and how it helps us every day.", "સત્સંગ એટલે શું અને તે રોજ આપણને કેવી રીતે મદદ કરે છે."),
                    quiz = new SabhaQuiz { groupId = 1, name = T("Sabha 1-10", "સભા 1-10") },
                    blocks = new List<SabhaBlock>
                    {
                        Text(101, "Satsang means the company of the truth. In Satsang we listen to kathas, sing kirtans and learn to live a good life.\nEvery Sabha teaches one small lesson that we can try at home.",
                            "સત્સંગ એટલે સત્યનો સંગ. સત્સંગમાં આપણે કથા સાંભળીએ છીએ, કીર્તન ગાઈએ છીએ અને સારું જીવન જીવતા શીખીએ છીએ.\nદરેક સભા એક નાનો પાઠ શીખવે છે, જે આપણે ઘરે અજમાવી શકીએ."),
                        new SabhaBlock
                        {
                            id = 102, type = "image",
                            caption = T("Sabha in the mandir (sample picture)", "મંદિરમાં સભા (નમૂનાનું ચિત્ર)"),
                            media = new SabhaMedia { url = SabhaRules.ResourceScheme + "Art/client/path_satsang", width = 1774, height = 887 },
                        },
                        new SabhaBlock
                        {
                            id = 103, type = "audio", title = T("Katha (sample)", "કથા (નમૂનો)"),
                            media = new SabhaMedia { url = SabhaRules.ResourceScheme + "Audio/Sfx/spin" },
                        },
                        new SabhaBlock
                        {
                            id = 104, type = "pdf", title = T("Sabha notes (sample)", "સભાની નોંધ (નમૂનો)"),
                        },
                    },
                },
                new Sabha
                {
                    id = 102, number = 2,
                    title = T("Seva and humility", "સેવા અને નમ્રતા"),
                    description = T("Why serving others with a humble heart pleases Bhagwan.", "નમ્ર હૃદયથી બીજાની સેવા કરવાથી ભગવાન કેમ રાજી થાય છે."),
                    blocks = new List<SabhaBlock>
                    {
                        Text(201, "Seva means serving others without wanting anything back.\nWhen we help at home, at school and at the mandir, we grow closer to Bhagwan.",
                            "સેવા એટલે બદલામાં કંઈ ઇચ્છ્યા વગર બીજાની મદદ કરવી.\nઘરમાં, શાળામાં અને મંદિરમાં મદદ કરીએ ત્યારે આપણે ભગવાનની નજીક જઈએ છીએ."),
                        new SabhaBlock
                        {
                            id = 202, type = "audio", title = T("Kirtan (sample)", "કીર્તન (નમૂનો)"),
                            media = new SabhaMedia { url = SabhaRules.ResourceScheme + "Audio/Sfx/reward" },
                        },
                        new SabhaBlock
                        {
                            id = 203, type = "video_link", title = T("Watch the Sabha (sample)", "સભા જુઓ (નમૂનો)"),
                            url = "https://www.youtube.com/",
                        },
                    },
                },
                new Sabha
                {
                    id = 103, number = 3,
                    title = T("Daily prayer", "રોજની પ્રાર્થના"),
                    description = T("A short prayer for the morning and the evening.", "સવાર અને સાંજ માટે એક નાની પ્રાર્થના."),
                    quiz = new SabhaQuiz { groupId = 1, name = T("Sabha 1-10", "સભા 1-10") },
                    blocks = new List<SabhaBlock>
                    {
                        new SabhaBlock
                        {
                            id = 301, type = "image",
                            media = new SabhaMedia { url = SabhaRules.ResourceScheme + "Art/mascot", width = 1254, height = 1254 },
                        },
                        Text(302, "In the morning we thank Bhagwan for the new day. In the evening we thank Him for everything we learned.",
                            "સવારે આપણે નવા દિવસ માટે ભગવાનનો આભાર માનીએ છીએ. સાંજે જે શીખ્યા તે બધા માટે આભાર માનીએ છીએ."),
                        new SabhaBlock
                        {
                            id = 303, type = "audio", title = T("Prayer (sample)", "પ્રાર્થના (નમૂનો)"),
                            media = new SabhaMedia { url = SabhaRules.ResourceScheme + "Audio/Sfx/tap" },
                        },
                        new SabhaBlock { id = 304, type = "pdf", title = T("Prayer booklet (sample)", "પ્રાર્થના પુસ્તિકા (નમૂનો)") },
                        new SabhaBlock { id = 305, type = "video_link", title = T("Prayer video (sample)", null), url = "https://www.youtube.com/" },
                    },
                },
            },
        };
    }
}
