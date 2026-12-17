using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SkeuoPlayer.Android.Audio;

internal static class PlaylistExportStore
{
    private static readonly object SyncRoot = new object();

    private static string FilePath(string? dir) =>
        Path.Combine(dir ?? string.Empty, "SkeuoPlayer", "playlist_export_hashes.txt");

    public static string? GetHash(string? dir, string id)
    {
        if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(id)) return null;
        var map = Load(dir);
        return map.TryGetValue(id.Trim(), out string? hash) ? hash : null;
    }

    public static void SetHash(string? dir, string id, string hash)
    {
        if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(hash)) return;
        lock (SyncRoot)
        {
            var map = Load(dir);
            map[id.Trim()] = hash.Trim();
            Save(dir, map);
        }
    }

    public static void Remove(string? dir, string id)
    {
        if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(id)) return;
        lock (SyncRoot)
        {
            var map = Load(dir);
            if (map.Remove(id.Trim())) Save(dir, map);
        }
    }

    private static Dictionary<string, string> Load(string? dir)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string path = FilePath(dir);
            if (!File.Exists(path)) return map;
            foreach (string raw in File.ReadLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab >= line.Length - 1) continue;
                string id = line.Substring(0, tab).Trim();
                string hash = line.Substring(tab + 1).Trim();
                if (id.Length > 0 && hash.Length > 0) map[id] = hash;
            }
        }
        catch
        {
        }
        return map;
    }

    private static void Save(string? dir, Dictionary<string, string> map)
    {
        try
        {
            string path = FilePath(dir);
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);
            var sb = new StringBuilder();
            sb.Append("SKPLH1\n");
            foreach (var pair in map)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value)) continue;
                sb.Append(Clean(pair.Key)).Append('\t').Append(Clean(pair.Value)).Append('\n');
            }
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            File.Move(tmp, path, true);
        }
        catch
        {
        }
    }

    private static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value!.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }
}
