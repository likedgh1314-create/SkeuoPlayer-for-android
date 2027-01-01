using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Media;
using Android.Util;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Android.Views;

namespace SkeuoPlayer.Android.Audio;

public static class LcdFormat
{
    public const int FrameMs = 25;
    public const int FramesPerSecond = 1000 / FrameMs;
    public const int Bands = LcdMonitorStage.BandCount;
    public const int HeaderSize = 24;
    public const int MaxFrames = FramesPerSecond * 60 * 30;
    public const int PeakWindowFrames = 32;
    public const float PeakDecayPerSecond = 0.34f;
    public const string Magic = "SKLCD2";
}

public sealed class LcdSidecar
{
    private readonly byte[] _frames;
    public string FilePath { get; }
    public int FrameCount { get; }
    public long DurationMs { get; }

    private LcdSidecar(string filePath, byte[] frames, int frameCount, long durationMs)
    {
        FilePath = filePath;
        _frames = frames;
        FrameCount = frameCount;
        DurationMs = durationMs;
    }

    public static LcdSidecar? Load(string filePath)
    {
        try
        {
            if (!File.Exists(filePath)) return null;
            byte[] raw = File.ReadAllBytes(filePath);
            if (raw.Length < LcdFormat.HeaderSize) return null;
            string magic = System.Text.Encoding.ASCII.GetString(raw, 0, 6);
            if (!string.Equals(magic, LcdFormat.Magic, StringComparison.Ordinal)) return null;
            int version = BitConverter.ToUInt16(raw, 6);
            int frameMs = raw[8];
            int bands = raw[9];
            int frameCount = BitConverter.ToInt32(raw, 10);
            long durationMs = BitConverter.ToInt32(raw, 14);
            if (version != 1 || frameMs != LcdFormat.FrameMs || bands != LcdFormat.Bands) return null;
            if (frameCount <= 0) return null;
            int payload = frameCount * bands;
            if (raw.Length < LcdFormat.HeaderSize + payload) return null;
            var frames = new byte[payload];
            Buffer.BlockCopy(raw, LcdFormat.HeaderSize, frames, 0, payload);
            return new LcdSidecar(filePath, frames, frameCount, durationMs);
        }
        catch
        {
            return null;
        }
    }

    public bool Fill(long positionMs, float[] levels, float[] peaks)
    {
        if (levels == null || peaks == null) return false;
        if (levels.Length < LcdFormat.Bands || peaks.Length < LcdFormat.Bands) return false;
        if (FrameCount <= 0) return false;
        int index = (int)(positionMs / LcdFormat.FrameMs);
        if (index < 0) index = 0;
        if (index >= FrameCount) index = FrameCount - 1;
        int baseOffset = index * LcdFormat.Bands;
        for (int b = 0; b < LcdFormat.Bands; b++)
        {
            float level = _frames[baseOffset + b] / 255f;
            levels[b] = level;
            int from = index - LcdFormat.PeakWindowFrames;
            if (from < 0) from = 0;
            float peak = level;
            for (int k = from; k <= index; k++)
            {
                float value = _frames[k * LcdFormat.Bands + b] / 255f;
                float elapsed = (index - k) * LcdFormat.FrameMs / 1000f;
                value -= elapsed * LcdFormat.PeakDecayPerSecond;
                if (value > peak) peak = value;
            }
            peaks[b] = peak < level ? level : peak;
        }
        return true;
    }
}

public sealed class LcdSidecarSampler : ILcdFrameSampler
{
    private const long RecheckMs = 2000;
    private readonly Func<TrackInfo?> _currentTrack;
    private TrackInfo? _cachedTrack;
    private LcdSidecar? _cachedReader;
    private long _cachedAtMs;

    public LcdSidecarSampler(Func<TrackInfo?> currentTrack) => _currentTrack = currentTrack;

    public bool Fill(long positionMs, float[] levels, float[] peaks)
    {
        var track = _currentTrack();
        if (track == null) return false;
        long now = global::Android.OS.SystemClock.ElapsedRealtime();
        if (!ReferenceEquals(track, _cachedTrack) || now - _cachedAtMs >= RecheckMs)
        {
            _cachedTrack = track;
            _cachedAtMs = now;
            _cachedReader = LcdSpectrumCache.TryGet(track);
            if (_cachedReader == null) LcdSpectrumCache.EnsureBuilt(track);
        }
        var sidecar = _cachedReader;
        if (sidecar == null) return false;
        return sidecar.Fill(positionMs, levels, peaks);
    }
}

public static class LcdSidecarBuilder
{
    private const string Tag = "SkeuoLcd";
    private const int LowBitrateSkip = 0;

    public static bool Build(Context context, TrackInfo track, CancellationToken ct)
    {
        if (context == null || track == null || string.IsNullOrWhiteSpace(track.FilePath)) return false;
        string cachePath = LcdSpectrumCache.PathFor(context, track);
        if (string.IsNullOrWhiteSpace(cachePath)) return false;
        MediaExtractor? extractor = null;
        MediaCodec? codec = null;
        var buffer = new MemoryStream(1 << 18);
        try
        {
            extractor = new MediaExtractor();
            if (IsContentUri(track.FilePath))
            {
                var uri = global::Android.Net.Uri.Parse(track.FilePath);
                if (uri == null) return false;
                extractor.SetDataSource(context, uri, null);
            }
            else
            {
                extractor.SetDataSource(track.FilePath);
            }
            MediaFormat? source = null;
            int trackIndex = -1;
            for (int i = 0; i < extractor.TrackCount; i++)
            {
                var fmt = extractor.GetTrackFormat(i);
                if (fmt == null) continue;
                string mime = fmt.GetString(MediaFormat.KeyMime) ?? string.Empty;
                if (!mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) continue;
                source = fmt;
                trackIndex = i;
                break;
            }
            if (source == null || trackIndex < 0) return false;
            extractor.SelectTrack(trackIndex);
            string codecMime = source.GetString(MediaFormat.KeyMime) ?? string.Empty;
            int sampleRate = source.ContainsKey(MediaFormat.KeySampleRate) ? source.GetInteger(MediaFormat.KeySampleRate) : 44100;
            int channels = source.ContainsKey(MediaFormat.KeyChannelCount) ? source.GetInteger(MediaFormat.KeyChannelCount) : 2;
            if (sampleRate <= 0) sampleRate = 44100;
            if (channels <= 0 || channels > 8) channels = 2;
            codec = MediaCodec.CreateDecoderByType(codecMime);
            if (codec == null) return false;
            codec.Configure(source, null, null, MediaCodecConfigFlags.None);
            codec.Start();

            buffer.Write(new byte[LcdFormat.HeaderSize], 0, LcdFormat.HeaderSize);

            var analyzer = new LcdSpectrumAnalyzer(sampleRate);
            int windowSamples = Math.Max(64, sampleRate * LcdFormat.FrameMs / 1000);
            short[] block = new short[windowSamples * channels];
            int blockFill = 0;
            int encodingBytes = 2;
            bool floatPcm = false;
            bool pcm8 = false;
            int frames = 0;

            bool inputEos = false;
            bool outputEos = false;
            var info = new MediaCodec.BufferInfo();

            while (!ct.IsCancellationRequested && !outputEos && frames < LcdFormat.MaxFrames)
            {
                if (!inputEos)
                {
                    int inputIndex = codec.DequeueInputBuffer(10_000);
                    if (inputIndex >= 0)
                    {
                        var input = codec.GetInputBuffer(inputIndex);
                        if (input != null)
                        {
                            input.Clear();
                            int size = extractor.ReadSampleData(input, 0);
                            if (size < 0)
                            {
                                codec.QueueInputBuffer(inputIndex, 0, 0, 0, MediaCodecBufferFlags.EndOfStream);
                                inputEos = true;
                            }
                            else
                            {
                                long sampleTime = extractor.SampleTime;
                                var flags = (MediaCodecBufferFlags)extractor.SampleFlags;
                                codec.QueueInputBuffer(inputIndex, 0, size, sampleTime, flags);
                                extractor.Advance();
                            }
                        }
                    }
                }

                int status = codec.DequeueOutputBuffer(info, 10_000);
                var state = (MediaCodecInfoState)status;
                if (state == MediaCodecInfoState.TryAgainLater) continue;
                if (state == MediaCodecInfoState.OutputFormatChanged)
                {
                    var outFormat = codec.OutputFormat;
                    if (outFormat != null)
                    {
                        int newRate = outFormat.ContainsKey(MediaFormat.KeySampleRate) ? outFormat.GetInteger(MediaFormat.KeySampleRate) : sampleRate;
                        int newChannels = outFormat.ContainsKey(MediaFormat.KeyChannelCount) ? outFormat.GetInteger(MediaFormat.KeyChannelCount) : channels;
                        bool changed = newRate != sampleRate || newChannels != channels;
                        sampleRate = newRate > 0 ? newRate : sampleRate;
                        channels = newChannels > 0 && newChannels <= 8 ? newChannels : channels;
                        encodingBytes = 2;
                        floatPcm = false;
                        pcm8 = false;
                        if (outFormat.ContainsKey(MediaFormat.KeyPcmEncoding))
                        {
                            int enc = outFormat.GetInteger(MediaFormat.KeyPcmEncoding);
                            if (enc == 4) { floatPcm = true; encodingBytes = 4; }
                            else if (enc == 3) { pcm8 = true; encodingBytes = 1; }
                        }
                        if (changed)
                        {
                            analyzer = new LcdSpectrumAnalyzer(sampleRate);
                            windowSamples = Math.Max(64, sampleRate * LcdFormat.FrameMs / 1000);
                            block = new short[windowSamples * channels];
                            blockFill = 0;
                        }
                    }
                    continue;
                }
                if (state == MediaCodecInfoState.OutputBuffersChanged) continue;

                var output = codec.GetOutputBuffer(status);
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
                            byte[]? bytes = null;
                            try
                            {
                                bytes = new byte[remaining];
                                output.Get(bytes, 0, remaining);
                            }
                            catch
                            {
                                bytes = null;
                            }
                            if (bytes != null)
                            {
                                int frameSamples = remaining / encodingBytes;
                                for (int i = 0; i < frameSamples; i++)
                                {
                                    short sample;
                                    if (floatPcm)
                                    {
                                        float value = BitConverter.ToSingle(bytes, i * 4);
                                        if (value > 1f) value = 1f;
                                        if (value < -1f) value = -1f;
                                        sample = (short)(value * 32767f);
                                    }
                                    else if (pcm8)
                                    {
                                        sample = (short)((bytes[i] - 128) << 8);
                                    }
                                    else
                                    {
                                        sample = BitConverter.ToInt16(bytes, i * 2);
                                    }
                                    block[blockFill++] = sample;
                                    if (blockFill < block.Length) continue;
                                    EmitFrame(buffer, analyzer, block, windowSamples, channels);
                                    frames++;
                                    blockFill = 0;
                                    if (frames >= LcdFormat.MaxFrames) break;
                                }
                            }
                        }
                    }
                }
                codec.ReleaseOutputBuffer(status, false);
                if (info.Flags.HasFlag(MediaCodecBufferFlags.EndOfStream)) outputEos = true;
            }

            if (ct.IsCancellationRequested) return false;
            if (frames <= 0) return false;

            long durationMs = frames * (long)LcdFormat.FrameMs;
            if (frames < LcdFormat.MaxFrames)
            {
                try
                {
                    if (source.ContainsKey(MediaFormat.KeyDuration))
                    {
                        long sourceDuration = source.GetLong(MediaFormat.KeyDuration) / 1000;
                        if (sourceDuration > 0) durationMs = sourceDuration;
                    }
                }
                catch { }
            }

            var header = new byte[LcdFormat.HeaderSize];
            var magic = System.Text.Encoding.ASCII.GetBytes(LcdFormat.Magic);
            Buffer.BlockCopy(magic, 0, header, 0, magic.Length);
            header[6] = 1;
            header[7] = 0;
            header[8] = (byte)LcdFormat.FrameMs;
            header[9] = (byte)LcdFormat.Bands;
            Buffer.BlockCopy(BitConverter.GetBytes(frames), 0, header, 10, 4);
            Buffer.BlockCopy(BitConverter.GetBytes((int)Math.Min(int.MaxValue, durationMs)), 0, header, 14, 4);

            string dir = Path.GetDirectoryName(cachePath) ?? string.Empty;
            if (dir.Length > 0) Directory.CreateDirectory(dir);
            string temp = cachePath + ".tmp";
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(header, 0, header.Length);
                buffer.Position = LcdFormat.HeaderSize;
                buffer.CopyTo(fs);
                fs.Flush();
            }
            if (File.Exists(cachePath)) File.Delete(cachePath);
            File.Move(temp, cachePath);
            Log.Info(Tag, $"built {Path.GetFileName(cachePath)} frames={frames} dur={durationMs}ms");
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn(Tag, "build failed: " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
        finally
        {
            try { codec?.Stop(); } catch { }
            try { codec?.Release(); } catch { }
            try { codec?.Dispose(); } catch { }
            try { extractor?.Release(); } catch { }
            try { extractor?.Dispose(); } catch { }
            try { buffer.Dispose(); } catch { }
        }
    }

    private static void EmitFrame(MemoryStream buffer, LcdSpectrumAnalyzer analyzer, short[] block, int windowSamples, int channels)
    {
        var bands = analyzer.Process(block, windowSamples, channels);
        for (int b = 0; b < LcdFormat.Bands; b++)
        {
            float value = bands[b];
            if (value < 0f) value = 0f;
            if (value > 1f) value = 1f;
            buffer.WriteByte((byte)(value * 255f));
        }
    }

    private static bool IsContentUri(string path) =>
        path.StartsWith("content://", StringComparison.OrdinalIgnoreCase);
}

public static class LcdSpectrumCache
{
    private const string Tag = "SkeuoLcd";
    private const long MaxCacheBytes = 120L * 1024 * 1024;
    private static readonly object Gate = new();
    private static readonly Dictionary<string, LcdSidecar?> Readers = new();
    private static readonly HashSet<string> Queued = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<TrackInfo> BuildQueue = new();
    private static Context? _context;
    private static bool _workerStarted;

    public static void Attach(Context context)
    {
        _context = context?.ApplicationContext ?? context;
        string dir = CacheDirectory(_context);
        try { if (dir.Length > 0) Directory.CreateDirectory(dir); } catch { }
    }

    public static string CacheDirectory(Context? context)
    {
        var ctx = context ?? _context;
        if (ctx == null) return string.Empty;
        try
        {
            var cache = ctx.CacheDir;
            if (cache == null) return string.Empty;
            return Path.Combine(cache.AbsolutePath, "lcd");
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string PathFor(Context? context, TrackInfo track)
    {
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return string.Empty;
        string dir = CacheDirectory(context);
        if (dir.Length == 0) return string.Empty;
        long size = track.FileSizeBytes;
        long stamp = 0;
        try
        {
            if (track.FilePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            {
                var ctx = context ?? _context;
                if (ctx != null) QueryContentStamp(ctx, track.FilePath, out size, out stamp);
            }
            else
            {
                var file = new Java.IO.File(track.FilePath);
                if (file.Exists())
                {
                    if (size <= 0) size = file.Length();
                    stamp = file.LastModified();
                }
            }
        }
        catch { }
        string key = track.FilePath + "|" + size + "|" + stamp;
        string hash = ShortHash(key);
        return Path.Combine(dir, hash + ".lcd");
    }

    public static LcdSidecar? TryGet(TrackInfo track)
    {
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return null;
        var ctx = _context;
        string path = PathFor(ctx, track);
        if (path.Length == 0) return null;
        lock (Gate)
        {
            if (Readers.TryGetValue(path, out var cached)) return cached;
        }
        if (!File.Exists(path)) return null;
        var sidecar = LcdSidecar.Load(path);
        if (sidecar == null)
        {
            try { File.Delete(path); } catch { }
            Enqueue(track, path);
        }
        lock (Gate)
        {
            if (Readers.Count >= 4) Readers.Clear();
            Readers[path] = sidecar;
        }
        return sidecar;
    }

    public static void EnsureBuilt(TrackInfo track)
    {
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
        var ctx = _context;
        if (ctx == null) return;
        string path = PathFor(ctx, track);
        if (path.Length == 0 || File.Exists(path)) return;
        Enqueue(track, path);
    }

    public static void PrecomputeLibrary(IReadOnlyList<TrackInfo> tracks)
    {
        if (tracks == null || _context == null) return;
        int limit = Math.Min(tracks.Count, 400);
        for (int i = 0; i < limit; i++)
        {
            var track = tracks[i];
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) continue;
            string path = PathFor(_context, track);
            if (path.Length == 0 || File.Exists(path)) continue;
            Enqueue(track, path);
        }
    }

    private static void Enqueue(TrackInfo track, string path)
    {
        lock (Gate)
        {
            if (!Queued.Add(path)) return;
            BuildQueue.Enqueue(track);
        }
        EnsureWorker();
    }

    private static void EnsureWorker()
    {
        lock (Gate)
        {
            if (_workerStarted) return;
            _workerStarted = true;
        }
        var thread = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal,
            Name = "SkeuoLcdCache"
        };
        thread.Start();
    }

    private static void WorkerLoop()
    {
        while (true)
        {
            TrackInfo? track = null;
            try
            {
                lock (Gate)
                {
                    if (BuildQueue.Count > 0) track = BuildQueue.Dequeue();
                }
                if (track == null)
                {
                    Thread.Sleep(1500);
                    continue;
                }
                bool foreground = MainActivity.Current != null;
                bool playing = PlaybackHost.Controller?.IsPlaying ?? false;
                if (!foreground && !playing)
                {
                    lock (Gate) Queued.Clear();
                    Thread.Sleep(2000);
                    continue;
                }
                var ctx = _context;
                if (ctx == null) continue;
                string path = PathFor(ctx, track);
                if (path.Length > 0 && File.Exists(path))
                {
                    lock (Gate) Queued.Remove(path);
                    continue;
                }
                LcdSidecarBuilder.Build(ctx, track, CancellationToken.None);
                lock (Gate) Queued.Remove(path);
                Prune(MaxCacheBytes);
                Thread.Sleep(300);
            }
            catch (Exception ex)
            {
                Log.Warn(Tag, "worker: " + ex.GetType().Name + ": " + ex.Message);
                Thread.Sleep(1000);
            }
        }
    }

    private static void Prune(long maxBytes)
    {
        try
        {
            string dir = CacheDirectory(_context);
            if (dir.Length == 0 || !Directory.Exists(dir)) return;
            var files = new DirectoryInfo(dir).GetFiles("*.lcd");
            long total = 0;
            foreach (var file in files) total += file.Length;
            if (total <= maxBytes) return;
            Array.Sort(files, (a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
            foreach (var file in files)
            {
                if (total <= maxBytes) break;
                total -= file.Length;
                try { file.Delete(); } catch { }
            }
        }
        catch { }
    }

    private static void QueryContentStamp(Context context, string path, out long size, out long stamp)
    {
        size = 0;
        stamp = 0;
        try
        {
            var uri = global::Android.Net.Uri.Parse(path);
            if (uri == null) return;
            using var cursor = context.ContentResolver?.Query(uri, new[] { "_size", "last_modified" }, null, null, null);
            if (cursor == null || !cursor.MoveToFirst()) return;
            int sizeIndex = cursor.GetColumnIndex("_size");
            if (sizeIndex >= 0) size = cursor.GetLong(sizeIndex);
            int stampIndex = cursor.GetColumnIndex("last_modified");
            if (stampIndex >= 0) stamp = cursor.GetLong(stampIndex);
        }
        catch { }
    }

    private static string ShortHash(string text)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text));
        var sb = new System.Text.StringBuilder(24);
        for (int i = 0; i < 12; i++) sb.Append(bytes[i].ToString("x2"));
        return sb.ToString();
    }
}
