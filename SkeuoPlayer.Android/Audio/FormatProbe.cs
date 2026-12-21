using System;
using System.IO;
using System.Text;
using Android.Content;
using Android.Media;
using SkeuoPlayer.Core.Model;
using Uri = global::Android.Net.Uri;
using Stream = System.IO.Stream;
using Encoding = System.Text.Encoding;
namespace SkeuoPlayer.Android.Audio;
internal static class FormatProbe
{
    public static void Fill(Context? ctx, TrackInfo track)
    {
        if (track == null || string.IsNullOrEmpty(track.FilePath)) return;
        bool headerOk = TryFillFromHeader(ctx, track);
        if (headerOk && track.SourceSampleRate > 0 && track.SourceBitsPerSample > 0
            && track.SourceChannels > 0 && track.DurationMs > 0 && track.Year > 0
            && !string.IsNullOrEmpty(track.SourceCodec))
        {
            if (track.SourceBitrateKbps <= 0)
            {
                if (track.FileSizeBytes > 0)
                {
                    long est = track.FileSizeBytes * 8 / Math.Max(1, track.DurationMs);
                    if (est > 0 && est < 100000) track.SourceBitrateKbps = (int)est;
                }
                else if (IsLosslessExtension(track.FilePath))
                {
                    long kbps = (long)track.SourceSampleRate * track.SourceBitsPerSample * track.SourceChannels / 1000;
                    if (kbps > 0 && kbps < 100000) track.SourceBitrateKbps = (int)kbps;
                }
            }
            return;
        }
        MediaExtractor? extractor = null;
        try
        {
            extractor = new MediaExtractor();
            if (track.FilePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase) && ctx != null)
            {
                var uri = Uri.Parse(track.FilePath);
                if (uri == null) return;
                extractor.SetDataSource(ctx, uri, null);
            }
            else
            {
                extractor.SetDataSource(track.FilePath);
            }
            int trackCount = extractor.TrackCount;
            for (int i = 0; i < trackCount; i++)
            {
                var fmt = extractor.GetTrackFormat(i);
                if (fmt == null) continue;
                string mime = fmt.GetString(MediaFormat.KeyMime) ?? string.Empty;
                if (!mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.IsNullOrEmpty(track.SourceCodec)) track.SourceCodec = mime;
                if (fmt.ContainsKey(MediaFormat.KeyBitRate))
                {
                    int bps = fmt.GetInteger(MediaFormat.KeyBitRate);
                    if (bps > 0) track.SourceBitrateKbps = bps / 1000;
                }
                if (fmt.ContainsKey(MediaFormat.KeySampleRate) && track.SourceSampleRate <= 0)
                    track.SourceSampleRate = fmt.GetInteger(MediaFormat.KeySampleRate);
                if (fmt.ContainsKey(MediaFormat.KeyChannelCount) && track.SourceChannels <= 0)
                    track.SourceChannels = fmt.GetInteger(MediaFormat.KeyChannelCount);
                if (fmt.ContainsKey("bits-per-sample") && track.SourceBitsPerSample <= 0)
                    track.SourceBitsPerSample = fmt.GetInteger("bits-per-sample");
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
        if (track.SourceBitrateKbps <= 0 && track.SourceSampleRate > 0
            && track.SourceBitsPerSample > 0 && track.SourceChannels > 0
            && IsLosslessExtension(track.FilePath))
        {
            long kbps = (long)track.SourceSampleRate * track.SourceBitsPerSample * track.SourceChannels / 1000;
            if (kbps > 0 && kbps < 100000) track.SourceBitrateKbps = (int)kbps;
        }
        if (track.SourceSampleRate <= 0 || track.DurationMs <= 0 || track.Year <= 0)
            FillFromMetadata(ctx, track);
        if (track.IsOgg && track.SourceBitrateKbps <= 0 && track.DurationMs > 0)
        {
            long size = TryGetFileSize(ctx, track.FilePath);
            if (size > 0)
            {
                long kbps = size * 8 / Math.Max(1, track.DurationMs);
                if (kbps > 0 && kbps < int.MaxValue) track.SourceBitrateKbps = (int)kbps;
            }
        }
    }
    private static long TryGetFileSize(Context? ctx, string path)
    {
        if (string.IsNullOrEmpty(path)) return 0;
        try
        {
            if (path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            {
                if (ctx?.ContentResolver == null) return 0;
                var uri = Uri.Parse(path);
                if (uri == null) return 0;
                using var afd = ctx.ContentResolver.OpenAssetFileDescriptor(uri, "r");
                if (afd != null && afd.Length > 0) return afd.Length;
                return 0;
            }
            return new FileInfo(path).Length;
        }
        catch
        {
            return 0;
        }
    }
    private static bool IsLosslessExtension(string path)
    {
        string ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
        switch (ext)
        {
            case ".flac": case ".wav": case ".aiff": case ".aif":
            case ".ape": case ".alac": case ".dsf": case ".dff":
            case ".wv": case ".tta": case ".tak":
                return true;
            default:
                return false;
        }
    }
    private static bool TryFillFromHeader(Context? ctx, TrackInfo track)
    {
        byte[] head = new byte[4096];
        int read;
        try
        {
            Stream? stream = OpenReadStream(ctx, track.FilePath);
            if (stream == null) return false;
            read = 0;
            using (stream)
            {
                while (read < head.Length)
                {
                    int n = stream.Read(head, read, head.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
        }
        catch
        {
            return false;
        }
        if (read < 26) return false;
        if (head[0] == (byte)'f' && head[1] == (byte)'L' && head[2] == (byte)'a' && head[3] == (byte)'C')
        {
            if ((head[4] & 0x7F) != 0) return false;
            int sampleRate = (head[18] << 12) | (head[19] << 4) | (head[20] >> 4);
            int channels = ((head[20] >> 1) & 0x07) + 1;
            int bits = (((head[20] & 0x01) << 4) | (head[21] >> 4)) + 1;
            long totalSamples = ((long)(head[21] & 0x0F) << 32)
                              | ((long)head[22] << 24) | ((long)head[23] << 16)
                              | ((long)head[24] << 8) | head[25];
            if (sampleRate > 0 && sampleRate <= 768000) track.SourceSampleRate = sampleRate;
            if (bits >= 4 && bits <= 64) track.SourceBitsPerSample = bits;
            if (channels >= 1 && channels <= 16) track.SourceChannels = channels;
            if (track.DurationMs <= 0 && sampleRate > 0 && totalSamples > 0)
            {
                long ms = totalSamples * 1000L / sampleRate;
                if (ms > 0 && ms < int.MaxValue) track.DurationMs = (int)ms;
            }
            return true;
        }
        if (read >= 44
            && head[0] == (byte)'R' && head[1] == (byte)'I' && head[2] == (byte)'F' && head[3] == (byte)'F'
            && head[8] == (byte)'W' && head[9] == (byte)'A' && head[10] == (byte)'V' && head[11] == (byte)'E')
        {
            int pos = 12;
            int byteRate = 0;
            while (pos + 8 <= read)
            {
                string id = Encoding.ASCII.GetString(head, pos, 4);
                int size = BitConverter.ToInt32(head, pos + 4);
                if (size < 0) break;
                if (id == "fmt " && pos + 24 <= read)
                {
                    int channels = BitConverter.ToInt16(head, pos + 10);
                    int sampleRate = BitConverter.ToInt32(head, pos + 12);
                    byteRate = BitConverter.ToInt32(head, pos + 16);
                    int bits = BitConverter.ToInt16(head, pos + 22);
                    if (sampleRate > 0 && sampleRate <= 768000) track.SourceSampleRate = sampleRate;
                    if (bits > 0 && bits <= 64) track.SourceBitsPerSample = bits;
                    if (channels > 0 && channels <= 16) track.SourceChannels = channels;
                }
                else if (id == "data")
                {
                    if (track.DurationMs <= 0 && byteRate > 0 && size > 0)
                    {
                        long ms = (long)size * 1000L / byteRate;
                        if (ms > 0 && ms < int.MaxValue) track.DurationMs = (int)ms;
                    }
                    break;
                }
                pos += 8 + size + (size & 1);
            }
            return track.SourceSampleRate > 0;
        }
        return false;
    }
    private static Stream? OpenReadStream(Context? ctx, string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            if (ctx?.ContentResolver == null) return null;
            var uri = Uri.Parse(path);
            if (uri == null) return null;
            return ctx.ContentResolver.OpenInputStream(uri);
        }
        return File.OpenRead(path);
    }
    private static void FillFromMetadata(Context? ctx, TrackInfo track)
    {
        if (track == null || string.IsNullOrEmpty(track.FilePath)) return;
        global::Android.Media.MediaMetadataRetriever? retriever = null;
        try
        {
            retriever = new global::Android.Media.MediaMetadataRetriever();
            if (track.FilePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase) && ctx != null)
            {
                var uri = Uri.Parse(track.FilePath);
                if (uri == null) return;
                retriever.SetDataSource(ctx, uri);
            }
            else
            {
                retriever.SetDataSource(track.FilePath);
            }
            if (track.SourceSampleRate <= 0)
            {
                string? rate = SafeExtract(retriever, 38);
                if (int.TryParse(rate, out int sr) && sr > 0)
                    track.SourceSampleRate = sr;
            }
            if (track.DurationMs <= 0)
            {
                string? dur = retriever.ExtractMetadata(MetadataKey.Duration);
                if (int.TryParse(dur, out int ms) && ms > 0)
                    track.DurationMs = ms;
            }
            if (track.Year <= 0)
            {
                string? year = retriever.ExtractMetadata(MetadataKey.Year);
                if (int.TryParse(year, out int y) && y >= 1900 && y <= 2999)
                    track.Year = y;
            }
        }
        catch
        {
        }
        finally
        {
            try { retriever?.Release(); } catch { }
        }
    }
    private static string? SafeExtract(global::Android.Media.MediaMetadataRetriever retriever, int keyCode)
    {
        try
        {
            return retriever.ExtractMetadata(keyCode);
        }
        catch
        {
            return null;
        }
    }
}
