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

        TryFillFromHeader(ctx, track);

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

        if (read < 24) return false;

        if (head[0] == (byte)'f' && head[1] == (byte)'L' && head[2] == (byte)'a' && head[3] == (byte)'C')
        {

            int sampleRate = (head[16] << 12) | (head[17] << 4) | (head[18] >> 4);
            int channels = ((head[18] >> 1) & 0x07) + 1;
            int bits = (((head[18] & 0x01) << 4) | (head[19] >> 4)) + 1;
            long totalSamples = ((long)(head[19] & 0x0F) << 32)
                              | ((long)head[20] << 24) | ((long)head[21] << 16)
                              | ((long)head[22] << 8) | head[23];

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
                string? rate = ReadMeta(retriever, MetaKeySampleRate, "android.samplerate");
                if (int.TryParse(rate, out int sr) && sr > 0)
                    track.SourceSampleRate = sr;
            }

            if (track.DurationMs <= 0)
            {
                string? dur = ReadMeta(retriever, MetaKeyDuration, "android.duration");
                if (int.TryParse(dur, out int ms) && ms > 0)
                    track.DurationMs = ms;
            }

            if (track.Year <= 0)
            {
                string? year = ReadMeta(retriever, MetaKeyYear, "android.year");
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

    private const int MetaKeyYear = 6;
    private const int MetaKeyDuration = 9;
    private const int MetaKeySampleRate = 38;

    private static string? ReadMeta(global::Android.Media.MediaMetadataRetriever retriever,
                                    int keyCode, string keyName)
    {
        try
        {
            foreach (var mi in retriever.GetType().GetMethods())
            {
                if (mi.Name != "ExtractMetadata") continue;
                var ps = mi.GetParameters();
                if (ps.Length != 1) continue;

                var pt = ps[0].ParameterType;
                object arg;
                if (pt == typeof(string)) arg = keyName;
                else if (pt.IsEnum) arg = Enum.ToObject(pt, keyCode);
                else if (pt == typeof(int)) arg = keyCode;
                else continue;

                return mi.Invoke(retriever, new[] { arg }) as string;
            }
        }
        catch
        {

        }
        return null;
    }
}
