using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Android.Audio;

internal static class LibraryCache
{
    private const string Header = "SKLIB5";
    private const char FieldSep = '\t';
    private const int MaxCoverBytes = 24000;
    private static readonly object SaveLock = new object();

    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);

    private static string CachePath(string dir) => Path.Combine(dir, "SkeuoPlayer", "library.cache");

    public static List<TrackInfo> Load(string? dir)
    {
        var list = new List<TrackInfo>();
        if (string.IsNullOrWhiteSpace(dir)) return list;

        string path = CachePath(dir!);
        if (!File.Exists(path)) return list;

        try
        {
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length < 2 || !string.Equals(lines[0].Trim(), Header, StringComparison.Ordinal))
                return list;

            for (int i = 2; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                string[] f = line.Split(FieldSep);
                if (f.Length < 11) continue;

                string filePath = f[0];
                if (string.IsNullOrWhiteSpace(filePath)) continue;

                var track = new TrackInfo
                {
                    FilePath = filePath,
                    Title = f[1],
                    Artist = f[2],
                    Album = f[3],
                    DurationMs = ParseInt(f[4]),
                    Year = ParseInt(f[5]),
                    SourceSampleRate = ParseInt(f[6]),
                    SourceBitsPerSample = ParseInt(f[7]),
                    SourceBitrateKbps = ParseInt(f[8]),
                    SourceChannels = ParseInt(f[9]),
                    SourceCodec = f.Length > 11 ? f[11] : string.Empty,
                    MediaStoreAlbumId = f.Length > 12 ? ParseLong(f[12]) : 0,
                    IsOgg = f.Length > 13 && f[13] == "1",
                    FileName = f.Length > 14 ? f[14] : string.Empty,
                    DiscNumber = f.Length > 15 ? Math.Max(1, ParseInt(f[15])) : 1,
                    TrackNumber = f.Length > 16 ? Math.Max(0, ParseInt(f[16])) : 0
                };
                if (string.IsNullOrWhiteSpace(track.FileName) &&
                    !filePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
                    track.FileName = Path.GetFileName(filePath) ?? string.Empty;

                track.SampleRate = track.SourceSampleRate;
                track.BitsPerSample = track.SourceBitsPerSample;
                track.Channels = track.SourceChannels > 0 ? track.SourceChannels : 2;

                if (f[10].Length > 0)
                {
                    try { track.CoverBytes = Convert.FromBase64String(f[10]); }
                    catch { track.CoverBytes = null; }
                }

                list.Add(track);
            }
        }
        catch
        {
            return new List<TrackInfo>();
        }

        return list;
    }

    public static void Save(string? dir, IList<TrackInfo> tracks)
    {
        if (string.IsNullOrWhiteSpace(dir) || tracks == null) return;

        lock (SaveLock)
        {
            try
            {
                string path = CachePath(dir!);
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                    Directory.CreateDirectory(folder);

                var coverText = new Dictionary<string, string>(StringComparer.Ordinal);

                var sb = new StringBuilder(tracks.Count * 96 + 64);
                sb.Append(Header).Append('\n');
                sb.Append(DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');

                foreach (var t in tracks)
                {
                    if (t == null || string.IsNullOrWhiteSpace(t.FilePath)) continue;

                    string cover = string.Empty;
                    var bytes = t.CoverBytes;
                    if (bytes != null && bytes.Length > 0 && bytes.Length <= MaxCoverBytes)
                    {
                        string key = bytes.Length.ToString(CultureInfo.InvariantCulture) + ":"
                            + Convert.ToBase64String(bytes, 0, Math.Min(64, bytes.Length));
                        if (!coverText.TryGetValue(key, out string b64))
                        {
                            b64 = Convert.ToBase64String(bytes);
                            coverText[key] = b64;
                        }
                        cover = b64;
                    }

                    sb.Append(Clean(t.FilePath)).Append(FieldSep)
                      .Append(Clean(t.Title)).Append(FieldSep)
                      .Append(Clean(t.Artist)).Append(FieldSep)
                      .Append(Clean(t.Album)).Append(FieldSep)
                      .Append(t.DurationMs.ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(t.Year.ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(t.SourceSampleRate.ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(t.SourceBitsPerSample.ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(t.SourceBitrateKbps.ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(t.SourceChannels.ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(cover).Append(FieldSep)
                      .Append(Clean(t.SourceCodec)).Append(FieldSep)
                      .Append(t.MediaStoreAlbumId.ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(t.IsOgg ? "1" : "0").Append(FieldSep)
                      .Append(Clean(t.FileName)).Append(FieldSep)
                      .Append((t.DiscNumber > 0 ? t.DiscNumber : 1).ToString(CultureInfo.InvariantCulture)).Append(FieldSep)
                      .Append(Math.Max(0, t.TrackNumber).ToString(CultureInfo.InvariantCulture)).Append('\n');
                }

                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                File.Move(tmp, path, true);
            }
            catch
            {

            }
        }
    }

    public static bool IsStale(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return true;
        try
        {
            string path = CachePath(dir!);
            if (!File.Exists(path)) return true;

            string second = File.ReadLines(path, Encoding.UTF8).Skip(1).FirstOrDefault() ?? string.Empty;
            if (!long.TryParse(second.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
                return true;

            var written = new DateTime(ticks, DateTimeKind.Utc);
            return DateTime.UtcNow - written > MaxAge;
        }
        catch
        {
            return true;
        }
    }

    public static void Invalidate(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return;
        lock (SaveLock)
        {
            try
            {
                string path = CachePath(dir!);
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }

    private static long ParseLong(string s)
    {
        return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0;
    }

    private static int ParseInt(string s)
    {
        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
    }

    private static string Clean(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s!.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }
}
