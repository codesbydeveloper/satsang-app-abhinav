using SatsangSpark.Core;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Sabha audio through the app's one <see cref="AudioManager"/> (its Sabha source: only one plays at a time). Does
    /// nothing without an AudioManager (EditMode, shutdown).
    /// </summary>
    public sealed class SabhaAudioOutput : ISabhaAudioOutput
    {
        readonly AudioManager audio;

        public SabhaAudioOutput(AudioManager audio) { this.audio = audio; }

        bool Ready => audio != null;   // Unity's == null: also false once destroyed

        public void Start(string url) { if (Ready) audio.PlayTalk(url); }

        public void Pause() { if (Ready) audio.PauseTalk(); }

        public void Resume() { if (Ready) audio.ResumeTalk(); }

        public void Stop() { if (Ready) audio.StopTalk(); }

        public SabhaAudioState State => Ready ? audio.TalkState : SabhaAudioState.Stopped;

        public double Time => Ready ? audio.TalkTime : 0;

        public double Length => Ready ? audio.TalkLength : 0;
    }
}
