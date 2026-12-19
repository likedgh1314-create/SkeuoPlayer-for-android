using System;
using System.Runtime.CompilerServices;
using Android.Graphics;

namespace SkeuoPlayer.Android;

internal static class CoverArtCache
{
    private sealed class Holder
    {
        public readonly object Sync = new();
        public Bitmap? Large;
        public Bitmap? Small;
    }

    private static readonly ConditionalWeakTable<byte[], Holder> Cache = new();

    public static Bitmap? Decode(byte[]? bytes, int maxSide)
    {
        if (bytes == null || bytes.Length == 0) return null;
        var holder = Cache.GetOrCreateValue(bytes);
        lock (holder.Sync)
        {
            var cached = maxSide >= 1024 ? holder.Large : holder.Small;
            if (cached != null && !cached.IsRecycled) return cached;
        }

        var bmp = DecodeUncached(bytes, maxSide);
        if (bmp != null)
        {
            lock (holder.Sync)
            {
                if (maxSide >= 1024) holder.Large = bmp;
                else holder.Small = bmp;
            }
        }
        return bmp;
    }

    private static Bitmap? DecodeUncached(byte[] bytes, int maxSide)
    {
        try
        {
            var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, bounds);
            int w = bounds.OutWidth;
            int h = bounds.OutHeight;
            if (w <= 0 || h <= 0)
                return BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length);

            int sample = 1;
            if (maxSide >= 1024)
            {
                while (Math.Max(w, h) / (sample * 2) >= maxSide) sample *= 2;
            }
            else
            {
                while (w / sample > maxSide || h / sample > maxSide) sample *= 2;
            }

            var opts = new BitmapFactory.Options { InSampleSize = sample };
            return BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, opts);
        }
        catch
        {
            return null;
        }
    }
}
