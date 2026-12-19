using System;
using System.Collections.Generic;
using System.IO;
using Android.Content;
using Android.Database;
using Android.Graphics;
using Android.OS;
using Android.Provider;
using SkeuoPlayer.Core.Model;

using Path = System.IO.Path;
using Uri = global::Android.Net.Uri;

namespace SkeuoPlayer.Android.Audio;

internal static class MediaLibrary
{
    private static readonly HashSet<string> SupportedExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma",
        ".ogg", ".oga", ".opus", ".aiff", ".aif", ".ape", ".alac"
    };

    private static readonly HashSet<string> VideoExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mkv", ".mov", ".avi", ".webm", ".3gp", ".flv", ".wmv", ".ts", ".mpg", ".mpeg"
    };

    private const string ColId = "_id";
    private const string ColData = "_data";
    private const string ColTitle = "title";
    private const string ColArtist = "artist";
    private const string ColAlbum = "album";
    private const string ColAlbumId = "album_id";
    private const string ColDocId = "document_id";
    private const string ColMime = "mime_type";
    private const string ColDisplayName = "_display_name";
    private const string ColDuration = "duration";
    private const string ColYear = "year";
    private const string ColSize = "_size";
    private const string ColRelativePath = "relative_path";
    private const string ColBitrate = "bitrate";
    private const string ColIsRingtone = "is_ringtone";
    private const string ColTrackNumber = "track";
    private const string ColDiscNumber = "disc_number";
    private const string MimeDirectory = "vnd.android.document/directory";
    private const string AlbumArtBase = "content://media/external/audio/albumart";

    public const int MinTrackDurationMs = 30000;
    public const int MinOggBitrateKbps = 128;

    public const int AlbumArtBudget = 240;

    public static bool IsSupported(string? pathOrName)
    {
        if (string.IsNullOrEmpty(pathOrName)) return false;
        string ext = Path.GetExtension(pathOrName) ?? string.Empty;
        return SupportedExt.Contains(ext);
    }

    private static bool IsAudioMime(string? mime)
    {
        return !string.IsNullOrEmpty(mime)
               && mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase);
    }

    private static string DecodePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        try { return System.Uri.UnescapeDataString(value!); }
        catch { return value!; }
    }

    public static bool IsVideoMime(string? mime)
    {
        if (string.IsNullOrEmpty(mime)) return false;
        return mime!.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
               || string.Equals(mime, "application/mp4", StringComparison.OrdinalIgnoreCase)
               || string.Equals(mime, "application/x-matroska", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsVideoFile(string? pathOrName)
    {
        if (string.IsNullOrWhiteSpace(pathOrName)) return false;
        string decoded = DecodePath(pathOrName);
        string ext = Path.GetExtension(decoded) ?? string.Empty;
        return VideoExt.Contains(ext);
    }

    public static bool IsOggMime(string? mime)
    {
        if (string.IsNullOrEmpty(mime)) return false;
        return string.Equals(mime, "audio/ogg", StringComparison.OrdinalIgnoreCase)
               || string.Equals(mime, "audio/vorbis", StringComparison.OrdinalIgnoreCase)
               || string.Equals(mime, "application/ogg", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsOggFile(string? pathOrName)
    {
        if (string.IsNullOrWhiteSpace(pathOrName)) return false;
        string decoded = DecodePath(pathOrName);
        string ext = Path.GetExtension(decoded) ?? string.Empty;
        return ext.Equals(".ogg", StringComparison.OrdinalIgnoreCase)
               || ext.Equals(".oga", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsOggTrack(string? displayName, string? title, string? path, string? mime)
    {
        if (IsOggFile(displayName) || IsOggFile(path) || IsOggMime(mime)) return true;
        return string.IsNullOrWhiteSpace(displayName) && IsOggFile(title);
    }

    public static bool IsRingtonePath(string? pathOrName)
    {
        if (string.IsNullOrWhiteSpace(pathOrName)) return false;
        string decoded = DecodePath(pathOrName);
        string normalized = decoded.Replace('\\', '/').Replace(':', '/');
        string[] parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string seg = parts[i].Trim().ToLowerInvariant();
            if (seg == "ringtone" || seg == "ringtones" || seg == "ringone" || seg == "ringones")
                return true;
        }
        return false;
    }

    public static bool IsExcludedTrack(TrackInfo? track)
    {
        if (track == null) return true;
        if (IsVideoFile(track.FilePath)) return true;
        if (track.DurationMs > 0 && track.DurationMs < MinTrackDurationMs) return true;
        if (track.IsOgg)
        {
            if (IsRingtonePath(track.FilePath)) return true;
            if (track.SourceBitrateKbps > 0 && track.SourceBitrateKbps < MinOggBitrateKbps) return true;
        }
        return false;
    }

    private static ICursor? QueryAudio(ContentResolver resolver, string[] projection)
    {
        ICursor? cursor = null;
        try
        {
            cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection,
                "is_music=1", null, null);
        }
        catch { }
        if (cursor == null)
        {
            try { cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection, null, null, null); }
            catch { }
        }
        return cursor;
    }

    public static List<TrackInfo> ScanMediaStore(Context ctx)
    {
        var list = new List<TrackInfo>();
        var resolver = ctx.ContentResolver;
        if (resolver == null) return list;

        var projectionList = new List<string>
        {
            ColId, ColData, ColTitle, ColArtist, ColAlbum, ColAlbumId, ColDisplayName, ColMime,
            ColDuration, ColYear, ColSize, ColIsRingtone, ColTrackNumber
        };
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            projectionList.Add(ColDiscNumber);
            projectionList.Add(ColRelativePath);
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R) projectionList.Add(ColBitrate);
        string[] projection = projectionList.ToArray();
        string[] coreProjection =
        {
            ColId, ColData, ColTitle, ColArtist, ColAlbum, ColAlbumId, ColDisplayName, ColMime,
            ColDuration, ColYear, ColSize, ColIsRingtone, ColTrackNumber
        };
        ICursor? cursor = null;
        try
        {
            cursor = QueryAudio(resolver, projection);
            if (cursor == null && projection.Length != coreProjection.Length)
                cursor = QueryAudio(resolver, coreProjection);
            if (cursor == null) return list;

            int iId = cursor.GetColumnIndex(ColId);
            int iData = cursor.GetColumnIndex(ColData);
            int iTitle = cursor.GetColumnIndex(ColTitle);
            int iArtist = cursor.GetColumnIndex(ColArtist);
            int iAlbum = cursor.GetColumnIndex(ColAlbum);
            int iAlbumId = cursor.GetColumnIndex(ColAlbumId);
            int iName = cursor.GetColumnIndex(ColDisplayName);
            int iMime = cursor.GetColumnIndex(ColMime);
            int iDur = cursor.GetColumnIndex(ColDuration);
            int iYear = cursor.GetColumnIndex(ColYear);
            int iSize = cursor.GetColumnIndex(ColSize);
            int iRingtone = cursor.GetColumnIndex(ColIsRingtone);
            int iRelativePath = cursor.GetColumnIndex(ColRelativePath);
            int iBitrate = cursor.GetColumnIndex(ColBitrate);
            int iTrack = cursor.GetColumnIndex(ColTrackNumber);
            int iDisc = cursor.GetColumnIndex(ColDiscNumber);

            while (cursor.MoveToNext())
            {
                string? path = iData >= 0 ? cursor.GetString(iData) : null;
                string? displayName = iName >= 0 ? cursor.GetString(iName) : null;
                string? mime = iMime >= 0 ? cursor.GetString(iMime) : null;
                string title = iTitle >= 0 ? (cursor.GetString(iTitle) ?? string.Empty) : string.Empty;
                long id = iId >= 0 ? cursor.GetLong(iId) : 0;
                int durationMs = iDur >= 0 ? (int)Math.Max(0, cursor.GetLong(iDur)) : 0;
                long sizeBytes = iSize >= 0 ? cursor.GetLong(iSize) : 0;
                string? relativePath = iRelativePath >= 0 ? cursor.GetString(iRelativePath) : null;
                bool ringtoneFlag = iRingtone >= 0 && cursor.GetInt(iRingtone) == 1;
                long bitrateBps = iBitrate >= 0 ? cursor.GetLong(iBitrate) : 0;
                int rawTrack = iTrack >= 0 ? cursor.GetInt(iTrack) : 0;
                int rawDisc = iDisc >= 0 ? cursor.GetInt(iDisc) : 0;
                if (rawTrack >= 100 && rawDisc <= 0)
                {
                    rawDisc = rawTrack / 100;
                    rawTrack = rawTrack % 100;
                }

                if (IsVideoMime(mime) || IsVideoFile(displayName) || IsVideoFile(path)) continue;

                if (durationMs > 0 && durationMs < MinTrackDurationMs) continue;

                bool isOgg = IsOggTrack(displayName, title, path, mime);
                int estimatedKbps = 0;
                if (bitrateBps > 0) estimatedKbps = (int)(bitrateBps / 1000);
                else if (sizeBytes > 0 && durationMs > 0) estimatedKbps = (int)(sizeBytes * 8 / durationMs);
                if (isOgg)
                {
                    if (ringtoneFlag || IsRingtonePath(path) || IsRingtonePath(relativePath)) continue;
                    if (estimatedKbps > 0 && estimatedKbps < MinOggBitrateKbps) continue;
                }

                bool supported = IsSupported(displayName) || IsSupported(title)
                                 || IsAudioMime(mime) || IsSupported(path);
                if (!supported) continue;

                string? originalDataPath = path;
                if (id > 0)
                {
                    var rowUri = ContentUris.WithAppendedId(MediaStore.Audio.Media.ExternalContentUri!, id);
                    if (rowUri != null)
                    {
                        string? uriText = rowUri.ToString();
                        if (!string.IsNullOrEmpty(uriText)) path = uriText;
                    }
                }

                if (string.IsNullOrEmpty(path)) continue;
                string nameSource = !string.IsNullOrWhiteSpace(displayName)
                    ? displayName!
                    : (path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase)
                        ? (string.IsNullOrWhiteSpace(title) ? path : title)
                        : path);

                var track = new TrackInfo
                {
                    FilePath = path!,
                    FileName = !string.IsNullOrWhiteSpace(displayName)
                        ? displayName!
                        : (Path.GetFileName(originalDataPath ?? string.Empty) ?? string.Empty),
                    Title = string.IsNullOrWhiteSpace(title)
                        ? (Path.GetFileNameWithoutExtension(nameSource) ?? string.Empty)
                        : title,
                    Artist = iArtist >= 0 ? (cursor.GetString(iArtist) ?? string.Empty) : string.Empty,
                    Album = iAlbum >= 0 ? (cursor.GetString(iAlbum) ?? string.Empty) : string.Empty,
                    DurationMs = durationMs,
                    Year = iYear >= 0 ? (int)Math.Max(0, cursor.GetLong(iYear)) : 0,
                    DiscNumber = rawDisc > 0 ? rawDisc : 1,
                    TrackNumber = rawTrack,
                    IsOgg = isOgg
                };
                if (isOgg && estimatedKbps > 0) track.SourceBitrateKbps = estimatedKbps;

                if (track.TrackNumber <= 0)
                {
                    int pd, pt;
                    if (TryParseTrackFromName(track.FileName, out pd, out pt) ||
                        TryParseTrackFromName(track.Title, out pd, out pt))
                    {
                        if (rawDisc <= 0 && pd > 0) track.DiscNumber = pd;
                        track.TrackNumber = pt;
                    }
                }

                track.MediaStoreAlbumId = iAlbumId >= 0 ? cursor.GetLong(iAlbumId) : 0;

                list.Add(track);
            }
        }
        catch
        {

        }
        finally
        {
            try { cursor?.Close(); } catch { }
        }

        list.Sort((a, b) => string.Compare(a.DisplayTitle, b.DisplayTitle, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    internal static byte[]? ReadAlbumArt(ContentResolver resolver, long albumId)
    {
        try
        {
            var baseUri = Uri.Parse(AlbumArtBase);
            if (baseUri == null) return null;
            var artUri = ContentUris.WithAppendedId(baseUri, albumId);
            if (artUri == null) return null;

            using var input = resolver.OpenInputStream(artUri);
            if (input == null) return null;
            using var ms = new MemoryStream();
            input.CopyTo(ms);
            byte[] bytes = ms.ToArray();
            return bytes.Length > 0 ? NormalizeCover(bytes) : null;
        }
        catch
        {
            return null;
        }
    }

    public const int CoverMaxSide = 512;

    public const int CoverTargetBytes = 24000;

    public static byte[]? NormalizeCover(byte[]? source)
    {
        if (source == null || source.Length == 0) return null;

        Bitmap? bmp = null;
        try
        {
            var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeByteArray(source, 0, source.Length, bounds);
            int w = bounds.OutWidth;
            int h = bounds.OutHeight;

            bool oversize = source.Length > 256 * 1024 || w > CoverMaxSide || h > CoverMaxSide;
            if (!oversize) return source;
            if (w <= 0 || h <= 0) return source;

            int srcSide = Math.Max(w, h);
            int sample = 1;
            while (srcSide / (sample * 2) >= CoverMaxSide) sample *= 2;

            var opts = new BitmapFactory.Options { InSampleSize = sample };
            bmp = BitmapFactory.DecodeByteArray(source, 0, source.Length, opts);
            if (bmp == null) return source;

            int longest = Math.Max(bmp.Width, bmp.Height);
            float scale = longest > CoverMaxSide ? (float)CoverMaxSide / longest : 1f;
            int tw = Math.Max(1, (int)(bmp.Width * scale));
            int th = Math.Max(1, (int)(bmp.Height * scale));

            Bitmap? scaled = null;
            try
            {
                scaled = Bitmap.CreateScaledBitmap(bmp, tw, th, true) ?? bmp;
                var format = scaled.HasAlpha ? Bitmap.CompressFormat.Png! : Bitmap.CompressFormat.Jpeg!;
                int[] qualities = { 82, 75, 68, 60, 50 };
                foreach (int q in qualities)
                {
                    using var outMs = new MemoryStream();
                    scaled.Compress(format, q, outMs);
                    byte[] result = outMs.ToArray();
                    if (result.Length > 0 && result.Length <= CoverTargetBytes) return result;
                }
                using var lastMs = new MemoryStream();
                scaled.Compress(format, 45, lastMs);
                byte[] last = lastMs.ToArray();
                return last.Length > 0 && last.Length <= CoverTargetBytes ? last : source;
            }
            finally
            {
                if (scaled != null && !ReferenceEquals(scaled, bmp) && !scaled.IsRecycled) scaled.Recycle();
            }
        }
        catch
        {
            return source;
        }
        finally
        {
            try { if (bmp != null && !bmp.IsRecycled) bmp.Recycle(); } catch { }
        }
    }

    public static void FillAlbumArt(Context ctx, IList<TrackInfo> tracks, int budget)
    {
        if (ctx == null || tracks == null || budget <= 0) return;
        var resolver = ctx.ContentResolver;
        if (resolver == null) return;

        var cache = new Dictionary<long, byte[]?>();
        int used = 0;

        foreach (var t in tracks)
        {
            if (t == null || t.MediaStoreAlbumId <= 0) continue;
            if (t.CoverBytes != null && t.CoverBytes.Length > 0) continue;

            if (!cache.TryGetValue(t.MediaStoreAlbumId, out byte[]? art))
            {
                if (used >= budget) continue;
                used++;
                art = ReadAlbumArt(resolver, t.MediaStoreAlbumId);
                cache[t.MediaStoreAlbumId] = art;
            }

            if (art != null && art.Length > 0) t.CoverBytes = art;
        }
    }

    public static List<TrackInfo> ScanTree(Context ctx, Uri treeUri)
    {
        var list = new List<TrackInfo>();
        var resolver = ctx.ContentResolver;
        if (resolver == null || treeUri == null) return list;

        try
        {
            string? rootId = DocumentsContract.GetTreeDocumentId(treeUri);
            if (string.IsNullOrEmpty(rootId)) return list;
            WalkTree(resolver, treeUri, rootId!, list, 0);
        }
        catch
        {

        }

        list.Sort((a, b) => string.Compare(a.DisplayTitle, b.DisplayTitle, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    private static void WalkTree(ContentResolver resolver, Uri treeUri, string docId,
                                 List<TrackInfo> outList, int depth)
    {
        if (depth > 12 || outList.Count > 5000) return;

        ICursor? cursor = null;
        try
        {
            var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, docId);
            if (childrenUri == null) return;

            cursor = resolver.Query(childrenUri, new[] { ColDocId, ColMime, ColDisplayName }, null, null, null);
            if (cursor == null) return;

            int iDoc = cursor.GetColumnIndex(ColDocId);
            int iMime = cursor.GetColumnIndex(ColMime);
            int iName = cursor.GetColumnIndex(ColDisplayName);

            while (cursor.MoveToNext())
            {
                string? childId = iDoc >= 0 ? cursor.GetString(iDoc) : null;
                if (string.IsNullOrEmpty(childId)) continue;

                string? mime = iMime >= 0 ? cursor.GetString(iMime) : null;
                string? name = iName >= 0 ? cursor.GetString(iName) : null;

                if (string.Equals(mime, MimeDirectory, StringComparison.OrdinalIgnoreCase))
                {
                    WalkTree(resolver, treeUri, childId!, outList, depth + 1);
                    continue;
                }

                if (IsVideoMime(mime) || IsVideoFile(name)) continue;
                if (!IsSupported(name)) continue;

                bool isOgg = IsOggTrack(name, null, null, mime);
                if (isOgg && (IsRingtonePath(childId) || IsRingtonePath(treeUri.ToString()) || IsRingtonePath(name)))
                    continue;

                var docUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, childId!);
                if (docUri == null) continue;

                var track = new TrackInfo
                {
                    FilePath = docUri.ToString()!,
                    FileName = name ?? string.Empty,
                    Title = Path.GetFileNameWithoutExtension(name ?? string.Empty) ?? string.Empty,
                    IsOgg = isOgg
                };
                ApplyFileNameTrackNumber(track);
                outList.Add(track);
            }
        }
        catch
        {

        }
        finally
        {
            try { cursor?.Close(); } catch { }
        }
    }

    public static void ApplyFileNameTrackNumber(TrackInfo? t)
    {
        if (t == null) return;
        if (t.DiscNumber <= 0) t.DiscNumber = 1;
        if (t.TrackNumber > 0) return;
        int pd, pt;
        if (TryParseTrackFromName(t.FileName, out pd, out pt) ||
            TryParseTrackFromName(t.Title, out pd, out pt))
        {
            if (t.DiscNumber <= 1 && pd > 1) t.DiscNumber = pd;
            t.TrackNumber = pt;
        }
    }

    public static bool TryParseTrackFromName(string? fileName, out int disc, out int track)
    {
        disc = 0;
        track = 0;
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        string name = fileName!.Trim();
        try
        {
            string stem = Path.GetFileNameWithoutExtension(name) ?? string.Empty;
            if (!string.IsNullOrEmpty(stem)) name = stem;
        }
        catch { }
        name = name.TrimStart();
        if (name.Length == 0 || !char.IsDigit(name[0])) return false;

        int di = 0;
        while (di < name.Length && char.IsDigit(name[di]) && di < 4) di++;
        if (di == 0 || di > 3) return false;

        if (di == 1 && di + 1 < name.Length && (name[di] == '-' || name[di] == '_'))
        {
            int j = di + 1, start = j;
            while (j < name.Length && char.IsDigit(name[j]) && j - start < 2) j++;
            int len = j - start;
            if (len >= 1 && len <= 2 && (j >= name.Length || IsNameSeparator(name[j])))
            {
                int d1 = name[0] - '0';
                if (int.TryParse(name.Substring(start, len), out int t1) && d1 >= 1 && t1 > 0)
                {
                    disc = d1;
                    track = t1;
                    return true;
                }
            }
        }

        if (di < name.Length && !IsNameSeparator(name[di])) return false;
        if (!int.TryParse(name.Substring(0, di), out int num) || num <= 0) return false;
        if (di == 3 && num >= 100)
        {
            int d2 = num / 100;
            int t2 = num % 100;
            if (d2 >= 1 && t2 >= 1)
            {
                disc = d2;
                track = t2;
                return true;
            }
            return false;
        }
        if (num > 99) return false;
        disc = 1;
        track = num;
        return true;
    }

    private static bool IsNameSeparator(char c) =>
        c == ' ' || c == '.' || c == '-' || c == '_' || c == ')' || c == '、'
        || c == '　' || c == '．' || c == '－' || c == '·';

    public static int EnrichTrackNumbers(Context? ctx, IList<TrackInfo>? tracks)
    {
        if (tracks == null || tracks.Count == 0) return 0;
        int changed = 0;
        foreach (var t in tracks)
        {
            if (t == null) continue;
            if (t.DiscNumber <= 0) t.DiscNumber = 1;
            if (t.TrackNumber > 0) continue;
            ApplyFileNameTrackNumber(t);
            if (t.TrackNumber > 0) { changed++; continue; }
            if (string.IsNullOrWhiteSpace(t.FilePath)) continue;

            global::Android.Media.MediaMetadataRetriever? mmr = null;
            try
            {
                mmr = new global::Android.Media.MediaMetadataRetriever();
                if (t.FilePath!.StartsWith("content://", StringComparison.OrdinalIgnoreCase) && ctx != null)
                {
                    var uri = global::Android.Net.Uri.Parse(t.FilePath);
                    if (uri == null) continue;
                    mmr.SetDataSource(ctx, uri);
                }
                else
                {
                    mmr.SetDataSource(t.FilePath);
                }
                string? tr = mmr.ExtractMetadata(global::Android.Media.MetadataKey.CdTrackNumber);
                string? ds = mmr.ExtractMetadata(global::Android.Media.MetadataKey.DiscNumber);
                int track = ParseLeadingInt(tr);
                int disc = ParseLeadingInt(ds);
                if (track > 0)
                {
                    t.TrackNumber = track;
                    changed++;
                }
                if (disc > 0) t.DiscNumber = disc;
            }
            catch { }
            finally
            {
                try { mmr?.Release(); } catch { }
                try { mmr?.Dispose(); } catch { }
            }
        }
        return changed;
    }

    private static int ParseLeadingInt(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        string s = value!.Trim();
        int i = 0;
        while (i < s.Length && s[i] >= '0' && s[i] <= '9' && i < 4) i++;
        if (i == 0) return 0;
        return int.TryParse(s.Substring(0, i), out int v) ? v : 0;
    }
}
