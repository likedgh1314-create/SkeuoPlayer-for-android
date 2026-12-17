using System;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Logic;

namespace SkeuoPlayer.Core.Abstractions;

public delegate void FormatAppliedCallback(int srcRate, int srcBits, int srcKbps, int outRate, int outCh, float gain);

public interface IAudioPlayer : IDisposable
{
    bool IsLoaded { get; }
    bool IsPlaying { get; }
    bool IsPaused { get; }
    long TotalDurationMs { get; }
    float Volume { get; set; }
    int ActiveSampleRate { get; }
    int ActiveChannels { get; }
    int ActiveBitsPerSample { get; }
    int ActiveAudioSessionId { get; }
    float ActiveGain { get; }

    event Action PlaybackCompleted;
    event Action<string> PlaybackFailed;
    event Action<string> GaplessAdvanced;

    void SetNextTrack(string nextPath);
    void StartStream(string path, AudioNormalizer normalizer, FormatAppliedCallback onFormat, AudioEffectPipeline pipeline, bool autoPlay = true);
    void Pause();
    void PlayOrResume();
    void Stop();
    void SeekMs(long ms);
    long GetPositionMs();
}
