using System;
using Android.Content;
using Android.Media;
using Uri = global::Android.Net.Uri;
namespace SkeuoPlayer.Android.Audio;
internal static class AudioFormatUtils
{
    private const string MediaExtractorFmt = "android.media.mediaextractor.fmt";
    private const string KeyMime = "mime";
    private const string KeyAacProfile = "aac-profile";
    private const string KeyPcmEncoding = "pcm-encoding";
    private const string MimeMpeg = "audio/mpeg";
    private const string MimeMp4aLatm = "audio/mp4a-latm";
    private const string MimeRaw = "audio/raw";
    private const string Mime3gpp = "audio/3gpp";
    private const string ExtractorMpeg4 = "mpeg4extractor";
    private const string ExtractorMp3 = "mp3extractor";
    private const string ExtractorFlac = "flacextractor";
    private const string ExtractorWav = "wavextractor";
    private const string ExtractorAmr = "amrextractor";
    private const string ExtractorMidi = "midiextractor";
    public const string CodecMp3 = "mp3";
    public const string CodecAac = "aac";
    public const string CodecPcm = "pcm";
    public const string CodecFlac = "flac";
    public const string CodecAmr = "amr-nb";
    public const string CodecMidi = "midi";
    public static string DetectFormat(Context? ctx, string? pathOrUri)
    {
        if (string.IsNullOrWhiteSpace(pathOrUri)) return string.Empty;
        MediaExtractor? extractor = null;
        try
        {
            extractor = new MediaExtractor();
            if (!SetDataSource(extractor, ctx, pathOrUri!)) return string.Empty;
            int trackCount = extractor.TrackCount;
            for (int i = 0; i < trackCount; i++)
            {
                MediaFormat? format = null;
                try { format = extractor.GetTrackFormat(i); } catch { }
                if (format == null) continue;
                string mime = string.Empty;
                try { mime = format.GetString(KeyMime) ?? string.Empty; } catch { }
                if (string.IsNullOrEmpty(mime)) continue;
                string extractorName = string.Empty;
                try
                {
                    var metrics = extractor.Metrics;
                    if (metrics != null) extractorName = metrics.GetString(MediaExtractorFmt) ?? string.Empty;
                }
                catch { }
                string lowerExtractor = extractorName.ToLowerInvariant();
                if (string.Equals(mime, MimeMpeg, StringComparison.OrdinalIgnoreCase))
                {
                    if (lowerExtractor.Length == 0)
                        return CodecMp3;
                    if (lowerExtractor.Contains(ExtractorMpeg4, StringComparison.Ordinal) ||
                        lowerExtractor.Contains(ExtractorMp3, StringComparison.Ordinal))
                        return CodecMp3;
                    continue;
                }
                if (string.Equals(mime, MimeMp4aLatm, StringComparison.OrdinalIgnoreCase))
                {
                    if (format.ContainsKey(KeyAacProfile))
                    {
                        try
                        {
                            int profile = format.GetInteger(KeyAacProfile);
                            if (profile == 2 || profile == 5 || profile == 29 || profile == 39)
                                return CodecAac;
                        }
                        catch { }
                    }
                    continue;
                }
                if (string.Equals(mime, MimeRaw, StringComparison.OrdinalIgnoreCase))
                {
                    if (lowerExtractor.Contains(ExtractorWav, StringComparison.Ordinal) && format.ContainsKey(KeyPcmEncoding))
                    {
                        try
                        {
                            if (format.GetInteger(KeyPcmEncoding) == 2) return CodecPcm;
                        }
                        catch { }
                    }
                    if (lowerExtractor.Contains(ExtractorFlac, StringComparison.Ordinal))
                        return CodecFlac;
                    string rawSub = mime.Substring(mime.IndexOf('/') + 1).ToUpperInvariant();
                    return rawSub;
                }
                if (string.Equals(mime, Mime3gpp, StringComparison.OrdinalIgnoreCase) &&
                    lowerExtractor.Contains(ExtractorAmr, StringComparison.Ordinal))
                    return CodecAmr;
                if (lowerExtractor.Contains(ExtractorMidi, StringComparison.Ordinal))
                    return CodecMidi;
                int slash = mime.IndexOf('/');
                return slash >= 0 && slash + 1 < mime.Length
                    ? mime.Substring(slash + 1).ToUpperInvariant()
                    : mime.ToUpperInvariant();
            }
            return string.Empty;
        }
        catch
        {
            return string.Empty;
        }
        finally
        {
            try { extractor?.Release(); } catch { }
            try { extractor?.Dispose(); } catch { }
        }
    }
    private static bool SetDataSource(MediaExtractor extractor, Context? ctx, string pathOrUri)
    {
        if (pathOrUri.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            if (ctx == null) return false;
            var uri = Uri.Parse(pathOrUri);
            if (uri == null) return false;
            extractor.SetDataSource(ctx, uri, null);
            return true;
        }
        extractor.SetDataSource(pathOrUri);
        return true;
    }
}
