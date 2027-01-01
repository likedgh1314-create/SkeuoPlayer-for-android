using System;
using System.Collections.Generic;
using System.IO;
using Android.Content;
using Android.Database;
using Android.Net;
using Android.OS;
using Uri = Android.Net.Uri;
namespace SkeuoPlayer.Android.Audio;
[ContentProvider(new[] { Authority }, Exported = false, GrantUriPermissions = true)]
public sealed class ShareFileProvider : ContentProvider
{
    public const string Authority = "com.skeuo.player.share";
    private const string UriPrefix = "content://" + Authority + "/f/";
    public static Uri BuildUri(string path, string? displayName = null)
    {
        string b64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(path ?? string.Empty))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
        string name = CleanName(displayName, path);
        string tail = IsPlainSafe(name) ? name : Uri.Encode(name)!;
        return Uri.Parse(UriPrefix + b64 + "/" + tail)!;
    }
    private static bool IsPlainSafe(string name)
    {
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c)) continue;
            switch (c)
            {
                case ' ':
                case '-':
                case '_':
                case '.':
                case '(':
                case ')':
                case '[':
                case ']':
                case '+':
                case '~':
                case '!':
                case ',':
                case '&':
                case '\'':
                    continue;
                default:
                    return false;
            }
        }
        return true;
    }
    private static string CleanName(string? displayName, string? path)
    {
        string name = (displayName ?? string.Empty).Trim();
        if (name.Length == 0) name = Path.GetFileName(path ?? string.Empty);
        var chars = new char[name.Length];
        int count = 0;
        foreach (char c in name)
        {
            if (c == '/' || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"'
                || c == '<' || c == '>' || c == '|' || char.IsControl(c))
                continue;
            chars[count++] = c;
        }
        name = new string(chars, 0, count).Trim();
        if (name.Length == 0) name = "audio";
        if (Path.GetExtension(name).Length == 0)
        {
            string ext = Path.GetExtension(path ?? string.Empty);
            if (ext.Length > 0) name += ext;
        }
        if (name.Length > 96) name = name.Substring(0, 96);
        return name;
    }
    public static string MimeOf(string? path)
    {
        string ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
        switch (ext)
        {
            case ".mp3": return "audio/mpeg";
            case ".flac": return "audio/flac";
            case ".wav":
            case ".wave": return "audio/wav";
            case ".m4a":
            case ".mp4": return "audio/mp4";
            case ".aac": return "audio/aac";
            case ".ogg":
            case ".oga": return "audio/ogg";
            case ".opus": return "audio/opus";
            case ".wma": return "audio/x-ms-wma";
            case ".ape": return "audio/x-ape";
            case ".aiff":
            case ".aif": return "audio/x-aiff";
            case ".dsf": return "audio/x-dsf";
            case ".dff": return "audio/x-dff";
            default: return "audio/*";
        }
    }
    private static bool IsAudioExtension(string path)
    {
        string ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
        switch (ext)
        {
            case ".mp3":
            case ".flac":
            case ".wav":
            case ".wave":
            case ".m4a":
            case ".mp4":
            case ".aac":
            case ".ogg":
            case ".oga":
            case ".opus":
            case ".wma":
            case ".ape":
            case ".aiff":
            case ".aif":
            case ".dsf":
            case ".dff":
            case ".alac":
                return true;
            default:
                return false;
        }
    }
    private static bool IsAllowedDocumentProvider(string? authority)
    {
        if (string.IsNullOrEmpty(authority)) return false;
        switch (authority)
        {
            case "com.android.externalstorage.documents":
            case "com.android.providers.media.documents":
            case "com.android.providers.downloads.documents":
                return true;
            default:
                return false;
        }
    }
    private static string? Decode(Uri? uri)
    {
        var segments = uri?.PathSegments;
        if (segments == null || segments.Count < 2) return null;
        string? segment = segments[1];
        if (string.IsNullOrWhiteSpace(segment)) return null;
        string b64 = segment!.Replace('-', '+').Replace('_', '/');
        switch (b64.Length % 4)
        {
            case 2: b64 += "=="; break;
            case 3: b64 += "="; break;
        }
        try
        {
            string value = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b64));
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch { return null; }
    }
    private static string? DisplayNameOf(Uri? uri)
    {
        var segments = uri?.PathSegments;
        if (segments == null || segments.Count < 3) return null;
        string name = (segments[2] ?? string.Empty).Trim();
        return name.Length == 0 ? null : name;
    }
    private static Uri? ResolveSource(Uri? uri)
    {
        string? value = Decode(uri);
        if (value == null) return null;
        if (value.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            Uri? source;
            try { source = Uri.Parse(value); }
            catch { return null; }
            if (source == null) return null;
            if (!IsAllowedDocumentProvider(source.Authority)) return null;
            if (source.Scheme != null && !string.Equals(source.Scheme, "content", StringComparison.OrdinalIgnoreCase)) return null;
            return source;
        }
        if (value.IndexOf("..", StringComparison.Ordinal) >= 0) return null;
        if (!value.StartsWith("/storage/", StringComparison.Ordinal)
            && !value.StartsWith("/sdcard/", StringComparison.Ordinal)
            && !value.StartsWith("/mnt/", StringComparison.Ordinal)
            && !value.StartsWith("/data/media/", StringComparison.Ordinal))
            return null;
        if (!IsAudioExtension(value)) return null;
        try { return Uri.FromFile(new Java.IO.File(value)); }
        catch { return null; }
    }
    private static string? ResolvePath(Uri? uri)
    {
        string? value = Decode(uri);
        if (value == null) return null;
        if (value.StartsWith("content://", StringComparison.OrdinalIgnoreCase)) return null;
        if (value.IndexOf("..", StringComparison.Ordinal) >= 0) return null;
        if (!value.StartsWith("/storage/", StringComparison.Ordinal)
            && !value.StartsWith("/sdcard/", StringComparison.Ordinal)
            && !value.StartsWith("/mnt/", StringComparison.Ordinal)
            && !value.StartsWith("/data/media/", StringComparison.Ordinal))
            return null;
        if (!IsAudioExtension(value)) return null;
        return value;
    }
    public override bool OnCreate() => true;
    public override string? GetType(Uri uri)
    {
        string? value = Decode(uri);
        if (value == null) return "audio/*";
        if (value.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var resolver = Context?.ContentResolver;
                if (resolver != null) return resolver.GetType(Uri.Parse(value)!);
            }
            catch { }
            return "audio/*";
        }
        return MimeOf(value);
    }
    public override ParcelFileDescriptor? OpenFile(Uri uri, string mode)
    {
        if (!string.Equals(mode, "r", StringComparison.OrdinalIgnoreCase))
            throw new Java.Lang.SecurityException("read-only provider");
        string? value = Decode(uri);
        if (value == null) throw new Java.IO.FileNotFoundException("not shareable");
        if (value.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            Uri? source = ResolveSource(uri);
            if (source == null) throw new Java.IO.FileNotFoundException("not shareable");
            var resolver = Context?.ContentResolver;
            if (resolver == null) throw new Java.IO.FileNotFoundException("not shareable");
            var pfd = resolver.OpenFileDescriptor(source, "r");
            if (pfd == null) throw new Java.IO.FileNotFoundException("not readable");
            return pfd;
        }
        string? path = ResolvePath(uri);
        if (path == null) throw new Java.IO.FileNotFoundException("not shareable");
        return ParcelFileDescriptor.Open(new Java.IO.File(path), ParcelFileMode.ReadOnly);
    }
    public override ICursor? Query(Uri uri, string[]? projection, string? selection,
        string[]? selectionArgs, string? sortOrder)
    {
        string? value = Decode(uri);
        if (value == null) return null;
        string name = DisplayNameOf(uri) ?? "audio";
        long size = 0;
        if (value.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            Uri? source = ResolveSource(uri);
            if (source == null) return null;
            var resolver = Context?.ContentResolver;
            if (resolver == null) return null;
            try
            {
                using var cursor = resolver.Query(source, null, null, null, null);
                if (cursor != null && cursor.MoveToFirst())
                {
                    int iSize = cursor.GetColumnIndex("_size");
                    if (iSize >= 0) size = cursor.GetLong(iSize);
                    if (string.Equals(name, "audio", StringComparison.Ordinal))
                    {
                        int iName = cursor.GetColumnIndex("_display_name");
                        if (iName >= 0) name = cursor.GetString(iName) ?? name;
                    }
                }
            }
            catch { }
        }
        else
        {
            string? path = ResolvePath(uri);
            if (path == null) return null;
            if (string.Equals(name, "audio", StringComparison.Ordinal))
            {
                var info = new Java.IO.File(path);
                name = info.Name ?? "audio";
            }
            try { size = new Java.IO.File(path).Length(); } catch { }
        }
        var result = new MatrixCursor(new[] { "_display_name", "_size" });
        result.AddRow(new Java.Lang.Object[] { name, Java.Lang.Long.ValueOf(size) });
        return result;
    }
    public override int Delete(Uri uri, string? selection, string[]? selectionArgs) => 0;
    public override int Update(Uri uri, ContentValues? values, string? selection, string[]? selectionArgs) => 0;
    public override Uri? Insert(Uri uri, ContentValues? values) => null;
}
