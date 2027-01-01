using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using Android.Window;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Android.Glass;
using SkeuoPlayer.Android.Views;
using SkeuoPlayer.Core.Abstractions;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;
using LayoutOrientation = global::Android.Widget.Orientation;
namespace SkeuoPlayer.Android;
public partial class MainActivity : Activity
{
    private void ShowOnboardingIfNeeded()
    {
        if (_settings == null || _settings.AboutSeen || _contentFrame == null) return;
        var page = new AboutPage(this, true);
        page.InfoProvider = BuildAboutDynamicInfo;
        page.ExportRequested += OpenLogExportPicker;
        page.Relocalize();
        page.ApplyPalette(_theme?.Palette);
        page.ApplyTopInset(_settings?.HideStatusBar == true ? 0 : (_insetTop >= 0 ? _insetTop : StatusBarHeightPx()));
        page.SetPadding(_insetLeft, 0, _insetRight, _insetBottom);
        page.CloseRequested += () =>
        {
            if (_settings != null)
            {
                _settings.AboutSeen = true;
                try { _settings.Save(); } catch { }
            }
            CloseOnboarding();
        };
        _contentFrame.AddView(page, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        _onboardingView = page;
    }

    private int StatusBarHeightPx()
    {
        if (Resources == null) return 0;
        int resId = Resources.GetIdentifier("status_bar_height", "dimen", "android");
        return resId > 0 ? Resources.GetDimensionPixelSize(resId) : 0;
    }

    private void CloseOnboarding()
    {
        if (_onboardingView == null) return;
        if (_onboardingView.Parent is ViewGroup parent) parent.RemoveView(_onboardingView);
        _onboardingView.Dispose();
        _onboardingView = null;
    }

    private void OpenAbout()
    {
        BuildSecondaryPages();
        if (_aboutPage == null || _theme == null) return;
        _aboutPage.ApplyPalette(_theme.Palette);
        _aboutPage.Relocalize();
        _aboutPage.Visibility = ViewStates.Visible;
        _aboutPage.BringToFront();
    }

    private void CloseAbout()
    {
        if (_aboutPage == null) return;
        _aboutPage.Visibility = ViewStates.Gone;
    }

    private bool IsAboutVisible => _aboutPage?.Visibility == ViewStates.Visible;

    private string SystemLocaleTag()
    {
        try
        {
            var locale = Resources?.Configuration?.Locale ?? Java.Util.Locale.Default;
            string lang = locale?.Language ?? "en";
            string country = locale?.Country ?? string.Empty;
            return string.IsNullOrWhiteSpace(country) ? lang : $"{lang}-{country}";
        }
        catch
        {
            return "en";
        }
    }

    private bool ReadSystemDark()
    {
        try
        {
            var cfg = Resources?.Configuration;
            int uiMode = cfg == null ? 0 : (int)cfg.UiMode;
            return (uiMode & 48) == 32;
        }
        catch
        {
            return true;
        }
    }

    private void ApplyTheme()
    {
        if (_theme == null || _settings == null) return;
        bool dark = _settings.FollowSystemTheme ? ReadSystemDark() : _settings.IsDark;
        _theme.SetDark(dark);
        if (_settings.AutoCoverAccent)
        {
            var accent = ResolveAutoAccent(_stage?.Track?.CoverBytes);
            if (accent.HasValue) _theme.SetAccent(accent.Value);
        }
        ApplyPaletteToViews();
    }

    private void ApplyPaletteToViews()
    {
        var pal = _theme?.Palette;
        if (pal == null) return;
        ApplyRootBackground();
        if (_titleView != null) _titleView.SetTextColor(PC(pal.TextPrimary));
        if (_artistView != null) _artistView.SetTextColor(PC(pal.TextSecondary));
        if (_albumView != null) _albumView.SetTextColor(PC(pal.TextMuted));
        if (_codecLabel != null)
        {
            TrackInfo? curTrack = _controller?.CurrentTrack ?? _stage?.Track;
            _codecLabel.SetTextColor(curTrack != null && curTrack.IsHiRes
                ? Color.Argb(255, 214, 172, 66)
                : PC(pal.TextMuted));
        }
        if (_curTime != null) _curTime.SetTextColor(PC(pal.TextSecondary));
        if (_totalTime != null) _totalTime.SetTextColor(PC(pal.TextSecondary));
        if (_countLabel != null) _countLabel.SetTextColor(PC(pal.TextMuted));
        if (_stage != null)
        {
            _stage.Palette = pal;
            _stage.Invalidate();
        }
        Color topTint = PC(pal.TextPrimary);
        if (_themeButton != null) _themeButton.SetTint(topTint);
        if (_libraryButton != null) _libraryButton.SetTint(topTint);
        if (_playlistButton != null) _playlistButton.SetTint(topTint);
        if (_albumButton != null) _albumButton.SetTint(topTint);
        if (_artistButton != null) _artistButton.SetTint(topTint);
        if (_stageButton != null) _stageButton.SetTint(topTint);
        if (_settingsButton != null) _settingsButton.SetTint(topTint);
        ApplyBottomBarBackground();
        Color ctrl = PC(pal.TextPrimary);
        Color ctrlDim = PC(pal.TextSecondary);
        if (_favoriteButton != null) RefreshFavoriteTint();
        if (_playButton != null) _playButton.SetTint(ctrlDim);
        if (_prevButton != null) _prevButton.SetTint(ctrlDim);
        if (_nextButton != null) _nextButton.SetTint(ctrlDim);
        if (_playlistAddButton != null) _playlistAddButton.SetTint(ctrlDim);
        UpdatePlayModeIcons();
        StyleSeekBar();
        if (_curTime != null) _curTime.SetTextColor(ctrlDim);
        if (_totalTime != null) _totalTime.SetTextColor(ctrlDim);
        if (_stage?.Track != null) UpdateTrackInfo(_stage.Track);
        _libraryPage?.ApplyPalette(pal);
        _settingsPage?.ApplyPalette(pal);
        _artistsPage?.ApplyPalette(pal);
        _albumsPage?.ApplyPalette(pal);
        _playlistsPage?.ApplyPalette(pal);
        _detailPage?.ApplyPalette(pal);
        try { Widgets.StageWidgets.RequestUpdate(300); } catch { }
    }

    private Color TopTint() => PC(_theme?.Palette.TextPrimary ?? RgbaColor.FromRgb(235, 235, 238));

    private void ApplyRootBackground()
    {
        if (_contentRoot == null || _theme == null) return;
        var bg = _theme.Palette.WindowBg;
        bool glassOn = _settings?.GlassEnabled ?? false;
        byte alpha = !glassOn ? (byte)255 : (_theme?.IsDark ?? true ? (byte)132 : (byte)188);
        _contentRoot.SetBackgroundColor(Color.Argb(alpha, bg.R, bg.G, bg.B));
    }

    private void ApplyStatusBarPadding()
    {
        ApplySystemInsets();
    }

    private void ApplyStatusBarVisibility()
    {
        bool hide = _settings?.HideStatusBar ?? false;
        try
        {
            if (Window != null)
            {
                if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
                {
                    var controller = Window.InsetsController;
                    if (controller != null)
                    {
                        if (hide)
                        {
                            controller.Hide(WindowInsets.Type.StatusBars());
                            controller.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
                        }
                        else
                        {
                            controller.Show(WindowInsets.Type.StatusBars());
                        }
                    }
                }
                else
                {
                    if (hide) Window.AddFlags(WindowManagerFlags.Fullscreen);
                    else Window.ClearFlags(WindowManagerFlags.Fullscreen);
                }
            }
        }
        catch
        {
        }
        ApplySystemInsets();
    }

    private void ApplySystemInsets()
    {
        if (_contentRoot == null) return;
        if (_basePadTop < 0) _basePadTop = _contentRoot.PaddingTop;
        if (_basePadLeft < 0) _basePadLeft = _contentRoot.PaddingLeft;
        if (_basePadRight < 0) _basePadRight = _contentRoot.PaddingRight;
        if (_basePadBottom < 0) _basePadBottom = _contentRoot.PaddingBottom;
        bool hasInsets = _insetTop >= 0;
        bool hideStatusBar = _settings?.HideStatusBar ?? false;
        int top = hideStatusBar ? 0 : (hasInsets ? _insetTop : StatusBarHeightPx());
        int bottom = hasInsets ? _insetBottom : 0;
        int left = hasInsets ? _insetLeft : 0;
        int right = hasInsets ? _insetRight : 0;
        _contentRoot.SetPadding(
            _basePadLeft + left,
            _basePadTop + top,
            _basePadRight + right,
            _basePadBottom + bottom);
        _libraryPage?.ApplyTopInset(top);
        _settingsPage?.ApplyTopInset(top);
        _aboutPage?.ApplyTopInset(top);
        _playlistsPage?.ApplyTopInset(top);
        _albumsPage?.ApplyTopInset(top);
        _artistsPage?.ApplyTopInset(top);
        _detailPage?.ApplyTopInset(top);
        _libraryPage?.SetPadding(left, 0, right, bottom);
        _settingsPage?.SetPadding(left, 0, right, bottom);
        _aboutPage?.SetPadding(left, 0, right, bottom);
        _playlistsPage?.SetPadding(left, 0, right, bottom);
        _albumsPage?.SetPadding(left, 0, right, bottom);
        _artistsPage?.SetPadding(left, 0, right, bottom);
        _detailPage?.SetPadding(left, 0, right, bottom);
        _onboardingView?.ApplyTopInset(top);
        _onboardingView?.SetPadding(left, 0, right, bottom);
    }

    internal void HandleWindowInsets(WindowInsets? insets)
    {
        if (insets == null || Build.VERSION.SdkInt < BuildVersionCodes.R) return;
        int top = insets.SystemWindowInsetTop;
        int bottom = insets.SystemWindowInsetBottom;
        int left = insets.SystemWindowInsetLeft;
        int right = insets.SystemWindowInsetRight;
        if (top == _insetTop && bottom == _insetBottom && left == _insetLeft && right == _insetRight) return;
        _insetTop = top;
        _insetBottom = bottom;
        _insetLeft = left;
        _insetRight = right;
        ApplySystemInsets();
    }

    private void ConfigureWindowInsets(View root)
    {
        try
        {
            if (Window != null)
            {
                Window.SetStatusBarColor(Color.Transparent);
                Window.SetNavigationBarColor(Color.Transparent);
                if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
                {
                    Window.SetDecorFitsSystemWindows(false);
                    var lp = Window.Attributes;
                    if (lp != null)
                    {
                        lp.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
                        Window.Attributes = lp;
                    }
                }
            }
        }
        catch { }
        try
        {
            root.SetOnApplyWindowInsetsListener(new RootInsetsListener(this));
            root.RequestApplyInsets();
        }
        catch { }
    }

    private sealed class RootInsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        private readonly MainActivity _owner;
        public RootInsetsListener(MainActivity owner) => _owner = owner;
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
            _owner.HandleWindowInsets(insets);
            return insets;
        }
    }

    private void RefreshGlassAfterFrame()
    {
        if (_contentRoot == null) return;
        if (_contentRoot.Width <= 0 || _contentRoot.Height <= 0)
        {
            _contentRoot.Post(RefreshGlassAfterFrame);
            return;
        }
        ApplyGlassBackground();
    }

    private void ApplyGlassBackground()
    {
        if (_glassBackdrop == null) return;
        ApplyRootBackground();
        bool glassOn = _settings?.GlassEnabled ?? false;
        if (_libraryPage != null) _libraryPage.GlassEnabled = glassOn;
        if (_settingsPage != null) _settingsPage.GlassEnabled = glassOn;
        if (_playlistsPage != null) _playlistsPage.GlassEnabled = glassOn;
        if (_albumsPage != null) _albumsPage.GlassEnabled = glassOn;
        if (_artistsPage != null) _artistsPage.GlassEnabled = glassOn;
        if (_detailPage != null) _detailPage.GlassEnabled = glassOn;
        if (!glassOn)
        {
            _libraryPage?.GlassBackdropBitmap = null;
            _settingsPage?.GlassBackdropBitmap = null;
            _playlistsPage?.GlassBackdropBitmap = null;
            _albumsPage?.GlassBackdropBitmap = null;
            _artistsPage?.GlassBackdropBitmap = null;
            _detailPage?.GlassBackdropBitmap = null;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.S)
                try { _glassBackdrop.SetRenderEffect(null); } catch { }
            _glassBackdrop.SetImageBitmap(null);
            _glassBackdrop.Visibility = ViewStates.Gone;
            return;
        }
        if (_glass == null || _contentRoot == null) return;
        if (_contentRoot.Width <= 0 || _contentRoot.Height <= 0)
        {
            _contentRoot.Post(ApplyGlassBackground);
            return;
        }
        _glass.BaseColor = PC(_theme?.Palette.WindowBg ?? RgbaColor.FromRgb(12, 12, 14));
        _glass.SoftGlow = _theme?.IsDark ?? true ? 0.16f : 0.10f;
        _glass.SourceView = _contentRoot;
        _glass.RequestRefresh();
        var backdrop = _glass.Backdrop;
        _libraryPage?.GlassBackdropBitmap = backdrop;
        _settingsPage?.GlassBackdropBitmap = backdrop;
        _playlistsPage?.GlassBackdropBitmap = backdrop;
        _albumsPage?.GlassBackdropBitmap = backdrop;
        _artistsPage?.GlassBackdropBitmap = backdrop;
        _detailPage?.GlassBackdropBitmap = backdrop;
        if (backdrop == null)
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.S)
                try { _glassBackdrop.SetRenderEffect(null); } catch { }
            _glassBackdrop.SetImageBitmap(null);
            var stale = _lastBackdropShown;
            _lastBackdropShown = null;
            DisposeBackdropBitmap(ref stale, null);
            _glassBackdrop.Visibility = ViewStates.Gone;
            return;
        }
        if (!ReferenceEquals(_lastBackdropShown, backdrop))
        {
            _glassBackdrop.SetImageBitmap(backdrop);
            var previous = _lastBackdropShown;
            _lastBackdropShown = backdrop;
            DisposeBackdropBitmap(ref previous, backdrop);
        }
        try
        {
            if (_glassBackdrop.Drawable is BitmapDrawable bd)
            {
                AndroidGlassEngine.ConfigureDisplayView(_glassBackdrop);
            }
        }
        catch
        {
        }
        _glassBackdrop.Visibility = ViewStates.Visible;
    }

    private static void DisposeBackdropBitmap(ref Bitmap? target, Bitmap? keep)
    {
        var old = target;
        target = null;
        if (old == null) return;
        if (ReferenceEquals(old, keep)) return;
        try { if (!old.IsRecycled) old.Recycle(); } catch { }
    }

    private void CycleTheme()
    {
        if (_theme == null || _settings == null) return;
        if (_settings.FollowSystemTheme)
        {
            _settings.FollowSystemTheme = false;
            _settings.IsDark = false;
        }
        else if (!_settings.IsDark)
        {
            _settings.IsDark = true;
        }
        else
        {
            _settings.FollowSystemTheme = true;
        }
        try { _settings.Save(); } catch { }
        ApplyTheme();
        RefreshGlassAfterFrame();
    }

    private float Dp(float dp) =>
        TypedValue.ApplyDimension(ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);

    private int Idp(float dp) =>
        (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);

    private void ScheduleSecondaryPages(View anchor)
    {
        try
        {
            var observer = anchor.ViewTreeObserver;
            if (observer != null && observer.IsAlive)
            {
                observer.AddOnPreDrawListener(new FirstDrawListener(this, anchor));
                return;
            }
        }
        catch { }
        anchor.Post(BuildSecondaryPages);
    }

    private sealed class FirstDrawListener : Java.Lang.Object, ViewTreeObserver.IOnPreDrawListener
    {
        private readonly MainActivity _owner;
        private readonly View _anchor;
        private bool _done;
        public FirstDrawListener(MainActivity owner, View anchor)
        {
            _owner = owner;
            _anchor = anchor;
        }
        public bool OnPreDraw()
        {
            if (_done) return true;
            _done = true;
            try { _anchor.ViewTreeObserver?.RemoveOnPreDrawListener(this); } catch { }
            try { _anchor.Post(_owner.BuildSecondaryPages); } catch { }
            return true;
        }
    }

    private void BuildSecondaryPages()
    {
        if (_secondaryPagesBuilt) return;
        var frame = _contentFrame;
        if (frame == null) return;
        _secondaryPagesBuilt = true;
        try
        {
            if (_settings != null)
            {
                ListeningStore.Initialize(FilesDir!.AbsolutePath, _settings.RecentLimit, _settings.GuessLimit, _settings.Incognito);
                _playlists = PlaylistStore.Load(FilesDir!.AbsolutePath);
            }
        }
        catch { }
        _libraryPage = new LibraryPage(this) { Visibility = ViewStates.Gone };
        _libraryPage.TrackSelected += (queue, position) =>
        {
            if (_controller == null || queue == null || queue.Count == 0) return;
            if (position < 0 || position >= queue.Count) return;
            _controller.SetQueue(queue, position);
            _controller.PlayAt(position);
            if (_settings?.StayInList != true) CloseLibrary();
        };
        _libraryPage.BackRequested += CloseLibrary;
        _libraryPage.FavoriteToggled += path => ToggleFavoritePath(path);
        _libraryPage.AddToPlaylistRequested += AddTrackToPlaylistRequested;
        _libraryPage.TrackLongPressed += path => ShowTrackActions(path, false);
        _libraryPage.RecentClearRequested += ClearRecentPlays;
        _libraryPage.PlayPauseRequested += () => _controller?.TogglePlayPause();
        frame.AddView(_libraryPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        _settingsPage = new SettingsPage(this) { Visibility = ViewStates.Gone };
        _settingsPage.BackRequested += CloseSettings;
        _settingsPage.PickFolderRequested += OpenFolderPicker;
        _settingsPage.RescanRequested += () => LoadLibrary(true);
        _settingsPage.SettingsChanged += ApplySettingsFromPage;
        _settingsPage.BatteryRequested += OpenBatterySettings;
        _settingsPage.RemoveFolderRequested += RemoveMountedFolder;
        _settingsPage.StartSleepRequested += minutes => PlaybackHost.StartSleepTimer(minutes);
        _settingsPage.StopSleepRequested += () => PlaybackHost.StopSleepTimer();
        _settingsPage.AboutRequested += OpenAbout;
        _settingsPage.SoundEffectsRequested += OpenSoundEffects;
        _settingsPage.PickFontRequested += OpenFontPicker;
        _settingsPage.ResetFontRequested += ResetCustomFont;
        frame.AddView(_settingsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        _aboutPage = new AboutPage(this, false) { Visibility = ViewStates.Gone };
        _aboutPage.InfoProvider = BuildAboutDynamicInfo;
        _aboutPage.ExportRequested += OpenLogExportPicker;
        _aboutPage.CloseRequested += CloseAbout;
        frame.AddView(_aboutPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        _playlistsPage = new PlaylistsPage(this) { Visibility = ViewStates.Gone };
        _playlistsPage.TrackSelected += (queue, position) =>
        {
            if (_controller == null || queue == null || queue.Count == 0) return;
            if (position < 0 || position >= queue.Count) return;
            _controller.SetQueue(queue, position);
            _controller.PlayAt(position);
            if (_settings?.StayInList != true) ClosePlaylists();
        };
        _playlistsPage.BackRequested += ClosePlaylists;
        _playlistsPage.CreateRequested += CreatePlaylistRequested;
        _playlistsPage.RemoveTrackRequested += RemoveTrackFromPlaylist;
        _playlistsPage.AddTracksRequested += AddTracksToPlaylistRequested;
        _playlistsPage.PlaylistLongPressed += ShowPlaylistMenu;
        _playlistsPage.ClearGuessRequested += ClearGuessTracks;
        _playlistsPage.ImportRequested += OpenPlaylistImportPicker;
        _playlistsPage.ExportRequested += OpenPlaylistExport;
        _playlistsPage.TrackLongPressed += (path, inPlaylist) => ShowTrackActions(path, inPlaylist);
        frame.AddView(_playlistsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        _albumsPage = new AlbumsPage(this) { Visibility = ViewStates.Gone };
        _albumsPage.TrackSelected += (queue, position) =>
        {
            if (_controller == null || queue == null || queue.Count == 0) return;
            if (position < 0 || position >= queue.Count) return;
            _controller.SetQueue(queue, position);
            _controller.PlayAt(position);
            if (_settings?.StayInList != true) CloseAlbums();
        };
        _albumsPage.BackRequested += CloseAlbums;
        _albumsPage.TrackLongPressed += path => ShowTrackActions(path, false);
        frame.AddView(_albumsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        _artistsPage = new ArtistsPage(this) { Visibility = ViewStates.Gone };
        _artistsPage.TrackSelected += (queue, position) =>
        {
            if (_controller == null || queue == null || queue.Count == 0) return;
            if (position < 0 || position >= queue.Count) return;
            _controller.SetQueue(queue, position);
            _controller.PlayAt(position);
            if (_settings?.StayInList != true) CloseArtists();
        };
        _artistsPage.BackRequested += CloseArtists;
        _artistsPage.TrackLongPressed += path => ShowTrackActions(path, false);
        frame.AddView(_artistsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        ApplySystemInsets();
        ApplyPaletteToViews();
        RefreshGlassAfterFrame();
        if (AppFont.HasCustom) ApplyCustomFontToViews();
        try { if (_controller != null) _settingsPage?.SyncPlayMode(_controller.Mode); } catch { }
        ShowOnboardingIfNeeded();
    }


    private void BuildLayout()
    {
        var frame = new FrameLayout(this);
        _contentFrame = frame;
        _glassBackdrop = new ImageView(this);
        _glassBackdrop.SetScaleType(ImageView.ScaleType.CenterCrop);
        _glassBackdrop.Visibility = ViewStates.Gone;
        frame.AddView(_glassBackdrop, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        var root = new LinearLayout(this) { Orientation = LayoutOrientation.Vertical };
        _contentRoot = root;
        root.SetPadding((int)Dp(16), (int)Dp(12), (int)Dp(16), (int)Dp(12));
        frame.AddView(root, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        ScheduleSecondaryPages(frame);
        _detailPage = new TrackDetailPage(this) { Visibility = ViewStates.Gone };
        _detailPage.BackRequested += CloseDetail;
        frame.AddView(_detailPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
        var topBar = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        topBar.SetGravity(GravityFlags.CenterVertical);
        var iconView = new ImageView(this);
        iconView.SetScaleType(ImageView.ScaleType.FitCenter);
        var logo = LoadIcon();
        if (logo != null) logo = CropTransparentBitmap(logo);
        iconView.SetImageBitmap(logo);
        int iconSize = (int)Dp(26);
        var logoLp = new LinearLayout.LayoutParams(iconSize, iconSize) { MarginStart = (int)Dp(4) };
        topBar.AddView(iconView, logoLp);
        var title = new TextView(this)
        {
            Text = "Skeuo Player",
            TextSize = 21f,
            Gravity = GravityFlags.CenterVertical
        };
        title.SetSingleLine(true);
        title.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        title.SetIncludeFontPadding(false);
        _topTitleView = title;
        var titleParams = new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WrapContent, 1f)
        {
            MarginStart = (int)Dp(10)
        };
        topBar.AddView(title, titleParams);
        _libraryButton = new IconButton(this);
        _libraryButton.SetIcon(IconKind.Library);
        _libraryButton.StrokePx = Dp(1.4f);
        _libraryButton.SetTint(TopTint());
        _libraryButton.Click += (_, _) => OpenLibrary();
        topBar.AddView(_libraryButton, TopButtonSize());
        _playlistButton = new IconButton(this);
        _playlistButton.SetIcon(IconKind.Playlist);
        _playlistButton.StrokePx = Dp(1.4f);
        _playlistButton.SetTint(TopTint());
        _playlistButton.Click += (_, _) => OpenPlaylists();
        topBar.AddView(_playlistButton, TopButtonSize());
        _albumButton = new IconButton(this);
        _albumButton.SetIcon(IconKind.Album);
        _albumButton.StrokePx = Dp(1.4f);
        _albumButton.SetTint(TopTint());
        _albumButton.Click += (_, _) => OpenAlbums();
        topBar.AddView(_albumButton, TopButtonSize());
        _artistButton = new IconButton(this);
        _artistButton.SetIcon(IconKind.Artist);
        _artistButton.StrokePx = Dp(1.4f);
        _artistButton.SetTint(TopTint());
        _artistButton.Click += (_, _) => OpenArtists();
        topBar.AddView(_artistButton, TopButtonSize());
        _themeButton = new IconButton(this);
        _themeButton.SetIcon(IconKind.SunMoon);
        _themeButton.StrokePx = Dp(1.4f);
        _themeButton.SetTint(TopTint());
        _themeButton.Click += (_, _) => CycleTheme();
        topBar.AddView(_themeButton, TopButtonSize());
        _stageButton = new IconButton(this);
        _stageButton.SetIcon(IconKind.Stage);
        _stageButton.StrokePx = Dp(1.4f);
        _stageButton.SetTint(TopTint());
        _stageButton.Click += (_, _) => CycleStageMode();
        topBar.AddView(_stageButton, TopButtonSize());
        _settingsButton = new IconButton(this);
        _settingsButton.SetIcon(IconKind.Settings);
        _settingsButton.StrokePx = Dp(1.4f);
        _settingsButton.SetTint(TopTint());
        _settingsButton.Click += (_, _) => OpenSettings();
        topBar.AddView(_settingsButton, TopButtonSize());
        root.AddView(topBar);
        _topBarView = topBar;
        _topButtons.Clear();
        _topButtons.Add(_libraryButton);
        _topButtons.Add(_playlistButton);
        _topButtons.Add(_albumButton);
        _topButtons.Add(_artistButton);
        _topButtons.Add(_themeButton);
        _topButtons.Add(_stageButton);
        _topButtons.Add(_settingsButton);
        topBar.Post(() => FitTopBar());
        var mode = PlayerThemeMode.Default;
        if (_settings != null && Enum.TryParse(_settings.ThemeMode, true, out PlayerThemeMode savedMode))
            mode = savedMode;
        _stageLcdActive = _settings != null &&
                          string.Equals(_settings.ThemeMode, "Lcd", StringComparison.OrdinalIgnoreCase);
        _playerPage = new LinearLayout(this) { Orientation = LayoutOrientation.Vertical };
        root.AddView(_playerPage, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, 0, 1f));
        _stage = new StageView(this, null)
        {
            Controller = _controller,
            Palette = _theme?.Palette,
            Mode = mode
        };
        _playerPage.AddView(_stage, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, 0, 1f));
        _lcdStage = new LcdMonitorStage(this)
        {
            TrackProvider = () => _controller?.CurrentTrack,
            PositionProvider = () => _controller?.GetCurrentPositionMs() ?? 0,
            DurationProvider = () => _controller?.TotalDurationMs ?? 0,
            PlayingProvider = () => _controller?.IsPlaying ?? false,
            FrameSampler = new LcdSidecarSampler(() => _controller?.CurrentTrack)
        };
        _lcdStage.KeyPressed += OnLcdMonitorKey;
        _playerPage.AddView(_lcdStage, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, 0, 1f));
        _swipeController = new PlayerSwipeController(this, CanUseStageGesture, OnStageSwipe);
        _stage.SetOnTouchListener(_swipeController);
        _swipeLcd = new PlayerSwipeController(this, CanUseStageGesture, OnStageSwipe)
        {
            TapSink = OnLcdStageTap
        };
        _lcdStage.SetOnTouchListener(_swipeLcd);
        ApplyStageVisibility();
        _codecLabel = new TextView(this) { Gravity = GravityFlags.Center, TextSize = 12f };
        _playerPage.AddView(_codecLabel);
        var titleRow = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        titleRow.SetGravity(GravityFlags.CenterVertical);
        _favoriteButton = new IconButton(this);
        _favoriteButton.SetIcon(IconKind.Star);
        _favoriteButton.StrokePx = Dp(1.4f);
        _favoriteButton.Click += (_, _) => ToggleFavorite();
        titleRow.AddView(_favoriteButton, new LinearLayout.LayoutParams((int)Dp(32), (int)Dp(32)));
        _titleView = new TextView(this)
        {
            Gravity = GravityFlags.Center,
            TextSize = 20f
        };
        _titleView.SetMaxLines(1);
        _titleView.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        _titleView.Typeface = Typeface.DefaultBold;
        titleRow.AddView(_titleView, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WrapContent, 1f));
        _playlistAddButton = new IconButton(this);
        _playlistAddButton.SetIcon(IconKind.Plus);
        _playlistAddButton.StrokePx = Dp(1.4f);
        _playlistAddButton.Click += (_, _) => AddCurrentTrackToPlaylist();
        titleRow.AddView(_playlistAddButton, new LinearLayout.LayoutParams((int)Dp(32), (int)Dp(32)));
        _playerPage.AddView(titleRow, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent));
        _artistView = new TextView(this) { Gravity = GravityFlags.Center, TextSize = 14f };
        _playerPage.AddView(_artistView);
        _albumView = new TextView(this) { Gravity = GravityFlags.Center, TextSize = 12f };
        _playerPage.AddView(_albumView);
        _bottomBar = new LinearLayout(this) { Orientation = LayoutOrientation.Vertical };
        root.AddView(_bottomBar, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent));
        _seekBar = new SeekBar(this) { Max = 0, Progress = 0, SplitTrack = false };
        _seekBar.SetOnSeekBarChangeListener(new SeekListener(this));
        StyleSeekBar();
        _bottomBar.AddView(_seekBar, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, (int)Dp(32)));
        var timeRow = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        timeRow.SetGravity(GravityFlags.CenterVertical);
        _curTime = new TextView(this) { Text = "00:00", TextSize = 11f };
        _countLabel = new TextView(this) { Text = "0/0", TextSize = 11f, Gravity = GravityFlags.Center };
        _totalTime = new TextView(this) { Text = "00:00", TextSize = 11f, Gravity = GravityFlags.Right };
        timeRow.AddView(_curTime);
        timeRow.AddView(_countLabel, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WrapContent, 1f));
        timeRow.AddView(_totalTime);
        _bottomBar.AddView(timeRow);
        var transport = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        transport.SetGravity(GravityFlags.CenterVertical);
        var shuffleBox = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        shuffleBox.SetGravity(GravityFlags.CenterVertical | GravityFlags.Start);
        _shuffleButton = new IconButton(this);
        _shuffleButton.SetIcon(IconKind.ShuffleSony);
        _shuffleButton.StrokePx = Dp(1.5f);
        _shuffleButton.Click += (_, _) => ToggleShuffle();
        shuffleBox.AddView(_shuffleButton, new LinearLayout.LayoutParams((int)Dp(44), (int)Dp(44)));
        transport.AddView(shuffleBox, new LinearLayout.LayoutParams(0, (int)Dp(52), 1f));
        _prevButton = new IconButton(this);
        _prevButton.SetIcon(IconKind.Prev);
        _prevButton.StrokePx = Dp(1.6f);
        _prevButton.IsPrimaryTransport = false;
        _prevButton.Click += (_, _) => _controller?.Previous();
        var prevLp = TransportButtonSize(62);
        prevLp.LeftMargin = (int)Dp(5);
        prevLp.RightMargin = (int)Dp(5);
        transport.AddView(_prevButton, prevLp);
        _playButton = new IconButton(this);
        _playButton.SetIcon(IconKind.Play);
        _playButton.StrokePx = Dp(1.8f);
        _playButton.IsPrimaryTransport = true;
        _playButton.Click += (_, _) => _controller?.TogglePlayPause();
        var playLp = TransportButtonSize(82);
        playLp.LeftMargin = (int)Dp(6);
        playLp.RightMargin = (int)Dp(6);
        transport.AddView(_playButton, playLp);
        _nextButton = new IconButton(this);
        _nextButton.SetIcon(IconKind.Next);
        _nextButton.StrokePx = Dp(1.6f);
        _nextButton.IsPrimaryTransport = false;
        _nextButton.Click += (_, _) => _controller?.Next();
        var nextLp = TransportButtonSize(62);
        nextLp.LeftMargin = (int)Dp(5);
        nextLp.RightMargin = (int)Dp(5);
        transport.AddView(_nextButton, nextLp);
        var repeatBox = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        repeatBox.SetGravity(GravityFlags.CenterVertical | GravityFlags.End);
        _repeatButton = new IconButton(this);
        _repeatButton.SetIcon(IconKind.LoopList);
        _repeatButton.StrokePx = Dp(1.5f);
        _repeatButton.Click += (_, _) => ToggleRepeat();
        repeatBox.AddView(_repeatButton, new LinearLayout.LayoutParams((int)Dp(44), (int)Dp(44)));
        transport.AddView(repeatBox, new LinearLayout.LayoutParams(0, (int)Dp(52), 1f));
        var transportLp = new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent);
        transportLp.TopMargin = (int)Dp(4);
        transportLp.BottomMargin = (int)Dp(10);
        _bottomBar.AddView(transport, transportLp);
        SetContentView(frame);
        ConfigureWindowInsets(frame);
        ApplyTheme();
        _contentRoot.Post(() => ApplyGlassBackground());
        _pixelShift = new PixelShiftController(
            Dp,
            () => _uiVisible
                && !IsSeeking
                && !IsLibraryVisible
                && !IsSettingsVisible
                && !IsPlaylistsVisible
                && !IsAlbumsVisible
                && !IsAboutVisible,
            stepDp: 1f,
            maxOffsetDp: 3f,
            intervalMs: 45_000,
            new View?[] { _codecLabel, _titleView, _artistView, _albumView, _bottomBar });
    }

    private void StyleSeekBar()
    {
        if (_seekBar == null) return;
        Color primary = PC(_theme?.Palette.TextPrimary ?? RgbaColor.FromRgb(235, 235, 238));
        Color muted = PC(_theme?.Palette.TextMuted ?? RgbaColor.FromRgb(150, 150, 156));
        try
        {
            _seekBar.ProgressTintList = ColorStateList.ValueOf(primary);
            _seekBar.ProgressBackgroundTintList =
                ColorStateList.ValueOf(Color.Argb(64, muted.R, muted.G, muted.B));
            int ball = (int)Dp(15);
            int halo = (int)Dp(22);
            int inset = (int)Dp(3.5f);
            var ballDrawable = new GradientDrawable();
            ballDrawable.SetShape(ShapeType.Oval);
            ballDrawable.SetColor(primary);
            ballDrawable.SetSize(ball, ball);
            ballDrawable.SetStroke((int)Dp(1), Color.Argb(70, muted.R, muted.G, muted.B));
            var haloDrawable = new GradientDrawable();
            haloDrawable.SetShape(ShapeType.Oval);
            haloDrawable.SetColor(Color.Argb(38, primary.R, primary.G, primary.B));
            haloDrawable.SetSize(halo, halo);
            var thumb = new LayerDrawable(new Drawable[] { haloDrawable, ballDrawable });
            thumb.SetLayerInset(1, inset, inset, inset, inset);
            _seekBar.SetThumb(thumb);
            _seekBar.ThumbOffset = (int)(ball * 0.5f);
            _seekBar.MaxHeight = (int)Dp(3);
        }
        catch
        {
        }
        _seekBar.SetPadding((int)Dp(12), (int)Dp(7), (int)Dp(12), (int)Dp(7));
    }

    private void ApplyBottomBarBackground()
    {
        if (_bottomBar == null) return;
        _bottomBar.Background = null;
        _bottomBar.SetBackgroundColor(global::Android.Graphics.Color.Transparent);
        _bottomBar.SetPadding(_bottomBar.PaddingLeft, _bottomBar.PaddingTop,
                              _bottomBar.PaddingRight, _bottomBar.PaddingBottom);
    }

    private LinearLayout.LayoutParams TopButtonSize()
    {
        int px = _topButtonPx > 0 ? _topButtonPx : (int)Dp(38);
        return new LinearLayout.LayoutParams(px, px);
    }

    private void FitTopBar()
    {
        var bar = _topBarView;
        var title = _topTitleView;
        var dm = Resources?.DisplayMetrics;
        if (bar == null || title == null || dm == null || _topButtons.Count == 0) return;
        int count = _topButtons.Count;
        float width = bar.Width;
        if (width <= 0) width = dm.WidthPixels - Dp(32);
        if (width <= 0) return;
        string text = title.Text ?? string.Empty;
        float logoPx = Dp(4) + Dp(26);
        float titleMargin = Dp(10);
        float avail = width - logoPx - titleMargin;
        float maxBtnPx = Dp(38);
        float minBtnPx = Dp(30);
        float btnPx = maxBtnPx;
        float MeasureAt(float sp)
        {
            title.SetTextSize(ComplexUnitType.Sp, sp);
            return title.Paint != null ? title.Paint.MeasureText(text) : 0f;
        }
        float titleW = MeasureAt(21f);
        if (titleW <= 0f)
        {
            title.SetTextSize(ComplexUnitType.Sp, 21f);
            _topButtonPx = (int)Math.Round(maxBtnPx);
            ApplyTopButtonSize(_topButtonPx);
            return;
        }
        if (titleW + btnPx * count > avail)
        {
            float per = (avail - titleW) / count;
            btnPx = Math.Max(minBtnPx, Math.Min(maxBtnPx, (float)Math.Floor(per)));
        }
        float room = avail - btnPx * count;
        if (titleW > room)
        {
            float sp = (float)Math.Floor(21f * Math.Max(0f, room) / titleW * 2f) / 2f;
            sp = Math.Max(13f, Math.Min(21f, sp));
            title.SetTextSize(ComplexUnitType.Sp, sp);
        }
        else
        {
            title.SetTextSize(ComplexUnitType.Sp, 21f);
        }
        _topButtonPx = (int)Math.Round(btnPx);
        ApplyTopButtonSize(_topButtonPx);
    }

    private void ApplyTopButtonSize(int px)
    {
        if (px <= 0) return;
        foreach (var b in _topButtons)
        {
            if (b == null) continue;
            if (b.LayoutParameters is LinearLayout.LayoutParams lp)
            {
                if (lp.Width == px && lp.Height == px) continue;
                lp.Width = px;
                lp.Height = px;
                b.LayoutParameters = lp;
            }
        }
    }

    private LinearLayout.LayoutParams TransportButtonSize(float dp) =>
        new LinearLayout.LayoutParams((int)Dp(dp), (int)Dp(dp));

    private void OpenLibrary()
    {
        BuildSecondaryPages();
        if (_libraryPage == null || _settings == null) return;
        ClosePlaylists();
        CloseAlbums();
        _libraryPage.GlassEnabled = _settings.GlassEnabled;
        _libraryPage.Bind(_tracks, _settings, _theme?.Palette);
        SyncLibraryPlayback();
        if (_controller != null)
            _libraryPage.SyncProgress(_controller.GetCurrentPositionMs(), _controller.TotalDurationMs);
        _libraryPage.Visibility = ViewStates.Visible;
        _libraryPage.BringToFront();
        ApplyGlassBackground();
    }

    private void CloseLibrary()
    {
        if (_libraryPage == null) return;
        HideSoftKeyboard();
        _libraryPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() =>
        {
            ApplyGlassBackground();
            try { _contentRoot?.RequestApplyInsets(); } catch { }
        });
    }

    private void HideSoftKeyboard()
    {
        try
        {
            var focus = CurrentFocus;
            var token = focus?.WindowToken ?? Window?.DecorView?.WindowToken;
            _libraryPage?.DismissSearchFocus();
            focus?.ClearFocus();
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            {
                try { Window?.InsetsController?.Hide(WindowInsets.Type.Ime()); } catch { }
            }
            var imm = GetSystemService(Context.InputMethodService) as InputMethodManager;
            if (imm != null && token != null)
                imm.HideSoftInputFromWindow(token, HideSoftInputFlags.None);
        }
        catch { }
    }

    private void OpenPlaylists()
    {
        BuildSecondaryPages();
        if (_playlistsPage == null || _settings == null) return;
        CloseLibrary();
        CloseAlbums();
        _playlistsPage.GlassEnabled = _settings.GlassEnabled;
        _playlistsPage.NavigateToRoot();
        _playlistsPage.Bind(_tracks, _playlists, _theme?.Palette, BuildGuessTracks());
        _playlistsPage.Visibility = ViewStates.Visible;
        _playlistsPage.BringToFront();
        ApplyGlassBackground();
    }

    private void ClosePlaylists()
    {
        if (_playlistsPage == null) return;
        _playlistsPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private bool IsPlaylistsVisible => _playlistsPage?.Visibility == ViewStates.Visible;

    private void OpenAlbums()
    {
        BuildSecondaryPages();
        if (_albumsPage == null || _settings == null) return;
        CloseLibrary();
        ClosePlaylists();
        _albumsPage.GlassEnabled = _settings.GlassEnabled;
        _albumsPage.NavigateToRoot();
        _albumsPage.CurrentPath = _controller?.CurrentTrack?.FilePath;
        _albumsPage.Bind(_tracks, _theme?.Palette);
        _albumsPage.Visibility = ViewStates.Visible;
        _albumsPage.BringToFront();
        ApplyGlassBackground();
    }

    private void CloseAlbums()
    {
        if (_albumsPage == null) return;
        _albumsPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private bool IsAlbumsVisible => _albumsPage?.Visibility == ViewStates.Visible;

    private void OpenArtists()
    {
        BuildSecondaryPages();
        if (_artistsPage == null || _settings == null) return;
        CloseLibrary();
        ClosePlaylists();
        CloseAlbums();
        _artistsPage.GlassEnabled = _settings.GlassEnabled;
        _artistsPage.NavigateToRoot();
        _artistsPage.CurrentPath = _controller?.CurrentTrack?.FilePath;
        _artistsPage.Bind(_tracks, _theme?.Palette);
        _artistsPage.Visibility = ViewStates.Visible;
        _artistsPage.BringToFront();
        ApplyGlassBackground();
    }

    private void CloseArtists()
    {
        if (_artistsPage == null) return;
        _artistsPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private bool IsArtistsVisible => _artistsPage?.Visibility == ViewStates.Visible;

    private void OpenDetail(string path)
    {
        if (_detailPage == null || string.IsNullOrWhiteSpace(path)) return;
        TrackInfo? track = null;
        foreach (var t in _tracks)
        {
            if (t != null && string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase))
            {
                track = t;
                break;
            }
        }
        if (track == null)
        {
            track = new TrackInfo { FilePath = path, FileName = System.IO.Path.GetFileName(path) };
            try
            {
                var file = new Java.IO.File(path);
                if (file.Exists()) track.FileSizeBytes = file.Length();
            }
            catch { }
        }
        HideSoftKeyboard();
        _detailPage.GlassEnabled = _settings?.GlassEnabled ?? false;
        _detailPage.Bind(track, _theme?.Palette);
        _detailPage.Visibility = ViewStates.Visible;
        _detailPage.BringToFront();
        ApplyGlassBackground();
    }

    private void CloseDetail()
    {
        if (_detailPage == null) return;
        _detailPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private bool IsDetailVisible => _detailPage?.Visibility == ViewStates.Visible;

    private bool IsLibraryVisible => _libraryPage?.Visibility == ViewStates.Visible;

    private void CycleStageMode()
    {
        if (_stage == null) return;
        if (_stageLcdActive)
        {
            _stageLcdActive = false;
            _stage.Mode = PlayerThemeMode.Default;
        }
        else if (_stage.Mode == PlayerThemeMode.Vinyl)
        {
            _stageLcdActive = true;
        }
        else
        {
            _stage.Mode = _stage.Mode switch
            {
                PlayerThemeMode.Default => PlayerThemeMode.Cd,
                PlayerThemeMode.Cd => PlayerThemeMode.Cassette,
                _ => PlayerThemeMode.Vinyl
            };
        }
        PersistStageMode();
        ApplyStageVisibility();
        _stage.Invalidate();
    }


    private void PersistStageMode()
    {
        if (_settings == null) return;
        _settings.ThemeMode = _stageLcdActive ? "Lcd" : (_stage?.Mode ?? PlayerThemeMode.Default).ToString();
        try { _settings.Save(); } catch { }
    }


    private void ApplyStageVisibility()
    {
        if (_stage != null)
            _stage.Visibility = _stageLcdActive ? ViewStates.Gone : ViewStates.Visible;
        if (_lcdStage != null)
        {
            _lcdStage.Visibility = _stageLcdActive ? ViewStates.Visible : ViewStates.Gone;
            if (_stageLcdActive) _lcdStage.Refresh();
        }
    }


    private void OnLcdStageTap(float x, float y)
    {
        try { _lcdStage?.HandleTap(x, y); } catch { }
    }


    private void OnLcdMonitorKey(MonitorKey key)
    {
        switch (key)
        {
            case MonitorKey.Power:
                _controller?.TogglePlayPause();
                break;
            case MonitorKey.Mode:
                CycleStageMode();
                break;
            case MonitorKey.SeekBack:
                SeekRelative(-10000);
                break;
            case MonitorKey.SeekForward:
                SeekRelative(10000);
                break;
        }
    }


    private void OpenSettings()
    {
        BuildSecondaryPages();
        if (_settingsPage == null || _settings == null) return;
        _settingsPage.GlassEnabled = _settings.GlassEnabled;
        _settingsPage.Bind(_settings, _theme?.Palette);
        _settingsPage.RefreshFolderList();
        _settingsPage.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
        _aboutPage?.RefreshDynamic();
        _settingsPage.Visibility = ViewStates.Visible;
        _settingsPage.BringToFront();
        ApplyGlassBackground();
    }

    private void CloseSettings()
    {
        if (_settingsPage == null) return;
        _settingsPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private bool IsSettingsVisible => _settingsPage?.Visibility == ViewStates.Visible;

    private bool CanUseStageGesture()
    {
        if (_settings == null || !_settings.GestureSwitchEnabled) return false;
        if (!HasBoundStageGesture()) return false;
        if (!_uiVisible) return false;
        if (IsSettingsVisible || IsLibraryVisible || IsPlaylistsVisible || IsAlbumsVisible || IsAboutVisible
            || IsArtistsVisible || IsDetailVisible) return false;
        if (_onboardingView != null) return false;
        if (_controller == null) return false;
        if (_trackFlip?.IsRunning == true) return false;
        return true;
    }

    private bool HasBoundStageGesture()
    {
        if (_settings == null) return false;
        return _settings.SwipeUpAction != PlayerGestureAction.None
            || _settings.SwipeDownAction != PlayerGestureAction.None
            || _settings.SwipeLeftAction != PlayerGestureAction.None
            || _settings.SwipeRightAction != PlayerGestureAction.None;
    }

    private void OnStageSwipe(PlayerSwipeDirection direction)
    {
        if (_controller == null || _settings == null || !_settings.GestureSwitchEnabled) return;
        PlayerGestureAction action = direction switch
        {
            PlayerSwipeDirection.Up => _settings.SwipeUpAction,
            PlayerSwipeDirection.Down => _settings.SwipeDownAction,
            PlayerSwipeDirection.Left => _settings.SwipeLeftAction,
            PlayerSwipeDirection.Right => _settings.SwipeRightAction,
            _ => PlayerGestureAction.None
        };
        if (action == PlayerGestureAction.None) return;
        bool horizontalAxis = direction == PlayerSwipeDirection.Left || direction == PlayerSwipeDirection.Right;
        switch (action)
        {
            case PlayerGestureAction.Previous:
                TriggerTrackFlip(false, horizontalAxis);
                break;
            case PlayerGestureAction.Next:
                TriggerTrackFlip(true, horizontalAxis);
                break;
            case PlayerGestureAction.TogglePlayPause:
                _controller.TogglePlayPause();
                break;
            case PlayerGestureAction.OpenLibrary:
                _libraryPage?.ShowAll();
                OpenLibrary();
                break;
            case PlayerGestureAction.OpenPlaylists:
                OpenPlaylists();
                break;
            case PlayerGestureAction.OpenAlbums:
                OpenAlbums();
                break;
            case PlayerGestureAction.OpenSettings:
                OpenSettings();
                break;
        }
    }

    private void TriggerTrackFlip(bool next, bool horizontalAxis)
    {
        if (_controller == null || _playerPage == null) return;
        if (_trackFlip == null) _trackFlip = new TrackFlipAnimator(_playerPage);
        if (_trackFlip.IsRunning) return;
        string? beforePath = _controller.CurrentTrack?.FilePath;
        _trackFlip.Play(next, horizontalAxis, () =>
        {
            var controller = _controller;
            if (controller == null) return;
            string? nowPath = controller.CurrentTrack?.FilePath;
            if (!string.Equals(beforePath, nowPath, StringComparison.OrdinalIgnoreCase))
            {
                _stage?.Invalidate();
                return;
            }
            if (next) controller.Next();
            else controller.Previous(true);
        });
    }

    private void ApplyGlassDialog(AlertDialog dialog)
    {
        var win = dialog.Window;
        if (win == null) return;
        bool dark = _theme?.IsDark ?? true;
        var pal = _theme?.Palette;
        var baseCol = pal?.PanelBg ?? RgbaColor.FromRgb(18, 18, 20);
        bool glassOn = _settings?.GlassEnabled ?? false;
        int alpha = glassOn ? (dark ? 214 : 228) : 250;
        var muted = pal?.TextMuted ?? RgbaColor.FromRgb(118, 122, 130);
        var gd = new GradientDrawable();
        gd.SetCornerRadius(Idp(20));
        gd.SetColor(Color.Argb(alpha, baseCol.R, baseCol.G, baseCol.B));
        gd.SetStroke(Math.Max(1, Idp(1)), Color.Argb(40, muted.R, muted.G, muted.B));
        win.SetBackgroundDrawable(gd);
        ThemeDialogText(dialog, win, pal);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.S && glassOn && _contentRoot != null)
        {
            _dialogBlurNesting++;
            try
            {
                _contentRoot.SetRenderEffect(
                    RenderEffect.CreateBlurEffect(28f, 28f, Shader.TileMode.Clamp));
            }
            catch { }
            dialog.DismissEvent += (_, _) =>
            {
                _dialogBlurNesting = Math.Max(0, _dialogBlurNesting - 1);
                if (_dialogBlurNesting == 0 && _contentRoot != null)
                {
                    try { _contentRoot.SetRenderEffect(null); } catch { }
                }
            };
        }
    }

    private void ThemeDialogText(AlertDialog dialog, Window win, ThemePalette? pal)
    {
        var decor = win.DecorView;
        if (decor == null || pal == null) return;
        RecolorDialogText(decor, pal);
        try
        {
            var observer = decor.ViewTreeObserver;
            if (observer == null) return;
            var listener = new GlobalLayoutAction(() => RecolorDialogText(decor, pal));
            observer.AddOnGlobalLayoutListener(listener);
            dialog.DismissEvent += (_, _) =>
            {
                try
                {
                    var vto = decor.ViewTreeObserver;
                    if (vto != null && vto.IsAlive) vto.RemoveOnGlobalLayoutListener(listener);
                }
                catch { }
            };
        }
        catch { }
    }

    private static void RecolorDialogText(View? view, ThemePalette? pal)
    {
        if (view == null || pal == null) return;
        if (view is TextView tv && !(view is Button) && !(view is CheckBox))
        {
            if (string.Equals(tv.Tag?.ToString(), "skeuo-keep", StringComparison.Ordinal)) return;
            var col = PC(pal.TextPrimary);
            if (tv.CurrentTextColor != col) tv.SetTextColor(col);
        }
        if (view is ViewGroup vg)
        {
            for (int i = 0; i < vg.ChildCount; i++)
                RecolorDialogText(vg.GetChildAt(i), pal);
        }
    }

    private void RefreshFavoriteTint()
    {
        var path = CurrentTrackPath();
        bool fav = path != null && _settings?.Favorites.Contains(path) == true;
        if (_favoriteButton == null) return;
        _favoriteButton.SetIcon(fav ? IconKind.FavoriteOn : IconKind.Star);
        _favoriteButton.SetTint(fav
            ? Color.Argb(255, 224, 124, 48)
            : PC(_theme?.Palette.TextSecondary ?? RgbaColor.FromRgb(200, 200, 206)));
    }

    private Bitmap? CropTransparentBitmap(Bitmap? src)
    {
        if (src == null || src.IsRecycled) return src;
        try
        {
            int w = src.Width, h = src.Height;
            if (w < 4 || h < 4) return src;
            int step = Math.Max(1, Math.Min(w, h) / 128);
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y += step)
            {
                for (int x = 0; x < w; x += step)
                {
                    int argb = src.GetPixel(x, y);
                    if (((argb >> 24) & 0xFF) <= 16) continue;
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX <= minX || maxY <= minY) return src;
            int cw = Math.Min(w - minX, maxX - minX + step);
            int ch = Math.Min(h - minY, maxY - minY + step);
            if (cw <= 0 || ch <= 0) return src;
            var cropped = Bitmap.CreateBitmap(src, minX, minY, cw, ch);
            if (cropped == null || ReferenceEquals(cropped, src)) return src;
            int pad = Math.Max(2, Math.Min(cw, ch) / 12);
            var padded = Bitmap.CreateBitmap(cw + pad * 2, ch + pad * 2, Bitmap.Config.Argb8888!);
            var canvas = new Canvas(padded);
            canvas.DrawBitmap(cropped, pad, pad, null);
            try { cropped.Recycle(); } catch { }
            try { src.Recycle(); } catch { }
            return padded;
        }
        catch
        {
            return src;
        }
    }

    private Bitmap? LoadIcon()
    {
        try
        {
            using var s = Assets!.Open("skeuo_icon.png");
            return BitmapFactory.DecodeStream(s);
        }
        catch
        {
            return null;
        }
    }

    private static Bitmap? DecodeCover(byte[]? coverBytes)
    {
        return CoverArtCache.Decode(coverBytes, CoverDecodeSide);
    }

    private static byte[]? ExtractEmbeddedCover(Context ctx, string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        global::Android.Media.MediaMetadataRetriever? retriever = null;
        try
        {
            retriever = new global::Android.Media.MediaMetadataRetriever();
            if (path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            {
                var uri = global::Android.Net.Uri.Parse(path);
                if (uri == null) return null;
                retriever.SetDataSource(ctx, uri);
            }
            else
            {
                retriever.SetDataSource(path);
            }
            return retriever.GetEmbeddedPicture();
        }
        catch
        {
            return null;
        }
        finally
        {
            try { retriever?.Release(); } catch { }
        }
    }

    private static Color PC(RgbaColor c) => Color.Argb(c.A, c.R, c.G, c.B);

    private RgbaColor? ResolveAutoAccent(byte[]? coverBytes)
    {
        var cover = PickAccent(coverBytes);
        if (cover.HasValue) return cover;
        return ReadMonetAccent();
    }

    private RgbaColor? ReadMonetAccent()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.S) return null;
        try
        {
            var res = Resources;
            if (res == null) return null;
            bool dark = _theme?.IsDark ?? true;
            int id = res.GetIdentifier(dark ? "system_accent1_200" : "system_accent1_400", "color", "android");
            if (id == 0) id = res.GetIdentifier("system_accent1_300", "color", "android");
            if (id == 0) return null;
            Color c = res.GetColor(id, Theme);
            if (c.A == 0) return null;
            return RgbaColor.FromRgb(c.R, c.G, c.B);
        }
        catch
        {
            return null;
        }
    }

    private static RgbaColor? PickAccent(byte[]? coverBytes)
    {
        if (coverBytes == null || coverBytes.Length == 0) return null;
        Bitmap? bmp = null;
        try
        {
            var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeByteArray(coverBytes, 0, coverBytes.Length, bounds);
            int sample = 1;
            while (Math.Max(bounds.OutWidth, bounds.OutHeight) / (sample * 2) >= 96) sample *= 2;
            bmp = BitmapFactory.DecodeByteArray(coverBytes, 0, coverBytes.Length,
                new BitmapFactory.Options { InSampleSize = sample });
            if (bmp == null) return null;
            int w = bmp.Width;
            int h = bmp.Height;
            if (w <= 0 || h <= 0) return null;
            const int Bins = 36;
            var weight = new float[Bins];
            var sumS = new float[Bins];
            var sumV = new float[Bins];
            var row = new int[w];
            for (int y = 0; y < h; y++)
            {
                bmp.GetPixels(row, 0, w, 0, y, w, 1);
                for (int x = 0; x < w; x++)
                {
                    int p = row[x];
                    if (((p >> 24) & 0xFF) < 128) continue;
                    var c = RgbaColor.FromRgb(
                        (byte)((p >> 16) & 0xFF),
                        (byte)((p >> 8) & 0xFF),
                        (byte)(p & 0xFF));
                    ColorUtil.RgbToHsv(c, out float hh, out float ss, out float vv);
                    if (ss < 0.18f || vv < 0.12f) continue;
                    float hueDeg = hh;
                    if (hueDeg < 0f) hueDeg += 360f;
                    int bin = (int)(hueDeg / (360f / Bins)) % Bins;
                    if (bin < 0) bin += Bins;
                    float weightOfPixel = ss * vv;
                    weight[bin] += weightOfPixel;
                    sumS[bin] += ss * weightOfPixel;
                    sumV[bin] += vv * weightOfPixel;
                }
            }
            int best = -1;
            float bestWeight = 0f;
            for (int i = 0; i < Bins; i++)
            {
                if (weight[i] <= bestWeight) continue;
                bestWeight = weight[i];
                best = i;
            }
            if (best < 0 || bestWeight <= 0f) return null;
            float binWidth = 360f / Bins;
            float dominantHue = (best + 0.5f) * binWidth;
            float avgS = sumS[best] / bestWeight;
            float avgV = sumV[best] / bestWeight;
            float sat = Math.Max(0.48f, Math.Min(0.82f, avgS * 1.15f));
            float val = Math.Max(0.60f, Math.Min(0.90f, avgV * 1.02f));
            return ColorUtil.HsvToRgb(dominantHue, sat, val);
        }
        catch
        {
            return null;
        }
        finally
        {
            try { bmp?.Dispose(); } catch { }
        }
    }

    private static string FormatClock(long ms)
    {
        if (ms < 0) ms = 0;
        long totalSec = ms / 1000;
        long m = totalSec / 60;
        long s = totalSec % 60;
        return $"{m:00}:{s:00}";
    }

}
