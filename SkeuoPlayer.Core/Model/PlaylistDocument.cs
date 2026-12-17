using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SkeuoPlayer.Core.Model;

public sealed class PlaylistDocumentTrack
{
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public int DurationMs { get; set; }
    public string FileName { get; set; } = string.Empty;
}

public sealed class PlaylistDocument
{
    public const string FormatName = "skeuo-playlist-v1";

    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int DeclaredCount { get; set; }
    public string DeclaredSha256 { get; set; } = string.Empty;
    public string ComputedSha256 { get; set; } = string.Empty;
    public bool HashMatched { get; set; }
    public bool CountMatched { get; set; }
    public List<PlaylistDocumentTrack> Tracks { get; } = new List<PlaylistDocumentTrack>();

    public bool ContentChanged => !HashMatched || !CountMatched;

    public static string CleanField(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        bool pendingSpace = false;
        foreach (char raw in value.Trim())
        {
            char ch = raw;
            if (ch == '\r' || ch == '\n' || ch == '\t' || char.IsWhiteSpace(ch))
            {
                pendingSpace = true;
                continue;
            }
            if (pendingSpace && sb.Length > 0) sb.Append(' ');
            pendingSpace = false;
            sb.Append(ch == '|' ? '｜' : ch);
        }
        return sb.ToString();
    }

    public static string CleanHeaderValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        foreach (char raw in value.Trim())
        {
            char ch = raw;
            if (ch == '\r' || ch == '\n' || ch == '\t') ch = ' ';
            sb.Append(ch);
        }
        return sb.ToString().Trim();
    }

    public static string BuildBody(IEnumerable<PlaylistDocumentTrack> tracks)
    {
        var sb = new StringBuilder();
        int index = 1;
        if (tracks != null)
        {
            foreach (var track in tracks)
            {
                if (track == null) continue;
                sb.Append(index.ToString(CultureInfo.InvariantCulture)).Append(". ")
                  .Append(CleanField(track.Title)).Append(" | ")
                  .Append(CleanField(track.Artist)).Append(" | ")
                  .Append(CleanField(track.Album)).Append(" | ")
                  .Append(Math.Max(0, track.DurationMs).ToString(CultureInfo.InvariantCulture)).Append(" | ")
                  .Append(CleanField(track.FileName)).Append('\n');
                index++;
            }
        }
        return sb.ToString();
    }

    public static string ComputeSha256(string canonicalBody)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(canonicalBody ?? string.Empty);
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string BuildDocument(string id, string name, IList<PlaylistDocumentTrack> tracks, DateTime exportedUtc, out string sha256)
    {
        var list = tracks ?? new List<PlaylistDocumentTrack>();
        int count = 0;
        if (tracks != null)
        {
            foreach (var track in tracks)
            {
                if (track != null) count++;
            }
        }
        string body = BuildBody(list);
        sha256 = ComputeSha256(body);

        var sb = new StringBuilder();
        sb.Append("---\n");
        sb.Append("format: ").Append(FormatName).Append('\n');
        if (!string.IsNullOrWhiteSpace(id))
            sb.Append("id: ").Append(CleanHeaderValue(id)).Append('\n');
        sb.Append("name: ").Append(CleanHeaderValue(name)).Append('\n');
        sb.Append("exported: ").Append(exportedUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append('\n');
        sb.Append("count: ").Append(count.ToString(CultureInfo.InvariantCulture)).Append('\n');
        sb.Append("sha256: ").Append(sha256).Append('\n');
        sb.Append("---\n\n");
        sb.Append(body);
        return sb.ToString();
    }

    public static PlaylistDocument Parse(string text, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "empty";
            return null;
        }

        string normalized = text!.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('\uFEFF');
        string[] lines = normalized.Split('\n');
        int cursor = 0;
        while (cursor < lines.Length && string.IsNullOrWhiteSpace(lines[cursor])) cursor++;
        if (cursor >= lines.Length || lines[cursor].Trim() != "---")
        {
            error = "header";
            return null;
        }
        cursor++;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        bool headerClosed = false;
        for (; cursor < lines.Length; cursor++)
        {
            string line = lines[cursor];
            string trimmed = line.Trim();
            if (trimmed == "---")
            {
                headerClosed = true;
                cursor++;
                break;
            }
            if (trimmed.Length == 0) continue;
            int colon = trimmed.IndexOf(':');
            if (colon <= 0)
            {
                error = "header";
                return null;
            }
            string key = trimmed.Substring(0, colon).Trim();
            string value = trimmed.Substring(colon + 1).Trim();
            if (key.Length == 0)
            {
                error = "header";
                return null;
            }
            headers[key] = value;
        }
        if (!headerClosed)
        {
            error = "header";
            return null;
        }

        if (!headers.TryGetValue("format", out string format) ||
            !string.Equals(format.Trim(), FormatName, StringComparison.OrdinalIgnoreCase))
        {
            error = "format";
            return null;
        }
        if (!headers.TryGetValue("count", out string countText) ||
            !int.TryParse(countText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int declaredCount) ||
            declaredCount < 0)
        {
            error = "count";
            return null;
        }
        if (!headers.TryGetValue("sha256", out string declaredHash) || !IsSha256Hex(declaredHash.Trim()))
        {
            error = "sha256";
            return null;
        }
        if (!headers.TryGetValue("name", out string nameText))
        {
            error = "name";
            return null;
        }

        var doc = new PlaylistDocument
        {
            Id = headers.TryGetValue("id", out string idText) ? CleanHeaderValue(idText) : string.Empty,
            Name = CleanHeaderValue(nameText),
            DeclaredCount = declaredCount,
            DeclaredSha256 = declaredHash.Trim().ToLowerInvariant()
        };

        for (; cursor < lines.Length; cursor++)
        {
            string line = lines[cursor].Trim();
            if (line.Length == 0) continue;
            int dot = 0;
            while (dot < line.Length && char.IsDigit(line[dot])) dot++;
            if (dot == 0 || dot >= line.Length || line[dot] != '.')
            {
                error = "track";
                return null;
            }
            string rest = line.Substring(dot + 1).TrimStart();
            string[] fields = rest.Split('|');
            if (fields.Length != 5)
            {
                error = "fields";
                return null;
            }
            int duration = 0;
            if (!int.TryParse(fields[3].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out duration) || duration < 0)
            {
                error = "duration";
                return null;
            }
            var track = new PlaylistDocumentTrack
            {
                Title = CleanField(fields[0]),
                Artist = CleanField(fields[1]),
                Album = CleanField(fields[2]),
                DurationMs = duration,
                FileName = CleanField(fields[4])
            };
            if (track.Title.Length == 0 && track.FileName.Length == 0)
            {
                error = "track";
                return null;
            }
            doc.Tracks.Add(track);
        }

        string computedBody = BuildBody(doc.Tracks);
        doc.ComputedSha256 = ComputeSha256(computedBody);
        doc.HashMatched = string.Equals(doc.ComputedSha256, doc.DeclaredSha256, StringComparison.OrdinalIgnoreCase);
        doc.CountMatched = declaredCount == doc.Tracks.Count;
        return doc;
    }

    private static bool IsSha256Hex(string value)
    {
        if (value.Length != 64) return false;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex) return false;
        }
        return true;
    }
}
