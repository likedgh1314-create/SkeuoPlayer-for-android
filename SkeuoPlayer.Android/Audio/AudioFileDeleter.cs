using System;
using System.Collections.Generic;
using Android.App;
using Android.Content;
using Android.Net;
using Android.OS;
using Android.Provider;
using Uri = Android.Net.Uri;
namespace SkeuoPlayer.Android.Audio;
public enum AudioDeleteOutcome
{
    Deleted,
    NeedConsent,
    NeedTree,
    Failed
}
public static class AudioFileDeleter
{
    public static AudioDeleteOutcome Delete(Context? context, string? path, out IntentSender? consent)
    {
        consent = null;
        if (context == null || string.IsNullOrWhiteSpace(path)) return AudioDeleteOutcome.Failed;
        try
        {
            if (path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
                return DeleteDocument(context, path, out consent);
            return DeleteFile(context, path, out consent);
        }
        catch
        {
            consent = null;
            return AudioDeleteOutcome.Failed;
        }
    }
    private static AudioDeleteOutcome DeleteDocument(Context context, string path, out IntentSender? consent)
    {
        consent = null;
        Uri? uri;
        try { uri = Uri.Parse(path); }
        catch { return AudioDeleteOutcome.Failed; }
        if (uri == null) return AudioDeleteOutcome.Failed;
        var resolver = context.ContentResolver;
        if (resolver == null) return AudioDeleteOutcome.NeedTree;
        if (string.Equals(uri.Authority, "media", StringComparison.OrdinalIgnoreCase))
            return DeleteMediaUri(resolver, uri, out consent);
        var outcome = TryDeleteDocument(resolver, uri);
        if (outcome == AudioDeleteOutcome.Deleted) return AudioDeleteOutcome.Deleted;
        return AudioDeleteOutcome.NeedTree;
    }
    private static AudioDeleteOutcome TryDeleteDocument(ContentResolver resolver, Uri uri)
    {
        try
        {
            if (DocumentsContract.DeleteDocument(resolver, uri)) return AudioDeleteOutcome.Deleted;
        }
        catch (Java.IO.FileNotFoundException) { return AudioDeleteOutcome.Deleted; }
        catch (Java.Lang.SecurityException) { return AudioDeleteOutcome.NeedTree; }
        catch { }
        try
        {
            if (resolver.Delete(uri, null, null) > 0) return AudioDeleteOutcome.Deleted;
        }
        catch (Java.IO.FileNotFoundException) { return AudioDeleteOutcome.Deleted; }
        catch (Java.Lang.SecurityException) { return AudioDeleteOutcome.NeedTree; }
        catch { }
        return AudioDeleteOutcome.Failed;
    }
    private static AudioDeleteOutcome DeleteMediaUri(ContentResolver resolver, Uri item, out IntentSender? consent)
    {
        consent = null;
        try
        {
            if (resolver.Delete(item, null, null) > 0) return AudioDeleteOutcome.Deleted;
        }
        catch (RecoverableSecurityException rec)
        {
            try { consent = rec.UserAction?.ActionIntent?.IntentSender; }
            catch { consent = null; }
            if (consent != null) return AudioDeleteOutcome.NeedConsent;
        }
        catch (Java.Lang.SecurityException)
        {
        }
        catch
        {
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
            try
            {
                var request = MediaStore.CreateDeleteRequest(resolver, new List<Uri> { item });
                consent = request?.IntentSender;
            }
            catch { consent = null; }
            if (consent != null) return AudioDeleteOutcome.NeedConsent;
        }
        return AudioDeleteOutcome.NeedTree;
    }
    private static AudioDeleteOutcome DeleteFile(Context context, string path, out IntentSender? consent)
    {
        consent = null;
        bool existed = false;
        try
        {
            var file = new Java.IO.File(path);
            existed = file.Exists();
            if (existed && file.Delete()) return AudioDeleteOutcome.Deleted;
        }
        catch { }
        Uri? item = FindMediaStoreItem(context, path);
        if (item == null) return existed ? AudioDeleteOutcome.NeedTree : AudioDeleteOutcome.Deleted;
        var resolver = context.ContentResolver;
        if (resolver == null) return AudioDeleteOutcome.NeedTree;
        return DeleteMediaUri(resolver, item, out consent);
    }
    public static AudioDeleteOutcome DeleteUnderTree(Context? context, Uri? treeUri, string? path)
    {
        if (context == null || treeUri == null || string.IsNullOrWhiteSpace(path)) return AudioDeleteOutcome.Failed;
        var resolver = context.ContentResolver;
        if (resolver == null) return AudioDeleteOutcome.Failed;
        string? docId = null;
        try
        {
            if (path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            {
                Uri? old = Parse(path);
                if (old != null) docId = DocumentsContract.GetDocumentId(old);
            }
            else
            {
                docId = PathToDocumentId(path!);
            }
        }
        catch { docId = null; }
        string? rootId = null;
        try { rootId = DocumentsContract.GetTreeDocumentId(treeUri); }
        catch { rootId = null; }
        if (!string.IsNullOrEmpty(docId) && !string.IsNullOrEmpty(rootId) && IsUnderRoot(docId!, rootId!))
        {
            Uri? target = null;
            try { target = DocumentsContract.BuildDocumentUriUsingTree(treeUri, docId!); }
            catch { target = null; }
            if (target != null)
            {
                var outcome = TryDeleteDocument(resolver, target);
                if (outcome == AudioDeleteOutcome.Deleted) return AudioDeleteOutcome.Deleted;
                if (outcome == AudioDeleteOutcome.NeedTree) return AudioDeleteOutcome.NeedTree;
            }
        }
        if (path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            Uri? old = Parse(path);
            if (old != null)
            {
                var outcome = TryDeleteDocument(resolver, old);
                if (outcome == AudioDeleteOutcome.Deleted) return AudioDeleteOutcome.Deleted;
            }
        }
        return AudioDeleteOutcome.NeedTree;
    }
    private static Uri? Parse(string path)
    {
        try { return Uri.Parse(path); }
        catch { return null; }
    }
    private static string? PathToDocumentId(string path)
    {
        string p = path.Replace('\\', '/');
        if (p.StartsWith("/storage/emulated/0/", StringComparison.Ordinal))
            return "primary:" + p.Substring("/storage/emulated/0/".Length);
        if (p.StartsWith("/sdcard/", StringComparison.Ordinal))
            return "primary:" + p.Substring("/sdcard/".Length);
        if (p.StartsWith("/mnt/media_rw/", StringComparison.Ordinal))
            return SplitVolume(p.Substring("/mnt/media_rw/".Length));
        if (p.StartsWith("/storage/", StringComparison.Ordinal))
            return SplitVolume(p.Substring("/storage/".Length));
        return null;
    }
    private static string? SplitVolume(string rest)
    {
        int slash = rest.IndexOf('/');
        if (slash <= 0 || slash + 1 >= rest.Length) return null;
        return rest.Substring(0, slash) + ":" + rest.Substring(slash + 1);
    }
    private static bool IsUnderRoot(string docId, string rootId)
    {
        int a = docId.IndexOf(':');
        int b = rootId.IndexOf(':');
        if (a < 0 || b < 0) return false;
        string volumeA = docId.Substring(0, a);
        string volumeB = rootId.Substring(0, b);
        if (!string.Equals(volumeA, volumeB, StringComparison.OrdinalIgnoreCase)) return false;
        string pathA = docId.Substring(a + 1).Trim('/');
        string pathB = rootId.Substring(b + 1).Trim('/');
        if (pathB.Length == 0) return true;
        return pathA.Equals(pathB, StringComparison.Ordinal)
            || pathA.StartsWith(pathB + "/", StringComparison.Ordinal);
    }
    public static bool Exists(Context? context, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            if (path!.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            {
                var resolver = context?.ContentResolver;
                if (resolver == null) return false;
                Uri? uri = Parse(path);
                if (uri == null) return false;
                try
                {
                    using var cursor = resolver.Query(uri,
                        new[] { DocumentsContract.Document.ColumnDocumentId }, null, null, null);
                    if (cursor != null && cursor.MoveToFirst()) return true;
                }
                catch { }
                try
                {
                    using var pfd = resolver.OpenFileDescriptor(uri, "r");
                    if (pfd != null) return true;
                }
                catch { }
                return false;
            }
            return new Java.IO.File(path).Exists();
        }
        catch { return false; }
    }
    private static IEnumerable<string> VolumeNames(Context context)
    {
        var list = new List<string>();
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            try
            {
                var names = MediaStore.GetExternalVolumeNames(context);
                if (names != null)
                {
                    foreach (var name in names)
                    {
                        if (!string.IsNullOrWhiteSpace(name)) list.Add(name!);
                    }
                }
            }
            catch { }
        }
        if (list.Count == 0) list.Add("external");
        return list;
    }
    private static Uri? AudioCollection(string volume)
    {
        try
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
                return MediaStore.Audio.Media.GetContentUri(volume);
            return MediaStore.Audio.Media.ExternalContentUri;
        }
        catch { return null; }
    }
    private static Uri? FindMediaStoreItem(Context context, string path)
    {
        var resolver = context.ContentResolver;
        if (resolver == null) return null;
        foreach (var volume in VolumeNames(context))
        {
            Uri? collection = AudioCollection(volume);
            if (collection == null) continue;
            long id = QueryId(resolver, collection, path);
            if (id > 0) return ContentUris.WithAppendedId(collection, id);
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            try
            {
                Uri merged = MediaStore.Audio.Media.GetContentUri(MediaStore.VolumeExternal);
                string? volume = QueryVolume(resolver, merged, path);
                if (!string.IsNullOrEmpty(volume))
                {
                    Uri? collection = AudioCollection(volume!);
                    if (collection != null)
                    {
                        long id = QueryId(resolver, collection, path);
                        if (id > 0) return ContentUris.WithAppendedId(collection, id);
                    }
                }
            }
            catch { }
        }
        return null;
    }
    private static long QueryId(ContentResolver resolver, Uri collection, string path)
    {
        try
        {
            var projection = new[] { MediaStore.Audio.Media.InterfaceConsts.Id };
            string selection = MediaStore.Audio.Media.InterfaceConsts.Data + "=?";
            using var cursor = resolver.Query(collection, projection, selection, new[] { path }, null);
            if (cursor != null && cursor.MoveToFirst()) return cursor.GetLong(0);
        }
        catch { }
        return 0;
    }
    private static string? QueryVolume(ContentResolver resolver, Uri collection, string path)
    {
        try
        {
            var projection = new[] { MediaStore.Audio.Media.InterfaceConsts.Id, MediaStore.MediaColumns.VolumeName };
            string selection = MediaStore.Audio.Media.InterfaceConsts.Data + "=?";
            using var cursor = resolver.Query(collection, projection, selection, new[] { path }, null);
            if (cursor != null && cursor.MoveToFirst())
            {
                int idx = cursor.GetColumnIndex(MediaStore.MediaColumns.VolumeName);
                if (idx >= 0) return cursor.GetString(idx);
            }
        }
        catch { }
        return null;
    }
}
