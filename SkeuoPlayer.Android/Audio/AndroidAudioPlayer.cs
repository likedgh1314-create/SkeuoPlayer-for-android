using System;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Media;
using Android.OS;
using SkeuoPlayer.Core.Abstractions;
using Uri = global::Android.Net.Uri;
namespace SkeuoPlayer.Android.Audio;
public sealed class AndroidAudioPlayer : IAudioPlayer
{
    private readonly Context? _context;
    private readonly object _sync = new object();
    private readonly SemaphoreSlim _startGate = new SemaphoreSlim(1, 1);
    private readonly CancellationTokenSource _workerCts = new CancellationTokenSource();
    private int _streamToken;
    private CodecAudioPipelinePlayer? _codecPlayer;
    private MediaPlayer? _mp;
    private MediaPlayer? _nextMp;
    private string? _currentPath;
    private string? _nextPath;
    private string? _nextPreparedPath;
    private int _nextRate;
    private int _nextChannels;
    private bool _loaded;
    private bool _playing;
    private bool _paused;
    private bool _disposed;
    private bool _ducked;
    private EventHandler? _currentCompletionHandler;
    private EventHandler<MediaPlayer.ErrorEventArgs>? _currentErrorHandler;
    private EventHandler<MediaPlayer.ErrorEventArgs>? _nextErrorHandler;
    private long _pendingSeekMs = -1;
    private long _pendingSeekUntilTick;
    private bool _desiredPlayback = true;
    private float _volume = 0.85f;
    private AudioManager? _audioManager;
    private AudioFocusChangeListener? _focusListener;
    private AudioFocusRequestClass? _focusRequest;
    private NoisyReceiver? _noisyReceiver;
    public AndroidAudioPlayer(Context? context = null)
    {
        _context = context;
        RegisterNoisyReceiver();
    }
    private bool CodecActive => _codecPlayer != null && (_codecPlayer.IsLoaded || _codecPlayer.IsPlaying || _codecPlayer.IsPaused);
    private static void SafeLog(string message)
    {
        try { global::Android.Util.Log.Debug("SkeuoAudio", message); } catch { }
        AppLog.Info("Audio", message);
    }
    public bool IsLoaded => CodecActive ? _codecPlayer!.IsLoaded : _loaded;
    public bool IsPlaying => CodecActive ? _codecPlayer!.IsPlaying : _playing;
    public bool IsPaused => CodecActive ? _codecPlayer!.IsPaused : _paused;
    public long TotalDurationMs => CodecActive ? _codecPlayer!.TotalDurationMs : MediaPlayerDurationMs();
    public float Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Max(0f, Math.Min(1f, value));
            lock (_sync)
            {
                ApplyVolumeLocked();
            }
        }
    }
    public int ActiveSampleRate { get; private set; } = 44100;
    public int ActiveChannels { get; private set; } = 2;
    public int ActiveBitsPerSample => _codecPlayer?.ActiveBitsPerSample ?? 16;
    public int ActiveAudioSessionId => _codecPlayer?.ActiveAudioSessionId ?? MediaPlayerSessionId();
    private int MediaPlayerSessionId()
    {
        lock (_sync)
        {
            try { return _mp?.AudioSessionId ?? 0; }
            catch { return 0; }
        }
    }
    private long MediaPlayerDurationMs()
    {
        lock (_sync)
        {
            try { return _mp?.Duration ?? 0; }
            catch { return 0; }
        }
    }
    public event Action? HeadphonesUnplugged;
    public event Action? PlaybackCompleted;
    public event Action<string>? PlaybackFailed;
    public event Action<string>? GaplessAdvanced;
    public event Action? FocusLostPermanent;
    public event Action? FocusLostTransient;
    public event Action? FocusGained;
    public void SetNextTrack(string? nextPath)
    {
        if (CodecActive)
        {
            try { _codecPlayer!.SetNextTrack(nextPath ?? string.Empty); } catch { }
            return;
        }
        string? desired = string.IsNullOrWhiteSpace(nextPath) ? null : nextPath;
        int token;
        lock (_sync)
        {
            _nextPath = desired;
            if (_nextMp != null && !string.Equals(_nextPreparedPath, desired, StringComparison.OrdinalIgnoreCase))
            {
                CancelNextLocked();
            }
            token = _streamToken;
            if (_mp == null || desired == null || _nextMp != null) return;
        }
        TryPrefetchNext(token, desired);
    }
    private void WireCodec(CodecAudioPipelinePlayer codec)
    {
        codec.PlaybackCompleted += () =>
        {
            bool active;
            lock (_sync) { active = ReferenceEquals(_codecPlayer, codec); }
            if (active) { try { PlaybackCompleted?.Invoke(); } catch { } }
        };
        codec.PlaybackFailed += msg =>
        {
            bool active;
            lock (_sync) { active = ReferenceEquals(_codecPlayer, codec); }
            if (active) HandleCodecRuntimeFail(msg);
        };
        codec.GaplessAdvanced += advanced =>
        {
            bool active;
            lock (_sync) { active = ReferenceEquals(_codecPlayer, codec); }
            if (active) { try { GaplessAdvanced?.Invoke(advanced); } catch { } }
        };
    }
    private void DisposeCodecLocked()
    {
        var codec = _codecPlayer;
        _codecPlayer = null;
        if (codec == null) return;
        try { codec.Dispose(); } catch { }
    }
    private void StartCodecHealthWatchdog(int token)
    {
        Task.Run(async () =>
        {
            try { await Task.Delay(3000, _workerCts.Token); } catch { return; }
            bool shouldFallback;
            lock (_sync)
            {
                shouldFallback = !_disposed
                    && token == _streamToken
                    && _desiredPlayback
                    && _codecPlayer != null
                    && !_codecPlayer.IsTrackBuilt
                    && !_codecPlayer.HasWrittenAudio;
            }
            if (shouldFallback)
            {
                HandleCodecRuntimeFail("Codec pipeline did not build a track or produce audio, fallback to MediaPlayer");
            }
        });
    }
    private void HandleCodecRuntimeFail(string message)
    {
        SafeLog("codec pipeline failed: " + message);
        AppLog.Error("Backend", "codec pipeline failed: " + message);
        AppLog.SetBackend("MediaPlayer fallback");
        string? path;
        int token;
        bool desiredPlay;
        lock (_sync)
        {
            if (_disposed) return;
            path = _currentPath;
            token = _streamToken;
            desiredPlay = _desiredPlayback;
            DisposeCodecLocked();
            _loaded = false;
            _playing = false;
            _paused = false;
            _pendingSeekMs = -1;
        }
        if (string.IsNullOrWhiteSpace(path))
        {
            var failed = PlaybackFailed;
            if (failed != null) { try { failed(message); } catch { } }
            return;
        }
        Task.Run(() =>
        {
            bool acquired;
            try { acquired = _startGate.Wait(TimeSpan.FromSeconds(3), _workerCts.Token); } catch { acquired = false; }
            if (!acquired) return;
            MediaPlayer? mp = null;
            bool committed = false;
            try
            {
                lock (_sync)
                {
                    if (_disposed || token != _streamToken || _mp != null) return;
                }
                mp = new MediaPlayer();
                ConfigurePlayer(mp);
                if (IsContentUri(path) && _context != null)
                {
                    var uri = Uri.Parse(path);
                    if (uri == null) throw new InvalidOperationException("Cannot parse audio Uri");
                    mp.SetDataSource(_context, uri);
                }
                else
                {
                    mp.SetDataSource(path);
                }
                mp.Prepare();
                mp.SetVolume(EffectiveVolume, EffectiveVolume);
                ProbeSourceFormat(path, out int srcRate, out int srcBits, out int srcBr, out int srcCh);
                string? prefetchPath;
                lock (_sync)
                {
                    if (_disposed || token != _streamToken || _mp != null) return;
                    _mp = mp;
                    _currentPath = path;
                    AttachCurrentLocked(mp);
                    if (desiredPlay)
                    {
                        RequestAudioFocus();
                        mp.Start();
                        _playing = true;
                        _paused = false;
                    }
                    else
                    {
                        try { mp.Pause(); } catch { }
                        _playing = false;
                        _paused = true;
                    }
                    committed = true;
                    _loaded = true;
                    _pendingSeekMs = -1;
                    ActiveSampleRate = srcRate > 0 ? srcRate : 44100;
                    ActiveChannels = srcCh > 0 ? srcCh : 2;
                    AppLog.Info("Backend", "MediaPlayer fallback committed");
                    prefetchPath = _nextPath;
                }
                if (!string.IsNullOrWhiteSpace(prefetchPath))
                    TryPrefetchNext(token, prefetchPath);
            }
            catch
            {
                bool stillCurrent = false;
                lock (_sync)
                {
                    if (ReferenceEquals(_mp, mp))
                    {
                        DetachCurrentLocked(mp);
                        _mp = null;
                    }
                    stillCurrent = !_disposed && token == _streamToken && _mp == null;
                }
                if (!committed && stillCurrent) { var f = PlaybackFailed; if (f != null) { try { f(message); } catch { } } }
            }
            finally
            {
                if (!committed && mp != null)
                {
                    lock (_sync)
                    {
                        if (ReferenceEquals(_mp, mp)) { DetachCurrentLocked(mp); _mp = null; }
                    }
                    ReleaseMedia(mp);
                }
                try { _startGate.Release(); } catch { }
            }
        });
    }
    public void StartStream(string path, FormatAppliedCallback onFormat, bool autoPlay = true)
    {
        int token;
        lock (_sync)
        {
            token = ++_streamToken;
            AbandonAudioFocus();
            ReleasePlayer();
            _loaded = false;
            _playing = false;
            _paused = false;
            _pendingSeekMs = -1;
            _ducked = false;
            _desiredPlayback = autoPlay;
        }
        bool acquired;
        try { acquired = _startGate.Wait(TimeSpan.FromSeconds(3), _workerCts.Token); }
        catch { acquired = false; }
        if (!acquired) throw new global::System.OperationCanceledException();
        try
        {
            lock (_sync)
            {
                if (_disposed || token != _streamToken)
                    throw new global::System.OperationCanceledException();
            }
            var codec = new CodecAudioPipelinePlayer(_context);
            try
            {
                codec.StartStream(path, (srcRate, srcBits, srcBr, outRate, outCh) =>
                {
                    ActiveSampleRate = outRate > 0 ? outRate : srcRate;
                    ActiveChannels = outCh > 0 ? outCh : 2;
                    onFormat(srcRate, srcBits, srcBr, outRate, outCh);
                }, autoPlay);
                lock (_sync)
                {
                    if (_disposed || token != _streamToken)
                        throw new global::System.OperationCanceledException();
                    _codecPlayer = codec;
                    _currentPath = path;
                    WireCodec(codec);
                    RequestAudioFocus();
                }
                StartCodecHealthWatchdog(token);
                SafeLog("codec pipeline active");
                AppLog.SetBackend("codec pipeline");
                return;
            }
            catch (global::System.OperationCanceledException)
            {
                try { codec.Dispose(); } catch { }
                throw;
            }
            catch (Exception ex)
            {
                SafeLog("codec pipeline unavailable: " + ex.Message);
                AppLog.Warn("Backend", "codec pipeline unavailable: " + CodecAudioPipelinePlayer.Describe(ex));
                AppLog.SetBackend("MediaPlayer fallback");
                try { codec.Dispose(); } catch { }
                lock (_sync) { DisposeCodecLocked(); }
            }
            var mp = new MediaPlayer();
            bool committed = false;
            try
            {
                ConfigurePlayer(mp);
                if (IsContentUri(path) && _context != null)
                {
                    var uri = Uri.Parse(path);
                    if (uri == null) throw new InvalidOperationException("无法解析音频 Uri");
                    mp.SetDataSource(_context, uri);
                }
                else
                {
                    mp.SetDataSource(path);
                }
                mp.Prepare();
                mp.SetVolume(EffectiveVolume, EffectiveVolume);
                int srcRate, srcBits, srcBr, srcCh;
                ProbeSourceFormat(path, out srcRate, out srcBits, out srcBr, out srcCh);
                int outRate = srcRate > 0 ? srcRate : 44100;
                int outChannels = srcCh > 0 ? srcCh : 2;
                string? prefetchPath;
                lock (_sync)
                {
                    if (_disposed || token != _streamToken)
                        throw new global::System.OperationCanceledException();
                    _mp = mp;
                    _currentPath = path;
                    AttachCurrentLocked(mp);
                    if (autoPlay)
                    {
                        RequestAudioFocus();
                        mp.Start();
                    }
                    committed = true;
                    _pendingSeekMs = -1;
                    ActiveSampleRate = outRate;
                    ActiveChannels = outChannels;
                    _loaded = true;
                    _playing = autoPlay;
                    _paused = !autoPlay;
                    AppLog.SetBackend("MediaPlayer fallback");
                    AppLog.Info("Backend", "MediaPlayer backend active");
                    prefetchPath = _nextPath;
                }
                onFormat(srcRate, srcBits, srcBr, outRate, outChannels);
                if (!string.IsNullOrWhiteSpace(prefetchPath))
                    TryPrefetchNext(token, prefetchPath);
            }
            catch (Exception ex)
            {
                AppLog.Error("Backend", "MediaPlayer backend start failed: " + ex.Message);
                if (!committed)
                {
                    lock (_sync)
                    {
                        if (ReferenceEquals(_mp, mp))
                        {
                            DetachCurrentLocked(mp);
                            _mp = null;
                            _loaded = false;
                            _playing = false;
                            _paused = false;
                        }
                    }
                    ReleaseMedia(mp);
                }
                throw;
            }
        }
        finally
        {
            try { _startGate.Release(); } catch { }
        }
    }
    private void AttachCurrentLocked(MediaPlayer mp)
    {
        var completion = new EventHandler((s, e) => OnCurrentCompletion(mp));
        var error = new EventHandler<MediaPlayer.ErrorEventArgs>((s, e) => OnCurrentError(mp, e));
        _currentCompletionHandler = completion;
        _currentErrorHandler = error;
        try { mp.Completion += completion; } catch { }
        try { mp.Error += error; } catch { }
    }
    private void DetachCurrentLocked(MediaPlayer? mp)
    {
        var completion = _currentCompletionHandler;
        var error = _currentErrorHandler;
        _currentCompletionHandler = null;
        _currentErrorHandler = null;
        if (mp == null) return;
        if (completion != null) try { mp.Completion -= completion; } catch { }
        if (error != null) try { mp.Error -= error; } catch { }
    }
    private void AttachNextErrorLocked(MediaPlayer next)
    {
        var error = new EventHandler<MediaPlayer.ErrorEventArgs>((s, e) => OnNextError(next));
        _nextErrorHandler = error;
        try { next.Error += error; } catch { }
    }
    private void DetachNextErrorLocked(MediaPlayer? next)
    {
        var error = _nextErrorHandler;
        _nextErrorHandler = null;
        if (next != null && error != null) try { next.Error -= error; } catch { }
    }
    private void ConfigurePlayer(MediaPlayer mp)
    {
        try
        {
            var attrs = new AudioAttributes.Builder()
                .SetUsage(AudioUsageKind.Media)
                .SetContentType(AudioContentType.Music)
                .Build();
            mp.SetAudioAttributes(attrs);
        }
        catch
        {
            try { mp.SetAudioStreamType(Stream.Music); } catch { }
        }
        if (_context != null)
        {
            try { mp.SetWakeMode(_context, WakeLockFlags.Partial); }
            catch { }
        }
    }
    private void TryPrefetchNext(int token, string path)
    {
        if (_disposed || string.IsNullOrWhiteSpace(path)) return;
        Task.Run(() =>
        {
            if (_workerCts.IsCancellationRequested) return;
            MediaPlayer? next = null;
            bool attached = false;
            try
            {
                int sessionId = 0;
                lock (_sync)
                {
                    if (_disposed || token != _streamToken || _mp == null || _nextMp != null) return;
                    if (!string.Equals(_nextPath, path, StringComparison.OrdinalIgnoreCase)) return;
                    try { sessionId = _mp.AudioSessionId; } catch { }
                }
                next = new MediaPlayer();
                ConfigurePlayer(next);
                if (sessionId > 0)
                {
                    try { next.AudioSessionId = sessionId; } catch { }
                }
                if (IsContentUri(path) && _context != null)
                {
                    var uri = Uri.Parse(path);
                    if (uri == null) return;
                    next.SetDataSource(_context, uri);
                }
                else
                {
                    next.SetDataSource(path);
                }
                next.Prepare();
                int rate, bits, br, channels;
                ProbeSourceFormat(path, out rate, out bits, out br, out channels);
                lock (_sync)
                {
                    if (_disposed
                        || token != _streamToken
                        || _mp == null
                        || _nextMp != null
                        || !string.Equals(_nextPath, path, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                    next.SetVolume(EffectiveVolume, EffectiveVolume);
                    _nextMp = next;
                    _nextPreparedPath = path;
                    _nextRate = rate;
                    _nextChannels = channels;
                    AttachNextErrorLocked(next);
                    try
                    {
                        _mp.SetNextMediaPlayer(next);
                        attached = true;
                    }
                    catch
                    {
                        _nextMp = null;
                        _nextPreparedPath = null;
                        _nextRate = 0;
                        _nextChannels = 0;
                        DetachNextErrorLocked(next);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (!attached) ReleaseMedia(next);
            }
        });
    }
    private float EffectiveVolume => _ducked ? Math.Min(_volume, 0.2f) : _volume;
    private void ApplyVolumeLocked()
    {
        float v = EffectiveVolume;
        try { if (_codecPlayer != null) _codecPlayer.Volume = v; } catch { }
        try { _mp?.SetVolume(v, v); } catch { }
        try { _nextMp?.SetVolume(v, v); } catch { }
    }
    private void CancelNextLocked()
    {
        var next = _nextMp;
        _nextMp = null;
        _nextPreparedPath = null;
        _nextRate = 0;
        _nextChannels = 0;
        DetachNextErrorLocked(next);
        try { _mp?.SetNextMediaPlayer(null); } catch { }
        ReleaseMedia(next);
    }
    private void ProbeSourceFormat(string path, out int sampleRate, out int bits, out int bitrateKbps, out int channels)
    {
        sampleRate = 0;
        bits = 0;
        bitrateKbps = 0;
        channels = 0;
        MediaExtractor? extractor = null;
        try
        {
            extractor = new MediaExtractor();
            if (IsContentUri(path) && _context != null)
            {
                var uri = Uri.Parse(path);
                if (uri == null) return;
                extractor.SetDataSource(_context, uri, null);
            }
            else
            {
                extractor.SetDataSource(path);
            }
            int count = extractor.TrackCount;
            for (int i = 0; i < count; i++)
            {
                var fmt = extractor.GetTrackFormat(i);
                if (fmt == null) continue;
                string mime = fmt.GetString(MediaFormat.KeyMime) ?? string.Empty;
                if (!mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) continue;
                if (fmt.ContainsKey(MediaFormat.KeySampleRate))
                {
                    int sr = fmt.GetInteger(MediaFormat.KeySampleRate);
                    if (sr > 0) sampleRate = sr;
                }
                if (fmt.ContainsKey(MediaFormat.KeyChannelCount))
                {
                    int ch = fmt.GetInteger(MediaFormat.KeyChannelCount);
                    if (ch > 0) channels = ch;
                }
                if (fmt.ContainsKey(MediaFormat.KeyBitRate))
                {
                    int br = fmt.GetInteger(MediaFormat.KeyBitRate);
                    if (br > 0) bitrateKbps = br / 1000;
                }
                if (fmt.ContainsKey("bits-per-sample"))
                {
                    int b = fmt.GetInteger("bits-per-sample");
                    if (b > 0) bits = b;
                }
                break;
            }
        }
        catch
        {
        }
        finally
        {
            try { extractor?.Release(); } catch { }
        }
    }
    public void Pause()
    {
        lock (_sync)
        {
            _desiredPlayback = false;
            if (CodecActive) { _codecPlayer!.Pause(); return; }
            try { _mp?.Pause(); } catch { }
            _playing = false;
            _paused = true;
        }
    }
    public void PlayOrResume()
    {
        lock (_sync)
        {
            if (CodecActive)
            {
                _desiredPlayback = true;
                RequestAudioFocus();
                _codecPlayer!.PlayOrResume();
                return;
            }
            var mp = _mp;
            if (mp == null) throw new InvalidOperationException("播放器尚未加载");
            _desiredPlayback = true;
            RequestAudioFocus();
            mp.Start();
            _playing = true;
            _paused = false;
        }
    }
    public void Stop()
    {
        lock (_sync)
        {
            _streamToken++;
            AbandonAudioFocus();
            ReleasePlayer(clearNextHint: true);
            _loaded = false;
            _playing = false;
            _paused = false;
            _pendingSeekMs = -1;
            _ducked = false;
            _desiredPlayback = true;
        }
    }
    public void SeekMs(long ms)
    {
        lock (_sync)
        {
            if (CodecActive)
            {
                _codecPlayer!.SeekMs(ms);
                return;
            }
            if (_mp == null) return;
            long target = Math.Max(0, ms);
            _pendingSeekMs = target;
            _pendingSeekUntilTick = global::System.Environment.TickCount64 + 800;
            try { _mp.SeekTo((int)Math.Min(int.MaxValue, target)); }
            catch { _pendingSeekMs = -1; }
        }
    }
    public long GetPositionMs()
    {
        lock (_sync)
        {
            if (CodecActive) return _codecPlayer!.GetPositionMs();
            try
            {
                long pos = _mp?.CurrentPosition ?? 0;
                if (_pendingSeekMs >= 0)
                {
                    if (_playing && global::System.Environment.TickCount64 < _pendingSeekUntilTick)
                        return _pendingSeekMs;
                    long tolerance = _playing ? 1500 : 200;
                    if (Math.Abs(pos - _pendingSeekMs) <= tolerance)
                    {
                        _pendingSeekMs = -1;
                        return pos;
                    }
                    if (!_playing) return _pendingSeekMs;
                }
                return pos;
            }
            catch { return 0; }
        }
    }
    private void RegisterNoisyReceiver()
    {
        if (_context == null) return;
        try
        {
            _noisyReceiver = new NoisyReceiver(this);
            var filter = new IntentFilter(AudioManager.ActionAudioBecomingNoisy);
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
                try { _context.RegisterReceiver(_noisyReceiver, filter, ReceiverFlags.NotExported); } catch { }
            else
                try { _context.RegisterReceiver(_noisyReceiver, filter); } catch { }
        }
        catch
        {
            _noisyReceiver = null;
        }
    }
    private void UnregisterNoisyReceiver()
    {
        if (_context == null || _noisyReceiver == null) return;
        try { _context.UnregisterReceiver(_noisyReceiver); } catch { }
        _noisyReceiver = null;
    }
    private void HandleBecomingNoisy()
    {
        try { HeadphonesUnplugged?.Invoke(); } catch { }
    }
    private sealed class NoisyReceiver : BroadcastReceiver
    {
        private readonly AndroidAudioPlayer _owner;
        public NoisyReceiver(AndroidAudioPlayer owner) => _owner = owner;
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent?.Action != AudioManager.ActionAudioBecomingNoisy) return;
            _owner.HandleBecomingNoisy();
        }
    }
    private void RequestAudioFocus()
    {
        if (_context == null) return;
        try
        {
            _audioManager = _context.GetSystemService(Context.AudioService) as AudioManager;
            if (_audioManager == null) return;
            _focusListener ??= new AudioFocusChangeListener(this);
            if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            {
                if (_focusRequest == null)
                {
                    var attrs = new AudioAttributes.Builder()
                        .SetUsage(AudioUsageKind.Media)
                        .SetContentType(AudioContentType.Music)
                        .Build();
                    var builder = new AudioFocusRequestClass.Builder(AudioFocus.Gain);
                    builder.SetAudioAttributes(attrs);
                    builder.SetOnAudioFocusChangeListener(_focusListener);
                    builder.SetWillPauseWhenDucked(false);
                    _focusRequest = builder.Build();
                }
                if (_focusRequest != null) _audioManager.RequestAudioFocus(_focusRequest);
            }
            else
            {
                _audioManager.RequestAudioFocus(_focusListener, Stream.Music, AudioFocus.Gain);
            }
        }
        catch
        {
        }
    }
    private void Duck(bool on)
    {
        lock (_sync)
        {
            _ducked = on;
            ApplyVolumeLocked();
        }
    }
    private void AbandonAudioFocus()
    {
        try
        {
            if (_audioManager != null)
            {
                if (Build.VERSION.SdkInt >= BuildVersionCodes.O && _focusRequest != null)
                    _audioManager.AbandonAudioFocusRequest(_focusRequest);
                else if (_focusListener != null)
                    _audioManager.AbandonAudioFocus(_focusListener);
            }
        }
        catch
        {
        }
        finally
        {
            _focusRequest = null;
            _focusListener = null;
        }
    }
    private static bool IsContentUri(string? path) =>
        !string.IsNullOrEmpty(path)
        && path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase);
    private bool PromoteNextLocked(MediaPlayer old, out string? advancedPath, out MediaPlayer? oldToRelease)
    {
        advancedPath = null;
        oldToRelease = null;
        if (_nextMp == null || string.IsNullOrEmpty(_nextPreparedPath)) return false;
        var promoted = _nextMp;
        string path = _nextPreparedPath!;
        bool shouldPlay = _playing;
        DetachNextErrorLocked(promoted);
        DetachCurrentLocked(old);
        _nextMp = null;
        _nextPreparedPath = null;
        _mp = promoted;
        _currentPath = path;
        _pendingSeekMs = -1;
        ActiveSampleRate = _nextRate > 0 ? _nextRate : 44100;
        ActiveChannels = _nextChannels > 0 ? _nextChannels : 2;
        _nextRate = 0;
        _nextChannels = 0;
        AttachCurrentLocked(promoted);
        try { promoted.SetVolume(EffectiveVolume, EffectiveVolume); } catch { }
        oldToRelease = old;
        _loaded = true;
        if (shouldPlay)
        {
            _playing = true;
            _paused = false;
        }
        else
        {
            try { promoted.Pause(); } catch { }
            _playing = false;
            _paused = true;
        }
        advancedPath = path;
        return true;
    }
    private void ReleaseCompletedAsync(MediaPlayer old)
    {
        Task.Run(() =>
        {
            try { old.SetNextMediaPlayer(null); } catch { }
            ReleaseMedia(old, stop: false);
        });
    }
    private void OnCurrentCompletion(MediaPlayer completed)
    {
        string? advancedPath = null;
        bool fireCompleted = false;
        MediaPlayer? oldToRelease = null;
        lock (_sync)
        {
            if (_mp == null || !ReferenceEquals(_mp, completed)) return;
            if (PromoteNextLocked(completed, out advancedPath, out oldToRelease))
            {
            }
            else
            {
                _loaded = false;
                _playing = false;
                _paused = false;
                _pendingSeekMs = -1;
                fireCompleted = true;
            }
        }
        if (oldToRelease != null)
        {
            var old = oldToRelease;
            ReleaseCompletedAsync(old);
        }
        if (advancedPath != null)
        {
            try { GaplessAdvanced?.Invoke(advancedPath); } catch { }
        }
        else if (fireCompleted)
        {
            try { PlaybackCompleted?.Invoke(); } catch { }
        }
    }
    private void OnCurrentError(MediaPlayer failed, MediaPlayer.ErrorEventArgs? e)
    {
        string? advancedPath = null;
        bool fireCompleted = false;
        bool failCurrent = false;
        MediaPlayer? oldToRelease = null;
        MediaPlayer? nextToRelease = null;
        string failMessage = "MediaPlayer 播放失败";
        int errWhat = (int)(e?.What ?? 0);
        int errExtra = (int)(e?.Extra ?? 0);
        lock (_sync)
        {
            if (_disposed) return;
            if (_mp == null || !ReferenceEquals(_mp, failed)) return;
            if (CodecActive)
            {
                DetachCurrentLocked(failed);
                _mp = null;
                oldToRelease = failed;
            }
            else
            {
                int dur = 0, pos = 0;
                try { dur = failed.Duration; pos = failed.CurrentPosition; } catch { }
                bool nearEnd = dur > 0 && pos > 0 && pos >= dur - 1500;
                bool hardError = e != null
                    && (e.What == MediaError.Malformed
                        || e.What == MediaError.Unsupported
                        || e.What == MediaError.NotValidForProgressivePlayback);
                bool wasPlaying = _playing;
                if (PromoteNextLocked(failed, out advancedPath, out oldToRelease))
                {
                }
                else if (nearEnd)
                {
                    DetachCurrentLocked(failed);
                    _mp = null;
                    _loaded = false;
                    _playing = false;
                    _paused = false;
                    _pendingSeekMs = -1;
                    fireCompleted = true;
                    oldToRelease = failed;
                }
                else if (!_loaded || hardError)
                {
                    DetachCurrentLocked(failed);
                    try { failed.SetNextMediaPlayer(null); } catch { }
                    nextToRelease = _nextMp;
                    _nextMp = null;
                    _nextPreparedPath = null;
                    _nextRate = 0;
                    _nextChannels = 0;
                    DetachNextErrorLocked(nextToRelease);
                    _mp = null;
                    _loaded = false;
                    _playing = false;
                    _paused = false;
                    _pendingSeekMs = -1;
                    failCurrent = true;
                    failMessage = "MediaPlayer 播放失败";
                }
                else
                {
                    DetachCurrentLocked(failed);
                    try { failed.SetNextMediaPlayer(null); } catch { }
                    nextToRelease = _nextMp;
                    _nextMp = null;
                    _nextPreparedPath = null;
                    _nextRate = 0;
                    _nextChannels = 0;
                    DetachNextErrorLocked(nextToRelease);
                    _mp = null;
                    _loaded = false;
                    _playing = false;
                    _paused = false;
                    _pendingSeekMs = -1;
                    oldToRelease = failed;
                    if (wasPlaying) fireCompleted = true;
                }
            }
        }
        if (failCurrent)
            AppLog.Error("MediaPlayer", $"hard error what={errWhat} extra={errExtra}");
        else if (fireCompleted)
            AppLog.Info("MediaPlayer", $"near-end completion after error what={errWhat} extra={errExtra}");
        else
            AppLog.Warn("MediaPlayer", $"soft error swallowed what={errWhat} extra={errExtra}");
        if (oldToRelease != null)
        {
            var old = oldToRelease;
            if (failCurrent) Task.Run(() => { try { old.SetNextMediaPlayer(null); } catch { } ReleaseMedia(old, stop: false); });
            else ReleaseCompletedAsync(old);
        }
        if (nextToRelease != null)
        {
            var nxt = nextToRelease;
            Task.Run(() => ReleaseMedia(nxt));
        }
        if (advancedPath != null)
        {
            try { GaplessAdvanced?.Invoke(advancedPath); } catch { }
        }
        else if (fireCompleted)
        {
            try { PlaybackCompleted?.Invoke(); } catch { }
        }
        else if (failCurrent)
        {
            try { PlaybackFailed?.Invoke(failMessage); } catch { }
        }
    }
    private void OnNextError(MediaPlayer failed)
    {
        lock (_sync)
        {
            if (_nextMp == null || !ReferenceEquals(_nextMp, failed)) return;
            var next = _nextMp;
            _nextMp = null;
            _nextPreparedPath = null;
            _nextRate = 0;
            _nextChannels = 0;
            DetachNextErrorLocked(next);
            try { _mp?.SetNextMediaPlayer(null); } catch { }
            ReleaseMedia(next);
        }
    }
    private void ReleasePlayer(bool clearNextHint = false)
    {
        DisposeCodecLocked();
        var mp = _mp;
        var next = _nextMp;
        DetachCurrentLocked(mp);
        DetachNextErrorLocked(next);
        _mp = null;
        _nextMp = null;
        _currentPath = null;
        _nextPreparedPath = null;
        _nextRate = 0;
        _nextChannels = 0;
        if (clearNextHint)
        {
            _nextPath = null;
        }
        _pendingSeekMs = -1;
        Task.Run(() =>
        {
            try { mp?.SetNextMediaPlayer(null); } catch { }
            ReleaseMedia(mp);
            ReleaseMedia(next);
        });
    }
    private void ReleaseMedia(MediaPlayer? mp, bool stop = true)
    {
        if (mp == null) return;
        if (stop)
        {
            try { mp.Stop(); } catch { }
        }
        try { mp.Release(); } catch { }
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _workerCts.Cancel(); } catch { }
        UnregisterNoisyReceiver();
        lock (_sync)
        {
            _streamToken++;
            AbandonAudioFocus();
            ReleasePlayer(clearNextHint: true);
        }
        try { _startGate.Dispose(); } catch { }
        try { _workerCts.Dispose(); } catch { }
    }
    private sealed class AudioFocusChangeListener : global::Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
    {
        private readonly AndroidAudioPlayer _owner;
        public AudioFocusChangeListener(AndroidAudioPlayer owner) => _owner = owner;
        public void OnAudioFocusChange(AudioFocus focusChange)
        {
            switch (focusChange)
            {
                case AudioFocus.Loss:
                    _owner.Duck(false);
                    _owner.FocusLostPermanent?.Invoke();
                    break;
                case AudioFocus.LossTransient:
                    _owner.FocusLostTransient?.Invoke();
                    break;
                case AudioFocus.LossTransientCanDuck:
                    _owner.Duck(true);
                    break;
                case AudioFocus.Gain:
                    _owner.Duck(false);
                    _owner.FocusGained?.Invoke();
                    break;
                default:
                    break;
            }
        }
    }
}
