using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Android.Glass;
using SkeuoPlayer.Android.Views;
using SkeuoPlayer.Core.Abstractions;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

using LayoutOrientation = global::Android.Widget.Orientation;

namespace SkeuoPlayer.Android;

[Activity(
    Label = "Skeuo Player",
    MainLauncher = true,
    ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode)]
public class MainActivity : Activity
{
    private const string PermMediaAudio = "android.permission.READ_MEDIA_AUDIO";
    private const string PermStorage = "android.permission.READ_EXTERNAL_STORAGE";
    private const string PermNotify = "android.permission.POST_NOTIFICATIONS";
    private const int ReqAudio = 100;
    private const int ReqPickFolder = 101;

    private PlaybackController? _controller;
    private ThemeEngine? _theme;
    private AppSettings? _settings;
    private AndroidGlassEngine? _glass;

    private StageView? _stage;
    private LibraryPage? _libraryPage;
    private SettingsPage? _settingsPage;
    private PlaylistsPage? _playlistsPage;
    private AlbumsPage? _albumsPage;
    private ImageView? _glassBackdrop;
    private FrameLayout? _contentFrame;
    private AboutPage? _aboutPage;
    private AboutPage? _onboardingView;

    private Bitmap? _lastBackdropShown;
    private LinearLayout? _contentRoot;
    private LinearLayout? _bottomBar;

    private TextView? _codecLabel;
    private TextView? _titleView;
    private TextView? _artistView;
    private TextView? _albumView;
    private TextView? _curTime;
    private TextView? _totalTime;
    private TextView? _countLabel;
    private SeekBar? _seekBar;

    private IconButton? _playButton;
    private IconButton? _prevButton;
    private IconButton? _nextButton;
    private IconButton? _themeButton;
    private IconButton? _queueButton;
    private IconButton? _playlistButton;
    private IconButton? _albumButton;
    private IconButton? _stageButton;
    private IconButton? _settingsButton;
    private IconButton? _favoriteButton;
    private IconButton? _loopListButton;
    private IconButton? _loopOneButton;
    private IconButton? _shuffleButton;

    private readonly List<TrackInfo> _tracks = PlaybackHost.Tracks;

    private List<CustomPlaylist> _playlists = new List<CustomPlaylist>();

    private int _scanGeneration;

    private long _lastErrorToastMs = -10000;
    private string? _restoreTrackPath;
    private long _restorePositionMs;
    private int _restoreTries;
    private readonly global::Android.OS.Handler _ui = new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
    private bool _restoreAutoPlay;
    private bool _restoreApplied;

    internal bool IsSeeking;

    internal static MainActivity? Current { get; private set; }

    internal AppSettings? Settings => _settings;

    protected override void OnCreate(Bundle? savedInstanceState)
    {

        RequestWindowFeature(WindowFeatures.NoTitle);
        base.OnCreate(savedInstanceState);

        Current = this;
        AppSettings.SettingsDirectory = FilesDir!.AbsolutePath;
        _settings = AppSettings.Load();
        _playlists = PlaylistStore.Load(FilesDir!.AbsolutePath);
        I18n.Current = _settings.Language;

        _theme = new ThemeEngine();
        _glass = new AndroidGlassEngine();
        ApplyTheme();
        _theme!.AutoCoverAccent = _settings.AutoCoverAccent;

        _controller = PlaybackHost.Ensure(this, _settings?.Mode ?? PlayMode.RepeatAll);
        if (_controller != null) _controller.Volume = _settings.Volume;

        BuildLayout();

        PlaybackMediaSession.Ensure(this);
        PlaybackMediaSession.Mode = _controller?.Mode ?? PlayMode.RepeatAll;
        ApplyStatusBarPadding();
        WireControllerEvents();

        RestorePlaybackView();
        EnsureAudioPermission();
        ShowOnboardingIfNeeded();
    }

    private void ShowOnboardingIfNeeded()
    {
        if (_settings == null || _settings.AboutSeen || _contentFrame == null) return;

        var page = new AboutPage(this, true);
        page.ApplyPalette(_theme?.Palette);
        page.ApplyTopInset(StatusBarHeightPx());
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

    private bool HasAudioPermission =>
        CheckSelfPermission(PermMediaAudio) == Permission.Granted
        || CheckSelfPermission(PermStorage) == Permission.Granted;

    private void EnsureAudioPermission()
    {
        if (HasAudioPermission) LoadLibrary();
        else RequestPermissions(new[] { PermMediaAudio, PermStorage, PermNotify }, ReqAudio);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode != ReqAudio) return;

        if (HasAudioPermission || HasMountedSource()) LoadLibrary();
    }

    private bool HasMountedSource() => _settings?.MountedFolders.Count > 0;

    private bool _scanRunning;

    private void LoadLibrary(bool forceScan = false)
    {
        string? cacheDir = FilesDir?.AbsolutePath;

        bool folderOnly = _settings?.FolderModeOnly ?? false;

        if (!forceScan)
        {
            bool hasTree = !string.IsNullOrWhiteSpace(_settings?.LastFolder)
                           && _settings!.LastFolder!.StartsWith("content://", StringComparison.OrdinalIgnoreCase);
            bool hasMounted = _settings?.MountedFolders.Count > 0;
            if (!HasAudioPermission && !hasTree && !hasMounted)
            {
                if (_tracks.Count == 0)
                {
                    var onlyCache = LibraryCache.Load(cacheDir);
                    if (onlyCache.Count > 0) MergeTracks(onlyCache, persist: false);
                }
                return;
            }

            if (!folderOnly)
            {
                if (_tracks.Count == 0)
                {
                    var cached = LibraryCache.Load(cacheDir);
                    if (cached.Count > 0)
                    {
                        MergeTracks(cached, persist: false);
                        StartAlbumArtPass();
                    }
                }

                if (_tracks.Count > 0 && !LibraryCache.IsStale(cacheDir)) return;
            }

            if (_scanRunning) return;
        }
        else
        {
            LibraryCache.Invalidate(cacheDir);
        }

        ScanInBackground(cacheDir, forceScan);
    }

    private void ScanInBackground(string? cacheDir, bool manual)
    {
        var mounted = _settings?.MountedFolders ?? new List<string>();
        bool folderOnly = _settings?.FolderModeOnly ?? false;
        int generation = ++_scanGeneration;
        _scanRunning = true;
        _settingsPage?.SetScanning(true);

        System.Threading.Tasks.Task.Run(() =>
        {
            var collected = new List<TrackInfo>();

            if (!folderOnly)
            {
                try { collected.AddRange(MediaLibrary.ScanMediaStore(this)); }
                catch { }
            }

            foreach (var folder in mounted)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(folder)) continue;
                    List<TrackInfo> part;
                    if (folder.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
                    {
                        var treeUri = global::Android.Net.Uri.Parse(folder);
                        part = treeUri == null ? new List<TrackInfo>() : MediaLibrary.ScanTree(this, treeUri);
                    }
                    else
                    {
                        part = new LibraryManager().ScanFolder(folder);
                    }

                    foreach (var t in part)
                    {
                        if (IsUnderSource(t.FilePath, folder)) collected.Add(t);
                    }
                }
                catch { }
            }

            foreach (var t in collected)
            {
                var cover = t.CoverBytes;
                if (cover == null || cover.Length == 0) continue;
                if (cover.Length <= 256 * 1024) continue;
                try { t.CoverBytes = MediaLibrary.NormalizeCover(cover); } catch { }
            }

            if (folderOnly)
            {
                collected.RemoveAll(t => t.FilePath != null &&
                                         t.FilePath.StartsWith("content://media/", StringComparison.OrdinalIgnoreCase));
            }

            if (generation != _scanGeneration) return;

            try { LibraryCache.Save(cacheDir, collected); } catch { }

            RunOnUiThread(() =>
            {
                if (generation != _scanGeneration) return;
                _scanRunning = false;
                _settingsPage?.SetScanning(false);

                ReplaceTracks(collected);

                if (_tracks.Count == 0)
                {
                    RefreshLibraryAfterClear();
                    if (manual) ShowToast(I18n.ScanComplete(0));
                    return;
                }

                StartAlbumArtPass();

                ProbeMissingSpecs(generation);

                if (manual) ShowToast(I18n.ScanComplete(_tracks.Count));
            });
        });
    }

    private void ReplaceTracks(List<TrackInfo> collected)
    {
        var cur = _controller?.CurrentTrack;
        string? curPath = cur?.FilePath;

        if (cur != null) _restoreApplied = true;

        _tracks.Clear();
        _controller?.ResetPlaylist(_tracks);
        _controller?.RebaseIndex(curPath);
        MergeTracks(collected, persist: true);

        if (string.IsNullOrWhiteSpace(curPath) || cur == null || _controller == null) return;

        bool curPresent = false;
        for (int i = 0; i < _tracks.Count; i++)
        {
            if (string.Equals(_tracks[i].FilePath, curPath, StringComparison.OrdinalIgnoreCase))
            {
                curPresent = true;
                break;
            }
        }
        if (!curPresent) _tracks.Add(cur);

        _controller.ResetPlaylist(_tracks);
        _controller.RebaseIndex(curPath);
        if (_controller.CurrentIndex >= 0)
        {
            RestorePlaybackView();
            var nowTrack = _controller.CurrentTrack;
            if (nowTrack != null)
            {
                long dur = _controller.TotalDurationMs > 0 ? _controller.TotalDurationMs : nowTrack.DurationMs;
                PlaybackKeepAliveService.UpdateNowPlaying(
                    nowTrack.DisplayTitle, nowTrack.DisplayArtist, nowTrack.Album, dur, nowTrack.CoverBytes);
            }
        }
    }

    private static bool IsUnderSource(string? filePath, string? source)
    {
        if (string.IsNullOrWhiteSpace(filePath) || string.IsNullOrWhiteSpace(source)) return false;

        if (source.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            return filePath!.StartsWith(source, StringComparison.OrdinalIgnoreCase);

        string root = source!.TrimEnd('/');
        if (root.Length == 0) return false;
        if (!filePath!.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
        if (filePath.Length == root.Length) return true;

        char next = filePath[root.Length];
        return next == '/' || next == '\\';
    }

    private void ProbeMissingSpecs(int generation)
    {
        List<TrackInfo> targets = new List<TrackInfo>();
        foreach (var t in _tracks)
        {

            if (t.SourceSampleRate <= 0 || t.DurationMs <= 0 || string.IsNullOrEmpty(t.SourceCodec))
                targets.Add(t);
        }
        if (targets.Count == 0) return;
        if (targets.Count > 400) targets = targets.GetRange(0, 400);

        string? cacheDir = FilesDir?.AbsolutePath;

        System.Threading.Tasks.Task.Run(() =>
        {
            foreach (var t in targets)
            {
                if (generation != _scanGeneration) return;
                try { FormatProbe.Fill(this, t); } catch { }
            }

            RunOnUiThread(() =>
            {
                if (generation != _scanGeneration) return;
                try { LibraryCache.Save(cacheDir, _tracks.ToArray()); } catch { }

                PruneShortTracks();
                StartAlbumArtPass();

                var cur = _controller?.CurrentTrack;
                if (cur != null)
                {
                    UpdateTrackInfo(cur);
                    if (_stage != null) _stage.Invalidate();
                }

                if (IsLibraryVisible) _libraryPage?.Refresh();
            });
        });
    }

    private void PruneShortTracks()
    {
        if ((_controller?.CurrentIndex ?? -1) >= 0) return;

        int removed = _tracks.RemoveAll(t =>
            t != null && t.DurationMs > 0 && t.DurationMs < MediaLibrary.MinTrackDurationMs);
        if (removed <= 0) return;

        if (_countLabel != null) _countLabel.Text = $"0/{_tracks.Count}";
        try { LibraryCache.Save(FilesDir?.AbsolutePath, _tracks.ToArray()); } catch { }
        if (IsLibraryVisible) _libraryPage?.Refresh();
        if (IsSettingsVisible) _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
    }

    private void StartAlbumArtPass()
    {
        if (_tracks.Count == 0) return;

        var snapshot = _tracks.ToArray();
        bool need = false;
        foreach (var t in snapshot)
        {
            if (t.CoverBytes == null || t.CoverBytes.Length == 0) { need = true; break; }
        }
        if (!need) return;

        string? cacheDir = FilesDir?.AbsolutePath;
        System.Threading.Tasks.Task.Run(() =>
        {
            try { MediaLibrary.FillAlbumArt(this, snapshot, MediaLibrary.AlbumArtBudget); }
            catch { }

            try { LibraryCache.Save(cacheDir, snapshot); } catch { }

            RunOnUiThread(() =>
            {
                if (UiGone) return;
                if (IsLibraryVisible) _libraryPage?.Refresh();

                if (_stage?.Track != null && (_stage.Cover == null) &&
                    (_stage.Track.CoverBytes != null && _stage.Track.CoverBytes.Length > 0))
                {
                    _stage.Cover = DecodeCover(_stage.Track.CoverBytes);
                    _stage.Invalidate();
                }
            });
        });
    }

    private void MergeTracks(List<TrackInfo> collected, bool persist)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in _tracks)
            if (!string.IsNullOrWhiteSpace(t.FilePath)) seen.Add(t.FilePath);

        foreach (var t in collected)
        {
            if (string.IsNullOrWhiteSpace(t.FilePath)) continue;

            if (t.DurationMs > 0 && t.DurationMs < MediaLibrary.MinTrackDurationMs) continue;
            if (!seen.Add(t.FilePath)) continue;
            _tracks.Add(t);
        }

        if (_countLabel != null) _countLabel.Text = $"0/{_tracks.Count}";

        if ((_controller?.CurrentIndex ?? -1) >= 0) RestorePlaybackView();
        else TryRestoreLastState();

        if (IsLibraryVisible) _libraryPage?.Refresh();

        if (IsSettingsVisible) _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);

        if (persist && _tracks.Count > 0 && _controller?.CurrentIndex < 0)
            PlaybackKeepAliveService.UpdateNowPlaying(
                _tracks[0].DisplayTitle, _tracks[0].DisplayArtist, _tracks[0].Album,
                _tracks[0].DurationMs, _tracks[0].CoverBytes);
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
        if (_playlistButton != null) _playlistButton.SetTint(topTint);
        if (_albumButton != null) _albumButton.SetTint(topTint);
        if (_queueButton != null) _queueButton.SetTint(topTint);
        if (_stageButton != null) _stageButton.SetTint(topTint);
        if (_settingsButton != null) _settingsButton.SetTint(topTint);

        ApplyBottomBarBackground();
        Color ctrl = PC(pal.TextPrimary);
        Color ctrlDim = PC(pal.TextSecondary);
        if (_favoriteButton != null) RefreshFavoriteTint();
        if (_playButton != null) _playButton.SetTint(ctrl);

        if (_prevButton != null) _prevButton.SetTint(ctrlDim);
        if (_nextButton != null) _nextButton.SetTint(ctrlDim);
        UpdatePlayModeIcons();
        StyleSeekBar();
        if (_curTime != null) _curTime.SetTextColor(ctrlDim);
        if (_totalTime != null) _totalTime.SetTextColor(ctrlDim);

        if (_stage?.Track != null) UpdateTrackInfo(_stage.Track);

        _libraryPage?.ApplyPalette(pal);
        _settingsPage?.ApplyPalette(pal);
    }

    private Color TopTint() => PC(_theme?.Palette.TextPrimary ?? RgbaColor.FromRgb(235, 235, 238));

    private void ApplyRootBackground()
    {
        if (_contentRoot == null || _theme == null) return;
        var bg = _theme.Palette.WindowBg;
        bool glassOn = _settings?.GlassEnabled ?? false;

        byte alpha = glassOn ? (byte)188 : (byte)255;
        _contentRoot.SetBackgroundColor(Color.Argb(alpha, bg.R, bg.G, bg.B));
    }

    private int _basePadTop = -1;

    private void ApplyStatusBarPadding()
    {
        if (_contentRoot == null || Resources == null) return;
        int resId = Resources.GetIdentifier("status_bar_height", "dimen", "android");
        if (resId <= 0) return;
        int statusBarHeight = Resources.GetDimensionPixelSize(resId);
        if (statusBarHeight <= 0) return;

        if (_basePadTop < 0) _basePadTop = _contentRoot.PaddingTop;

        _contentRoot.SetPadding(
            _contentRoot.PaddingLeft,
            _basePadTop + statusBarHeight,
            _contentRoot.PaddingRight,
            _contentRoot.PaddingBottom);

        _libraryPage?.ApplyTopInset(statusBarHeight);
        _settingsPage?.ApplyTopInset(statusBarHeight);
        _aboutPage?.ApplyTopInset(statusBarHeight);
        _playlistsPage?.ApplyTopInset(statusBarHeight);
        _albumsPage?.ApplyTopInset(statusBarHeight);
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

        if (!glassOn)
        {
            _glassBackdrop.Visibility = ViewStates.Gone;
            return;
        }

        if (_glass == null || _contentRoot == null) return;

        _glass.BaseColor = PC(_theme?.Palette.WindowBg ?? RgbaColor.FromRgb(12, 12, 14));
        _glass.SourceView = _contentRoot;
        _glass.RequestRefresh();
        var backdrop = _glass.Backdrop;
        if (backdrop == null)
        {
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
                var bdPaint = bd.Paint;
                if (bdPaint != null)
                {
                    bdPaint.FilterBitmap = true;
                    bdPaint.AntiAlias = true;
                }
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

    internal void PersistPlayMode(PlayMode mode)
    {
        if (_settings != null)
        {
            _settings.Mode = mode;
            try { _settings.Save(); } catch { }
        }
        _settingsPage?.SyncPlayMode(mode);
        UpdatePlayModeIcons();
    }

    private void SetPlayMode(PlayMode mode)
    {
        if (_controller == null) return;
        _controller.Mode = mode;
        PlaybackMediaSession.Mode = mode;
        PersistPlayMode(mode);
    }

    internal void ApplyExternalMode(PlayMode mode)
    {
        if (_controller == null) return;
        _controller.Mode = mode;
        PlaybackMediaSession.Mode = mode;
        try { PlaybackMediaSession.UpdateState(_controller.IsPlaying, _controller.GetCurrentPositionMs()); } catch { }
        PersistPlayMode(mode);
    }

    private void ToggleShuffle()
    {
        if (_controller == null) return;
        SetPlayMode(_controller.Mode == PlayMode.Shuffle ? PlayMode.RepeatAll : PlayMode.Shuffle);
    }

    private void CyclePlayModeFromUi()
    {
        if (_controller == null) return;
        var mode = _controller.CycleMode();
        PlaybackMediaSession.Mode = mode;
        PersistPlayMode(mode);
    }

    private void UpdatePlayModeIcons()
    {
        var pal = _theme?.Palette;
        Color normal = PC(pal?.TextSecondary ?? RgbaColor.FromRgb(200, 200, 206));
        Color active = PC(pal?.Accent ?? RgbaColor.FromRgb(224, 124, 48));
        var mode = _controller?.Mode ?? (_settings?.Mode ?? PlayMode.RepeatAll);

        if (_loopListButton != null)
        {
            _loopListButton.SetIcon(IconKind.LoopList);
            _loopListButton.SetTint(mode == PlayMode.RepeatAll ? active : normal);
        }
        if (_loopOneButton != null)
        {
            _loopOneButton.SetIcon(IconKind.LoopOne);
            _loopOneButton.SetTint(mode == PlayMode.RepeatOne ? active : normal);
        }
        if (_shuffleButton != null)
        {
            _shuffleButton.SetIcon(IconKind.ShuffleSony);
            _shuffleButton.SetTint(mode == PlayMode.Shuffle ? active : normal);
        }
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
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        ApplyTheme();
        ApplyGlassBackground();
    }

    protected override void OnResume()
    {
        base.OnResume();
        _uiVisible = true;
        SyncProgressUiNow();
    }

    protected override void OnPause()
    {
        _uiVisible = false;
        PersistPlaybackState();
        base.OnPause();
    }

    private bool _uiVisible = true;

    private Action<TrackInfo>? _hTrack;
    private Action<bool>? _hPlay;
    private Action<long, long>? _hProgress;
    private Action<string>? _hError;

    private void WireControllerEvents()
    {
        if (_controller == null) return;
        UnwireControllerEvents();

        _hTrack = track => RunOnUiThread(() => OnTrackChanged(track));
        _hPlay = playing => RunOnUiThread(() => OnPlayStateChanged(playing));
        _hProgress = (pos, total) => RunOnUiThread(() => OnProgress(pos, total));
        _hError = msg => RunOnUiThread(() => ShowPlaybackError(msg));

        _controller.TrackChanged += _hTrack;
        _controller.PlayStateChanged += _hPlay;
        _controller.ProgressChanged += _hProgress;
        _controller.PlaybackError += _hError;
    }

    private void UnwireControllerEvents()
    {
        if (_controller != null)
        {
            if (_hTrack != null) _controller.TrackChanged -= _hTrack;
            if (_hPlay != null) _controller.PlayStateChanged -= _hPlay;
            if (_hProgress != null) _controller.ProgressChanged -= _hProgress;
            if (_hError != null) _controller.PlaybackError -= _hError;
        }
        _hTrack = null;
        _hPlay = null;
        _hProgress = null;
        _hError = null;
    }

    private bool UiGone => IsFinishing || IsDestroyed;

    private void PersistTrackSwitch(TrackInfo track)
    {
        if (_settings == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
        if (!string.IsNullOrEmpty(_restoreTrackPath)) return;

        _settings.LastTrackPath = track.FilePath;
        _settings.LastPositionMs = 0;
        _settings.LastWasPlaying = _controller?.IsPlaying ?? false;
        try { _settings.Save(); } catch { }
    }

    private void OnTrackChanged(TrackInfo track)
    {
        if (UiGone) return;

        PersistTrackSwitch(track);

        bool needProbe = track.SourceSampleRate <= 0
                         || track.DurationMs <= 0
                         || string.IsNullOrEmpty(track.SourceCodec)
                         || track.CoverBytes == null
                         || track.CoverBytes.Length == 0;

        if (needProbe)
        {
            var target = track;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    FormatProbe.Fill(this, target);
                    if (target.CoverBytes == null || target.CoverBytes.Length == 0)
                    {
                        var embedded = ExtractEmbeddedCover(this, target.FilePath);
                        if (embedded != null && embedded.Length > 0)
                            target.CoverBytes = MediaLibrary.NormalizeCover(embedded);
                    }
                }
                catch { }

                RunOnUiThread(() =>
                {
                    if (UiGone) return;
                    if (!ReferenceEquals(_stage?.Track, target)) return;
                    try
                    {
                        _stage!.Cover = DecodeCover(target.CoverBytes);
                        _stage.Palette = _theme?.Palette;
                        _stage.Invalidate();
                        UpdateTrackInfo(target);
                        if (target.CoverBytes != null && target.CoverBytes.Length > 0)
                        {
                            long dur = _controller != null && _controller.TotalDurationMs > 0
                                ? _controller.TotalDurationMs
                                : target.DurationMs;
                            PlaybackKeepAliveService.UpdateNowPlaying(
                                target.DisplayTitle, target.DisplayArtist, target.Album, dur, target.CoverBytes);
                        }
                    }
                    catch { }
                });
            });
        }

        var theme = _theme;
        if ((_settings?.AutoCoverAccent ?? false) && theme != null)
        {
            var accent = PickAccent(track.CoverBytes);
            if (accent.HasValue)
            {
                theme.SetAccent(accent.Value);
                ApplyPaletteToViews();
            }
        }

        if (_stage != null)
        {
            _stage.Track = track;
            _stage.Cover = DecodeCover(track.CoverBytes);
            _stage.Palette = _theme?.Palette;
            _stage.Invalidate();
        }
        UpdateTrackInfo(track);
        RefreshFavoriteTint();
        if (_albumsPage != null) _albumsPage.CurrentPath = track.FilePath;

        if (IsLibraryVisible)
        {
            _libraryPage?.Refresh();
            SyncLibraryPlayback();
        }

        ApplyPendingRestore();
    }

    private void ApplyPendingRestore()
    {
        if (string.IsNullOrEmpty(_restoreTrackPath) || _controller == null) return;

        var cur = _controller.CurrentTrack;
        if (cur == null)
        {
            _restoreTrackPath = null;
            _restoreTries = 0;
            return;
        }
        if (!string.Equals(cur.FilePath, _restoreTrackPath, StringComparison.OrdinalIgnoreCase))
        {
            ScheduleRestoreRetry();
            return;
        }
        if (PlaybackHost.Player?.IsLoaded != true)
        {
            ScheduleRestoreRetry();
            return;
        }

        long pos = _restorePositionMs;
        long total = _controller.TotalDurationMs;
        if (pos > 0)
        {
            try { _controller.SeekTo(pos); } catch { }
        }
        if (_seekBar != null)
        {
            int max = (int)Math.Max(0, total);
            if (_seekBar.Max != max) _seekBar.Max = max;
            _seekBar.Progress = (int)Math.Max(0, Math.Min(pos, max));
        }
        if (_curTime != null) _curTime.Text = FormatClock(pos);
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_stage != null) _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;

        _restoreTrackPath = null;
        _restoreTries = 0;

        PersistPlaybackState();
    }

    private void ScheduleRestoreRetry()
    {
        if (++_restoreTries > 40)
        {
            _restoreTries = 0;
            _restoreTrackPath = null;
            return;
        }
        _ui.PostDelayed(() => ApplyPendingRestore(), 120);
    }

    private void OnPlayStateChanged(bool playing)
    {
        if (UiGone) return;

        PersistPlaybackState();

        if (_stage != null)
        {
            _stage.IsPlaying = playing;
            _stage.Invalidate();
        }
        if (_playButton != null)
            _playButton.SetIcon(playing ? IconKind.Pause : IconKind.Play);

        if (IsLibraryVisible)
            SyncLibraryPlayback();
    }

    private void OnProgress(long pos, long total)
    {
        if (UiGone) return;
        if (!_uiVisible) return;

        if (!IsSeeking)
        {
            if (_seekBar != null)
            {
                int max = (int)Math.Max(0, total);
                if (_seekBar.Max != max) _seekBar.Max = max;
                _seekBar.Progress = (int)Math.Max(0, pos);
            }
            if (_curTime != null) _curTime.Text = FormatClock(pos);
            if (_stage != null)
                _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;
        }
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_countLabel != null && _controller != null)
        {
            int qi = _controller.CurrentIndex;
            int qn = _controller.Playlist.Count;
            if (qi >= 0 && qn > 0) _countLabel.Text = $"{qi + 1}/{qn}";
        }

        if (IsLibraryVisible) _libraryPage?.SyncProgress(pos, total);
    }

    private void SyncProgressUiNow()
    {
        if (_controller == null || UiGone) return;
        long pos = _controller.GetCurrentPositionMs();
        long total = _controller.TotalDurationMs;
        if (!IsSeeking)
        {
            if (_seekBar != null && total > 0)
            {
                int max = (int)Math.Max(0, total);
                if (_seekBar.Max != max) _seekBar.Max = max;
                _seekBar.Progress = (int)Math.Max(0, pos);
            }
            if (_curTime != null) _curTime.Text = FormatClock(pos);
            if (_stage != null)
                _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;
        }
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_countLabel != null)
        {
            int qi = _controller.CurrentIndex;
            int qn = _controller.Playlist.Count;
            if (qi >= 0 && qn > 0) _countLabel.Text = $"{qi + 1}/{qn}";
        }
        if (_playButton != null)
            _playButton.SetIcon(_controller.IsPlaying ? IconKind.Pause : IconKind.Play);
        if (IsLibraryVisible)
        {
            _libraryPage?.SyncProgress(pos, total);
            SyncLibraryPlayback();
        }
    }

    private void SyncLibraryPlayback()
    {
        if (_libraryPage == null || _controller == null) return;
        var cur = _controller.CurrentTrack;
        _libraryPage.SyncPlayback(cur?.FilePath, cur?.DisplayTitle, _controller.IsPlaying);
    }

    private void ShowPlaybackError(string message)
    {
        if (UiGone || string.IsNullOrWhiteSpace(message)) return;
        long now = global::Android.OS.SystemClock.ElapsedRealtime();
        if (now - _lastErrorToastMs < 1500) return;
        _lastErrorToastMs = now;
        ShowToast(message, ToastLength.Long);
    }

    private void ShowToast(string message, ToastLength length = ToastLength.Short)
    {
        try { Toast.MakeText(this, message, length)?.Show(); } catch { }
    }

    private void RefreshLibraryAfterClear()
    {
        if (_countLabel != null) _countLabel.Text = $"0/{_tracks.Count}";
        if (IsLibraryVisible) _libraryPage?.Refresh();
        if (IsSettingsVisible) _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
    }

    private void PersistPlaybackState()
    {
        if (_controller == null || _settings == null) return;
        if (!string.IsNullOrEmpty(_restoreTrackPath)) return;
        var track = _controller.CurrentTrack;
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return;

        _settings.LastTrackPath = track.FilePath;
        _settings.LastPositionMs = Math.Max(0, _controller.GetCurrentPositionMs());
        _settings.LastWasPlaying = _controller.IsPlaying;
        try { _settings.Save(); } catch { }
    }

    private void TryRestoreLastState()
    {
        if (_restoreApplied || _settings == null || _controller == null) return;
        if (_controller.CurrentIndex >= 0) return;
        string path = _settings.LastTrackPath;
        if (string.IsNullOrWhiteSpace(path)) return;

        int idx = -1;
        for (int i = 0; i < _tracks.Count; i++)
        {
            if (string.Equals(_tracks[i].FilePath, path, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
        }
        if (idx < 0) return;

        _restoreApplied = true;
        _restoreTrackPath = path;
        _restorePositionMs = Math.Max(0, _settings.LastPositionMs);
        _restoreAutoPlay = _settings.LastWasPlaying;
        try { _controller.PlayAt(idx, _restoreAutoPlay); } catch { }
    }

    private void RestorePlaybackView()
    {
        if (_controller == null) return;

        var track = _controller.CurrentTrack;
        if (track == null) return;
        if (_stage != null)
        {
            _stage.Track = track;
            _stage.Cover = DecodeCover(track.CoverBytes);
            _stage.Palette = _theme?.Palette;
            _stage.IsPlaying = _controller.IsPlaying;
            _stage.Invalidate();
        }
        UpdateTrackInfo(track);
        RefreshFavoriteTint();
        if (_playButton != null)
            _playButton.SetIcon(_controller.IsPlaying ? IconKind.Pause : IconKind.Play);

        long pos = _controller.GetCurrentPositionMs();
        long total = _controller.TotalDurationMs;
        if (_seekBar != null && total > 0)
        {
            _seekBar.Max = (int)total;
            _seekBar.Progress = (int)Math.Max(0, pos);
        }
        if (_curTime != null) _curTime.Text = FormatClock(pos);
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_countLabel != null)
            _countLabel.Text = $"{_controller.CurrentIndex + 1}/{_controller.Playlist.Count}";
        if (_stage != null) _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;
    }

    private void UpdateTrackInfo(TrackInfo track)
    {
        if (_titleView != null) _titleView.Text = track.DisplayTitle;
        if (_artistView != null) _artistView.Text = track.DisplayArtist;
        if (_albumView != null) _albumView.Text = string.IsNullOrWhiteSpace(track.Album) ? "—" : track.Album;

        string codec = track.Extension.TrimStart('.').ToUpperInvariant();
        string br = track.SourceBitrateKbps > 0 ? $" {track.SourceBitrateKbps}kbps" : "";
        if (_codecLabel != null)
        {
            _codecLabel.Text = $"{codec}{br}";

            _codecLabel.SetTextColor(track.IsHiRes
                ? Color.Argb(255, 214, 172, 66)
                : PC(_theme?.Palette.TextMuted ?? RgbaColor.FromRgb(150, 150, 156)));
        }
    }

    private float Dp(float dp) =>
        TypedValue.ApplyDimension(ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);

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

        _libraryPage = new LibraryPage(this) { Visibility = ViewStates.Gone };
        _libraryPage.TrackSelected += (queue, position) =>
        {
            if (_controller == null || queue == null || queue.Count == 0) return;
            if (position < 0 || position >= queue.Count) return;
            _controller.SetQueue(queue, position);
            _controller.PlayAt(position);
            CloseLibrary();
        };
        _libraryPage.BackRequested += CloseLibrary;
        _libraryPage.FavoriteToggled += path => ToggleFavoritePath(path);
        _libraryPage.AddToPlaylistRequested += AddTrackToPlaylistRequested;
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
        frame.AddView(_settingsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));

        _aboutPage = new AboutPage(this, false) { Visibility = ViewStates.Gone };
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
            ClosePlaylists();
        };
        _playlistsPage.BackRequested += ClosePlaylists;
        _playlistsPage.CreateRequested += CreatePlaylistRequested;
        _playlistsPage.RemoveTrackRequested += RemoveTrackFromPlaylist;
        _playlistsPage.AddTracksRequested += AddTracksToPlaylistRequested;
        _playlistsPage.PlaylistLongPressed += ShowPlaylistMenu;
        frame.AddView(_playlistsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));

        _albumsPage = new AlbumsPage(this) { Visibility = ViewStates.Gone };
        _albumsPage.TrackSelected += (queue, position) =>
        {
            if (_controller == null || queue == null || queue.Count == 0) return;
            if (position < 0 || position >= queue.Count) return;
            _controller.SetQueue(queue, position);
            _controller.PlayAt(position);
            CloseAlbums();
        };
        _albumsPage.BackRequested += CloseAlbums;
        frame.AddView(_albumsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));

        var topBar = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        topBar.SetGravity(GravityFlags.CenterVertical);

        var iconView = new ImageView(this);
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
        var titleParams = new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WrapContent, 1f)
        {
            MarginStart = (int)Dp(10)
        };
        topBar.AddView(title, titleParams);

        _queueButton = new IconButton(this);
        _queueButton.SetIcon(IconKind.Queue);
        _queueButton.StrokePx = Dp(1.4f);
        _queueButton.SetTint(TopTint());
        _queueButton.Click += (_, _) => OpenLibrary();
        topBar.AddView(_queueButton, TopButtonSize());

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

        var mode = PlayerThemeMode.Default;
        if (_settings != null && Enum.TryParse(_settings.ThemeMode, true, out PlayerThemeMode savedMode))
            mode = savedMode;
        _stage = new StageView(this, null)
        {
            Controller = _controller,
            Palette = _theme?.Palette,
            Mode = mode
        };
        root.AddView(_stage, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, 0, 1f));

        _codecLabel = new TextView(this) { Gravity = GravityFlags.Center, TextSize = 12f };
        root.AddView(_codecLabel);

        _titleView = new TextView(this)
        {
            Gravity = GravityFlags.Center,
            TextSize = 20f
        };
        _titleView.SetMaxLines(1);
        _titleView.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        _titleView.Typeface = Typeface.DefaultBold;
        root.AddView(_titleView);

        _artistView = new TextView(this) { Gravity = GravityFlags.Center, TextSize = 14f };
        root.AddView(_artistView);

        _albumView = new TextView(this) { Gravity = GravityFlags.Center, TextSize = 12f };
        root.AddView(_albumView);

        _bottomBar = new LinearLayout(this) { Orientation = LayoutOrientation.Vertical };
        root.AddView(_bottomBar, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent));

        _seekBar = new SeekBar(this) { Max = 0, Progress = 0, SplitTrack = false };
        _seekBar.SetOnSeekBarChangeListener(new SeekListener(this));
        StyleSeekBar();
        _bottomBar.AddView(_seekBar, new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, (int)Dp(26)));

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

        var loopBox = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        loopBox.SetGravity(GravityFlags.CenterVertical | GravityFlags.Start);
        _loopListButton = new IconButton(this);
        _loopListButton.SetIcon(IconKind.LoopList);
        _loopListButton.StrokePx = Dp(1.4f);
        _loopListButton.Click += (_, _) => SetPlayMode(PlayMode.RepeatAll);

        _loopListButton.LongClick += (_, _) => CyclePlayModeFromUi();
        loopBox.AddView(_loopListButton, new LinearLayout.LayoutParams((int)Dp(38), (int)Dp(38)));

        _shuffleButton = new IconButton(this);
        _shuffleButton.SetIcon(IconKind.ShuffleSony);
        _shuffleButton.StrokePx = Dp(1.4f);
        _shuffleButton.Click += (_, _) => ToggleShuffle();
        loopBox.AddView(_shuffleButton, new LinearLayout.LayoutParams((int)Dp(38), (int)Dp(38)));

        transport.AddView(loopBox, new LinearLayout.LayoutParams(0, (int)Dp(44), 1f));

        _prevButton = new IconButton(this);
        _prevButton.SetIcon(IconKind.Prev);
        _prevButton.StrokePx = Dp(1.5f);
        _prevButton.Click += (_, _) => _controller?.Previous();
        transport.AddView(_prevButton, TransportButtonSize(54));

        _playButton = new IconButton(this);
        _playButton.SetIcon(IconKind.Play);
        _playButton.StrokePx = Dp(1.65f);
        _playButton.Click += (_, _) => _controller?.TogglePlayPause();
        transport.AddView(_playButton, TransportButtonSize(82));

        _nextButton = new IconButton(this);
        _nextButton.SetIcon(IconKind.Next);
        _nextButton.StrokePx = Dp(1.5f);
        _nextButton.Click += (_, _) => _controller?.Next();
        transport.AddView(_nextButton, TransportButtonSize(54));

        _favoriteButton = new IconButton(this);
        _favoriteButton.SetIcon(IconKind.Star);
        _favoriteButton.StrokePx = Dp(1.5f);
        _favoriteButton.Click += (_, _) => ToggleFavorite();

        var favBox = new LinearLayout(this) { Orientation = LayoutOrientation.Horizontal };
        favBox.SetGravity(GravityFlags.CenterVertical | GravityFlags.End);

        _loopOneButton = new IconButton(this);
        _loopOneButton.SetIcon(IconKind.LoopOne);
        _loopOneButton.StrokePx = Dp(1.4f);
        _loopOneButton.Click += (_, _) => SetPlayMode(PlayMode.RepeatOne);
        _loopOneButton.LongClick += (_, _) => CyclePlayModeFromUi();
        favBox.AddView(_loopOneButton, new LinearLayout.LayoutParams((int)Dp(38), (int)Dp(38)));

        favBox.AddView(_favoriteButton, new LinearLayout.LayoutParams((int)Dp(42), (int)Dp(42)));
        var sideRp = new LinearLayout.LayoutParams(0, (int)Dp(44), 1f);
        transport.AddView(favBox, sideRp);

        var transportLp = new LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent);
        transportLp.TopMargin = (int)Dp(4);
        transportLp.BottomMargin = (int)Dp(10);
        _bottomBar.AddView(transport, transportLp);

        SetContentView(frame);
        ApplyTheme();
        _contentRoot.Post(() => ApplyGlassBackground());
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

            var thumb = new GradientDrawable();
            thumb.SetShape(ShapeType.Oval);
            thumb.SetColor(primary);
            int thumbSize = (int)Dp(10);
            thumb.SetSize(thumbSize, thumbSize);
            thumb.SetStroke((int)Dp(1), Color.Argb(70, muted.R, muted.G, muted.B));
            _seekBar.SetThumb(thumb);

            _seekBar.MaxHeight = (int)Dp(3);
        }
        catch
        {

        }

        _seekBar.SetPadding((int)Dp(2), (int)Dp(3), (int)Dp(2), (int)Dp(3));
    }

    private void ApplyBottomBarBackground()
    {
        if (_bottomBar == null) return;
        _bottomBar.Background = null;
        _bottomBar.SetBackgroundColor(global::Android.Graphics.Color.Transparent);

        _bottomBar.SetPadding(_bottomBar.PaddingLeft, _bottomBar.PaddingTop,
                              _bottomBar.PaddingRight, _bottomBar.PaddingBottom);
    }

    private LinearLayout.LayoutParams TopButtonSize() =>
        new LinearLayout.LayoutParams((int)Dp(38), (int)Dp(38));

    private LinearLayout.LayoutParams TransportButtonSize(float dp) =>
        new LinearLayout.LayoutParams((int)Dp(dp), (int)Dp(dp));

    private void OpenLibrary()
    {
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
    }

    private void CloseLibrary()
    {
        if (_libraryPage == null) return;
        _libraryPage.Visibility = ViewStates.Gone;

        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private void OpenPlaylists()
    {
        if (_playlistsPage == null || _settings == null) return;

        CloseLibrary();
        CloseAlbums();
        _playlistsPage.GlassEnabled = _settings.GlassEnabled;
        _playlistsPage.NavigateToRoot();
        _playlistsPage.Bind(_tracks, _playlists, _theme?.Palette);
        _playlistsPage.Visibility = ViewStates.Visible;
        _playlistsPage.BringToFront();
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
        if (_albumsPage == null || _settings == null) return;

        CloseLibrary();
        ClosePlaylists();
        _albumsPage.GlassEnabled = _settings.GlassEnabled;
        _albumsPage.NavigateToRoot();
        _albumsPage.CurrentPath = _controller?.CurrentTrack?.FilePath;
        _albumsPage.Bind(_tracks, _theme?.Palette);
        _albumsPage.Visibility = ViewStates.Visible;
        _albumsPage.BringToFront();
    }

    private void CloseAlbums()
    {
        if (_albumsPage == null) return;
        _albumsPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private bool IsAlbumsVisible => _albumsPage?.Visibility == ViewStates.Visible;

    private bool IsLibraryVisible => _libraryPage?.Visibility == ViewStates.Visible;

    private void ToggleFavoritePath(string path)
    {
        if (_settings == null || string.IsNullOrWhiteSpace(path)) return;
        if (_settings.Favorites.Contains(path)) _settings.Favorites.Remove(path);
        else _settings.Favorites.Add(path);
        try { _settings.Save(); } catch { }

        RefreshFavoriteTint();
        _libraryPage?.Refresh();
        SyncLibraryPlayback();
    }

    private void SavePlaylists()
    {
        try { PlaylistStore.Save(FilesDir?.AbsolutePath, _playlists); } catch { }
    }

    private void RefreshPlaylistPages()
    {
        if (IsPlaylistsVisible) _playlistsPage?.Bind(_tracks, _playlists, _theme?.Palette);
        if (IsAlbumsVisible) _albumsPage?.Bind(_tracks, _theme?.Palette);
    }

    private static bool AddPathToPlaylist(CustomPlaylist playlist, string path)
    {
        foreach (var existing in playlist.Paths)
        {
            if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)) return false;
        }
        playlist.Paths.Add(path);
        return true;
    }

    private bool PlaylistNameExists(string name, CustomPlaylist? exclude)
    {
        foreach (var existing in _playlists)
        {
            if (existing == null) continue;
            if (exclude != null && ReferenceEquals(existing, exclude)) continue;
            if (string.Equals((existing.Name ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void PromptPlaylistName(string title, string current, Action<string> onDone, CustomPlaylist? exclude = null)
    {
        var input = new EditText(this) { Text = current };
        new AlertDialog.Builder(this)
            .SetTitle(title)
            .SetView(input)
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                var name = (input.Text ?? string.Empty).Trim();
                if (name.Length == 0) return;
                if (PlaylistNameExists(name, exclude))
                {
                    ShowToast(I18n.PlaylistNameDuplicate());
                    PromptPlaylistName(title, name, onDone, exclude);
                    return;
                }
                onDone(name);
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create().Show();
    }

    private void CreatePlaylistRequested()
    {
        PromptPlaylistName(I18n.NewPlaylist(), string.Empty, name =>
        {
            var playlist = new CustomPlaylist
            {
                Id = PlaylistStore.NewId(),
                Name = name,
                CreatedUtcTicks = DateTime.UtcNow.Ticks
            };
            _playlists.Add(playlist);
            SavePlaylists();
            RefreshPlaylistPages();
        });
    }

    private void RenamePlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null) return;
        PromptPlaylistName(I18n.RenamePlaylist(), playlist.Name, name =>
        {
            playlist.Name = name;
            SavePlaylists();
            RefreshPlaylistPages();
        }, playlist);
    }

    private void DeletePlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null) return;
        new AlertDialog.Builder(this)
            .SetMessage(I18n.DeletePlaylistConfirm())
            .SetPositiveButton(I18n.DeletePlaylist(), (_, _) =>
            {
                _playlists.Remove(playlist);
                SavePlaylists();
                RefreshPlaylistPages();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create().Show();
    }

    private void RemoveTrackFromPlaylist(CustomPlaylist playlist, string path)
    {
        if (playlist == null || string.IsNullOrWhiteSpace(path)) return;
        playlist.Paths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        SavePlaylists();
        RefreshPlaylistPages();
    }

    private void ShowPlaylistMenu(CustomPlaylist playlist)
    {
        if (playlist == null) return;
        string[] labels = { I18n.RenamePlaylist(), I18n.DeletePlaylist() };
        new AlertDialog.Builder(this)
            .SetItems(labels, (_, e) =>
            {
                if (e.Which == 0) RenamePlaylistRequested(playlist);
                else DeletePlaylistRequested(playlist);
            })
            .Create().Show();
    }

    private void AddTracksToPlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null) return;

        var candidates = new List<TrackInfo>();
        foreach (var track in _tracks)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) continue;
            candidates.Add(track);
        }
        if (candidates.Count == 0) return;

        var labels = new Java.Lang.ICharSequence[candidates.Count];
        var states = new bool[candidates.Count];
        for (int i = 0; i < candidates.Count; i++)
        {
            var track = candidates[i];
            string title = track.DisplayTitle;
            string artist = track.DisplayArtist;
            labels[i] = new Java.Lang.String(string.IsNullOrWhiteSpace(artist) ? title : title + " - " + artist);
            states[i] = PlaylistHasPath(playlist, track.FilePath);
        }

        new AlertDialog.Builder(this)
            .SetTitle(I18n.AddTracks())
            .SetMultiChoiceItems(labels, states, (_, e) =>
            {
                if (e.Which >= 0 && e.Which < states.Length) states[e.Which] = e.IsChecked;
            })
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                bool changed = false;
                for (int i = 0; i < candidates.Count; i++)
                {
                    string path = candidates[i].FilePath;
                    bool has = PlaylistHasPath(playlist, path);
                    if (states[i] && !has)
                    {
                        playlist.Paths.Add(path);
                        changed = true;
                    }
                    else if (!states[i] && has)
                    {
                        playlist.Paths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
                        changed = true;
                    }
                }
                if (!changed) return;
                SavePlaylists();
                RefreshPlaylistPages();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create().Show();
    }

    private static bool PlaylistHasPath(CustomPlaylist playlist, string path)
    {
        foreach (var existing in playlist.Paths)
        {
            if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void AddTrackToPlaylistRequested(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        var names = _playlists.Select(p => p.Name).ToList();
        names.Add(I18n.NewPlaylist());

        new AlertDialog.Builder(this)
            .SetTitle(I18n.AddToPlaylist())
            .SetItems(names.ToArray(), (_, e) =>
            {
                if (e.Which < _playlists.Count)
                {
                    var playlist = _playlists[e.Which];
                    AddPathToPlaylist(playlist, path);
                    SavePlaylists();
                    RefreshPlaylistPages();
                    return;
                }

                PromptPlaylistName(I18n.NewPlaylist(), string.Empty, name =>
                {
                    var playlist = new CustomPlaylist
                    {
                        Id = PlaylistStore.NewId(),
                        Name = name,
                        CreatedUtcTicks = DateTime.UtcNow.Ticks
                    };
                    AddPathToPlaylist(playlist, path);
                    _playlists.Add(playlist);
                    SavePlaylists();
                    RefreshPlaylistPages();
                });
            })
            .Create().Show();
    }

    public override void OnBackPressed()
    {

        if (_onboardingView != null)
        {
            if (_settings != null)
            {
                _settings.AboutSeen = true;
                try { _settings.Save(); } catch { }
            }
            CloseOnboarding();
            return;
        }

        if (IsAboutVisible)
        {
            CloseAbout();
            return;
        }

        if (IsSettingsVisible)
        {
            CloseSettings();
            return;
        }
        if (IsPlaylistsVisible)
        {
            if (_playlistsPage?.NavigateBack() != true) ClosePlaylists();
            return;
        }
        if (IsAlbumsVisible)
        {
            if (_albumsPage?.NavigateBack() != true) CloseAlbums();
            return;
        }
        if (IsLibraryVisible)
        {
            CloseLibrary();
            return;
        }
        base.OnBackPressed();
    }

    private void CycleStageMode()
    {
        if (_stage == null) return;
        _stage.Mode = _stage.Mode switch
        {
            PlayerThemeMode.Default => PlayerThemeMode.Cd,
            PlayerThemeMode.Cd => PlayerThemeMode.Cassette,
            PlayerThemeMode.Cassette => PlayerThemeMode.Vinyl,
            PlayerThemeMode.Vinyl => PlayerThemeMode.Default,
            _ => PlayerThemeMode.Cd
        };
        if (_settings != null)
        {
            _settings.ThemeMode = _stage.Mode.ToString();
            try { _settings.Save(); } catch { }
        }
        _stage.Invalidate();
    }

    private void OpenSettings()
    {
        if (_settingsPage == null || _settings == null) return;

        _settingsPage.GlassEnabled = _settings.GlassEnabled;
        _settingsPage.Bind(_settings, _theme?.Palette);
        _settingsPage.RefreshFolderList();
        _settingsPage.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);

        _settingsPage.Visibility = ViewStates.Visible;
        _settingsPage.BringToFront();
    }

    private void CloseSettings()
    {
        if (_settingsPage == null) return;
        _settingsPage.Visibility = ViewStates.Gone;
        _contentRoot?.Post(() => ApplyGlassBackground());
    }

    private bool IsSettingsVisible => _settingsPage?.Visibility == ViewStates.Visible;

    private void ApplySettingsFromPage()
    {
        if (_settings == null || _theme == null) return;

        _theme.AutoCoverAccent = _settings.AutoCoverAccent;
        if (!_settings.AutoCoverAccent)
        {
            _theme.ResetAccent();
        }
        else
        {
            var accent = PickAccent(_stage?.Track?.CoverBytes);
            if (accent.HasValue) _theme.SetAccent(accent.Value);
        }

        if (_controller != null) _controller.Mode = _settings.Mode;
        PlaybackMediaSession.Mode = _settings.Mode;

        I18n.Current = _settings.Language;
        _settingsPage?.Relocalize();
        _aboutPage?.Relocalize();
        _libraryPage?.Relocalize();
        _playlistsPage?.Relocalize();
        _albumsPage?.Relocalize();

        ApplyTheme();
        ApplyGlassBackground();
        _stage?.Invalidate();
    }

    private string? FolderDisplayText()
    {
        if (_settings == null) return null;
        if (_settings.MountedFolders.Count == 0) return null;
        if (_settings.MountedFolders.Count == 1) return FolderName(_settings.MountedFolders[0]);
        return I18n.MountedCount(_settings.MountedFolders.Count);
    }

    private static string FolderName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        try
        {
            var uri = global::Android.Net.Uri.Parse(raw);
            string? seg = uri?.LastPathSegment;
            if (!string.IsNullOrWhiteSpace(seg))
                return WebUtility.UrlDecode(seg!);
        }
        catch
        {

        }
        return raw;
    }

    private void OpenBatterySettings()
    {
        try
        {
            var power = GetSystemService(PowerService) as PowerManager;
            string? pkg = PackageName;

            if (power != null && !string.IsNullOrEmpty(pkg) &&
                Build.VERSION.SdkInt >= BuildVersionCodes.M &&
                !power.IsIgnoringBatteryOptimizations(pkg))
            {
                var request = new Intent(global::Android.Provider.Settings.ActionRequestIgnoreBatteryOptimizations);
                request.SetData(global::Android.Net.Uri.Parse("package:" + pkg));
                StartActivity(request);
                return;
            }

            StartActivity(new Intent(global::Android.Provider.Settings.ActionIgnoreBatteryOptimizationSettings));
        }
        catch
        {

        }
    }

    private void OpenFolderPicker()
    {
        var intent = new Intent(Intent.ActionOpenDocumentTree);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission);
        StartActivityForResult(intent, ReqPickFolder);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode != ReqPickFolder || resultCode != Result.Ok || data?.Data == null) return;

        var uri = data.Data;
        try
        {
            ContentResolver?.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission);
            if (_settings != null)
            {
                string folder = uri.ToString();
                _settings.LastFolder = folder;
                _settings.AddMountedFolder(folder);
                _settings.Save();
            }
            if (IsSettingsVisible)
            {
                _settingsPage?.RefreshFolderList();
                _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
            }

            LoadLibrary(true);
        }
        catch
        {

        }
    }

    private void RemoveMountedFolder(string folder)
    {
        if (_settings == null || string.IsNullOrWhiteSpace(folder)) return;
        _settings.RemoveMountedFolder(folder);
        if (string.Equals(_settings.LastFolder, folder, StringComparison.OrdinalIgnoreCase))
            _settings.LastFolder = _settings.MountedFolders.Count > 0 ? _settings.MountedFolders[0] : string.Empty;
        try { _settings.Save(); } catch { }
        if (IsSettingsVisible)
        {
            _settingsPage?.RefreshFolderList();
            _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
        }
        LoadLibrary(true);
    }

    private string? CurrentTrackPath()
    {
        return _controller?.CurrentTrack?.FilePath;
    }

    private void ToggleFavorite()
    {
        var path = CurrentTrackPath();
        if (path == null || _settings == null) return;
        if (_settings.Favorites.Contains(path)) _settings.Favorites.Remove(path);
        else _settings.Favorites.Add(path);
        try { _settings.Save(); } catch { }
        RefreshFavoriteTint();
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
            if (cropped != null && !ReferenceEquals(cropped, src))
            {
                try { src.Recycle(); } catch { }
                return cropped;
            }
            return src;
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
        if (coverBytes == null || coverBytes.Length == 0) return null;
        try
        {
            var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeByteArray(coverBytes, 0, coverBytes.Length, bounds);
            int w = bounds.OutWidth;
            int h = bounds.OutHeight;
            if (w <= 0 || h <= 0)
                return BitmapFactory.DecodeByteArray(coverBytes, 0, coverBytes.Length);

            int sample = 1;
            while (Math.Max(w, h) / (sample * 2) >= CoverDecodeSide) sample *= 2;

            var opts = new BitmapFactory.Options { InSampleSize = sample };
            return BitmapFactory.DecodeByteArray(coverBytes, 0, coverBytes.Length, opts);
        }
        catch
        {
            return null;
        }
    }

    private const int CoverDecodeSide = 1024;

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

            float sat = Math.Max(0.55f, Math.Min(0.95f, avgS * 1.3f));
            float val = Math.Max(0.65f, Math.Min(0.98f, avgV * 1.1f));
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

    private sealed class SeekListener : Java.Lang.Object, SeekBar.IOnSeekBarChangeListener
    {
        private readonly MainActivity _owner;

        public SeekListener(MainActivity owner) => _owner = owner;

        public void OnProgressChanged(SeekBar? seekBar, int progress, bool fromUser)
        {

            if (!fromUser || _owner._curTime == null) return;
            _owner._curTime.Text = FormatClock(progress);
        }

        public void OnStartTrackingTouch(SeekBar? seekBar)
        {
            _owner.IsSeeking = true;
        }

        public void OnStopTrackingTouch(SeekBar? seekBar)
        {
            int target = seekBar?.Progress ?? 0;
            _owner.IsSeeking = false;
            _owner._controller?.SeekTo(target);
            _owner.PersistPlaybackState();
        }
    }

    protected override void OnDestroy()
    {

        UnwireControllerEvents();

        PersistPlaybackState();

        try { _settings?.Save(); } catch { }

        if (_tracks.Count > 0)
        {
            try { LibraryCache.Save(FilesDir?.AbsolutePath, _tracks.ToArray()); } catch { }
        }

        if (ReferenceEquals(Current, this)) Current = null;
        _controller = null;
        base.OnDestroy();
    }
}
