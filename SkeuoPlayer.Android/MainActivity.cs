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
[Activity(
    Label = "Skeuo Player",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(
    new[] { Intent.ActionView },
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataMimeType = "audio/*")]
[IntentFilter(
    new[] { Intent.ActionSend },
    Categories = new[] { Intent.CategoryDefault },
    DataMimeType = "audio/*")]
public partial class MainActivity : Activity
{
    private const string PermMediaAudio = "android.permission.READ_MEDIA_AUDIO";
    private const string PermStorage = "android.permission.READ_EXTERNAL_STORAGE";
    private const string PermNotify = "android.permission.POST_NOTIFICATIONS";
    private const string PermWrite = "android.permission.WRITE_EXTERNAL_STORAGE";
    private const int ReqAudio = 100;
    private const int ReqPickFolder = 101;
    private const int ReqPickFont = 102;
    private const int ReqImportPlaylist = 103;
    private const int ReqExportPlaylist = 104;
    private const int ReqExportLogs = 105;
    private const int ReqDeleteTrack = 106;
    private const int ReqTreeForDelete = 107;
    private const string PermPrefsName = "skeuo_permissions";
    private const string PermStorageAskedKey = "storage_asked";
    private bool _permissionGuidePending;
    private PlaybackController? _controller;
    private PlaybackServiceConnection? _playbackConnection;
    private bool _playbackBound;
    private BackCallback? _backCallback;
    private ThemeEngine? _theme;
    private AppSettings? _settings;
    private AndroidGlassEngine? _glass;
    private StageView? _stage;
    private LcdMonitorStage? _lcdStage;
    private bool _stageLcdActive;
    private LinearLayout? _playerPage;
    private PlayerSwipeController? _swipeController;
    private PlayerSwipeController? _swipeLcd;
    private TrackFlipAnimator? _trackFlip;
    private LibraryPage? _libraryPage;
    private SettingsPage? _settingsPage;
    private PlaylistsPage? _playlistsPage;
    private AlbumsPage? _albumsPage;
    private ArtistsPage? _artistsPage;
    private TrackDetailPage? _detailPage;
    private string? _pendingOpenPath;
    private string? _pendingDeletePath;
    private bool _openHandled;
    private ImageView? _glassBackdrop;
    private FrameLayout? _contentFrame;
    private AboutPage? _aboutPage;
    private AboutPage? _onboardingView;
    private Bitmap? _lastBackdropShown;
    private LinearLayout? _contentRoot;
    private LinearLayout? _bottomBar;
    private int _dialogBlurNesting;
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
    private IconButton? _libraryButton;
    private IconButton? _playlistButton;
    private IconButton? _albumButton;
    private IconButton? _artistButton;
    private IconButton? _stageButton;
    private IconButton? _settingsButton;
    private LinearLayout? _topBarView;
    private TextView? _topTitleView;
    private readonly List<IconButton> _topButtons = new List<IconButton>();
    private int _topButtonPx;
    private IconButton? _favoriteButton;
    private IconButton? _repeatButton;
    private IconButton? _shuffleButton;
    private IconButton? _playlistAddButton;
    private PixelShiftController? _pixelShift;
    private readonly List<TrackInfo> _tracks = PlaybackHost.Tracks;
    private List<CustomPlaylist> _playlists = new List<CustomPlaylist>();
    private string? _pendingExportPlaylistId;
    private string? _pendingExportHash;
    private byte[]? _pendingExportBytes;
    private byte[]? _pendingLogBytes;
    private readonly Dictionary<string, string> _trackFileNameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private long _lastErrorToastMs = -10000;
    private string? _restoreTrackPath;
    private long _restorePositionMs;
    private int _restoreTries;
    private readonly global::Android.OS.Handler _ui = new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
    private bool _restoreAutoPlay;
    private bool _restoreApplied;
    internal bool IsSeeking;
    private EventHandler<global::Android.Runtime.RaiseThrowableEventArgs>? _unhandledHandler;
    internal static MainActivity? Current { get; private set; }
    internal AppSettings? Settings => _settings;
    internal void RequestLibraryRescan(bool forceScan) => RunOnUiThread(() => LoadLibrary(forceScan));
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        try
        {
            _unhandledHandler = (_, e) =>
            {
                try { AppLog.Error("Main", "unhandled: " + e.Exception); } catch { }
                try { e.Handled = true; } catch { }
            };
            global::Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += _unhandledHandler;
        }
        catch { }
        RequestWindowFeature(WindowFeatures.NoTitle);
        base.OnCreate(savedInstanceState);
        Current = this;
        AppSettings.SettingsDirectory = FilesDir!.AbsolutePath;
        _settings = AppSettings.Load();
        LcdSpectrumCache.Attach(this);
        I18n.ApplyCode(LanguageRegistry.Detect(SystemLocaleTag()));
        LoadCustomFont();
        _theme = new ThemeEngine();
        _glass = new AndroidGlassEngine();
        ApplyTheme();
        _theme!.AutoCoverAccent = _settings.AutoCoverAccent;
        BuildLayout();
        PlaybackMediaSession.Ensure(this);
        PlaybackMediaSession.Mode = _settings?.Mode ?? PlayMode.RepeatAll;
        ApplyStatusBarPadding();
        ApplyStatusBarVisibility();
        EnsureAudioPermission();
        if (AppFont.HasCustom) ApplyCustomFontToViews();
        BindPlaybackService();
        MusicInfoProvider.LibraryChanged += OnLibraryChanged;
        HandleOpenIntent(Intent);
        try
        {
            _backCallback = new BackCallback(this);
            OnBackInvokedDispatcher?.RegisterOnBackInvokedCallback(
                IOnBackInvokedDispatcher.PriorityDefault, _backCallback);
        }
        catch { }
    }
    private int _reloadGeneration;
    private List<TrackInfo>? _safTracks;
    private string _safSignature = string.Empty;
    private readonly HashSet<long> _artAttempted = new HashSet<long>();
    private int _basePadTop = -1;
    private int _basePadLeft = -1;
    private int _basePadRight = -1;
    private int _basePadBottom = -1;
    private int _insetTop = -1;
    private int _insetBottom;
    private int _insetLeft;
    private int _insetRight;
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        ApplyTheme();
        RefreshGlassAfterFrame();
        ApplySystemInsets();
    }
    protected override void OnResume()
    {
        base.OnResume();
        _uiVisible = true;
        ApplyStatusBarVisibility();
        if (_permissionGuidePending && HasAudioPermission)
        {
            _permissionGuidePending = false;
            LoadLibrary();
        }
        _stage?.ResumeAnimation();
        _lcdStage?.ResumeAnimation();
        SyncProgressUiNow();
        RefreshGlassAfterFrame();
        ApplyCustomFontToViews();
        _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        _pixelShift?.Start();
    }
    protected override void OnPause()
    {
        _uiVisible = false;
        _pixelShift?.Stop();
        _trackFlip?.Cancel();
        _stage?.SuspendAnimation();
        _lcdStage?.SuspendAnimation();
        PersistPlaybackState();
        base.OnPause();
    }
    public override void OnTrimMemory(global::Android.Content.TrimMemory level)
    {
        base.OnTrimMemory(level);
        try
        {
            if (level >= global::Android.Content.TrimMemory.Moderate)
                CoverArtCache.ClearLowMemory();
        }
        catch { }
    }
    private bool _uiVisible = true;
    private Action<TrackInfo>? _hTrack;
    private Action<bool>? _hPlay;
    private Action<long, long>? _hProgress;
    private Action<string>? _hError;
    private volatile int _coverLoadGen;
    private bool _secondaryPagesBuilt;
    public override void OnBackPressed() => HandleBack();
    private void HandleBack()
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
        if (IsDetailVisible)
        {
            CloseDetail();
            return;
        }
        if (IsArtistsVisible)
        {
            if (_artistsPage?.NavigateBack() != true) CloseArtists();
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
    private const int CoverDecodeSide = 1024;
    protected override void OnDestroy()
    {
        if (_unhandledHandler != null)
        {
            try { global::Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser -= _unhandledHandler; } catch { }
            _unhandledHandler = null;
        }
        UnwireControllerEvents();
        MusicInfoProvider.LibraryChanged -= OnLibraryChanged;
        PersistPlaybackState();
        try { _settings?.Save(); } catch { }
        try
        {
            if (_playbackBound && _playbackConnection != null)
                UnbindService(_playbackConnection);
        }
        catch { }
        _playbackBound = false;
        if (ReferenceEquals(Current, this)) Current = null;
        _pixelShift?.Stop();
        _trackFlip?.Cancel();
        _trackFlip = null;
        try { _stage?.SetOnTouchListener(null); } catch { }
        try { _lcdStage?.SetOnTouchListener(null); } catch { }
        _swipeLcd = null;
        _swipeController = null;
        _playerPage = null;
        _libraryPage = null;
        _settingsPage = null;
        _playlistsPage = null;
        _albumsPage = null;
        _artistsPage = null;
        _detailPage = null;
        _aboutPage = null;
        _controller = null;
        try
        {
            if (_backCallback != null)
            {
                try { OnBackInvokedDispatcher?.UnregisterOnBackInvokedCallback(_backCallback); } catch { }
                _backCallback = null;
            }
            var stale = _lastBackdropShown;
            _lastBackdropShown = null;
            DisposeBackdropBitmap(ref stale, null);
            _libraryPage?.GlassBackdropBitmap = null;
            _settingsPage?.GlassBackdropBitmap = null;
            _playlistsPage?.GlassBackdropBitmap = null;
            _albumsPage?.GlassBackdropBitmap = null;
            _glass?.Dispose();
            _glass = null;
        }
        catch { }
        base.OnDestroy();
    }
    private sealed class BackCallback : Java.Lang.Object, IOnBackInvokedCallback
    {
        private readonly MainActivity _owner;
        public BackCallback(MainActivity owner)
        {
            _owner = owner;
        }
        public void OnBackInvoked() => _owner.HandleBack();
    }
}
