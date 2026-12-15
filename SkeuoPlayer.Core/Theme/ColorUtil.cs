using System;

namespace SkeuoPlayer.Core.Theme;

public static class ColorUtil
{
    private static byte ClampByte(float v) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v)));

    public static RgbaColor Blend(RgbaColor a, RgbaColor b, float t)
    {
        if (float.IsNaN(t)) t = 0f;
        t = Math.Max(0f, Math.Min(1f, t));
        return RgbaColor.FromArgb(
            ClampByte(a.A + (b.A - a.A) * t),
            ClampByte(a.R + (b.R - a.R) * t),
            ClampByte(a.G + (b.G - a.G) * t),
            ClampByte(a.B + (b.B - a.B) * t));
    }

    public static RgbaColor Lighten(RgbaColor c, float t) => Blend(c, RgbaColor.White, t);

    public static RgbaColor Darken(RgbaColor c, float t) => Blend(c, RgbaColor.Black, t);

    public static void RgbToHsv(RgbaColor c, out float h, out float s, out float v)
    {
        float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
        float max = Math.Max(r, Math.Max(g, b));
        float min = Math.Min(r, Math.Min(g, b));
        float d = max - min;
        v = max;
        s = max <= 0.0001f ? 0f : d / max;
        if (d <= 0.0001f) { h = 0f; return; }

        if (max == r) h = 60f * (((g - b) / d) % 6f);
        else if (max == g) h = 60f * (((b - r) / d) + 2f);
        else h = 60f * (((r - g) / d) + 4f);

        if (h < 0f) h += 360f;
    }

    public static RgbaColor HsvToRgb(float h, float s, float v)
    {
        h = ((h % 360f) + 360f) % 360f;
        s = Math.Max(0f, Math.Min(1f, s));
        v = Math.Max(0f, Math.Min(1f, v));

        float c = v * s;
        float x = c * (1f - Math.Abs((h / 60f) % 2f - 1f));
        float m = v - c;
        float r, g, b;

        if (h < 60f) { r = c; g = x; b = 0f; }
        else if (h < 120f) { r = x; g = c; b = 0f; }
        else if (h < 180f) { r = 0f; g = c; b = x; }
        else if (h < 240f) { r = 0f; g = x; b = c; }
        else if (h < 300f) { r = x; g = 0f; b = c; }
        else { r = c; g = 0f; b = x; }

        return RgbaColor.FromRgb(
            ClampByte((r + m) * 255f),
            ClampByte((g + m) * 255f),
            ClampByte((b + m) * 255f));
    }
}
