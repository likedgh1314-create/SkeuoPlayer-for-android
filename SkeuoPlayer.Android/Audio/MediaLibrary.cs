using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    private const string ColSampleRate = "samplerate";
    private const string ColBitsPerSample = "bits_per_sample";
    private const string ColIsRingtone = "is_ringtone";
    private const string ColTrackNumber = "track";
    private const string ColDiscNumber = "disc_number";
    private const string ColAlbumArtist = "album_artist";
    private const string ColComposer = "composer";
    private const string ColBucketId = "bucket_id";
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
    internal static bool IsAudioMime(string? mime)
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
    internal sealed class ColIdx
    {
        public int Id = -1, Data = -1, Title = -1, Artist = -1, Album = -1, AlbumId = -1;
        public int Name = -1, Mime = -1, Dur = -1, Year = -1, Size = -1, Ringtone = -1;
        public int RelPath = -1, Bitrate = -1, Track = -1, Disc = -1, AlbumArtist = -1;
        public int Composer = -1, SampleRate = -1, Bits = -1, BucketId = -1;
    }
    internal static List<string> BuildProjectionList(out bool wantSpecCols)
    {
        var list = new List<string>
        {
            ColId, ColData, ColTitle, ColArtist, ColAlbum, ColAlbumId, ColDisplayName, ColMime,
            ColDuration, ColYear, ColSize, ColIsRingtone, ColTrackNumber, ColAlbumArtist, ColComposer,
            ColBucketId
        };
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            list.Add(ColDiscNumber);
            list.Add(ColRelativePath);
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R) list.Add(ColBitrate);
        wantSpecCols = (int)Build.VERSION.SdkInt >= 36;
        if (wantSpecCols)
        {
            list.Add(ColSampleRate);
            list.Add(ColBitsPerSample);
        }
        return list;
    }
    internal static string[] BuildCoreProjection()
    {
        return new[]
        {
            ColId, ColData, ColTitle, ColArtist, ColAlbum, ColAlbumId, ColDisplayName, ColMime,
            ColDuration, ColYear, ColSize, ColIsRingtone, ColTrackNumber
        };
    }
    internal static ColIdx ResolveCols(ICursor c, bool wantSpec)
    {
        var x = new ColIdx();
        x.Id = c.GetColumnIndex(ColId);
        x.Data = c.GetColumnIndex(ColData);
        x.Title = c.GetColumnIndex(ColTitle);
        x.Artist = c.GetColumnIndex(ColArtist);
        x.Album = c.GetColumnIndex(ColAlbum);
        x.AlbumId = c.GetColumnIndex(ColAlbumId);
        x.Name = c.GetColumnIndex(ColDisplayName);
        x.Mime = c.GetColumnIndex(ColMime);
        x.Dur = c.GetColumnIndex(ColDuration);
        x.Year = c.GetColumnIndex(ColYear);
        x.Size = c.GetColumnIndex(ColSize);
        x.Ringtone = c.GetColumnIndex(ColIsRingtone);
        x.RelPath = c.GetColumnIndex(ColRelativePath);
        x.Bitrate = c.GetColumnIndex(ColBitrate);
        x.Track = c.GetColumnIndex(ColTrackNumber);
        x.Disc = c.GetColumnIndex(ColDiscNumber);
        x.AlbumArtist = c.GetColumnIndex(ColAlbumArtist);
        x.Composer = c.GetColumnIndex(ColComposer);
        x.BucketId = c.GetColumnIndex(ColBucketId);
        if (wantSpec)
        {
            x.SampleRate = c.GetColumnIndex(ColSampleRate);
            x.Bits = c.GetColumnIndex(ColBitsPerSample);
        }
        return x;
    }
    private static ICursor? QueryCursor(ContentResolver resolver, string[] projection,
        string? selection, string[]? args)
    {
        ICursor? cursor = null;
        try
        {
            cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection, selection, args, null);
        }
        catch { }
        if (cursor == null)
        {
            try { cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection, null, null, null); }
            catch { }
        }
        return cursor;
    }
    internal static string NormalizeFolderPath(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return string.Empty;
        string p = folder.Replace('\\', '/').Trim();
        while (p.EndsWith("/")) p = p.Substring(0, p.Length - 1);
        return p;
    }
    internal static string EscapeLike(string s) =>
        s.Replace("%", "\\%").Replace("_", "\\_");
    internal static TrackInfo? ReadTrack(ICursor cursor, ColIdx col)
    {
        string? path = col.Data >= 0 ? cursor.GetString(col.Data) : null;
        string? displayName = col.Name >= 0 ? cursor.GetString(col.Name) : null;
        string? mime = col.Mime >= 0 ? cursor.GetString(col.Mime) : null;
        string title = col.Title >= 0 ? (cursor.GetString(col.Title) ?? string.Empty) : string.Empty;
        long id = col.Id >= 0 ? cursor.GetLong(col.Id) : 0;
        int durationMs = col.Dur >= 0 ? (int)Math.Max(0, cursor.GetLong(col.Dur)) : 0;
        long sizeBytes = col.Size >= 0 ? cursor.GetLong(col.Size) : 0;
        string? relativePath = col.RelPath >= 0 ? cursor.GetString(col.RelPath) : null;
        bool ringtoneFlag = col.Ringtone >= 0 && cursor.GetInt(col.Ringtone) == 1;
        long bitrateBps = col.Bitrate >= 0 ? cursor.GetLong(col.Bitrate) : 0;
        int rawTrack = col.Track >= 0 ? cursor.GetInt(col.Track) : 0;
        int rawDisc = col.Disc >= 0 ? cursor.GetInt(col.Disc) : 0;
        if (rawTrack >= 100 && rawDisc <= 0)
        {
            rawDisc = rawTrack / 100;
            rawTrack = rawTrack % 100;
        }
        if (IsVideoMime(mime) || IsVideoFile(displayName) || IsVideoFile(path)) return null;
        if (durationMs > 0 && durationMs < MinTrackDurationMs) return null;
        bool isOgg = IsOggTrack(displayName, title, path, mime);
        int estimatedKbps = 0;
        if (bitrateBps > 0) estimatedKbps = (int)(bitrateBps / 1000);
        else if (sizeBytes > 0 && durationMs > 0) estimatedKbps = (int)(sizeBytes * 8 / durationMs);
        if (isOgg)
        {
            if (ringtoneFlag || IsRingtonePath(path) || IsRingtonePath(relativePath)) return null;
            if (estimatedKbps > 0 && estimatedKbps < MinOggBitrateKbps) return null;
        }
        bool supported = IsSupported(displayName) || IsSupported(title)
                         || IsAudioMime(mime) || IsSupported(path);
        if (!supported) return null;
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
        if (string.IsNullOrEmpty(path)) return null;
        string nameSource = !string.IsNullOrWhiteSpace(displayName)
            ? displayName!
            : (path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase)
                ? (string.IsNullOrWhiteSpace(title) ? path : title)
                : path);
        string albumArtist = col.AlbumArtist >= 0 ? TrackInfo.NormalizeField(cursor.GetString(col.AlbumArtist)) : string.Empty;
        string composer = col.Composer >= 0 ? TrackInfo.NormalizeField(cursor.GetString(col.Composer)) : string.Empty;
        var track = new TrackInfo
        {
            FilePath = path!,
            FileName = !string.IsNullOrWhiteSpace(displayName)
                ? displayName!
                : (Path.GetFileName(originalDataPath ?? string.Empty) ?? string.Empty),
            Title = TrackInfo.NormalizeField(string.IsNullOrWhiteSpace(title)
                ? (Path.GetFileNameWithoutExtension(nameSource) ?? string.Empty)
                : title),
            Artist = TrackInfo.NormalizeField(col.Artist >= 0 ? cursor.GetString(col.Artist) : null),
            Album = TrackInfo.NormalizeField(col.Album >= 0 ? cursor.GetString(col.Album) : null),
            AlbumArtist = albumArtist,
            Composer = composer,
            DurationMs = durationMs,
            FileSizeBytes = sizeBytes,
            Year = col.Year >= 0 ? (int)Math.Max(0, cursor.GetLong(col.Year)) : 0,
            DiscNumber = rawDisc > 0 ? rawDisc : 1,
            TrackNumber = rawTrack,
            IsOgg = isOgg
        };
        if (isOgg && estimatedKbps > 0) track.SourceBitrateKbps = estimatedKbps;
        if (col.SampleRate >= 0)
        {
            int sr = (int)Math.Max(0, cursor.GetLong(col.SampleRate));
            if (sr > 0 && sr <= 768000) track.SourceSampleRate = sr;
        }
        if (col.Bits >= 0)
        {
            int bps = (int)Math.Max(0, cursor.GetLong(col.Bits));
            if (bps >= 4 && bps <= 64) track.SourceBitsPerSample = bps;
        }
        if (IsAudioMime(mime)) track.SourceCodec = mime;
        if (track.SourceBitrateKbps <= 0 && estimatedKbps > 0 && estimatedKbps < 100000)
            track.SourceBitrateKbps = estimatedKbps;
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
        track.MediaStoreAlbumId = col.AlbumId >= 0 ? cursor.GetLong(col.AlbumId) : 0;
        return track;
    }
    public static List<TrackInfo> ScanMediaStore(Context ctx)
    {
        var list = new List<TrackInfo>();
        var resolver = ctx.ContentResolver;
        if (resolver == null) return list;
        var projectionList = BuildProjectionList(out bool wantSpecCols);
        string[] baseProjection = projectionList.ToArray();
        string[] projection = projectionList.ToArray();
        string[] coreProjection =
        {
            ColId, ColData, ColTitle, ColArtist, ColAlbum, ColAlbumId, ColDisplayName, ColMime,
            ColDuration, ColYear, ColSize, ColIsRingtone, ColTrackNumber
        };
        ICursor? cursor = null;
        try
        {
            cursor = QueryCursor(resolver, projection, "is_music=1", null);
            if (cursor == null && wantSpecCols)
                cursor = QueryCursor(resolver, baseProjection, "is_music=1", null);
            if (cursor == null && projection.Length != coreProjection.Length)
                cursor = QueryCursor(resolver, coreProjection, "is_music=1", null);
            if (cursor == null) return list;
            var col = ResolveCols(cursor, wantSpecCols);
            while (cursor.MoveToNext())
            {
                var t = ReadTrack(cursor, col);
                if (t != null) list.Add(t);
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
    public static List<TrackInfo> ScanFolderByMediaStore(Context ctx, string folder)
    {
        var list = new List<TrackInfo>();
        var resolver = ctx?.ContentResolver;
        if (resolver == null || string.IsNullOrWhiteSpace(folder)) return list;
        string norm = NormalizeFolderPath(folder);
        if (string.IsNullOrEmpty(norm)) return list;
        var projectionList = BuildProjectionList(out bool wantSpecCols);
        string[] baseProjection = projectionList.ToArray();
        string[] projection = projectionList.ToArray();
        string pattern = EscapeLike(norm) + "/%";
        ICursor? cursor = null;
        try
        {
            cursor = QueryCursor(resolver, projection, "is_music=1 AND _data LIKE ? ESCAPE '\\'", new[] { pattern });
            if (cursor == null && wantSpecCols)
                cursor = QueryCursor(resolver, baseProjection, "is_music=1 AND _data LIKE ? ESCAPE '\\'", new[] { pattern });
            if (cursor == null) return list;
            var col = ResolveCols(cursor, wantSpecCols);
            var candidates = new List<(TrackInfo Track, long Bucket)>();
            var bucketCounts = new Dictionary<long, int>();
            while (cursor.MoveToNext())
            {
                var t = ReadTrack(cursor, col);
                if (t == null) continue;
                long bucket = col.BucketId >= 0 ? cursor.GetLong(col.BucketId) : 0;
                candidates.Add((t, bucket));
                if (bucket > 0) bucketCounts[bucket] = bucketCounts.TryGetValue(bucket, out int n) ? n + 1 : 1;
            }
            long dominantBucket = 0;
            int bestCount = 0;
            foreach (var kv in bucketCounts)
            {
                if (kv.Value > bestCount) { bestCount = kv.Value; dominantBucket = kv.Key; }
            }
            foreach (var cand in candidates)
            {
                if (dominantBucket > 0 && cand.Bucket > 0 && cand.Bucket != dominantBucket) continue;
                list.Add(cand.Track);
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
        var albumIds = new List<long>();
        var seen = new HashSet<long>();
        foreach (var t in tracks)
        {
            if (t == null || t.MediaStoreAlbumId <= 0) continue;
            if (t.CoverBytes != null && t.CoverBytes.Length > 0) continue;
            if (seen.Add(t.MediaStoreAlbumId)) albumIds.Add(t.MediaStoreAlbumId);
            if (albumIds.Count >= budget) break;
        }
        if (albumIds.Count == 0) return;
        var cache = new Dictionary<long, byte[]?>();
        var gate = new object();
        using var sem = new SemaphoreSlim(3);
        var tasks = albumIds.Select(id => Task.Run(async () =>
        {
            await sem.WaitAsync().ConfigureAwait(false);
            try
            {
                byte[]? art = ReadAlbumArt(resolver, id);
                lock (gate) cache[id] = art;
            }
            catch { }
            finally { sem.Release(); }
        })).ToArray();
        Task.WhenAll(tasks).GetAwaiter().GetResult();
        foreach (var t in tracks)
        {
            if (t == null || t.MediaStoreAlbumId <= 0) continue;
            if (t.CoverBytes != null && t.CoverBytes.Length > 0) continue;
            if (cache.TryGetValue(t.MediaStoreAlbumId, out byte[]? art) && art != null && art.Length > 0)
                t.CoverBytes = art;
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
    public static void EnrichMissingMetadata(Context? ctx, IList<TrackInfo>? tracks)
    {
        if (tracks == null || tracks.Count == 0) return;
        const int MaxEnrichPerScan = 400;
        var pending = new List<TrackInfo>();
        foreach (var t in tracks)
        {
            if (t == null || string.IsNullOrWhiteSpace(t.FilePath)) continue;
            bool artistMissing = string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Artist)) || t.Artist.Contains('�');
            bool aaMissing = string.IsNullOrEmpty(TrackInfo.NormalizeField(t.AlbumArtist)) || t.AlbumArtist.Contains('�');
            if (!artistMissing && !aaMissing) continue;
            if (pending.Count >= MaxEnrichPerScan) break;
            bool isContentUri = t.FilePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase);
            if (!isContentUri && !IsSupported(t.FilePath) && !IsSupported(t.FileName)) continue;
            pending.Add(t);
        }
        if (pending.Count == 0) return;
        using var sem = new SemaphoreSlim(3);
        var tasks = pending.Select(t => Task.Run(async () =>
        {
            await sem.WaitAsync().ConfigureAwait(false);
            try { EnrichOne(ctx, t); } finally { sem.Release(); }
        })).ToArray();
        Task.WhenAll(tasks).GetAwaiter().GetResult();
    }
    internal static void EnrichOne(Context? ctx, TrackInfo t)
    {
        bool artistMissing = string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Artist)) || t.Artist.Contains('�');
        bool aaMissing = string.IsNullOrEmpty(TrackInfo.NormalizeField(t.AlbumArtist)) || t.AlbumArtist.Contains('�');
        global::Android.Media.MediaMetadataRetriever? mmr = null;
        try
        {
            mmr = new global::Android.Media.MediaMetadataRetriever();
            bool isContentUri = t.FilePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase);
            if (isContentUri && ctx != null)
            {
                var uri = Uri.Parse(t.FilePath);
                if (uri == null) return;
                mmr.SetDataSource(ctx, uri);
            }
            else
            {
                mmr.SetDataSource(t.FilePath);
            }
            string mmrArtist = TrackInfo.NormalizeField(mmr.ExtractMetadata(global::Android.Media.MetadataKey.Artist));
            string mmrAlbumArtist = TrackInfo.NormalizeField(SafeExtract(mmr, 7));
            string mmrAuthor = TrackInfo.NormalizeField(SafeExtract(mmr, 4));
            string mmrComposer = TrackInfo.NormalizeField(mmr.ExtractMetadata(global::Android.Media.MetadataKey.Composer));
            string mmrAlbum = TrackInfo.NormalizeField(mmr.ExtractMetadata(global::Android.Media.MetadataKey.Album));
            string mmrTitle = TrackInfo.NormalizeField(mmr.ExtractMetadata(global::Android.Media.MetadataKey.Title));
            if (aaMissing && mmrAlbumArtist.Length > 0)
                t.AlbumArtist = mmrAlbumArtist;
            if (string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Composer)) && mmrComposer.Length > 0)
                t.Composer = mmrComposer;
            if (artistMissing)
            {
                if (mmrArtist.Length > 0) t.Artist = mmrArtist;
                else if (mmrAlbumArtist.Length > 0) t.Artist = mmrAlbumArtist;
                else if (mmrAuthor.Length > 0) t.Artist = mmrAuthor;
            }
            if (string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Album)) && mmrAlbum.Length > 0) t.Album = mmrAlbum;
            if (string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Title)) && mmrTitle.Length > 0) t.Title = mmrTitle;
        }
        catch { }
        finally
        {
            try { mmr?.Release(); } catch { }
            try { mmr?.Dispose(); } catch { }
        }
    }
    private static string? SafeExtract(global::Android.Media.MediaMetadataRetriever mmr, int keyCode)
    {
        try { return mmr.ExtractMetadata(keyCode); } catch { return null; }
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
