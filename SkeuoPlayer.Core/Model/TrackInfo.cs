using System.IO;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Core.Model;

public class TrackInfo
{
    public string FilePath;
    public string FileName = string.Empty;
    public string Title, Artist, Album;

    public byte[] CoverBytes;

    public int SampleRate;
    public int Channels;
    public int BitsPerSample;

    public int SourceSampleRate;
    public int SourceChannels;
    public int SourceBitsPerSample;

    public int SourceBitrateKbps;

    public bool IsOgg;

    public string SourceCodec = string.Empty;

    public long MediaStoreAlbumId;

    public int DurationMs;

    public int Year;

    public int DiscNumber;
    public int TrackNumber;

    public float AppliedGain = 1f;

    public bool IsHiRes => GradeResolver.Resolve(this) == TapeGrade.HiResMetallic;

    public string Extension => Path.GetExtension(FilePath ?? "").ToLowerInvariant();

    public string DisplayTitle =>
        string.IsNullOrWhiteSpace(Title) ? Path.GetFileNameWithoutExtension(FilePath) : Title;

    public string DisplayArtist =>
        string.IsNullOrWhiteSpace(Artist) ? I18n.UnknownArtist() : Artist;

    public string DisplayDuration
    {
        get
        {
            if (DurationMs <= 0) return "--:--";
            long totalSec = DurationMs / 1000;
            return $"{totalSec / 60:00}:{totalSec % 60:00}";
        }
    }

    public string SpecLine
    {
        get
        {
            var parts = new System.Collections.Generic.List<string>();
            int rate = SourceSampleRate > 0 ? SourceSampleRate : SampleRate;
            int bits = SourceBitsPerSample > 0 ? SourceBitsPerSample : BitsPerSample;
            if (rate > 0) parts.Add(rate % 1000 == 0 ? $"{rate / 1000}kHz" : $"{rate / 1000.0:0.#}kHz");
            if (bits > 0) parts.Add($"{bits}bit");
            if (SourceBitrateKbps > 0) parts.Add($"{SourceBitrateKbps}kbps");
            if (parts.Count == 0) return Extension.TrimStart('.').ToUpperInvariant();
            return string.Join(" / ", parts);
        }
    }

    public void DisposeCover()
    {
        CoverBytes = null;
    }
}
