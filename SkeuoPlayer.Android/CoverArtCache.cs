using System;
using System.Collections.Generic;
using Android.Graphics;
namespace SkeuoPlayer.Android;
internal static class CoverArtCache
{
    private const int MaxEntries = 48;
    private const long MaxCachedBytes = 32 * 1024 * 1024;
    private sealed class Holder
    {
        public Bitmap? Large;
        public Bitmap? Small;
    }
    private static readonly object _gate = new();
    private static readonly Dictionary<byte[], Holder> _cache = new();
    private static readonly LinkedList<byte[]> _lru = new();
    private static long _cachedBytes;

    public static Bitmap? Decode(byte[]? bytes, int maxSide)
    {
        if (bytes == null || bytes.Length == 0) return null;
        Holder holder;
        lock (_gate)
        {
            if (!_cache.TryGetValue(bytes, out holder))
            {
                holder = new Holder();
                _cache[bytes] = holder;
                _lru.AddFirst(bytes);
            }
            else
            {
                _lru.Remove(bytes);
                _lru.AddFirst(bytes);
            }
            var cached = maxSide >= 1024 ? holder.Large : holder.Small;
            if (cached != null && !cached.IsRecycled) return cached;
        }
        var bmp = DecodeUncached(bytes, maxSide);
        if (bmp != null)
        {
            lock (_gate)
            {
                if (maxSide >= 1024)
                {
                    if (holder.Large != null && !ReferenceEquals(holder.Large, bmp))
                    {
                        Release(holder.Large);
                    }
                    holder.Large = bmp;
                }
                else
                {
                    if (holder.Small != null && !ReferenceEquals(holder.Small, bmp))
                    {
                        Release(holder.Small);
                    }
                    holder.Small = bmp;
                }
                _cachedBytes += ByteCount(bmp);
                EvictIfNeeded();
            }
        }
        return bmp;
    }

    public static void ClearLowMemory()
    {
        lock (_gate)
        {
            foreach (var holder in _cache.Values)
            {
                Release(holder.Large);
                Release(holder.Small);
            }
            _cache.Clear();
            _lru.Clear();
            _cachedBytes = 0;
        }
    }

    private static void EvictIfNeeded()
    {
        while (_lru.Count > MaxEntries || _cachedBytes > MaxCachedBytes)
        {
            var tail = _lru.Last;
            if (tail == null) break;
            var key = tail.Value;
            _lru.RemoveLast();
            if (_cache.TryGetValue(key, out var holder))
            {
                Release(holder.Large);
                Release(holder.Small);
            }
            _cache.Remove(key);
        }
    }

    private static void Release(Bitmap? bmp)
    {
        if (bmp == null) return;
        _cachedBytes -= ByteCount(bmp);
        if (!bmp.IsRecycled)
        {
            try { bmp.Recycle(); } catch { }
        }
    }

    private static long ByteCount(Bitmap bmp)
    {
        try { return bmp.AllocationByteCount; }
        catch { try { return bmp.ByteCount; } catch { return (long)bmp.Width * bmp.Height * 4; } }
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
