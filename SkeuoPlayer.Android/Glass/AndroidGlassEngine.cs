using System;
using Android.Graphics;
using Android.Views;
using SkeuoPlayer.Core.Abstractions;

namespace SkeuoPlayer.Android.Glass;

public sealed class AndroidGlassEngine : IGlassBackend
{
    public const int DefaultBlurRadius = 10;
    public const int DefaultDownsample = 7;

    private Bitmap? _backdrop;
    private bool _disposed;

    public int Downsample { get; set; } = DefaultDownsample;

    public int BlurRadius { get; set; } = DefaultBlurRadius;

    public int BlurPasses { get; set; } = 3;

    public float Saturation { get; set; } = 1.16f;

    public float SoftGlow { get; set; } = 0.10f;

    public Color BaseColor { get; set; } = Color.Argb(255, 12, 12, 14);

    public View? SourceView { get; set; }

    public Bitmap? Backdrop
    {
        get => _backdrop;
        private set
        {
            if (ReferenceEquals(_backdrop, value)) return;
            _backdrop = value;
        }
    }

    public AndroidGlassEngine() { }

    public static bool UsesSystemBlur =>
        global::Android.OS.Build.VERSION.SdkInt >= global::Android.OS.BuildVersionCodes.S;

    public static void ConfigureDisplayView(View? view)
    {
        if (view == null || !UsesSystemBlur) return;
        try
        {
            float radius = DefaultBlurRadius * (float)DefaultDownsample;
            var effect = RenderEffect.CreateBlurEffect(radius, radius, Shader.TileMode.Clamp);
            view.SetRenderEffect(effect);
        }
        catch { }
    }

    public bool CaptureBackground(int x, int y, int width, int height, out byte[] rgba, out int outW, out int outH)
    {
        return Capture(extractRgba: true, out rgba, out outW, out outH);
    }

    private bool Capture(bool extractRgba, out byte[] rgba, out int outW, out int outH)
    {
        rgba = Array.Empty<byte>();
        outW = 0;
        outH = 0;

        var v = SourceView;
        if (v == null || v.Width <= 0 || v.Height <= 0) return false;

        try
        {
            int ds = Math.Max(2, Downsample);
            int bw = Math.Max(1, v.Width / ds);
            int bh = Math.Max(1, v.Height / ds);

            var small = Bitmap.CreateBitmap(bw, bh, Bitmap.Config.Argb8888!);
            var c = new Canvas(small);

            c.DrawColor(BaseColor);

            c.Scale(bw / (float)v.Width, bh / (float)v.Height);
            v.Draw(c);

            Soften(small);

            Backdrop = small;
            outW = bw;
            outH = bh;

            if (extractRgba)
            {
                var pixels = new int[bw * bh];
                small.GetPixels(pixels, 0, bw, 0, 0, bw, bh);
                rgba = new byte[bw * bh * 4];
                for (int i = 0; i < pixels.Length; i++)
                {
                    int p = pixels[i];
                    rgba[i * 4 + 0] = (byte)(p >> 16 & 0xFF);
                    rgba[i * 4 + 1] = (byte)(p >> 8 & 0xFF);
                    rgba[i * 4 + 2] = (byte)(p & 0xFF);
                    rgba[i * 4 + 3] = (byte)(p >> 24 & 0xFF);
                }
            }
            return true;
        }
        catch
        {
            Backdrop = null;
            return false;
        }
    }

    public void RequestRefresh()
    {
        Capture(extractRgba: false, out _, out _, out _);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var old = _backdrop;
        _backdrop = null;
        try { if (old != null && !old.IsRecycled) old.Recycle(); } catch { }
    }

    private void Soften(Bitmap bmp)
    {
        int w = bmp.Width;
        int h = bmp.Height;
        if (w <= 0 || h <= 0) return;

        var px = new int[w * h];
        bmp.GetPixels(px, 0, w, 0, 0, w, h);

        int radius = Math.Max(0, BlurRadius);
        int passes = Math.Max(0, BlurPasses);
        if (!UsesSystemBlur && radius > 0 && passes > 0)
        {
            var tmp = new int[w * h];
            for (int i = 0; i < passes; i++)
            {
                BoxBlurH(px, tmp, w, h, radius);
                BoxBlurV(tmp, px, w, h, radius);
            }
        }

        if (Math.Abs(Saturation - 1f) > 0.01f) Saturate(px, Saturation);
        if (SoftGlow > 0.001f) ApplyGlow(px, w, h, SoftGlow);

        bmp.SetPixels(px, 0, w, 0, 0, w, h);
    }

    private static void BoxBlurH(int[] src, int[] dst, int w, int h, int r)
    {
        int div = r * 2 + 1;
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            int a = 0, cr = 0, cg = 0, cb = 0;

            for (int i = -r; i <= r; i++)
            {
                int px = src[row + Clamp(i, 0, w - 1)];
                a += (px >> 24) & 0xFF;
                cr += (px >> 16) & 0xFF;
                cg += (px >> 8) & 0xFF;
                cb += px & 0xFF;
            }

            for (int x = 0; x < w; x++)
            {
                dst[row + x] = (((a / div) & 0xFF) << 24)
                             | (((cr / div) & 0xFF) << 16)
                             | (((cg / div) & 0xFF) << 8)
                             | ((cb / div) & 0xFF);

                int leftIdx = row + Clamp(x - r, 0, w - 1);
                int rightIdx = row + Clamp(x + r + 1, 0, w - 1);
                int po = src[leftIdx];
                int pi = src[rightIdx];
                a += ((pi >> 24) & 0xFF) - ((po >> 24) & 0xFF);
                cr += ((pi >> 16) & 0xFF) - ((po >> 16) & 0xFF);
                cg += ((pi >> 8) & 0xFF) - ((po >> 8) & 0xFF);
                cb += (pi & 0xFF) - (po & 0xFF);
            }
        }
    }

    private static void BoxBlurV(int[] src, int[] dst, int w, int h, int r)
    {
        int div = r * 2 + 1;
        for (int x = 0; x < w; x++)
        {
            int a = 0, cr = 0, cg = 0, cb = 0;

            for (int i = -r; i <= r; i++)
            {
                int px = src[Clamp(i, 0, h - 1) * w + x];
                a += (px >> 24) & 0xFF;
                cr += (px >> 16) & 0xFF;
                cg += (px >> 8) & 0xFF;
                cb += px & 0xFF;
            }

            for (int y = 0; y < h; y++)
            {
                dst[y * w + x] = (((a / div) & 0xFF) << 24)
                               | (((cr / div) & 0xFF) << 16)
                               | (((cg / div) & 0xFF) << 8)
                               | ((cb / div) & 0xFF);

                int po = src[Clamp(y - r, 0, h - 1) * w + x];
                int pi = src[Clamp(y + r + 1, 0, h - 1) * w + x];
                a += ((pi >> 24) & 0xFF) - ((po >> 24) & 0xFF);
                cr += ((pi >> 16) & 0xFF) - ((po >> 16) & 0xFF);
                cg += ((pi >> 8) & 0xFF) - ((po >> 8) & 0xFF);
                cb += (pi & 0xFF) - (po & 0xFF);
            }
        }
    }

    private static void Saturate(int[] px, float sat)
    {
        for (int i = 0; i < px.Length; i++)
        {
            int p = px[i];
            int a = (p >> 24) & 0xFF;
            int r = (p >> 16) & 0xFF;
            int g = (p >> 8) & 0xFF;
            int b = p & 0xFF;

            int luma = (r * 77 + g * 151 + b * 28) >> 8;
            r = Clamp((int)(luma + (r - luma) * sat), 0, 255);
            g = Clamp((int)(luma + (g - luma) * sat), 0, 255);
            b = Clamp((int)(luma + (b - luma) * sat), 0, 255);

            px[i] = (a << 24) | (r << 16) | (g << 8) | b;
        }
    }

    private static void ApplyGlow(int[] px, int w, int h, float strength)
    {
        if (h <= 1) return;
        for (int y = 0; y < h; y++)
        {
            float t = 1f - y / (float)(h - 1);
            int k = (int)(255f * strength * t * t);
            if (k <= 0) continue;

            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int p = px[row + x];
                int a = (p >> 24) & 0xFF;
                int r = (p >> 16) & 0xFF;
                int g = (p >> 8) & 0xFF;
                int b = p & 0xFF;

                r += (255 - r) * k / 255;
                g += (255 - g) * k / 255;
                b += (255 - b) * k / 255;
                px[row + x] = (a << 24) | (r << 16) | (g << 8) | b;
            }
        }
    }

    private static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
}
