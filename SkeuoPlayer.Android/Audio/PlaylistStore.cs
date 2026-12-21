using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Android.Audio;
internal static class PlaylistStore
{
    private const string Header = "SKPLS1";
    private const char Sep = '\t';
    private static readonly object SaveLock = new object();
    private static string FilePath(string? dir) => Path.Combine(dir, "SkeuoPlayer", "playlists.txt");
    public static List<CustomPlaylist> Load(string? dir)
    {
        var result = new List<CustomPlaylist>();
        if (string.IsNullOrWhiteSpace(dir)) return result;
        string path = FilePath(dir!);
        if (!File.Exists(path)) return result;
        try
        {
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length < 2 || !string.Equals(lines[0].Trim(), Header, StringComparison.Ordinal))
                return result;
            CustomPlaylist? current = null;
            for (int i = 2; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] f = line.Split(Sep);
                if (f.Length < 2) continue;
                if (f[0] == "P")
                {
                    if (f.Length < 4) continue;
                    current = new CustomPlaylist
                    {
                        Id = f[1],
                        Name = f[3],
                        CreatedUtcTicks = long.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks) ? ticks : DateTime.UtcNow.Ticks
                    };
                    result.Add(current);
                    continue;
                }
                if (f[0] == "T" && current != null && f.Length > 1 && !string.IsNullOrWhiteSpace(f[1]))
                {
                    current.Paths.Add(f[1]);
                    long ticks = f.Length >= 3 && long.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long v)
                        ? v : 0;
                    current.AddedTimes[f[1]] = ticks;
                }
            }
        }
        catch
        {
            return new List<CustomPlaylist>();
        }
        return result;
    }
    public static void Save(string? dir, IList<CustomPlaylist> playlists)
    {
        if (string.IsNullOrWhiteSpace(dir)) return;
        lock (SaveLock)
        {
            try
            {
                string path = FilePath(dir!);
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                    Directory.CreateDirectory(folder);
                var sb = new StringBuilder();
                sb.Append(Header).Append('\n');
                sb.Append(DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
                foreach (var pl in playlists)
                {
                    if (pl == null || string.IsNullOrWhiteSpace(pl.Id)) continue;
                    sb.Append("P").Append(Sep)
                      .Append(pl.Id).Append(Sep)
                      .Append(pl.CreatedUtcTicks.ToString(CultureInfo.InvariantCulture)).Append(Sep)
                      .Append(Clean(pl.Name)).Append('\n');
                    foreach (var p in pl.Paths)
                    {
                        if (string.IsNullOrWhiteSpace(p)) continue;
                        pl.AddedTimes.TryGetValue(p, out long ticks);
                        sb.Append("T").Append(Sep).Append(Clean(p)).Append(Sep)
                          .Append(ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
                    }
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
    public static string NewId() => Guid.NewGuid().ToString("N");
    private static string Clean(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s!.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }
}
