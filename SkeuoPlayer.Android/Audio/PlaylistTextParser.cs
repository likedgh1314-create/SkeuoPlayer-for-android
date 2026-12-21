using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Android.Audio;
public static class PlaylistTextParser
{
    public static List<PlaylistDocumentTrack> ParseCommon(string text, out string playlistName)
    {
        playlistName = string.Empty;
        var result = new List<PlaylistDocumentTrack>();
        if (string.IsNullOrWhiteSpace(text)) return result;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        bool pls = text.Contains("[playlist]", StringComparison.OrdinalIgnoreCase);
        var plsTitles = new Dictionary<int, string>();
        var plsLengths = new Dictionary<int, int>();
        if (pls)
        {
            foreach (var raw in lines)
            {
                var line = raw?.Trim() ?? string.Empty;
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                if (key.StartsWith("File", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(ExtractIndex(key, "File"), out int n) && val.Length > 0)
                    {
                        result.Add(new PlaylistDocumentTrack { FileName = val });
                    }
                }
                else if (key.StartsWith("Title", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(ExtractIndex(key, "Title"), out int n)) plsTitles[n] = val;
                }
                else if (key.StartsWith("Length", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(ExtractIndex(key, "Length"), out int idx) && int.TryParse(val, out int sec))
                        plsLengths[idx] = sec;
                }
                else if (key.Equals("Name", StringComparison.OrdinalIgnoreCase))
                {
                    playlistName = val;
                }
            }
            for (int i = 0; i < result.Count; i++)
            {
                if (plsTitles.TryGetValue(i + 1, out string title))
                {
                    SplitTitleArtist(title, out string t, out string a);
                    result[i].Title = t;
                    result[i].Artist = a;
                }
                if (plsLengths.TryGetValue(i + 1, out int sec) && sec > 0)
                    result[i].DurationMs = sec * 1000;
            }
            return result;
        }
        string pendingTitle = string.Empty;
        string pendingArtist = string.Empty;
        foreach (var raw in lines)
        {
            var line = raw?.Trim() ?? string.Empty;
            if (line.Length == 0) continue;
            if (line.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("#PLAYLIST:", StringComparison.OrdinalIgnoreCase))
            {
                playlistName = line.Substring("#PLAYLIST:".Length).Trim();
                continue;
            }
            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                string body = line.Substring("#EXTINF:".Length);
                int comma = body.IndexOf(',');
                string meta = comma >= 0 ? body.Substring(comma + 1) : body;
                if (comma > 0 && int.TryParse(body.Substring(0, comma), out int sec) && sec > 0)
                {
                }
                SplitTitleArtist(meta, out pendingTitle, out pendingArtist);
                continue;
            }
            if (line.StartsWith("#")) continue;
            var track = new PlaylistDocumentTrack
            {
                FileName = line,
                Title = pendingTitle,
                Artist = pendingArtist
            };
            result.Add(track);
            pendingTitle = string.Empty;
            pendingArtist = string.Empty;
        }
        return result;
    }
    public static string BuildM3u(string playlistName, IList<TrackInfo> tracks)
    {
        var sb = new StringBuilder();
        sb.AppendLine("#EXTM3U");
        if (!string.IsNullOrWhiteSpace(playlistName))
            sb.AppendLine("#PLAYLIST:" + playlistName);
        foreach (var t in tracks)
        {
            if (t == null || string.IsNullOrWhiteSpace(t.FilePath)) continue;
            int sec = t.DurationMs > 0 ? t.DurationMs / 1000 : 0;
            sb.AppendLine($"#EXTINF:{sec},{t.DisplayArtist} - {t.DisplayTitle}");
            sb.AppendLine(t.FilePath);
        }
        return sb.ToString();
    }
    private static string ExtractIndex(string key, string prefix) =>
        key.Length > prefix.Length ? key.Substring(prefix.Length) : string.Empty;
    private static void SplitTitleArtist(string raw, out string title, out string artist)
    {
        title = string.Empty;
        artist = string.Empty;
        if (string.IsNullOrWhiteSpace(raw)) return;
        int dash = raw.IndexOf(" - ", StringComparison.OrdinalIgnoreCase);
        if (dash >= 0)
        {
            artist = raw.Substring(0, dash).Trim();
            title = raw.Substring(dash + 3).Trim();
        }
        else
        {
            title = raw.Trim();
        }
    }
}
