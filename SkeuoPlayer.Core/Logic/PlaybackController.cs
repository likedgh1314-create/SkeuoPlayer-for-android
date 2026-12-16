using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkeuoPlayer.Core.Abstractions;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Core.Logic;

public class PlaybackController : IDisposable
{
    private List<TrackInfo> _playlist;
    private readonly AudioNormalizer _normalizer;
    private readonly MutualAudioEffectCoordinator _effectCoordinator;
    private readonly AudioEffectPipeline _effectPipeline;
    private readonly IAudioPlayer _player;
    private readonly IPlatformTimer _timer;
    private readonly Random _rng = new Random();
    private readonly SynchronizationContext _syncCtx;

    private CancellationTokenSource _loadCts;
    private int _index = -1;
    private int _loadGeneration;
    private bool _completedHandled;

    public PlayMode Mode { get; set; } = PlayMode.RepeatAll;
    public int CurrentIndex => _index;
    public IReadOnlyList<TrackInfo> Playlist => _playlist;
    public TrackInfo CurrentTrack => _index >= 0 && _index < _playlist.Count ? _playlist[_index] : null;
    public bool IsPlaying => _player.IsPlaying;
    public bool IsPaused => _player.IsPaused;
    public long TotalDurationMs => _player.TotalDurationMs;
    public MutualAudioEffectCoordinator EffectCoordinator => _effectCoordinator;

    public float Volume
    {
        get => _player.Volume;
        set => _player.Volume = value;
    }

    public event Action<TrackInfo> TrackChanged;
    public event Action<bool> PlayStateChanged;
    public event Action<long, long> ProgressChanged;
    public event Action<string> StatusMessage;
    public event Action<string> PlaybackError;

    public PlaybackController(
        List<TrackInfo> playlist,
        AudioNormalizer normalizer,
        MutualAudioEffectCoordinator effectCoordinator,
        IAudioPlayer player,
        IPlatformTimer timer)
    {
        _playlist = playlist;
        _normalizer = normalizer;
        _effectCoordinator = effectCoordinator ?? new MutualAudioEffectCoordinator();
        _effectPipeline = new AudioEffectPipeline(_effectCoordinator);
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _timer = timer ?? throw new ArgumentNullException(nameof(timer));
        _syncCtx = SynchronizationContext.Current;

        _timer.Tick += OnTick;
        _player.PlaybackCompleted += () =>
        {
            _completedHandled = true;
            int gen = _loadGeneration;
            RunOnUi(() =>
            {
                if (gen == _loadGeneration) OnTrackCompleted();
            });
        };
        _player.PlaybackFailed += msg =>
        {
            int gen = _loadGeneration;
            RunOnUi(() =>
            {
                if (gen != _loadGeneration) return;
                _timer.Stop();
                PlayStateChanged?.Invoke(false);
                string text = I18n.PlayFailed(msg);
                StatusMessage?.Invoke(text);
                PlaybackError?.Invoke(text);
            });
        };
    }

    public long GetCurrentPositionMs() => _player.GetPositionMs();

    private void RunOnUi(Action action)
    {
        if (action == null) return;
        if (_syncCtx != null)
        {
            _syncCtx.Post(_ =>
            {
                try { action(); }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
            }, null);
        }
        else
        {
            try { action(); }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }
    }

    public void SetQueue(List<TrackInfo> queue, int startIndex)
    {
        if (queue == null || queue.Count == 0) return;
        _playlist = new List<TrackInfo>(queue);
        _index = Math.Max(0, Math.Min(startIndex, _playlist.Count - 1));
    }

    public void ResetPlaylist(List<TrackInfo> playlist)
    {
        _playlist = playlist ?? new List<TrackInfo>();
        if (_index >= _playlist.Count) _index = -1;
    }

    public async void PlayAt(int index, bool autoPlay = true)
    {
        if (index < 0 || index >= _playlist.Count) return;

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;
        int gen = ++_loadGeneration;

        _timer.Stop();
        _player.Stop();

        _index = index;
        _completedHandled = false;
        var track = _playlist[index];
        _effectCoordinator.SetCurrentTrackExtension(track.FilePath);
        TrackChanged?.Invoke(track);
        PlayStateChanged?.Invoke(false);
        ProgressChanged?.Invoke(0, 0);
        StatusMessage?.Invoke(I18n.DecodingStatus(track.DisplayTitle));

        try
        {
            await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                _player.StartStream(track.FilePath, _normalizer, (srcRate, srcBits, srcBr, outRate, outCh, gain) =>
                {
                    if (srcRate > 0 && track.SourceSampleRate <= 0) track.SourceSampleRate = srcRate;
                    if (srcBits > 0 && track.SourceBitsPerSample <= 0) track.SourceBitsPerSample = srcBits;
                    if (srcBr > 0 && track.SourceBitrateKbps <= 0) track.SourceBitrateKbps = srcBr;
                    if (track.SourceChannels <= 0 && outCh > 0 && srcRate > 0) track.SourceChannels = outCh;
                    track.SampleRate = outRate > 0 ? outRate : srcRate;
                    track.Channels = outCh;
                    track.BitsPerSample = srcBits > 0 ? srcBits : 16;
                    track.AppliedGain = gain;
                }, _effectPipeline, autoPlay);
            }, ct);

            if (ct.IsCancellationRequested || gen != _loadGeneration) return;

            track.SampleRate = _player.ActiveSampleRate;
            track.Channels = _player.ActiveChannels;
            track.AppliedGain = _player.ActiveGain;

            TrackChanged?.Invoke(track);
            PlayStateChanged?.Invoke(autoPlay);
            if (autoPlay)
            {
                ProgressChanged?.Invoke(0, _player.TotalDurationMs);
                StatusMessage?.Invoke(I18n.PlayingStatus(
                    track.DisplayTitle,
                    track.Extension.TrimStart('.').ToUpperInvariant(),
                    _player.ActiveSampleRate,
                    track.SourceBitsPerSample > 0 ? track.SourceBitsPerSample : 16,
                    _player.ActiveChannels,
                    _player.ActiveGain,
                    track.IsHiRes));
                _timer.Start();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (gen == _loadGeneration)
            {
                PlayStateChanged?.Invoke(false);
                string text = I18n.PlayFailed(ex.Message);
                StatusMessage?.Invoke(text);
                PlaybackError?.Invoke(text);
            }
        }
    }

    public void RebaseIndex(string currentPath)
    {
        _index = -1;
        if (_playlist.Count == 0 || string.IsNullOrEmpty(currentPath)) return;

        for (int i = 0; i < _playlist.Count; i++)
        {
            if (string.Equals(_playlist[i].FilePath, currentPath, StringComparison.OrdinalIgnoreCase))
            {
                _index = i;
                return;
            }
        }
    }

    public void TogglePlayPause()
    {
        if (_playlist.Count == 0) return;
        if (_index < 0) { PlayAt(0); return; }

        if (_player.IsPlaying)
        {
            _player.Pause();
            _timer.Stop();
            PlayStateChanged?.Invoke(false);
            return;
        }

        if (!_player.IsLoaded)
        {
            PlayAt(_index);
            return;
        }

        try
        {
            _player.PlayOrResume();
            _timer.Start();
            PlayStateChanged?.Invoke(true);
        }
        catch (Exception ex)
        {
            string text = I18n.PlayFailed(ex.Message);
            StatusMessage?.Invoke(text);
            PlaybackError?.Invoke(text);
            PlayAt(_index);
        }
    }

    public void Stop()
    {
        _loadCts?.Cancel();
        _loadGeneration++;
        _timer.Stop();
        _player.Stop();
        PlayStateChanged?.Invoke(false);
        ProgressChanged?.Invoke(0, 0);
    }

    public void Next(bool autoAdvance = false)
    {
        if (_playlist.Count == 0) return;

        if (autoAdvance && Mode == PlayMode.RepeatOne && _index >= 0 && _index < _playlist.Count)
        {
            PlayAt(_index);
            return;
        }

        if (Mode == PlayMode.Shuffle && _playlist.Count > 1)
        {
            int next;
            do { next = _rng.Next(_playlist.Count); } while (next == _index);
            PlayAt(next);
            return;
        }

        int target = _index < 0 ? 0 : (_index + 1) % _playlist.Count;
        PlayAt(target);
    }

    public void Previous()
    {
        if (_playlist.Count == 0) return;

        if (_player.IsLoaded && _player.GetPositionMs() > 3000)
        {
            SeekTo(0);
            return;
        }

        int target = _index < 0 ? 0 : (_index - 1 + _playlist.Count) % _playlist.Count;
        PlayAt(target);
    }

    public void SeekTo(long ms)
    {
        if (!_player.IsLoaded) return;
        try
        {
            _player.SeekMs(ms);
        }
        catch (Exception ex)
        {
            _timer.Stop();
            PlayStateChanged?.Invoke(false);
            string text = I18n.SeekFailed(ex.Message);
            StatusMessage?.Invoke(text);
            PlaybackError?.Invoke(text);
            return;
        }
        ProgressChanged?.Invoke(_player.GetPositionMs(), _player.TotalDurationMs);
    }

    public PlayMode CycleMode()
    {
        Mode = Mode == PlayMode.RepeatAll ? PlayMode.RepeatOne
             : Mode == PlayMode.RepeatOne ? PlayMode.Shuffle
             : PlayMode.RepeatAll;
        return Mode;
    }

    private void OnTick()
    {
        if (!_player.IsLoaded) return;

        long pos = _player.GetPositionMs();
        long total = _player.TotalDurationMs;
        ProgressChanged?.Invoke(pos, total);

        if (!_completedHandled
            && !_player.IsPaused
            && !_player.IsPlaying
            && total > 0
            && pos >= total - 400)
        {
            _completedHandled = true;
            OnTrackCompleted();
        }
    }

    private void OnTrackCompleted()
    {
        _completedHandled = true;
        Next(autoAdvance: true);
    }

    public void Dispose()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _timer.Stop();
        _timer.Dispose();
        _player.Dispose();
    }
}
