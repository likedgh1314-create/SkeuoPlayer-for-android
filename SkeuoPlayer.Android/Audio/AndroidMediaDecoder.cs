using System;
using System.Threading;
using Android.Media;
using Java.Nio;

namespace SkeuoPlayer.Android.Audio;

public sealed class AndroidMediaDecoder : IDisposable
{
    private const int EncodingPcm16Bit = 2;
    private const int EncodingPcmFloat = 4;

    private MediaExtractor? _extractor;
    private MediaCodec? _codec;
    private MediaFormat? _format;
    private bool _disposed, _inputEnded, _outputEnded;
    private short[] _pending = Array.Empty<short>();
    private int _readPos, _pendingCount, _encoding = EncodingPcm16Bit;

    public int SampleRate { get; private set; } = 44100;
    public int Channels { get; private set; } = 2;
    public int BitsPerSample { get; private set; } = 16;
    public int BitrateKbps { get; private set; }
    public long DurationMs { get; private set; }
    public string MimeType { get; private set; } = string.Empty;

    public void Open(string path)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(AndroidMediaDecoder));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("路径不能为空", nameof(path));
        Close();
        try
        {
            _extractor = new MediaExtractor();
            _extractor.SetDataSource(path);
            for (int i = 0; i < _extractor.TrackCount; i++)
            {
                var candidate = _extractor.GetTrackFormat(i);
                var mime = candidate.GetString(MediaFormat.KeyMime) ?? string.Empty;
                if (!mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) continue;
                _format = candidate;
                MimeType = mime;
                _extractor.SelectTrack(i);
                break;
            }
            if (_format == null) throw new InvalidOperationException("未找到音频轨");
            SampleRate = _format.ContainsKey(MediaFormat.KeySampleRate) ? _format.GetInteger(MediaFormat.KeySampleRate) : 44100;
            Channels = _format.ContainsKey(MediaFormat.KeyChannelCount) ? _format.GetInteger(MediaFormat.KeyChannelCount) : 2;
            if (Channels <= 0) throw new InvalidOperationException("声道数无效");
            BitrateKbps = _format.ContainsKey(MediaFormat.KeyBitRate) ? _format.GetInteger(MediaFormat.KeyBitRate) / 1000 : 0;
            DurationMs = _format.ContainsKey(MediaFormat.KeyDuration) ? _format.GetLong(MediaFormat.KeyDuration) / 1000 : 0;
            BitsPerSample = 16;
            _encoding = EncodingPcm16Bit;
            _codec = MediaCodec.CreateDecoderByType(MimeType);
            if (_codec == null) throw new InvalidOperationException("创建解码器失败");
            _codec.Configure(_format, null, null, MediaCodecConfigFlags.None);
            _codec.Start();
        }
        catch { Close(); throw; }
    }

    public int ReadNextPcmChunk(short[] dest, int frameCapacity, CancellationToken ct)
    {
        if (dest == null) throw new ArgumentNullException(nameof(dest));
        if (frameCapacity < 0) throw new ArgumentOutOfRangeException(nameof(frameCapacity));
        if (frameCapacity == 0 || ct.IsCancellationRequested || _codec == null || _extractor == null) return 0;
        if ((long)frameCapacity * Channels > dest.Length) throw new ArgumentException("输出数组容量不足", nameof(dest));
        int written = 0;
        var info = new MediaCodec.BufferInfo();
        while (written < frameCapacity && !ct.IsCancellationRequested)
        {
            if (_readPos < _pendingCount)
            {
                int n = Math.Min((_pendingCount - _readPos) / Channels, frameCapacity - written);
                Array.Copy(_pending, _readPos, dest, written * Channels, n * Channels);
                _readPos += n * Channels;
                written += n;
                if (_readPos == _pendingCount) _readPos = _pendingCount = 0;
                continue;
            }
            if (_outputEnded) break;
            if (!_inputEnded)
            {
                int inputIndex = _codec.DequeueInputBuffer(10000);
                if (inputIndex >= 0)
                {
                    var buffer = _codec.GetInputBuffer(inputIndex);
                    if (buffer == null) throw new InvalidOperationException("无法获取解码器输入缓冲区");
                    buffer.Clear();
                    int size = _extractor.ReadSampleData(buffer, 0);
                    if (size < 0)
                    {
                        _codec.QueueInputBuffer(inputIndex, 0, 0, 0, MediaCodecBufferFlags.EndOfStream);
                        _inputEnded = true;
                    }
                    else
                    {
                        _codec.QueueInputBuffer(inputIndex, 0, size, Math.Max(0, _extractor.SampleTime), MediaCodecBufferFlags.None);
                        _extractor.Advance();
                    }
                }
            }
            int outputIndex = _codec.DequeueOutputBuffer(info, 10000);
            if (outputIndex == (int)MediaCodecInfoState.OutputFormatChanged)
            {
                _format = _codec.OutputFormat;
                if (_format.ContainsKey(MediaFormat.KeySampleRate)) SampleRate = _format.GetInteger(MediaFormat.KeySampleRate);
                if (_format.ContainsKey(MediaFormat.KeyChannelCount)) Channels = _format.GetInteger(MediaFormat.KeyChannelCount);
                if (Channels <= 0) throw new InvalidOperationException("输出声道数无效");
                _encoding = _format.ContainsKey(MediaFormat.KeyPcmEncoding) ? _format.GetInteger(MediaFormat.KeyPcmEncoding) : EncodingPcm16Bit;
                if (_encoding != EncodingPcm16Bit && _encoding != EncodingPcmFloat)
                    throw new NotSupportedException("不支持的PCM编码: " + _encoding);
                BitsPerSample = _encoding == EncodingPcmFloat ? 32 : 16;
                if ((long)frameCapacity * Channels > dest.Length) throw new ArgumentException("声道数变化后输出数组容量不足", nameof(dest));
                continue;
            }
            if (outputIndex < 0) continue;
            try
            {
                var buffer = _codec.GetOutputBuffer(outputIndex);
                if (buffer != null && info.Size > 0)
                {
                    bool isFloat = _encoding == EncodingPcmFloat;
                    int bytesPerSample = isFloat ? 4 : 2;
                    if (info.Offset < 0 || (long)info.Offset + info.Size > buffer.Capacity() ||
                        info.Size % (bytesPerSample * Channels) != 0)
                        throw new InvalidOperationException("PCM输出缓冲区格式不正确");
                    buffer.Order(ByteOrder.LittleEndian);
                    int count = info.Size / bytesPerSample;
                    if (_pending.Length < count) _pending = new short[count];
                    for (int i = 0; i < count; i++)
                    {
                        int offset = info.Offset + i * bytesPerSample;
                        if (!isFloat) _pending[i] = buffer.GetShort(offset);
                        else
                        {
                            float v = buffer.GetFloat(offset);
                            if (float.IsNaN(v)) v = 0;
                            v = Math.Max(-1f, Math.Min(1f, v));
                            _pending[i] = (short)Math.Round(v * (v < 0 ? 32768f : 32767f));
                        }
                    }
                    _readPos = 0;
                    _pendingCount = count;
                }
                if ((info.Flags & MediaCodecBufferFlags.EndOfStream) != 0) _outputEnded = true;
            }
            finally { _codec.ReleaseOutputBuffer(outputIndex, false); }
        }
        return written;
    }

    public void SeekToMs(long ms)
    {
        if (_extractor == null || _codec == null) return;
        long us = ms <= 0 ? 0 : ms > long.MaxValue / 1000 ? long.MaxValue : ms * 1000;
        _extractor.SeekTo(us, MediaExtractorSeekTo.ClosestSync);
        _codec.Flush();
        ResetReadState();
    }

    private void ResetReadState()
    {
        _inputEnded = _outputEnded = false;
        _readPos = _pendingCount = 0;
    }

    public void Close()
    {
        try { _codec?.Stop(); } catch { }
        try { _codec?.Release(); } catch { }
        _codec = null;
        try { _extractor?.Release(); } catch { }
        _extractor = null;
        _format = null;
        ResetReadState();
        _encoding = EncodingPcm16Bit;
        SampleRate = 44100;
        Channels = 2;
        BitsPerSample = 16;
        BitrateKbps = 0;
        DurationMs = 0;
        MimeType = string.Empty;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Close();
    }
}