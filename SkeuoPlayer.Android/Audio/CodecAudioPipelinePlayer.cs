using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Media;
using Java.Nio;
using SkeuoPlayer.Core.Abstractions;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Logic;
using Uri = Android.Net.Uri;
namespace SkeuoPlayer.Android.Audio;
internal sealed class CodecAudioPipelinePlayer : IAudioPlayer
{
    private const int QueueCapacity = 8;
    private const int BlockBytes = 32 * 1024;
    private sealed class Session
    {
        public readonly object Sync = new();
        public CancellationTokenSource Cts = new();
        public MediaExtractor? Extractor;
        public MediaCodec? Codec;
        public AudioTrack? Track;
        public MediaFormat? SourceFormat;
        public Thread? DecodeThread;
        public Thread? WriteThread;
        public readonly ConcurrentQueue<byte[]> Queue = new();
        public SemaphoreSlim Slots = new(QueueCapacity, QueueCapacity);
        public SemaphoreSlim Data = new(0, int.MaxValue);
        public readonly ManualResetEventSlim TrackReady = new(false);
        public readonly ManualResetEventSlim PauseGate = new(true);
        public volatile bool Loaded;
        public volatile bool Playing;
        public volatile bool Paused;
        public volatile bool Failed;
        public volatile bool DecoderEos;
        public volatile bool TrackBuilt;
        public volatile bool FinishSignaled;
        public int CleanupStarted;
        public int SampleRate = 44100;
        public int Channels = 2;
        public int BitsPerSample = 16;
        public int EncodingBytes = 2;
        public int SrcRate;
        public int SrcBits;
        public int SrcKbps;
        public bool RawPcm;
        public FormatAppliedCallback? FormatCallback;
        public bool FormatReported;
        public int AudioSessionId;
        public long DurationMs;
        public long WrittenBytes;
        public long SeekBaseMs;
        public float Volume = 0.85f;
    }
    private readonly Context? _context;
    private readonly object _sync = new();
    private Session? _session;
    private string? _path;
    private AudioNormalizer? _normalizer;
    private AudioEffectPipeline? _pipeline;
    private FormatAppliedCallback? _formatCallback;
    private bool _desiredPlay;
    private bool _seeking;
    private long _pendingSeekMs;
    private long _durationMs;
    private long _generation;
    private float _volume = 0.85f;
    private volatile bool _disposed;
    public CodecAudioPipelinePlayer(Context? context)
    {
        _context = context;
    }
    public bool IsLoaded
    {
        get
        {
            lock (_sync)
            {
                if (_disposed) return false;
                if (_seeking) return true;
                var s = _session;
                return s != null && s.Loaded && !s.Failed;
            }
        }
    }
    public bool IsPlaying
    {
        get
        {
            lock (_sync)
            {
                if (_disposed) return false;
                if (_seeking) return _desiredPlay;
                var s = _session;
                return s != null && s.Playing && !s.Failed;
            }
        }
    }
    public bool IsPaused
    {
        get
        {
            lock (_sync)
            {
                if (_disposed) return false;
                if (_seeking) return !_desiredPlay;
                var s = _session;
                return s != null && s.Paused && !s.Failed;
            }
        }
    }
    public long TotalDurationMs
    {
        get
        {
            lock (_sync)
            {
                if (_seeking) return _durationMs;
                return _session?.DurationMs ?? 0;
            }
        }
    }
    public float Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Max(0f, Math.Min(1f, value));
            lock (_sync)
            {
                var s = _session;
                if (s == null) return;
                lock (s.Sync)
                {
                    s.Volume = _volume;
                    if (s.CleanupStarted == 0)
                    {
                        try { s.Track?.SetVolume(_volume); } catch { }
                    }
                }
            }
        }
    }
    public int ActiveSampleRate
    {
        get { lock (_sync) { return _session?.SampleRate ?? 44100; } }
    }
    public int ActiveChannels
    {
        get { lock (_sync) { return _session?.Channels ?? 2; } }
    }
    public int ActiveBitsPerSample
    {
        get { lock (_sync) { return _session?.BitsPerSample ?? 16; } }
    }
    public int ActiveAudioSessionId
    {
        get { lock (_sync) { return _session?.AudioSessionId ?? 0; } }
    }
    public float ActiveGain => 1f;
    public bool HasWrittenAudio
    {
        get
        {
            lock (_sync)
            {
                var s = _session;
                return s != null && Interlocked.Read(ref s.WrittenBytes) > 0;
            }
        }
    }
    public bool IsTrackBuilt
    {
        get
        {
            lock (_sync)
            {
                var s = _session;
                return s != null && s.TrackBuilt;
            }
        }
    }
    public event Action? PlaybackCompleted;
    public event Action<string>? PlaybackFailed;
    public event Action<string> GaplessAdvanced { add { } remove { } }
    public void SetNextTrack(string nextPath)
    {
    }
    public void StartStream(string path, AudioNormalizer normalizer, FormatAppliedCallback onFormat, AudioEffectPipeline pipeline, bool autoPlay = true)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Empty audio path", nameof(path));
        Session? old;
        long gen;
        lock (_sync)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CodecAudioPipelinePlayer));
            old = _session;
            _session = null;
            gen = ++_generation;
            _path = path;
            _normalizer = normalizer;
            _pipeline = pipeline;
            _formatCallback = onFormat;
            _desiredPlay = autoPlay;
            _seeking = false;
            _pendingSeekMs = 0;
            _durationMs = 0;
        }
        if (old != null) BeginCleanup(old);
        Session? created = null;
        try
        {
            created = CreateSession(path, 0, autoPlay, onFormat);
            lock (_sync)
            {
                if (_disposed || gen != _generation)
                    throw new OperationCanceledException();
                _session = created;
                _durationMs = created.DurationMs;
            }
            created = null;
        }
        finally
        {
            if (created != null)
            {
                created.Cts.Cancel();
                BeginCleanup(created);
            }
        }
    }
    private Session CreateSession(string path, long startMs, bool autoPlay, FormatAppliedCallback? onFormat)
    {
        var s = new Session { Volume = _volume };
        s.SeekBaseMs = startMs;
        try
        {
            OpenExtractor(s, path, startMs);
            var mime = s.SourceFormat!.GetString(MediaFormat.KeyMime) ?? string.Empty;
            var codec = MediaCodec.CreateDecoderByType(mime);
            if (codec == null) throw new InvalidOperationException("Unsupported audio codec");
            s.Codec = codec;
            codec.Configure(s.SourceFormat, null, null, MediaCodecConfigFlags.None);
            codec.Start();
            s.DurationMs = ReadDurationMs(s.SourceFormat);
            s.Loaded = true;
            s.Playing = autoPlay;
            s.Paused = !autoPlay;
            if (!autoPlay) s.PauseGate.Reset();
            s.FormatCallback = onFormat;
            StartWorkers(s);
            return s;
        }
        catch
        {
            try { s.Cts.Cancel(); } catch { }
            BeginCleanup(s);
            throw;
        }
    }
    private void StartWorkers(Session s)
    {
        var ct = s.Cts.Token;
        var decode = new Thread(() => DecodeLoop(s, ct))
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
            Name = "SkeuoDecode"
        };
        var write = new Thread(() => WriteLoop(s, ct))
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
            Name = "SkeuoAudioWrite"
        };
        s.DecodeThread = decode;
        s.WriteThread = write;
        decode.Start();
        write.Start();
    }
    private void OpenExtractor(Session s, string path, long startMs)
    {
        var extractor = new MediaExtractor();
        s.Extractor = extractor;
        if (IsContentUri(path) && _context != null)
        {
            var uri = Uri.Parse(path);
            if (uri == null) throw new InvalidOperationException("Cannot parse audio Uri");
            extractor.SetDataSource(_context, uri, null);
        }
        else
        {
            extractor.SetDataSource(path);
        }
        for (int i = 0; i < extractor.TrackCount; i++)
        {
            var fmt = extractor.GetTrackFormat(i);
            if (fmt == null) continue;
            var trackMime = fmt.GetString(MediaFormat.KeyMime) ?? string.Empty;
            if (!trackMime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) continue;
            s.SourceFormat = fmt;
            extractor.SelectTrack(i);
            if (fmt.ContainsKey(MediaFormat.KeySampleRate)) s.SrcRate = fmt.GetInteger(MediaFormat.KeySampleRate);
            if (fmt.ContainsKey(MediaFormat.KeyChannelCount)) s.Channels = fmt.GetInteger(MediaFormat.KeyChannelCount);
            if (fmt.ContainsKey(MediaFormat.KeyBitRate)) s.SrcKbps = fmt.GetInteger(MediaFormat.KeyBitRate) / 1000;
            if (fmt.ContainsKey("bits-per-sample")) s.SrcBits = fmt.GetInteger("bits-per-sample");
            s.RawPcm = trackMime.IndexOf("pcm", StringComparison.OrdinalIgnoreCase) >= 0
                || trackMime.IndexOf("raw", StringComparison.OrdinalIgnoreCase) >= 0
                || trackMime.IndexOf("l16", StringComparison.OrdinalIgnoreCase) >= 0;
            if (s.RawPcm && (s.SrcBits == 18 || s.SrcBits == 24 || s.SrcBits == 32))
                throw new InvalidOperationException("High-bit PCM is handled by MediaPlayer fallback");
            s.SampleRate = s.SrcRate > 0 ? s.SrcRate : 44100;
            s.Channels = s.Channels > 0 ? s.Channels : 2;
            if (startMs > 0)
            {
                try { extractor.SeekTo(startMs * 1000, MediaExtractorSeekTo.ClosestSync); }
                catch { }
            }
            return;
        }
        throw new InvalidOperationException("No audio track found");
    }
    private static long ReadDurationMs(MediaFormat? format)
    {
        try
        {
            if (format != null && format.ContainsKey(MediaFormat.KeyDuration))
                return format.GetLong(MediaFormat.KeyDuration) / 1000;
        }
        catch { }
        return 0;
    }
    private void DecodeLoop(Session s, CancellationToken ct)
    {
        string stage = "init";
        try
        {
            bool inputEos = false;
            bool outputEos = false;
            var codec = s.Codec!;
            var extractor = s.Extractor!;
            while (!ct.IsCancellationRequested && !outputEos)
            {
                if (!inputEos)
                {
                    stage = "dequeue-input";
                    int inputIndex = codec.DequeueInputBuffer(10_000);
                    if (inputIndex >= 0)
                    {
                        stage = "get-input-buffer";
                        var input = codec.GetInputBuffer(inputIndex);
                        if (input != null)
                        {
                            input.Clear();
                            stage = "read-sample";
                            int size = extractor.ReadSampleData(input, 0);
                            if (size < 0)
                            {
                                stage = "queue-eos";
                                codec.QueueInputBuffer(inputIndex, 0, 0, 0, MediaCodecBufferFlags.EndOfStream);
                                inputEos = true;
                            }
                            else
                            {
                                stage = "queue-input";
                                long sampleTime = extractor.SampleTime;
                                var flags = (MediaCodecBufferFlags)extractor.SampleFlags;
                                codec.QueueInputBuffer(inputIndex, 0, size, sampleTime, flags);
                                extractor.Advance();
                            }
                        }
                    }
                }
                stage = "dequeue-output";
                var info = new MediaCodec.BufferInfo();
                int status = codec.DequeueOutputBuffer(info, 10_000);
                var state = (MediaCodecInfoState)status;
                if (state == MediaCodecInfoState.TryAgainLater) continue;
                if (state == MediaCodecInfoState.OutputFormatChanged)
                {
                    stage = "build-track";
                    BuildTrack(s, codec.OutputFormat);
                    continue;
                }
                if (state == MediaCodecInfoState.OutputBuffersChanged) continue;
                stage = "get-output-buffer";
                var output = codec.GetOutputBuffer(status);
                byte[]? block = null;
                if (output != null && info.Size > 0)
                {
                    output.Clear();
                    int limit = info.Offset + info.Size;
                    if (limit > output.Capacity()) limit = output.Capacity();
                    if (info.Offset < limit)
                    {
                        output.Position(info.Offset);
                        output.Limit(limit);
                        int remaining = output.Remaining();
                        if (remaining > 0)
                        {
                            block = new byte[remaining];
                            output.Get(block!, 0, remaining);
                        }
                    }
                }
                stage = "release-output";
                codec.ReleaseOutputBuffer(status, false);
                if (block != null) EnqueueBlock(s, block, ct);
                if (info.Flags.HasFlag(MediaCodecBufferFlags.EndOfStream)) outputEos = true;
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            Fail(s, "decode@" + stage + ": " + Describe(ex));
            return;
        }
        s.DecoderEos = true;
        try { s.Data.Release(); } catch { }
    }
    internal static string Describe(Exception ex)
    {
        var sb = new System.Text.StringBuilder();
        var e = ex;
        int depth = 0;
        while (e != null && depth < 3)
        {
            if (depth > 0) sb.Append(" <- ");
            sb.Append(e.GetType().FullName).Append(": ").Append(e.Message ?? "(no message)");
            if (e is Java.Lang.Throwable jt)
            {
                try
                {
                    var cause = jt.Cause;
                    if (cause != null)
                        sb.Append(" [cause ").Append(cause.GetType().FullName).Append(": ")
                          .Append(cause.Message ?? "(no message)").Append(']');
                }
                catch { }
            }
            e = e.InnerException;
            depth++;
        }
        try
        {
            string? st = ex.StackTrace;
            if (!string.IsNullOrEmpty(st))
            {
                var lines = st!.Split('\n');
                int take = Math.Min(lines.Length, 4);
                sb.Append(" |");
                for (int i = 0; i < take; i++) sb.Append(' ').Append(lines[i].Trim());
            }
        }
        catch { }
        return sb.ToString();
    }
    private void WriteLoop(Session s, CancellationToken ct)
    {
        string stage = "wait-track";
        try
        {
            bool trackReady = false;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    if (s.TrackReady.Wait(200, ct)) { trackReady = true; break; }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                if (s.Failed) return;
            }
            if (!trackReady) return;
            long prebufferBytes = Math.Max(BlockBytes, s.SampleRate * s.Channels * s.EncodingBytes / 4);
            long pendingCap = Math.Max(prebufferBytes * 4, 256 * 1024);
            var pending = new List<byte[]>();
            long pendingBytes = 0;
            bool playing = false;
            while (!ct.IsCancellationRequested)
            {
                bool gateOpen;
                try { gateOpen = s.PauseGate.Wait(Timeout.Infinite, ct); }
                catch (ObjectDisposedException) { return; }
                if (!gateOpen)
                {
                    if (ct.IsCancellationRequested) return;
                    continue;
                }
                if (!TryDequeueBlock(s, out var block, ct))
                {
                    if (s.DecoderEos) break;
                    continue;
                }
                pending.Add(block);
                pendingBytes += block.Length;
                bool oversize = pendingBytes >= pendingCap;
                if (!playing && pendingBytes < prebufferBytes && !oversize && !s.DecoderEos) continue;
                AudioTrack? track;
                lock (s.Sync) { track = s.Track; }
                if (track == null) break;
                stage = "play";
                track.Play();
                playing = true;
                foreach (var buffered in pending)
                {
                    stage = "write";
                    WriteBlock(s, track, buffered, ct);
                    if (ct.IsCancellationRequested) return;
                }
                pending.Clear();
                pendingBytes = 0;
            }
            if (!ct.IsCancellationRequested) FinishPlayback(s);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Fail(s, "write@" + stage + ": " + Describe(ex));
        }
    }
    private void WriteBlock(Session s, AudioTrack track, byte[] block, CancellationToken ct)
    {
        if (block.Length == 0) return;
        int encodingBytes = s.EncodingBytes;
        if (encodingBytes == 2)
        {
            int sampleCount = block.Length / 2;
            var samples = new short[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = BitConverter.ToInt16(block, i * 2);
            }
            int offset = 0;
            while (offset < sampleCount && !ct.IsCancellationRequested)
            {
                int writtenSamples = track.Write(samples, offset, sampleCount - offset, WriteMode.Blocking);
                if (writtenSamples < 0) throw new InvalidOperationException("AudioTrack write failed");
                if (writtenSamples == 0) break;
                offset += writtenSamples;
                Interlocked.Add(ref s.WrittenBytes, writtenSamples * 2L);
            }
        }
        else if (encodingBytes == 4)
        {
            int sampleCount = block.Length / 4;
            var samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = BitConverter.ToSingle(block, i * 4);
            }
            int offset = 0;
            while (offset < sampleCount && !ct.IsCancellationRequested)
            {
                int writtenSamples = track.Write(samples, offset, sampleCount - offset, WriteMode.Blocking);
                if (writtenSamples < 0) throw new InvalidOperationException("AudioTrack write failed");
                if (writtenSamples == 0) break;
                offset += writtenSamples;
                Interlocked.Add(ref s.WrittenBytes, writtenSamples * 4L);
            }
        }
        else
        {
            int offset = 0;
            while (offset < block.Length && !ct.IsCancellationRequested)
            {
                int writtenBytes = track.Write(block, offset, block.Length - offset, WriteMode.Blocking);
                if (writtenBytes < 0) throw new InvalidOperationException("AudioTrack write failed");
                if (writtenBytes == 0) break;
                offset += writtenBytes;
                Interlocked.Add(ref s.WrittenBytes, writtenBytes);
            }
        }
    }
    private void BuildTrack(Session s, MediaFormat format)
    {
        lock (s.Sync)
        {
            if (s.TrackBuilt) return;
            if (s.Cts.IsCancellationRequested) return;
            s.SampleRate = format.ContainsKey(MediaFormat.KeySampleRate) ? format.GetInteger(MediaFormat.KeySampleRate) : 44100;
            s.Channels = format.ContainsKey(MediaFormat.KeyChannelCount) ? format.GetInteger(MediaFormat.KeyChannelCount) : 2;
            if (s.SampleRate <= 0 || s.Channels <= 0 || s.Channels > 8)
                throw new InvalidOperationException($"Bad output format rate={s.SampleRate} ch={s.Channels}; fallback to MediaPlayer");
            var encoding = Encoding.Pcm16bit;
            if (format.ContainsKey(MediaFormat.KeyPcmEncoding))
                encoding = (Encoding)format.GetInteger(MediaFormat.KeyPcmEncoding);
            if (encoding != Encoding.Pcm16bit && encoding != Encoding.Pcm8bit && encoding != Encoding.PcmFloat)
                throw new InvalidOperationException($"Unsupported PCM encoding {encoding} in custom pipeline; fallback to MediaPlayer");
            s.EncodingBytes = encoding == Encoding.Pcm16bit ? 2 : encoding == Encoding.Pcm8bit ? 1 : 4;
            s.BitsPerSample = encoding == Encoding.Pcm16bit ? 16 : encoding == Encoding.Pcm8bit ? 8 : 32;
            ChannelOut channelMask;
            if (s.Channels == 1) channelMask = ChannelOut.Mono;
            else if (s.Channels == 2) channelMask = ChannelOut.Stereo;
            else throw new InvalidOperationException($"Multichannel output {s.Channels}ch is handled by MediaPlayer fallback");
            int minBuffer = AudioTrack.GetMinBufferSize(s.SampleRate, channelMask, encoding);
            int safeBuffer = Math.Max(minBuffer > 0 ? minBuffer * 2 : 0, s.SampleRate * s.Channels * s.EncodingBytes / 2);
            var attrs = new AudioAttributes.Builder()
                .SetUsage(AudioUsageKind.Media)
                .SetContentType(AudioContentType.Music)
                .Build();
            var audioFormat = new AudioFormat.Builder()
                .SetSampleRate(s.SampleRate)
                .SetChannelMask(channelMask)
                .SetEncoding(encoding)
                .Build();
            var track = new AudioTrack(attrs, audioFormat, safeBuffer, AudioTrackMode.Stream, 0);
            if (track.State != AudioTrackState.Initialized)
            {
                try { track.Release(); } catch { }
                throw new InvalidOperationException($"AudioTrack init failed (rate={s.SampleRate} ch={s.Channels} enc={encoding} minBuf={minBuffer} buf={safeBuffer})");
            }
            s.Track = track;
            s.AudioSessionId = track.AudioSessionId;
            try { track.SetVolume(s.Volume); } catch { }
            s.TrackBuilt = true;
            AppLog.Info("Codec", $"track built rate={s.SampleRate} ch={s.Channels} enc={encoding} buf={safeBuffer}");
            if (!s.FormatReported)
            {
                s.FormatReported = true;
                var cb = s.FormatCallback;
                if (cb != null)
                {
                    try { cb(s.SrcRate, s.SrcBits, s.SrcKbps, s.SampleRate, s.Channels, 1f); } catch { }
                }
            }
            s.TrackReady.Set();
        }
    }
    private static long WrittenPositionMs(Session s)
    {
        int rate = s.SampleRate;
        int ch = s.Channels;
        int bytes = s.EncodingBytes;
        if (rate <= 0 || ch <= 0 || bytes <= 0) return 0;
        return Interlocked.Read(ref s.WrittenBytes) * 1000L / (rate * ch * bytes);
    }
    private static void EnqueueBlock(Session s, byte[] block, CancellationToken ct)
    {
        s.Slots.Wait(ct);
        s.Queue.Enqueue(block);
        try { s.Data.Release(); } catch { }
    }
    private static bool TryDequeueBlock(Session s, out byte[] block, CancellationToken ct)
    {
        if (!s.Data.Wait(100, ct)) { block = Array.Empty<byte>(); return false; }
        if (!s.Queue.TryDequeue(out block!)) return false;
        if (s.Slots.CurrentCount < QueueCapacity)
        {
            try { s.Slots.Release(); } catch { }
        }
        return true;
    }
    private bool IsCurrent(Session s)
    {
        lock (_sync) { return ReferenceEquals(_session, s); }
    }
    private void FinishPlayback(Session s)
    {
        lock (s.Sync)
        {
            if (s.FinishSignaled || s.Failed) return;
            s.FinishSignaled = true;
            s.Loaded = false;
            s.Playing = false;
            s.Paused = false;
        }
        if (!IsCurrent(s))
        {
            BeginCleanup(s);
            return;
        }
        _desiredPlay = false;
        try { PlaybackCompleted?.Invoke(); } catch { }
        BeginCleanup(s);
    }
    public void Pause()
    {
        Session? s;
        lock (_sync)
        {
            if (_disposed) return;
            _desiredPlay = false;
            if (_seeking) return;
            s = _session;
            if (s == null) return;
            lock (s.Sync)
            {
                if (s.CleanupStarted != 0) return;
                s.Playing = false;
                s.Paused = true;
                try { s.Track?.Pause(); } catch { }
            }
            s.PauseGate.Reset();
        }
    }
    public void PlayOrResume()
    {
        Session? s;
        lock (_sync)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CodecAudioPipelinePlayer));
            _desiredPlay = true;
            if (_seeking) return;
            s = _session;
            if (s == null || !s.Loaded) throw new InvalidOperationException("Player is not loaded");
            lock (s.Sync)
            {
                if (s.CleanupStarted != 0) throw new ObjectDisposedException(nameof(CodecAudioPipelinePlayer));
                s.Playing = true;
                s.Paused = false;
                if (s.TrackBuilt)
                {
                    try { s.Track?.Play(); } catch { }
                }
            }
            s.PauseGate.Set();
        }
    }
    public void Stop()
    {
        Session? old;
        lock (_sync)
        {
            old = _session;
            _session = null;
            _generation++;
            _seeking = false;
            _desiredPlay = false;
            _pendingSeekMs = 0;
        }
        if (old != null) BeginCleanup(old);
    }
    public void SeekMs(long ms)
    {
        long target = Math.Max(0, ms);
        string? path;
        FormatAppliedCallback? cb;
        long gen;
        Session? old;
        bool desired;
        lock (_sync)
        {
            if (_disposed || _path == null) return;
            var cur = _session;
            if (cur == null && !_seeking) return;
            path = _path;
            cb = _formatCallback;
            old = _session;
            _session = null;
            gen = ++_generation;
            _seeking = true;
            _pendingSeekMs = target;
            desired = _desiredPlay;
        }
        if (old != null) BeginCleanup(old);
        Task.Run(() =>
        {
            Session? created = null;
            try
            {
                created = CreateSession(path, target, desired, cb);
                lock (_sync)
                {
                    if (_disposed || gen != _generation)
                    {
                        created.Cts.Cancel();
                        BeginCleanup(created);
                        return;
                    }
                    _session = created;
                    _seeking = false;
                    _pendingSeekMs = target;
                    _durationMs = created.DurationMs;
                    created = null;
                }
            }
            catch (Exception ex)
            {
                lock (_sync)
                {
                    if (gen == _generation) _seeking = false;
                }
                try { PlaybackFailed?.Invoke("seek: " + Describe(ex)); } catch { }
            }
            finally
            {
                if (created != null)
                {
                    created.Cts.Cancel();
                    BeginCleanup(created);
                }
            }
        });
    }
    public long GetPositionMs()
    {
        Session? s;
        lock (_sync)
        {
            if (_seeking) return _pendingSeekMs;
            s = _session;
        }
        if (s == null) return 0;
        return s.SeekBaseMs + WrittenPositionMs(s);
    }
    private void Fail(Session s, string message)
    {
        lock (s.Sync)
        {
            if (s.Failed) return;
            s.Failed = true;
            s.Loaded = false;
            s.Playing = false;
            s.Paused = false;
        }
        BeginCleanup(s);
        if (!IsCurrent(s)) return;
        AppLog.Error("Codec", message);
        try { PlaybackFailed?.Invoke(message); } catch { }
    }
    private void BeginCleanup(Session s)
    {
        if (Interlocked.Exchange(ref s.CleanupStarted, 1) != 0) return;
        try { s.Cts.Cancel(); } catch { }
        AudioTrack? track;
        lock (s.Sync) { track = s.Track; }
        if (track != null)
        {
            try { track.Pause(); } catch { }
            try { track.Flush(); } catch { }
        }
        try { s.PauseGate.Set(); } catch { }
        try { s.TrackReady.Set(); } catch { }
        Task.Run(() => CleanupSession(s));
    }
    private static void CleanupSession(Session s)
    {
        var decode = s.DecodeThread;
        var write = s.WriteThread;
        var current = Thread.CurrentThread;
        if (decode != null && decode.IsAlive && decode != current) decode.Join(2000);
        if (write != null && write.IsAlive && write != current)
        {
            try { s.Track?.Flush(); } catch { }
            write.Join(2000);
        }
        bool threadsAlive = (decode != null && decode.IsAlive) || (write != null && write.IsAlive);
        if (threadsAlive)
            AppLog.Warn("Codec", $"cleanup thread still alive after 2s: decode={decode?.IsAlive} write={write?.IsAlive}");
        while (s.Queue.TryDequeue(out _)) { }
        try { int outstanding = QueueCapacity - s.Slots.CurrentCount; if (outstanding > 0) s.Slots.Release(outstanding); } catch { }
        lock (s.Sync)
        {
            try { s.Track?.Stop(); } catch { }
            try { s.Track?.Flush(); } catch { }
            try { s.Track?.Release(); } catch { }
            s.Track = null;
            try { s.Codec?.Stop(); } catch { }
            try { s.Codec?.Release(); } catch { }
            s.Codec = null;
            try { s.Extractor?.Release(); } catch { }
            s.Extractor = null;
        }
        try { s.Slots.Dispose(); } catch { }
        try { s.Data.Dispose(); } catch { }
        try { s.TrackReady.Dispose(); } catch { }
        try { s.PauseGate.Dispose(); } catch { }
        try { s.Cts.Dispose(); } catch { }
    }
    private static bool IsContentUri(string? path) =>
        !string.IsNullOrEmpty(path) && path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase);
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Session? old;
        lock (_sync)
        {
            old = _session;
            _session = null;
            _generation++;
            _seeking = false;
        }
        if (old != null) BeginCleanup(old);
    }
}
