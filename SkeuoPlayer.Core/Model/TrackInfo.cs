using System;
using System.IO;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Theme;
namespace SkeuoPlayer.Core.Model;
public class TrackInfo
{
    public string FilePath;
    public string FileName = string.Empty;
    public string Title, Artist, Album;
    public string Genre = string.Empty;
    public string AlbumArtist = string.Empty;
    public string Composer = string.Empty;
    public long FileSizeBytes;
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
        StripLeadingTrackPrefix(string.IsNullOrWhiteSpace(Title)
            ? Path.GetFileNameWithoutExtension(FilePath)
            : Title);
    private static readonly char[] PrefixSeparators = { '.', '-', '_', '、', '．', '·' };
    public static string StripLeadingTrackPrefix(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        string s = value.TrimStart();
        int i = 0;
        while (i < s.Length && char.IsDigit(s[i]) && i < 3) i++;
        if (i == 0 || i >= s.Length) return s;
        int k = i;
        while (k < s.Length && (s[k] == ' ' || s[k] == '\t')) k++;
        if (k >= s.Length || Array.IndexOf(PrefixSeparators, s[k]) < 0) return s;
        int j = k + 1;
        while (j < s.Length && (s[j] == ' ' || s[j] == '\t')) j++;
        return s.Substring(j).TrimStart();
    }
    public string DisplayArtist
    {
        get
        {
            string a = NormalizeField(Artist);
            if (a.IndexOf('�') >= 0 || IsPlaceholderArtist(a)) a = string.Empty;
            if (a.Length > 0) return a;
            string aa = NormalizeField(AlbumArtist);
            if (aa.IndexOf('�') >= 0 || IsPlaceholderArtist(aa)) aa = string.Empty;
            return aa.Length > 0 ? aa : I18n.UnknownArtist();
        }
    }
    private static bool IsPlaceholderArtist(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        switch (value.ToLowerInvariant())
        {
            case "unknown":
            case "unknown artist":
            case "unknown artist(s)":
            case "unknown artists":
            case "no artist":
            case "none":
            case "n/a":
            case "未知":
            case "未知艺术家":
            case "未命名":
            case "无名":
                return true;
            default:
                return false;
        }
    }
    public static string NormalizeField(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var sb = new System.Text.StringBuilder(value!.Length);
        bool prevSpace = false;
        foreach (char c in value!)
        {
            if (c == '\0') continue;
            if (c <= 0x1F || c == 0x7F) continue;
            bool space = c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '　';
            if (space)
            {
                if (!prevSpace && sb.Length > 0) sb.Append(' ');
                prevSpace = true;
            }
            else
            {
                sb.Append(c);
                prevSpace = false;
            }
        }
        return sb.ToString().Trim();
    }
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
