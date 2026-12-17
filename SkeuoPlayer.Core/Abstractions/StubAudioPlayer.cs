using System;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Logic;

namespace SkeuoPlayer.Core.Abstractions;

public sealed class StubAudioPlayer : IAudioPlayer
{
    public bool IsLoaded => false;
    public bool IsPlaying => false;
    public bool IsPaused => false;
    public long TotalDurationMs => 0;
    public float Volume { get; set; } = 0.85f;
    public int ActiveSampleRate => 0;
    public int ActiveChannels => 0;
    public int ActiveBitsPerSample => 0;
    public int ActiveAudioSessionId => 0;
    public float ActiveGain => 1f;

    public event Action PlaybackCompleted { add { } remove { } }
    public event Action<string> PlaybackFailed { add { } remove { } }
    public event Action<string> GaplessAdvanced { add { } remove { } }

    public void SetNextTrack(string nextPath) { }
    public void StartStream(string path, AudioNormalizer normalizer, FormatAppliedCallback onFormat, AudioEffectPipeline pipeline, bool autoPlay = true) { }
    public void Pause() { }
    public void PlayOrResume() { }
    public void Stop() { }
    public void SeekMs(long ms) { }
    public long GetPositionMs() => 0;
    public void Dispose() { }
}
