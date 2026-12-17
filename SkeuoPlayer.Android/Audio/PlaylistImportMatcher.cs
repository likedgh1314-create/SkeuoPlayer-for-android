using System;
using System.Collections.Generic;
using System.IO;
using Android.Content;
using Android.Database;
using Android.Provider;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Android.Audio;

internal sealed class PlaylistImportCandidate
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public int DurationMs { get; set; }
}

internal sealed class PlaylistImportMatchResult
{
    public List<string> Paths { get; } = new List<string>();
    public int NotFound { get; set; }
    public int Duplicates { get; set; }
}

internal static class PlaylistImportMatcher
{
    private sealed class MediaRecord
    {
        public string Uri { get; set; } = string.Empty;
        public string Data { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public int DurationMs { get; set; }
    }

    public static PlaylistImportMatchResult Match(Context context, IList<TrackInfo> libraryTracks,
        IReadOnlyList<PlaylistDocumentTrack> rows)
    {
        var result = new PlaylistImportMatchResult();
        var candidates = BuildCandidates(context, libraryTracks);
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (rows == null) return result;

        foreach (var row in rows)
        {
            if (row == null)
            {
                result.NotFound++;
                continue;
            }
            var candidate = FindMatch(candidates, row);
            if (candidate == null)
            {
                result.NotFound++;
                continue;
            }
            if (!seenPaths.Add(candidate.FilePath))
            {
                result.Duplicates++;
                continue;
            }
            result.Paths.Add(candidate.FilePath);
        }
        return result;
    }

    private static List<PlaylistImportCandidate> BuildCandidates(Context context, IList<TrackInfo> libraryTracks)
    {
        var candidates = new List<PlaylistImportCandidate>();
        if (libraryTracks == null || libraryTracks.Count == 0) return candidates;

        var byUri = new Dictionary<string, MediaRecord>(StringComparer.OrdinalIgnoreCase);
        var byData = new Dictionary<string, MediaRecord>(StringComparer.OrdinalIgnoreCase);
        LoadMediaStore(context, byUri, byData);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in libraryTracks)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) continue;
            string path = track.FilePath!.Trim();
            if (!seen.Add(path)) continue;

            MediaRecord? record = null;
            if (path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            {
                byUri.TryGetValue(path, out record);
            }
            else
            {
                byData.TryGetValue(path, out record);
                if (record == null) byData.TryGetValue(NormalizePath(path), out record);
            }

            string fileName = !string.IsNullOrWhiteSpace(track.FileName)
                ? track.FileName.Trim()
                : (record != null ? record.DisplayName : string.Empty);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = ResolveLibraryFileName(context, path, record);
            if (string.IsNullOrWhiteSpace(fileName) && record != null && !string.IsNullOrWhiteSpace(record.Data))
                fileName = FileNameFromPath(record.Data);

            string title = PlaylistDocument.CleanField(track.DisplayTitle);
            string artist = PlaylistDocument.CleanField(track.Artist ?? string.Empty);
            int duration = track.DurationMs;
            if (record != null)
            {
                if (artist.Length == 0) artist = PlaylistDocument.CleanField(record.Artist);
                if (duration <= 0) duration = record.DurationMs;
                if (title.Length == 0) title = PlaylistDocument.CleanField(record.Title);
            }

            candidates.Add(new PlaylistImportCandidate
            {
                FilePath = path,
                FileName = PlaylistDocument.CleanField(fileName),
                Title = title,
                Artist = artist,
                DurationMs = Math.Max(0, duration)
            });
        }
        return candidates;
    }

    private static void LoadMediaStore(Context context, Dictionary<string, MediaRecord> byUri,
        Dictionary<string, MediaRecord> byData)
    {
        try
        {
            var resolver = context?.ContentResolver;
            if (resolver == null) return;
            string[] projection = { "_id", "_display_name", "title", "artist", "duration", "_data" };
            var cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection, null, null, null);
            if (cursor == null) return;
            try
            {
                int iId = cursor.GetColumnIndex("_id");
                int iName = cursor.GetColumnIndex("_display_name");
                int iTitle = cursor.GetColumnIndex("title");
                int iArtist = cursor.GetColumnIndex("artist");
                int iDuration = cursor.GetColumnIndex("duration");
                int iData = cursor.GetColumnIndex("_data");
                while (cursor.MoveToNext())
                {
                    long id = iId >= 0 ? cursor.GetLong(iId) : 0;
                    string displayName = iName >= 0 ? (cursor.GetString(iName) ?? string.Empty) : string.Empty;
                    string title = iTitle >= 0 ? (cursor.GetString(iTitle) ?? string.Empty) : string.Empty;
                    string artist = iArtist >= 0 ? (cursor.GetString(iArtist) ?? string.Empty) : string.Empty;
                    int duration = iDuration >= 0 ? (int)Math.Max(0, cursor.GetLong(iDuration)) : 0;
                    string data = iData >= 0 ? (cursor.GetString(iData) ?? string.Empty) : string.Empty;

                    string uriText = string.Empty;
                    if (id > 0)
                    {
                        var rowUri = ContentUris.WithAppendedId(MediaStore.Audio.Media.ExternalContentUri!, id);
                        if (rowUri != null) uriText = rowUri.ToString() ?? string.Empty;
                    }

                    var record = new MediaRecord
                    {
                        Uri = uriText,
                        Data = data,
                        DisplayName = displayName,
                        Title = title,
                        Artist = artist,
                        DurationMs = duration
                    };
                    if (uriText.Length > 0) byUri[uriText] = record;
                    if (!string.IsNullOrWhiteSpace(data))
                    {
                        byData[data] = record;
                        byData[NormalizePath(data)] = record;
                    }
                }
            }
            finally
            {
                try { cursor.Close(); } catch { }
            }
        }
        catch
        {
        }
    }

    private static string ResolveLibraryFileName(Context context, string path, MediaRecord? record)
    {
        if (record != null && !string.IsNullOrWhiteSpace(record.DisplayName)) return record.DisplayName;
        if (record != null && !string.IsNullOrWhiteSpace(record.Data)) return FileNameFromPath(record.Data);

        if (!path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            return FileNameFromPath(path);

        string fromPath = FileNameFromPath(path);
        if (!string.IsNullOrWhiteSpace(fromPath) && fromPath.Contains('.')) return fromPath;

        try
        {
            var resolver = context?.ContentResolver;
            var uri = global::Android.Net.Uri.Parse(path);
            if (resolver != null && uri != null)
            {
                var cursor = resolver.Query(uri, new[] { OpenableColumns.DisplayName }, null, null, null);
                if (cursor != null)
                {
                    try
                    {
                        if (cursor.MoveToFirst())
                        {
                            int idx = cursor.GetColumnIndex(OpenableColumns.DisplayName);
                            if (idx >= 0)
                            {
                                string? value = cursor.GetString(idx);
                                if (!string.IsNullOrWhiteSpace(value)) return value!.Trim();
                            }
                        }
                    }
                    finally
                    {
                        try { cursor.Close(); } catch { }
                    }
                }
            }
        }
        catch
        {
        }

        return string.Empty;
    }

    private static PlaylistImportCandidate? FindMatch(List<PlaylistImportCandidate> candidates, PlaylistDocumentTrack row)
    {
        string rowFile = NormalizeFileName(row.FileName);
        if (rowFile.Length > 0)
        {
            PlaylistImportCandidate? best = null;
            int bestScore = int.MinValue;
            foreach (var candidate in candidates)
            {
                string candFile = NormalizeFileName(candidate.FileName);
                if (candFile.Length == 0 || !string.Equals(candFile, rowFile, StringComparison.OrdinalIgnoreCase)) continue;
                if (!DurationsMatch(row.DurationMs, candidate.DurationMs)) continue;

                int score = 0;
                if (row.DurationMs > 0 && candidate.DurationMs > 0)
                    score += (int)Math.Max(0, 10 - Math.Abs((long)row.DurationMs - candidate.DurationMs) / 100);
                if (TitlesEqual(row.Title, candidate.Title)) score += 3;
                if (ArtistsEqual(row.Artist, candidate.Artist)) score += 2;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            if (best != null) return best;
        }

        string rowTitle = NormalizeText(row.Title);
        string rowArtist = NormalizeText(row.Artist);
        if (rowTitle.Length == 0) return null;

        foreach (var candidate in candidates)
        {
            if (!string.Equals(rowTitle, NormalizeText(candidate.Title), StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(rowArtist, NormalizeText(candidate.Artist), StringComparison.OrdinalIgnoreCase)) continue;
            if (!DurationsMatch(row.DurationMs, candidate.DurationMs)) continue;
            return candidate;
        }
        return null;
    }

    private static bool TitlesEqual(string a, string b) =>
        string.Equals(NormalizeText(a), NormalizeText(b), StringComparison.OrdinalIgnoreCase);

    private static bool ArtistsEqual(string a, string b) =>
        string.Equals(NormalizeText(a), NormalizeText(b), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeText(string? value) =>
        PlaylistDocument.CleanField(value).ToLowerInvariant();

    private static string NormalizeFileName(string? value)
    {
        return FileNameFromPath(value).ToLowerInvariant();
    }

    private static string FileNameFromPath(string? pathOrName)
    {
        if (string.IsNullOrWhiteSpace(pathOrName)) return string.Empty;
        string value = pathOrName!.Trim();
        try { value = System.Uri.UnescapeDataString(value); } catch { }
        value = value.Replace('\\', '/');
        int slash = value.LastIndexOf('/');
        if (slash >= 0) value = value.Substring(slash + 1);
        if (value.Contains(':'))
        {
            int colon = value.LastIndexOf(':');
            if (colon >= 0 && colon < value.Length - 1) value = value.Substring(colon + 1);
        }
        return value.Trim();
    }

    private static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        return path!.Trim().Replace('\\', '/').ToLowerInvariant();
    }

    private static bool DurationsMatch(int exported, int candidate)
    {
        if (exported <= 0 || candidate <= 0) return true;
        long diff = Math.Abs((long)exported - candidate);
        long tolerance = Math.Max(1500L, Math.Min(5000L, Math.Max(exported, candidate) / 100L));
        return diff <= tolerance;
    }
}
