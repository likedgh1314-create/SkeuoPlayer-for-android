using System;
using Android.Content;
using Android.Media;
using Android.OS;
using SkeuoPlayer.Core.Abstractions;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Logic;

using Uri = global::Android.Net.Uri;

namespace SkeuoPlayer.Android.Audio;

public sealed class AndroidAudioPlayer : IAudioPlayer
{
    private readonly Context? _context;
    private MediaPlayer? _mp;
    private bool _loaded;
    private bool _playing;
    private bool _paused;
    private bool _disposed;
    private long _pendingSeekMs = -1;
    private float _volume = 0.85f;
    private AudioManager? _audioManager;
    private AudioFocusChangeListener? _focusListener;
    private NoisyReceiver? _noisyReceiver;

    public AndroidAudioPlayer(Context? context = null)
    {
        _context = context;
        RegisterNoisyReceiver();
    }

    public bool IsLoaded => _loaded;
    public bool IsPlaying => _playing;
    public bool IsPaused => _paused;
    public long TotalDurationMs
    {
        get
        {
            try { return _mp?.Duration ?? 0; }
            catch { return 0; }
        }
    }
    public float Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Max(0f, Math.Min(1f, value));
            if (_mp != null) _mp.SetVolume(_volume, _volume);
        }
    }
    public int ActiveSampleRate { get; private set; } = 44100;
    public int ActiveChannels { get; private set; } = 2;
    public float ActiveGain { get; private set; } = 1f;

    public event Action? HeadphonesUnplugged;

    public event Action? PlaybackCompleted;
    public event Action<string>? PlaybackFailed;

    public event Action? FocusLostPermanent;

    public event Action? FocusLostTransient;

    public event Action? FocusGained;

    public void StartStream(string path, AudioNormalizer normalizer, FormatAppliedCallback onFormat, AudioEffectPipeline pipeline, bool autoPlay = true)
    {
        Stop();

        var mp = new MediaPlayer();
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

        mp.Completion += OnCompletion;
        mp.Error += OnError;
        mp.SetVolume(_volume, _volume);

        int srcRate, srcBits, srcBr, srcCh;
        ProbeSourceFormat(path, out srcRate, out srcBits, out srcBr, out srcCh);
        int outRate = srcRate > 0 ? srcRate : 44100;
        ActiveSampleRate = outRate;
        ActiveChannels = srcCh > 0 ? srcCh : 2;

        _mp = mp;
        _pendingSeekMs = -1;
        if (autoPlay)
        {
            RequestAudioFocus();
            try
            {
                mp.Start();
            }
            catch
            {
                try { mp.Release(); } catch { }
                _mp = null;
                throw;
            }
            _loaded = true;
            _playing = true;
            _paused = false;
        }
        else
        {
            _loaded = true;
            _playing = false;
            _paused = true;
        }

        onFormat(srcRate, srcBits, srcBr, outRate, ActiveChannels, ActiveGain);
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
        try { _mp?.Pause(); } catch { }
        _playing = false;
        _paused = true;
    }

    public void PlayOrResume()
    {
        var mp = _mp;
        if (mp == null) throw new InvalidOperationException("播放器尚未加载");

        RequestAudioFocus();
        mp.Start();
        _playing = true;
        _paused = false;
    }

    public void Stop()
    {
        AbandonAudioFocus();
        ReleasePlayer();
        _loaded = false;
        _playing = false;
        _paused = false;
        _pendingSeekMs = -1;
    }

    public void SeekMs(long ms)
    {
        if (_mp == null) return;
        long target = Math.Max(0, ms);
        _pendingSeekMs = target;
        try { _mp.SeekTo((int)Math.Min(int.MaxValue, target)); }
        catch { _pendingSeekMs = -1; }
    }

    public long GetPositionMs()
    {
        try
        {
            long pos = _mp?.CurrentPosition ?? 0;
            if (_pendingSeekMs >= 0)
            {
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

    private void RegisterNoisyReceiver()
    {
        if (_context == null) return;
        try
        {
            _noisyReceiver = new NoisyReceiver(this);
            var filter = new IntentFilter(AudioManager.ActionAudioBecomingNoisy);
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
            _audioManager.RequestAudioFocus(_focusListener, Stream.Music, AudioFocus.Gain);
        }
        catch
        {

        }
    }

    private void Duck(bool on)
    {
        try
        {
            if (_mp == null) return;
            float v = on ? Math.Min(_volume, 0.2f) : _volume;
            _mp.SetVolume(v, v);
        }
        catch { }
    }

    private void AbandonAudioFocus()
    {
        try
        {
            if (_audioManager != null && _focusListener != null)
                _audioManager.AbandonAudioFocus(_focusListener);
        }
        catch
        {

        }
        finally
        {
            _focusListener = null;
        }
    }

    private static bool IsContentUri(string? path) =>
        !string.IsNullOrEmpty(path)
        && path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase);

    private void OnCompletion(object? sender, EventArgs e)
    {
        _loaded = false;
        _playing = false;
        _paused = false;
        _pendingSeekMs = -1;
        PlaybackCompleted?.Invoke();
    }

    private void OnError(object? sender, MediaPlayer.ErrorEventArgs e)
    {
        _loaded = false;
        _playing = false;
        _paused = false;
        _pendingSeekMs = -1;
        PlaybackFailed?.Invoke("MediaPlayer 播放失败");
    }

    private void ReleasePlayer()
    {
        if (_mp == null) return;
        _pendingSeekMs = -1;
        try { _mp.Completion -= OnCompletion; } catch { }
        try { _mp.Error -= OnError; } catch { }
        try { _mp.Stop(); } catch { }
        try { _mp.Release(); } catch { }
        _mp = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterNoisyReceiver();
        AbandonAudioFocus();
        ReleasePlayer();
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
