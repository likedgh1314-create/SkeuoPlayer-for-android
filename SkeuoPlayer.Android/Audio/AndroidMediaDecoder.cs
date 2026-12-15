using System;
using System.Threading;
using Android.Media;
using Java.Nio;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Android.Audio;

public sealed class AndroidMediaDecoder : IDisposable
{
    private MediaExtractor? _extractor;
    private MediaCodec? _codec;
    private MediaFormat? _format;
    private bool _disposed;

    public int SampleRate { get; private set; } = 44100;
    public int Channels { get; private set; } = 2;
    public int BitsPerSample { get; private set; } = 16;
    public int BitrateKbps { get; private set; }
    public long DurationMs { get; private set; }
    public string MimeType { get; private set; } = string.Empty;

    public void Open(string path)
    {
        Close();

        _extractor = new MediaExtractor();
        _extractor.SetDataSource(path);

        int trackCount = _extractor.TrackCount;
        for (int i = 0; i < trackCount; i++)
        {
            var candidate = _extractor.GetTrackFormat(i);
            string mime = candidate.GetString(MediaFormat.KeyMime) ?? string.Empty;
            if (mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            {
                _format = candidate;
                _extractor.SelectTrack(i);
                MimeType = mime;
                break;
            }
        }

        if (_format == null)
            throw new InvalidOperationException("未找到音频轨");

        SampleRate = _format.ContainsKey(MediaFormat.KeySampleRate)
            ? _format.GetInteger(MediaFormat.KeySampleRate) : 44100;
        Channels = _format.ContainsKey(MediaFormat.KeyChannelCount)
            ? _format.GetInteger(MediaFormat.KeyChannelCount) : 2;
        if (_format.ContainsKey(MediaFormat.KeyBitRate))
            BitrateKbps = _format.GetInteger(MediaFormat.KeyBitRate) / 1000;
        if (_format.ContainsKey(MediaFormat.KeyDuration))
            DurationMs = _format.GetLong(MediaFormat.KeyDuration) / 1000;

        _codec = MediaCodec.CreateDecoderByType(MimeType);
        _codec.Configure(_format, null, null, MediaCodecConfigFlags.None);
        _codec.Start();
    }

    public int ReadNextPcmChunk(short[] dest, int frameCapacity, CancellationToken ct)
    {
        if (_codec == null || _extractor == null) return 0;

        int framesWritten = 0;
        var info = new MediaCodec.BufferInfo();

        while (framesWritten < frameCapacity && !ct.IsCancellationRequested)
        {
            int inIndex = _codec.DequeueInputBuffer(10000);
            if (inIndex >= 0)
            {
                var inBuf = _codec.GetInputBuffer(inIndex);
                if (inBuf != null)
                {
                    inBuf.Clear();
                    int read = _extractor.ReadSampleData(inBuf, 0);
                    if (read < 0)
                    {
                        _codec.QueueInputBuffer(inIndex, 0, 0, 0, MediaCodecBufferFlags.EndOfStream);
                    }
                    else
                    {
                        long pts = _extractor.SampleTime;
                        _codec.QueueInputBuffer(inIndex, 0, read, pts, MediaCodecBufferFlags.None);
                        _extractor.Advance();
                    }
                }
            }

            int outIndex = _codec.DequeueOutputBuffer(info, 10000);
            if (outIndex == (int)MediaCodecInfoState.OutputFormatChanged)
            {
                _format = _codec.OutputFormat;
                if (_format.ContainsKey(MediaFormat.KeySampleRate))
                    SampleRate = _format.GetInteger(MediaFormat.KeySampleRate);
                if (_format.ContainsKey(MediaFormat.KeyChannelCount))
                    Channels = _format.GetInteger(MediaFormat.KeyChannelCount);
                continue;
            }
            if (outIndex < 0) continue;

            var outBuf = _codec.GetOutputBuffer(outIndex);
            if (outBuf != null && info.Size > 0)
            {
                outBuf.Order(ByteOrder.LittleEndian);

                int baseOffset = info.Offset;
                outBuf.Position(baseOffset);
                outBuf.Limit(baseOffset + info.Size);
                int bytesAvailable = outBuf.Remaining();
                int bytes = Math.Min(info.Size, bytesAvailable);
                int frames = bytes / 2 / Math.Max(1, Channels);
                int copy = Math.Min(frames, frameCapacity - framesWritten);

                for (int f = 0; f < copy; f++)
                {
                    for (int c = 0; c < Channels; c++)
                    {
                        int shortIndex = baseOffset + ((f * Channels + c) * 2);
                        dest[(framesWritten + f) * Channels + c] = outBuf.GetShort(shortIndex);
                    }
                }
                framesWritten += copy;
            }
            _codec.ReleaseOutputBuffer(outIndex, false);

            if ((info.Flags & MediaCodecBufferFlags.EndOfStream) != 0) break;
        }

        return framesWritten;
    }

    public void SeekToMs(long ms)
    {
        if (_extractor == null) return;

        _extractor.SeekTo(ms * 1000, MediaExtractorSeekTo.ClosestSync);
    }

    public void Close()
    {
        try { _codec?.Stop(); } catch { }
        try { _codec?.Release(); } catch { }
        _codec = null;
        try { _extractor?.Release(); } catch { }
        _extractor = null;
        _format = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Close();
    }
}
