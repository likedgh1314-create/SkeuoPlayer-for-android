using System;
using System.IO;
using System.Text;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Android.Views;

public sealed class AboutPage : FrameLayout
{
    public event Action? CloseRequested;

    public event Action? ExportRequested;

    public Func<AboutDynamicInfo>? InfoProvider { get; set; }

    private readonly LinearLayout _content;
    private readonly IconButton _backButton;
    private readonly TextView _titleView;
    private readonly TextView _appTitle;
    private readonly TextView _urlLabel;
    private readonly TextView _urlView;
    private readonly TextView _usageView;
    private readonly TextView _iconsView;
    private readonly TextView _permissionsView;
    private readonly TextView _dynamicView;
    private readonly TextView _copyrightView;
    private readonly TextView _exportButton;
    private readonly TextView _closeButton;
    private readonly bool _showCloseButton;

    public AboutPage(Context context, bool showCloseButton) : base(context)
    {
        _showCloseButton = showCloseButton;
        Clickable = true;

        _content = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        AddView(_content, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

        var header = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Dp(12), Dp(10), Dp(16), Dp(6));

        _backButton = new IconButton(context);
        _backButton.SetIcon(IconKind.Back);
        _backButton.StrokePx = Dp(1.6f);
        _backButton.Click += (_, _) => CloseRequested?.Invoke();
        _backButton.Visibility = showCloseButton ? ViewStates.Gone : ViewStates.Visible;
        header.AddView(_backButton, new LinearLayout.LayoutParams(Dp(40), Dp(40)));

        _titleView = new TextView(context) { Text = I18n.SectionAbout(), TextSize = 21f };
        _titleView.Typeface = Typeface.DefaultBold;
        var titleLp = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);
        titleLp.LeftMargin = Dp(10);
        header.AddView(_titleView, titleLp);

        _content.AddView(header);

        var scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        _content.AddView(scroll, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        var body = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        body.SetPadding(Dp(20), Dp(6), Dp(20), Dp(16));
        scroll.AddView(body, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        _appTitle = BuildParagraph(context, body, "Skeuo Player", 21f, true, 0);

        _urlLabel = BuildParagraph(context, body, I18n.AboutUrlLabel(), 11.5f, false, 14);
        _urlView = BuildParagraph(context, body, I18n.AboutUrl(), 12.5f, false, 2);
        _urlView.SetTextIsSelectable(false);
        _urlView.Clickable = true;
        _urlView.SetPadding(0, Dp(2), 0, Dp(2));
        _urlView.Click += (_, _) => OpenUrl();

        _usageView = BuildParagraph(context, body, I18n.AboutUsage(), 12.5f, false, 14);
        _iconsView = BuildParagraph(context, body, I18n.AboutIcons(), 12.5f, false, 14);
        _permissionsView = BuildParagraph(context, body, I18n.AboutPermissions(), 12.5f, false, 14);
        _dynamicView = BuildParagraph(context, body, string.Empty, 12.5f, false, 14);
        _copyrightView = BuildParagraph(context, body, I18n.AboutCopyright(), 12.5f, false, 14);

        _exportButton = new TextView(context)
        {
            Text = I18n.ExportLogsButton(),
            TextSize = 15f,
            Gravity = GravityFlags.Center,
            Clickable = true
        };
        _exportButton.Typeface = Typeface.DefaultBold;
        _exportButton.Click += (_, _) => ExportRequested?.Invoke();
        var exportLp = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, Dp(46))
        {
            LeftMargin = Dp(20),
            RightMargin = Dp(20),
            TopMargin = Dp(10),
            BottomMargin = Dp(2)
        };
        _content.AddView(_exportButton, exportLp);

        _closeButton = new TextView(context)
        {
            Text = I18n.CloseButton(),
            TextSize = 15f,
            Gravity = GravityFlags.Center,
            Clickable = true,
            Visibility = showCloseButton ? ViewStates.Visible : ViewStates.Gone
        };
        _closeButton.Typeface = Typeface.DefaultBold;
        _closeButton.Click += (_, _) => CloseRequested?.Invoke();
        var closeLp = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, Dp(46));
        closeLp.LeftMargin = Dp(20);
        closeLp.RightMargin = Dp(20);
        closeLp.TopMargin = Dp(6);
        closeLp.BottomMargin = Dp(16);
        _content.AddView(_closeButton, closeLp);

        Relocalize();
        ApplyPalette(null);
    }

    public void ApplyTopInset(int statusBarHeightPx)
    {
        _content.SetPadding(0, Math.Max(0, statusBarHeightPx), 0, 0);
    }

    public void Relocalize()
    {
        _titleView.Text = I18n.SectionAbout();
        _urlLabel.Text = I18n.AboutUrlLabel();
        _urlView.Text = I18n.AboutUrl();
        _usageView.Text = I18n.AboutUsage();
        _iconsView.Text = I18n.AboutIcons();
        _permissionsView.Text = I18n.AboutPermissions();
        RefreshDynamic();
        _copyrightView.Text = I18n.AboutCopyright();
        _exportButton.Text = I18n.ExportLogsButton();
        _closeButton.Text = I18n.CloseButton();
    }

    public void RefreshDynamic()
    {
        if (_dynamicView == null) return;
        try
        {
            var info = InfoProvider?.Invoke();
            if (info == null)
            {
                _dynamicView.Text = string.Empty;
                _dynamicView.Visibility = ViewStates.Gone;
                return;
            }
            string text = I18n.AboutDynamic(info);
            _dynamicView.Text = text;
            _dynamicView.Visibility = string.IsNullOrEmpty(text) ? ViewStates.Gone : ViewStates.Visible;
        }
        catch
        {
            _dynamicView.Text = string.Empty;
            _dynamicView.Visibility = ViewStates.Gone;
        }
    }

    public void ApplyPalette(ThemePalette? palette)
    {
        var bg = palette?.WindowBg ?? RgbaColor.FromRgb(18, 18, 20);
        var textPrimary = palette?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
        var textSecondary = palette?.TextSecondary ?? RgbaColor.FromRgb(186, 186, 194);
        var textMuted = palette?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
        var accent = palette?.Accent ?? RgbaColor.FromRgb(224, 168, 74);

        SetBackgroundColor(Color.Argb(255, bg.R, bg.G, bg.B));

        _titleView.SetTextColor(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        _backButton.SetTint(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));

        _appTitle.SetTextColor(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        _urlLabel.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));

        _urlView.SetTextColor(Color.Argb(accent.A, accent.R, accent.G, accent.B));
        _urlView.PaintFlags = _urlView.PaintFlags | PaintFlags.UnderlineText;

        Color sec = Color.Argb(textSecondary.A, textSecondary.R, textSecondary.G, textSecondary.B);
        _usageView.SetTextColor(sec);
        _iconsView.SetTextColor(sec);
        _permissionsView.SetTextColor(sec);
        _dynamicView.SetTextColor(sec);
        _copyrightView.SetTextColor(sec);

        _closeButton.SetTextColor(Color.Argb(255, 28, 22, 14));
        var bgDrawable = new GradientDrawable();
        bgDrawable.SetCornerRadius(Dp(23));
        bgDrawable.SetColor(Color.Argb(255, accent.R, accent.G, accent.B));
        _closeButton.Background = bgDrawable;

        _exportButton.SetTextColor(Color.Argb(accent.A, accent.R, accent.G, accent.B));
        var exportBg = new GradientDrawable();
        exportBg.SetCornerRadius(Dp(23));
        exportBg.SetColor(Color.Argb(0, 0, 0, 0));
        exportBg.SetStroke(Dp(1), Color.Argb(255, accent.R, accent.G, accent.B));
        _exportButton.Background = exportBg;
    }

    private void OpenUrl()
    {
        try
        {
            var uri = global::Android.Net.Uri.Parse(I18n.AboutUrl());
            var intent = new Intent(global::Android.Content.Intent.ActionView, uri);
            Context?.StartActivity(intent);
        }
        catch
        {
        }
    }

    private TextView BuildParagraph(Context context, LinearLayout parent, string text, float sizeSp, bool bold, int topGap)
    {
        var tv = new TextView(context) { Text = text, TextSize = sizeSp };
        if (bold) tv.Typeface = Typeface.DefaultBold;
        tv.SetMaxLines(40);
        tv.SetLineSpacing(4f, 1f);
        var lp = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Dp(topGap)
        };
        parent.AddView(tv, lp);
        return tv;
    }

    private int Dp(float dp) =>
        (int)global::Android.Util.TypedValue.ApplyDimension(
            global::Android.Util.ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);
}
