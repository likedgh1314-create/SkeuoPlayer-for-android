using System;
using System.Collections.Generic;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;
namespace SkeuoPlayer.Android.Views;
public sealed class TrackDetailPage : FrameLayout
{
    public event Action? BackRequested;
    private readonly LinearLayout _content;
    private readonly IconButton _backButton;
    private readonly TextView _titleView;
    private readonly LinearLayout _rows;
    private ThemePalette? _palette;
    private TrackInfo? _track;
    private bool _glassEnabled;
    private Bitmap? _glassBackdropBitmap;
    private ImageView? _glassBackdropImage;
    public TrackDetailPage(Context context) : base(context)
    {
        Clickable = true;
        _content = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        AddView(_content, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        _glassBackdropImage = new ImageView(context) { Clickable = false };
        _glassBackdropImage?.SetScaleType(ImageView.ScaleType.CenterCrop);
        AddView(_glassBackdropImage, 0, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        var header = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Dp(12), Dp(10), Dp(16), Dp(6));
        _backButton = new IconButton(context);
        _backButton.SetIcon(IconKind.Back);
        _backButton.StrokePx = Dp(1.6f);
        _backButton.Click += (_, _) => BackRequested?.Invoke();
        header.AddView(_backButton, new LinearLayout.LayoutParams(Dp(40), Dp(40)));
        _titleView = new TextView(context) { TextSize = 21f };
        _titleView.Typeface = Typeface.DefaultBold;
        var titleParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
        {
            LeftMargin = Dp(10)
        };
        header.AddView(_titleView, titleParams);
        _content.AddView(header);
        var scroll = new ScrollView(context);
        _rows = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        _rows.SetPadding(Dp(16), Dp(8), Dp(16), Dp(16));
        scroll.AddView(_rows, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        _content.AddView(scroll, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));
        ApplyPalette(null);
    }
    public bool GlassEnabled
    {
        get => _glassEnabled;
        set
        {
            if (_glassEnabled == value) return;
            _glassEnabled = value;
            ApplyPalette(_palette);
        }
    }
    public Bitmap? GlassBackdropBitmap
    {
        set
        {
            _glassBackdropBitmap = value;
            ApplyPalette(_palette);
        }
    }
    public void ApplyTopInset(int statusBarHeightPx)
    {
        _content.SetPadding(0, Math.Max(0, statusBarHeightPx), 0, 0);
    }
    public void Bind(TrackInfo? track, ThemePalette? palette)
    {
        _track = track;
        _palette = palette;
        ApplyPalette(palette);
        Refresh();
    }
    public void Relocalize() => Refresh();
    public void ApplyPalette(ThemePalette? palette)
    {
        _palette = palette;
        var bg = palette?.WindowBg ?? RgbaColor.FromRgb(18, 18, 20);
        bool dark = palette?.IsDark ?? true;
        var textPrimary = palette?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
        var textMuted = palette?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
        if (_glassEnabled && _glassBackdropBitmap != null)
        {
            if (SkeuoPlayer.Android.Glass.AndroidGlassEngine.UsesSystemBlur)
            {
                _glassBackdropImage!.SetImageBitmap(_glassBackdropBitmap);
                SkeuoPlayer.Android.Glass.AndroidGlassEngine.ConfigureDisplayView(_glassBackdropImage);
                Background = null;
                _glassBackdropImage.Visibility = ViewStates.Visible;
            }
            else
            {
                var backdrop = new BitmapDrawable(Resources, _glassBackdropBitmap);
                backdrop.Paint!.FilterBitmap = true;
                backdrop.Paint!.AntiAlias = true;
                Background = backdrop;
                if (_glassBackdropImage != null) _glassBackdropImage.Visibility = ViewStates.Gone;
            }
        }
        else
        {
            if (_glassBackdropImage != null) _glassBackdropImage.Visibility = ViewStates.Gone;
            Background = null;
            SetBackgroundColor(Color.Argb(_glassEnabled ? (dark ? 168 : 204) : 250, bg.R, bg.G, bg.B));
        }
        _titleView.SetTextColor(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        _backButton.SetTint(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
    }
    public void Refresh()
    {
        _rows.RemoveAllViews();
        var track = _track;
        if (track == null)
        {
            _titleView.Text = I18n.TrackDetails();
            return;
        }
        _titleView.Text = track.DisplayTitle;
        AddRow(I18n.DetailArtist(), track.DisplayArtist);
        AddRow(I18n.DetailAlbum(), track.Album);
        if (!string.IsNullOrWhiteSpace(track.AlbumArtist)) AddRow(I18n.DetailAlbumArtist(), track.AlbumArtist);
        if (!string.IsNullOrWhiteSpace(track.Composer)) AddRow(I18n.DetailComposer(), track.Composer);
        if (!string.IsNullOrWhiteSpace(track.Genre)) AddRow(I18n.DetailGenre(), track.Genre);
        if (track.Year > 0) AddRow(I18n.DetailYear(), track.Year.ToString());
        if (track.DiscNumber > 0 || track.TrackNumber > 0)
            AddRow(I18n.DetailTrackDisc(), $"{track.DiscNumber} · {track.TrackNumber}");
        AddRow(I18n.DetailFormat(), track.Extension.TrimStart('.').ToUpperInvariant());
        AddRow(I18n.DetailSpec(), track.SpecLine);
        AddRow(I18n.DetailDuration(), track.DisplayDuration);
        if (track.FileSizeBytes > 0) AddRow(I18n.DetailFileSize(), FormatSize(track.FileSizeBytes));
        AddRow(I18n.DetailFilePath(), track.FilePath);
    }
    private void AddRow(string label, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var pal = _palette;
        var textPrimary = pal?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
        var textSecondary = pal?.TextSecondary ?? RgbaColor.FromRgb(186, 186, 194);
        var textMuted = pal?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
        var card = new LinearLayout(Context!) { Orientation = global::Android.Widget.Orientation.Vertical };
        var cardBg = new GradientDrawable();
        cardBg.SetCornerRadius(Dp(14));
        var bg = pal?.WindowBg;
        cardBg.SetColor(Color.Argb(_glassEnabled ? 136 : 90,
            Math.Min(255, (bg?.R ?? 18) + 16),
            Math.Min(255, (bg?.G ?? 18) + 16),
            Math.Min(255, (bg?.B ?? 20) + 16)));
        card.Background = cardBg;
        card.SetPadding(Dp(14), Dp(12), Dp(14), Dp(12));
        var cardParams = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            BottomMargin = Dp(10)
        };
        var labelView = new TextView(Context!) { TextSize = 11f, Text = label };
        labelView.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));
        card.AddView(labelView);
        var valueView = new TextView(Context!) { TextSize = 14f, Text = value };
        valueView.SetTextColor(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        valueView.SetMaxLines(4);
        valueView.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        var valueParams = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(4)
        };
        card.AddView(valueView, valueParams);
        _rows.AddView(card, cardParams);
        _ = textSecondary;
    }
    private static string FormatSize(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB" };
        double v = bytes;
        int u = 0;
        while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
        return $"{v:0.#} {units[u]}";
    }
    private int Dp(float dp) =>
        (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);
}
