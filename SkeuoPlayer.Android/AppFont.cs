using System.Runtime.CompilerServices;
using Android.Graphics;
using Android.Views;
using Android.Widget;

namespace SkeuoPlayer.Android;

internal static class AppFont
{
    private sealed class Meta
    {
        public bool Bold;
    }

    private sealed class HierarchyListener : Java.Lang.Object, ViewGroup.IOnHierarchyChangeListener
    {
        public void OnChildViewAdded(View? parent, View? child)
        {
            if (child != null) ApplyTree(child);
        }

        public void OnChildViewRemoved(View? parent, View? child)
        {
        }
    }

    private static readonly ConditionalWeakTable<TextView, Meta> _meta = new();
    private static readonly HierarchyListener _listener = new();
    private static Typeface? _normal;
    private static Typeface? _bold;
    private static string _path = string.Empty;

    public static bool HasCustom => _normal != null;

    public static string LoadedPath => _path;

    public static bool Load(string? path)
    {
        Reset();
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            if (!System.IO.File.Exists(path)) return false;
            var tf = Typeface.CreateFromFile(path!);
            if (tf == null) return false;
            _normal = tf;
            _bold = Typeface.Create(tf, TypefaceStyle.Bold) ?? tf;
            _path = path!;
            return true;
        }
        catch
        {
            Reset();
            return false;
        }
    }

    public static void Reset()
    {
        var normal = _normal;
        var bold = _bold;
        _normal = null;
        _bold = null;
        _path = string.Empty;
        try { normal?.Dispose(); } catch { }
        try { if (!ReferenceEquals(bold, normal)) bold?.Dispose(); } catch { }
    }

    public static void ApplyTree(View? view)
    {
        if (view == null) return;
        try
        {
            if (view is TextView tv) ApplyOne(tv);
            if (view is ViewGroup vg)
            {
                vg.SetOnHierarchyChangeListener(_listener);
                for (int i = 0; i < vg.ChildCount; i++)
                    ApplyTree(vg.GetChildAt(i));
            }
        }
        catch
        {
        }
    }

    private static void ApplyOne(TextView tv)
    {
        if (_normal == null)
        {
            if (_meta.TryGetValue(tv, out var oldMeta))
                tv.SetTypeface(oldMeta.Bold ? Typeface.DefaultBold : Typeface.Default,
                    oldMeta.Bold ? TypefaceStyle.Bold : TypefaceStyle.Normal);
            return;
        }

        if (!_meta.TryGetValue(tv, out var meta))
        {
            bool isBold = false;
            try
            {
                var tf = tv.Typeface;
                isBold = tf != null && (tf.Style & TypefaceStyle.Bold) != 0;
            }
            catch
            {
            }
            meta = new Meta { Bold = isBold };
            _meta.Add(tv, meta);
        }

        tv.SetTypeface(meta.Bold ? _bold! : _normal!, meta.Bold ? TypefaceStyle.Bold : TypefaceStyle.Normal);
    }
}
