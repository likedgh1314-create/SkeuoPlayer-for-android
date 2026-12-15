using System;
using System.Collections.Generic;
using System.IO;
using Android.Content;
using Android.Database;
using Android.Provider;
using SkeuoPlayer.Core.Model;

using Uri = global::Android.Net.Uri;

namespace SkeuoPlayer.Android.Audio;

internal static class MediaLibrary
{
    private static readonly HashSet<string> SupportedExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma",
        ".ogg", ".oga", ".opus", ".aiff", ".aif", ".ape", ".alac", ".mp4"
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
    private const string MimeDirectory = "vnd.android.document/directory";
    private const string AlbumArtBase = "content://media/external/audio/albumart";

    public const int MinTrackDurationMs = 30000;

    public const int AlbumArtBudget = 240;

    public static bool IsSupported(string? pathOrName)
    {
        if (string.IsNullOrEmpty(pathOrName)) return false;
        string ext = Path.GetExtension(pathOrName) ?? string.Empty;
        return SupportedExt.Contains(ext);
    }

    public static List<TrackInfo> ScanMediaStore(Context ctx)
    {
        var list = new List<TrackInfo>();
        var resolver = ctx.ContentResolver;
        if (resolver == null) return list;

        string[] projection = { ColId, ColData, ColTitle, ColArtist, ColAlbum, ColAlbumId, ColDisplayName, ColDuration, ColYear };
        ICursor? cursor = null;
        try
        {

            cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection,
                "is_music=1", null, null);
            if (cursor == null)
                cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection, null, null, null);
            if (cursor == null) return list;

            int iId = cursor.GetColumnIndex(ColId);
            int iData = cursor.GetColumnIndex(ColData);
            int iTitle = cursor.GetColumnIndex(ColTitle);
            int iArtist = cursor.GetColumnIndex(ColArtist);
            int iAlbum = cursor.GetColumnIndex(ColAlbum);
            int iAlbumId = cursor.GetColumnIndex(ColAlbumId);
            int iName = cursor.GetColumnIndex(ColDisplayName);
            int iDur = cursor.GetColumnIndex(ColDuration);
            int iYear = cursor.GetColumnIndex(ColYear);

            while (cursor.MoveToNext())
            {
                string? path = iData >= 0 ? cursor.GetString(iData) : null;
                string? displayName = iName >= 0 ? cursor.GetString(iName) : null;
                string title = iTitle >= 0 ? (cursor.GetString(iTitle) ?? string.Empty) : string.Empty;
                long id = iId >= 0 ? cursor.GetLong(iId) : 0;
                int durationMs = iDur >= 0 ? (int)Math.Max(0, cursor.GetLong(iDur)) : 0;

                if (durationMs > 0 && durationMs < MinTrackDurationMs) continue;

                if (!IsSupported(path))
                {

                    if (id <= 0 || (!IsSupported(displayName) && !IsSupported(title))) continue;

                    var rowUri = ContentUris.WithAppendedId(MediaStore.Audio.Media.ExternalContentUri!, id);
                    if (rowUri == null) continue;
                    path = rowUri.ToString();
                    if (string.IsNullOrEmpty(path)) continue;
                }

                var track = new TrackInfo
                {
                    FilePath = path!,
                    Title = string.IsNullOrWhiteSpace(title)
                        ? (Path.GetFileNameWithoutExtension(displayName ?? path) ?? string.Empty)
                        : title,
                    Artist = iArtist >= 0 ? (cursor.GetString(iArtist) ?? string.Empty) : string.Empty,
                    Album = iAlbum >= 0 ? (cursor.GetString(iAlbum) ?? string.Empty) : string.Empty,
                    DurationMs = durationMs,
                    Year = iYear >= 0 ? (int)Math.Max(0, cursor.GetLong(iYear)) : 0
                };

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
            return bytes.Length > 0 ? bytes : null;
        }
        catch
        {
            return null;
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

                if (!IsSupported(name)) continue;

                var docUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, childId!);
                if (docUri == null) continue;

                outList.Add(new TrackInfo
                {
                    FilePath = docUri.ToString()!,
                    Title = Path.GetFileNameWithoutExtension(name ?? string.Empty) ?? string.Empty
                });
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
}
