using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Localization;

namespace SatsangSpark.Core
{
    // ---- Learn tab part 2: Sabhas (24 Dec 2026). Design and structure only, from a local sample (SampleSabhaSource);
    // the backend is being built (its docs: backend docs/postman-sabhas.md). The models below are the app's guess of the
    // list's shape: when the docs arrive, map the server's answer onto them in the server source (ISabhaSource) and the
    // screens stay as they are. ----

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
        public SabhaMedia media;
        public SabhaMedia mediaGu;
    }

    /// <summary>The quiz group of a Sabha (a Satsang "sabha_range" group of the Question Bank); null = no quiz.</summary>
    public class SabhaQuiz
    {
        public long groupId;
        public LearnText name;
    }

    /// <summary>One Sabha: its number ("Sabha 3"), title and short description in both languages, its blocks and its quiz.</summary>
    public class Sabha
    {
        public long id;
        public int number;
        public LearnText title;
        public LearnText description;
        public SabhaQuiz quiz;
        public List<SabhaBlock> blocks;
    }

    public class SabhaList
    {
        public List<Sabha> sabhas;
    }

    public enum SabhaBlockType { Text, Image, Audio, VideoLink, Pdf }

    /// <summary>A Sabha on this device: never opened, opened (in progress), read to the end (finished).</summary>
    public enum SabhaProgress { NotOpened, InProgress, Finished }

    /// <summary>
    /// Where the Sabhas come from. Now <see cref="SampleSabhaSource"/> (on the device, no server call); later the server
    /// (GET of the Sabhas list) behind the same interface, so the screens never change. Throws when the list cannot load.
    /// </summary>
    public interface ISabhaSource
    {
        Task<SabhaList> Load();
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

        /// <summary>The Sabhas in the list, by number (Sabha 1, 2, 3 …; the same number: by id). Null entries are dropped.</summary>
        public static List<Sabha> Shown(SabhaList list) =>
            (list?.sabhas ?? new List<Sabha>()).Where(s => s != null)
                .OrderBy(s => s.number <= 0 ? int.MaxValue : s.number).ThenBy(s => s.id).ToList();

        /// <summary>The same rule as the PDFs: loading / error without a list; a list (also an older one) wins.</summary>
        public static LearnListState State(bool loading, bool failed, IReadOnlyCollection<Sabha> shown)
        {
            if (shown != null) return shown.Count == 0 ? LearnListState.Empty : LearnListState.Ready;
            if (loading) return LearnListState.Loading;
            return failed ? LearnListState.Error : LearnListState.Loading;
        }

        /// <summary>Gujarati when it is the content language and written, else English (<see cref="LearnRules.Text"/>).</summary>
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

        /// <summary>"N parts" on the card (<see cref="Plural"/>: "1 part").</summary>
        public static string PartsText(Sabha sabha, string language)
        {
            int count = Blocks(sabha, language).Count;
            return count <= 0 ? null : Loc.Count("learn.sabha_parts", count);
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

        /// <summary>The video link (http / https only), else null.</summary>
        public static string VideoUrl(SabhaBlock block)
        {
            var url = block?.url?.Trim();
            if (string.IsNullOrEmpty(url)) return null;
            return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                ? url : null;
        }

        /// <summary>
        /// A link that leaves the app (the video) asks a grown-up first in Explore mode and while a child plays (store
        /// rules for children's apps), like the web links in Explore Settings. An independent player opens it directly.
        /// </summary>
        public static bool VideoNeedsGate(bool explore, bool childPlaying) => explore || childPlaying;

        public static bool IsResource(string url) => url != null && url.StartsWith(ResourceScheme, StringComparison.Ordinal);

        /// <summary>The Resources path of a "resource:" file (null for anything else).</summary>
        public static string ResourcePath(string url) => IsResource(url) ? url.Substring(ResourceScheme.Length) : null;

        /// <summary>The quiz button shows only when the Sabha is linked to a quiz group.</summary>
        public static bool HasQuiz(Sabha sabha) => sabha?.quiz != null && sabha.quiz.groupId > 0;

        /// <summary>The quiz group the button opens (the quiz screen shows its name in the app language).</summary>
        public static QuizGroup QuizGroupOf(Sabha sabha)
        {
            if (!HasQuiz(sabha)) return null;
            var name = sabha.quiz.name ?? sabha.title;
            return new QuizGroup
            {
                id = sabha.quiz.groupId,
                mode = "satsang",
                type = "sabha_range",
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
    /// The Sabhas list for the Learn tab (<c>App.Sabhas</c>). The source can be replaced (<see cref="Source"/>) when the
    /// server list is connected; the screens only call <see cref="Load"/> and read <see cref="Last"/>.
    /// </summary>
    public sealed class SabhaService
    {
        public SabhaService(ISabhaSource source, SabhaProgressStore progress = null)
        {
            Source = source;
            Progress = progress;
        }

        public ISabhaSource Source { get; set; }

        /// <summary>Opened / finished per playing profile on this device (null in tests that do not need it).</summary>
        public SabhaProgressStore Progress { get; }

        /// <summary>The last list loaded in this session (null before).</summary>
        public List<Sabha> Last { get; private set; }

        public async Task<List<Sabha>> Load()
        {
            if (Source == null) throw new InvalidOperationException("No Sabha source");
            var shown = SabhaRules.Shown(await Source.Load());
            Last = shown;
            return shown;
        }

        public Sabha Find(long id) => Last?.FirstOrDefault(s => s.id == id);
    }

    /// <summary>
    /// A Sabha's progress on this device, per playing profile (player data belongs to the profile; Explore = profile 0):
    /// opened → In progress; read to the end of its page → Finished (never goes back). Plain prefs: no personal data.
    /// The server keeps it later (when the backend has Sabha progress).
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

        /// <summary>A block started, paused, resumed or stopped (the rows redraw).</summary>
        public event Action Changed;

        public void Toggle(long blockId, string url)
        {
            if (output == null || string.IsNullOrWhiteSpace(url)) return;
            if (blockId == Current)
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
                output.Start(url);
            }
            Changed?.Invoke();
        }

        public void Stop()
        {
            if (Current == 0) return;
            output?.Stop();
            Current = 0;
            Changed?.Invoke();
        }

        public SabhaAudioState StateOf(long blockId) =>
            blockId != 0 && blockId == Current && output != null ? output.State : SabhaAudioState.Stopped;

        public double TimeOf(long blockId) => blockId != 0 && blockId == Current && output != null ? output.Time : 0;

        public double LengthOf(long blockId) => blockId != 0 && blockId == Current && output != null ? output.Length : 0;
    }

    /// <summary>
    /// Three sample Sabhas (texts in English and Gujarati, every block type) for the design until the server list is
    /// connected. Pictures and sounds are files inside the app ("resource:"); the PDF block has no file yet (a tap says
    /// so); the video link opens YouTube. Nothing is sent anywhere.
    /// </summary>
    public sealed class SampleSabhaSource : ISabhaSource
    {
        public Task<SabhaList> Load() => Task.FromResult(Sample());

        static LearnText T(string en, string gu) => new LearnText { en = en, gu = gu };

        static SabhaBlock Text(long id, string en, string gu) => new SabhaBlock { id = id, type = "text", text = T(en, gu) };

        public static SabhaList Sample() => new SabhaList
        {
            // Not in number order on purpose: the list is shown by number.
            sabhas = new List<Sabha>
            {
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
