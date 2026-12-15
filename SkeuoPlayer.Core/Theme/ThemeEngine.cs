using System;

namespace SkeuoPlayer.Core.Theme;

public class ThemeEngine
{
    private static readonly RgbaColor DefaultAccent = RgbaColor.FromRgb(0xF5, 0xF5, 0xF7);

    public ThemePalette Palette { get; private set; }
    public bool IsDark { get; private set; } = true;
    public bool AutoCoverAccent { get; set; } = false;
    public RgbaColor MonetAccent { get; private set; } = DefaultAccent;

    public event EventHandler ThemeChanged;

    public ThemeEngine() { Rebuild(); }

    public void SetDark(bool isDark)
    {
        if (IsDark == isDark) return;
        IsDark = isDark;
        Rebuild();
    }

    public void ToggleDark()
    {
        IsDark = !IsDark;
        Rebuild();
    }

    public void SetAccent(RgbaColor accent)
    {
        MonetAccent = accent.A == 0 ? DefaultAccent : accent;
        Rebuild();
    }

    public void ResetAccent()
    {
        MonetAccent = DefaultAccent;
        Rebuild();
    }

    private void Rebuild()
    {
        RgbaColor acc = MonetAccent;
        var p = new ThemePalette { IsDark = IsDark };
        if (IsDark)
        {
            p.WindowBg       = RgbaColor.FromRgb(0, 0, 0);
            p.PanelBg        = RgbaColor.FromRgb(14, 14, 16);
            p.PanelLight     = RgbaColor.FromRgb(32, 32, 36);
            p.PanelDark      = RgbaColor.FromRgb(6, 6, 8);
            p.TextPrimary    = RgbaColor.FromRgb(245, 245, 247);
            p.TextSecondary  = RgbaColor.FromRgb(170, 173, 180);
            p.TextMuted      = RgbaColor.FromRgb(118, 122, 130);
            p.Accent         = acc;
            p.AccentSoft     = ColorUtil.Blend(RgbaColor.FromRgb(22, 22, 26), acc, 0.22f);
            p.BorderColor    = RgbaColor.FromArgb(44, 255, 255, 255);
            p.HighlightColor = RgbaColor.FromArgb(65, 255, 255, 255);
            p.ShadowColor    = RgbaColor.FromArgb(180, 0, 0, 0);
            p.ListSelectedBg = RgbaColor.FromRgb(30, 32, 38);
            p.ProgressTrack  = RgbaColor.FromRgb(72, 75, 82);
        }
        else
        {
            p.WindowBg       = ColorUtil.Blend(RgbaColor.FromRgb(245, 244, 240), acc, 0.04f);
            p.PanelBg        = ColorUtil.Blend(RgbaColor.FromRgb(255, 254, 251), acc, 0.05f);
            p.PanelLight     = RgbaColor.White;
            p.PanelDark      = ColorUtil.Darken(p.PanelBg, 0.12f);
            p.TextPrimary    = RgbaColor.FromRgb(26, 28, 34);
            p.TextSecondary  = RgbaColor.FromRgb(92, 96, 106);
            p.TextMuted      = RgbaColor.FromRgb(145, 149, 158);
            p.Accent         = ColorUtil.Darken(acc, 0.10f);
            p.AccentSoft     = ColorUtil.Blend(p.PanelBg, acc, 0.22f);
            p.BorderColor    = RgbaColor.FromArgb(42, 0, 0, 0);
            p.HighlightColor = RgbaColor.FromArgb(230, 255, 255, 255);
            p.ShadowColor    = RgbaColor.FromArgb(32, 0, 0, 0);
            p.ListSelectedBg = ColorUtil.Blend(p.PanelBg, acc, 0.24f);
            p.ProgressTrack  = RgbaColor.FromRgb(205, 208, 214);
        }
        Palette = p;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

}
