using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkeuoPlayer.Core.Abstractions;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;
namespace SkeuoPlayer.Core.Logic;
public class PlaybackController : IDisposable
{
    private List<TrackInfo> _playlist;
    private readonly object _listLock = new();
    private readonly IAudioPlayer _player;
    private readonly IPlatformTimer _timer;
    private readonly Random _rng = new Random();
    private readonly SynchronizationContext _syncCtx;
    private readonly SemaphoreSlim _loadGate = new SemaphoreSlim(1, 1);
    private const long RapidSkipWindowMs = 450;
    private const int RapidSkipSettleMs = 260;
    private long _lastPlayRequestTick;
    private Action _playerCompletedHandler;
    private Action<string> _playerFailedHandler;
    private Action<string> _playerGaplessHandler;
    private CancellationTokenSource _loadCts;
    private int _index = -1;
    private int _loadGeneration;
    private bool _completedHandled;
    private int _failedSkipCount;
    private PlayMode _mode = PlayMode.RepeatAll;
    private readonly List<int> _shuffleOrder = new List<int>();
    private int _shufflePos = -1;
    public PlayMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value) return;
            _mode = value;
            UpdateGaplessHint();
        }
    }
    public int CurrentIndex => _index;
    public IReadOnlyList<TrackInfo> Playlist
    {
        get { lock (_listLock) return new List<TrackInfo>(_playlist); }
    }
    public TrackInfo CurrentTrack
    {
        get
        {
            lock (_listLock)
            {
                return _index >= 0 && _index < _playlist.Count ? _playlist[_index] : null;
            }
        }
    }
    public bool IsPlaying => _player.IsPlaying;
    public bool IsPaused => _player.IsPaused;
    public long TotalDurationMs => _player.TotalDurationMs;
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
        IAudioPlayer player,
        IPlatformTimer timer)
    {
        _playlist = playlist;
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _timer = timer ?? throw new ArgumentNullException(nameof(timer));
        _syncCtx = SynchronizationContext.Current;
        _timer.Tick += OnTick;
        _playerCompletedHandler = () =>
        {
            _completedHandled = true;
            int gen = _loadGeneration;
            RunOnUi(() =>
            {
                if (gen == _loadGeneration) OnTrackCompleted();
            });
        };
        _playerFailedHandler = msg =>
        {
            int gen = _loadGeneration;
            RunOnUi(() =>
            {
                if (gen != _loadGeneration) return;
                if (_player.IsPlaying) return;
                _timer.Stop();
                InvokeSafe(PlayStateChanged, false);
                string text = I18n.PlayFailed(msg);
                InvokeSafeStr(StatusMessage, text);
                InvokeSafeStr(PlaybackError, text);
                ScheduleSkipFailedTrack();
            });
        };
        _playerGaplessHandler = path =>
        {
            int gen = _loadGeneration;
            RunOnUi(() =>
            {
                if (gen == _loadGeneration) OnGaplessAdvanced(path);
            });
        };
        _player.PlaybackCompleted += _playerCompletedHandler;
        _player.PlaybackFailed += _playerFailedHandler;
        _player.GaplessAdvanced += _playerGaplessHandler;
    }
    private string GaplessNextPath()
    {
        if (_playlist == null || _playlist.Count == 0) return null;
        if (_index < 0 || _index >= _playlist.Count) return null;
        if (_mode == PlayMode.RepeatOne || _mode == PlayMode.Shuffle) return null;
        if (_playlist.Count < 2) return null;
        if (_mode == PlayMode.StopAfter && _index == _playlist.Count - 1) return null;
        int next = (_index + 1) % _playlist.Count;
        string path = _playlist[next].FilePath;
        return string.IsNullOrWhiteSpace(path) ? null : path;
    }
    private void UpdateGaplessHint()
    {
        try { _player.SetNextTrack(GaplessNextPath()); } catch { }
    }
    private void RebuildShuffleOrder()
    {
        _shuffleOrder.Clear();
        int n = _playlist == null ? 0 : _playlist.Count;
        for (int i = 0; i < n; i++) _shuffleOrder.Add(i);
        for (int i = _shuffleOrder.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (_shuffleOrder[i], _shuffleOrder[j]) = (_shuffleOrder[j], _shuffleOrder[i]);
        }
        _shufflePos = -1;
        if (_index >= 0 && _index < n)
        {
            for (int i = 0; i < _shuffleOrder.Count; i++)
            {
                if (_shuffleOrder[i] == _index) { _shufflePos = i; break; }
            }
        }
        if (_shufflePos < 0 && _shuffleOrder.Count > 0) _shufflePos = 0;
    }
    private bool TryShuffleStep(int direction, out int target)
    {
        target = -1;
        if (_playlist == null || _playlist.Count == 0) return false;
        if (_shuffleOrder.Count != _playlist.Count) RebuildShuffleOrder();
        int n = _shuffleOrder.Count;
        if (n == 0) return false;
        int pos = _shufflePos < 0
            ? (direction > 0 ? 0 : n - 1)
            : (_shufflePos + direction + n) % n;
        _shufflePos = pos;
        int index = _shuffleOrder[pos];
        if (index >= 0 && index < _playlist.Count)
        {
            target = index;
            return true;
        }
        RebuildShuffleOrder();
        n = _shuffleOrder.Count;
        if (n == 0) return false;
        pos = Math.Max(0, Math.Min(_shufflePos, n - 1));
        _shufflePos = pos;
        index = _shuffleOrder[pos];
        if (index < 0 || index >= _playlist.Count) return false;
        target = index;
        return true;
    }
    public void RefreshShuffleTracking()
    {
        if (_playlist == null || _playlist.Count == 0)
        {
            _shuffleOrder.Clear();
            _shufflePos = -1;
            UpdateGaplessHint();
            return;
        }
        if (_index >= _playlist.Count) _index = -1;
        RebuildShuffleOrder();
        UpdateGaplessHint();
    }
    private void OnGaplessAdvanced(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || _playlist == null) return;
        int idx = -1;
        int expected = _playlist.Count > 0 && _index >= 0 && _index < _playlist.Count
            ? (_index + 1) % _playlist.Count
            : -1;
        if (expected >= 0 && string.Equals(_playlist[expected].FilePath, path, StringComparison.OrdinalIgnoreCase))
        {
            idx = expected;
        }
        else
        {
            for (int i = 0; i < _playlist.Count; i++)
            {
                if (string.Equals(_playlist[i].FilePath, path, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
        }
        if (idx < 0)
        {
            _index = -1;
            return;
        }
        _index = idx;
        _completedHandled = false;
        var track = _playlist[idx];
        track.SampleRate = _player.ActiveSampleRate;
        track.Channels = _player.ActiveChannels;
        InvokeSafe(TrackChanged, track);
        InvokeSafe(PlayStateChanged, _player.IsPlaying);
        InvokeSafe(ProgressChanged, 0L, _player.TotalDurationMs);
        InvokeSafeStr(StatusMessage, I18n.PlayingStatus(
            track.DisplayTitle,
            track.Extension.TrimStart('.').ToUpperInvariant(),
            _player.ActiveSampleRate,
            track.SourceBitsPerSample > 0 ? track.SourceBitsPerSample : 16,
            _player.ActiveChannels,
            track.IsHiRes));
        if (_player.IsPlaying) _timer.Start();
        UpdateGaplessHint();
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
        lock (_listLock)
        {
            _playlist = new List<TrackInfo>(queue);
            _index = Math.Max(0, Math.Min(startIndex, _playlist.Count - 1));
        }
        RebuildShuffleOrder();
        UpdateGaplessHint();
    }
    public void ResetPlaylist(List<TrackInfo> playlist)
    {
        lock (_listLock)
        {
            _playlist = playlist ?? new List<TrackInfo>();
            if (_index >= _playlist.Count) _index = -1;
        }
        RebuildShuffleOrder();
        UpdateGaplessHint();
    }
    public void RefreshGaplessHint()
    {
        UpdateGaplessHint();
    }
    public async void PlayAt(int index, bool autoPlay = true)
    {
        TrackInfo track;
        lock (_listLock)
        {
            if (index < 0 || index >= _playlist.Count) return;
            track = _playlist[index];
        }
        var cts = new CancellationTokenSource();
        var prev = _loadCts;
        _loadCts = cts;
        var ct = cts.Token;
        try { prev?.Cancel(); } catch { }
        if (prev != null)
        {
            var stale = prev;
            _ = Task.Run(async () => { try { await Task.Delay(3000); stale.Dispose(); } catch { } });
        }
        int gen = ++_loadGeneration;
        long nowTick = Environment.TickCount64;
        bool rapidBurst = _lastPlayRequestTick > 0 && nowTick - _lastPlayRequestTick < RapidSkipWindowMs;
        _lastPlayRequestTick = nowTick;
        try
        {
            _timer.Stop();
            _player.Stop();
        }
        catch { }
        _index = index;
        _completedHandled = false;
        if (_shuffleOrder.Count == 0) RebuildShuffleOrder();
        _shufflePos = -1;
        for (int i = 0; i < _shuffleOrder.Count; i++)
        {
            if (_shuffleOrder[i] == index) { _shufflePos = i; break; }
        }
        if (_shufflePos < 0 && _shuffleOrder.Count > 0) _shufflePos = 0;
        UpdateGaplessHint();
        InvokeSafe(TrackChanged, track);
        InvokeSafe(PlayStateChanged, false);
        InvokeSafe(ProgressChanged, 0L, 0L);
        InvokeSafeStr(StatusMessage, I18n.DecodingStatus(track.DisplayTitle));
        try
        {
            if (rapidBurst)
            {
                await Task.Delay(RapidSkipSettleMs, ct);
                if (ct.IsCancellationRequested || gen != _loadGeneration) return;
            }
            await _loadGate.WaitAsync(ct);
            try
            {
                if (ct.IsCancellationRequested || gen != _loadGeneration) return;
                await Task.Run(() =>
                {
                    ct.ThrowIfCancellationRequested();
                    _player.StartStream(track.FilePath, (srcRate, srcBits, srcBr, outRate, outCh) =>
                    {
                        if (srcRate > 0 && track.SourceSampleRate <= 0) track.SourceSampleRate = srcRate;
                        if (srcBits > 0 && track.SourceBitsPerSample <= 0) track.SourceBitsPerSample = srcBits;
                        if (srcBr > 0 && track.SourceBitrateKbps <= 0) track.SourceBitrateKbps = srcBr;
                        if (track.SourceChannels <= 0 && outCh > 0 && srcRate > 0) track.SourceChannels = outCh;
                        track.SampleRate = outRate > 0 ? outRate : srcRate;
                        track.Channels = outCh;
                        track.BitsPerSample = srcBits > 0 ? srcBits : 16;
                    }, autoPlay);
                }, ct);
            }
            finally
            {
                try { _loadGate.Release(); } catch { }
            }
            if (ct.IsCancellationRequested || gen != _loadGeneration) return;
            _failedSkipCount = 0;
            track.SampleRate = _player.ActiveSampleRate;
            track.Channels = _player.ActiveChannels;
            InvokeSafe(TrackChanged, track);
            InvokeSafe(PlayStateChanged, autoPlay);
            if (autoPlay)
            {
                InvokeSafe(ProgressChanged, 0L, _player.TotalDurationMs);
                InvokeSafeStr(StatusMessage, I18n.PlayingStatus(
                    track.DisplayTitle,
                    track.Extension.TrimStart('.').ToUpperInvariant(),
                    _player.ActiveSampleRate,
                    track.SourceBitsPerSample > 0 ? track.SourceBitsPerSample : 16,
                    _player.ActiveChannels,
                    track.IsHiRes));
                _timer.Start();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            if (gen == _loadGeneration)
            {
                InvokeSafe(PlayStateChanged, false);
                string text = I18n.PlayFailed(ex.Message);
                InvokeSafeStr(StatusMessage, text);
                InvokeSafeStr(PlaybackError, text);
                ScheduleSkipFailedTrack();
            }
        }
        finally
        {
            if (!ReferenceEquals(_loadCts, cts))
            {
                _ = Task.Run(async () => { try { await Task.Delay(3000); cts.Dispose(); } catch { } });
            }
        }
    }
    private static void InvokeSafe<T>(Action<T> handler, T arg)
    {
        if (handler == null) return;
        try { handler(arg); } catch { }
    }
    private static void InvokeSafe(Action handler)
    {
        if (handler == null) return;
        try { handler(); } catch { }
    }
    private static void InvokeSafe(Action<long, long> handler, long a, long b)
    {
        if (handler == null) return;
        try { handler(a, b); } catch { }
    }
    private static void InvokeSafeStr(Action<string> handler, string arg)
    {
        if (handler == null) return;
        try { handler(arg); } catch { }
    }
    private void ScheduleSkipFailedTrack()
    {
        if (_playlist == null || _playlist.Count <= 1) return;
        if (_failedSkipCount + 1 >= _playlist.Count)
        {
            _failedSkipCount = 0;
            return;
        }
        _failedSkipCount++;
        int target = _index < 0 ? 0 : (_index + 1) % _playlist.Count;
        RunOnUi(() => PlayAt(target));
    }
    public void RebaseIndex(string currentPath)
    {
        _index = -1;
        if (_playlist.Count > 0 && !string.IsNullOrEmpty(currentPath))
        {
            for (int i = 0; i < _playlist.Count; i++)
            {
                if (string.Equals(_playlist[i].FilePath, currentPath, StringComparison.OrdinalIgnoreCase))
                {
                    _index = i;
                    break;
                }
            }
        }
        UpdateGaplessHint();
    }
    public void TogglePlayPause()
    {
        if (_playlist.Count == 0) return;
        if (_index < 0) { PlayAt(0); return; }
        if (_player.IsPlaying)
        {
            _player.Pause();
            _timer.Stop();
            InvokeSafe(PlayStateChanged, false);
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
            InvokeSafe(PlayStateChanged, true);
        }
        catch (Exception ex)
        {
            string text = I18n.PlayFailed(ex.Message);
            InvokeSafeStr(StatusMessage, text);
            InvokeSafeStr(PlaybackError, text);
            PlayAt(_index);
        }
    }
    public void Stop()
    {
        _loadCts?.Cancel();
        _loadGeneration++;
        _timer.Stop();
        _player.Stop();
        InvokeSafe(PlayStateChanged, false);
        InvokeSafe(ProgressChanged, 0L, 0L);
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
            if (TryShuffleStep(1, out int next)) PlayAt(next);
            else PlayAt(0);
            return;
        }
        if (Mode == PlayMode.StopAfter && autoAdvance && _index == _playlist.Count - 1)
        {
            Stop();
            return;
        }
        int target = _index < 0 ? 0 : (_index + 1) % _playlist.Count;
        PlayAt(target);
    }
    public void Previous(bool force = false)
    {
        if (_playlist.Count == 0) return;
        if (!force && _player.IsLoaded && _player.GetPositionMs() > 3000)
        {
            SeekTo(0);
            return;
        }
        if (Mode == PlayMode.Shuffle && _playlist.Count > 1)
        {
            if (TryShuffleStep(-1, out int prev)) PlayAt(prev);
            else PlayAt(0);
            return;
        }
        int target = _index < 0 ? 0 : (_index - 1 + _playlist.Count) % _playlist.Count;
        PlayAt(target);
    }
    public bool SeekTo(long ms)
    {
        if (!_player.IsLoaded) return false;
        try
        {
            _player.SeekMs(ms);
        }
        catch (Exception ex)
        {
            _timer.Stop();
            InvokeSafe(PlayStateChanged, false);
            string text = I18n.SeekFailed(ex.Message);
            InvokeSafeStr(StatusMessage, text);
            InvokeSafeStr(PlaybackError, text);
            return false;
        }
        InvokeSafe(ProgressChanged, _player.GetPositionMs(), _player.TotalDurationMs);
        return true;
    }
    public PlayMode CycleMode()
    {
        Mode = Mode == PlayMode.RepeatAll ? PlayMode.RepeatOne
             : Mode == PlayMode.RepeatOne ? PlayMode.Shuffle
             : Mode == PlayMode.Shuffle ? PlayMode.StopAfter
             : PlayMode.RepeatAll;
        return Mode;
    }
    private void OnTick()
    {
        if (!_player.IsLoaded) return;
        long pos = _player.GetPositionMs();
        long total = _player.TotalDurationMs;
        InvokeSafe(ProgressChanged, pos, total);
        if (!_completedHandled
            && !_player.IsPaused
            && !_player.IsPlaying
            && total > 0
            && pos >= total - 400)
        {
            _completedHandled = true;
            int gen = _loadGeneration;
            RunOnUi(() =>
            {
                if (gen == _loadGeneration) OnTrackCompleted();
            });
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
        if (_playerCompletedHandler != null) _player.PlaybackCompleted -= _playerCompletedHandler;
        if (_playerFailedHandler != null) _player.PlaybackFailed -= _playerFailedHandler;
        if (_playerGaplessHandler != null) _player.GaplessAdvanced -= _playerGaplessHandler;
        _playerCompletedHandler = null;
        _playerFailedHandler = null;
        _playerGaplessHandler = null;
        _timer.Stop();
        _timer.Dispose();
        _player.Dispose();
        try { _loadGate.Dispose(); } catch { }
    }
}
