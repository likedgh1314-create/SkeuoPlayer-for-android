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
using SkeuoPlayer.Core.AudioEffect;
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
public class MainActivity : Activity
{
    private const string PermMediaAudio = "android.permission.READ_MEDIA_AUDIO";
    private const string PermStorage = "android.permission.READ_EXTERNAL_STORAGE";
    private const string PermNotify = "android.permission.POST_NOTIFICATIONS";
    private const int ReqAudio = 100;
    private const int ReqPickFolder = 101;
    private const int ReqPickFont = 102;
    private const int ReqImportPlaylist = 103;
    private const int ReqExportPlaylist = 104;
    private const int ReqExportLogs = 105;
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
    private LinearLayout? _playerPage;
    private PlayerSwipeController? _swipeController;
    private TrackFlipAnimator? _trackFlip;
    private LibraryPage? _libraryPage;
    private SettingsPage? _settingsPage;
    private PlaylistsPage? _playlistsPage;
    private AlbumsPage? _albumsPage;
    private ArtistsPage? _artistsPage;
    private TrackDetailPage? _detailPage;
    private string? _pendingOpenPath;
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
    internal static MainActivity? Current { get; private set; }
    internal AppSettings? Settings => _settings;
    internal void RequestLibraryRescan(bool forceScan) => RunOnUiThread(() => LoadLibrary(forceScan));
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        try
        {
            global::Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
            {
                try { e.Handled = true; } catch { }
            };
        }
        catch { }
        RequestWindowFeature(WindowFeatures.NoTitle);
        base.OnCreate(savedInstanceState);
        Current = this;
        AppSettings.SettingsDirectory = FilesDir!.AbsolutePath;
        _settings = AppSettings.Load();
        _playlists = PlaylistStore.Load(FilesDir!.AbsolutePath);
        ListeningStore.Initialize(FilesDir!.AbsolutePath, _settings.RecentLimit, _settings.GuessLimit, _settings.Incognito);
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
        ShowOnboardingIfNeeded();
        ApplyCustomFontToViews();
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
    private void BindPlaybackService()
    {
        if (_playbackBound) return;
        try
        {
            _playbackConnection ??= new PlaybackServiceConnection(this);
            var intent = new Intent(this, typeof(PlaybackKeepAliveService));
            _playbackBound = BindService(intent, _playbackConnection, Bind.AutoCreate);
        }
        catch
        {
            _playbackBound = false;
        }
    }
    private void OnPlaybackServiceConnected(IBinder? binder)
    {
        if (IsFinishing || IsDestroyed) return;
        if (binder is not PlaybackKeepAliveService.LocalBinder local) return;
        var controller = local.Controller;
        if (controller == null) return;
        _controller = controller;
        if (_settings != null)
        {
            try { _controller.Volume = _settings.Volume; } catch { }
        }
        try { PlaybackMediaSession.Mode = _controller.Mode; } catch { }
        if (_stage != null) _stage.Controller = _controller;
        WireControllerEvents();
        RestorePlaybackView();
        TryRestoreLastState();
    }
    private void OnPlaybackServiceDisconnected()
    {
    }
    private sealed class PlaybackServiceConnection : Java.Lang.Object, IServiceConnection
    {
        private readonly MainActivity _owner;
        public PlaybackServiceConnection(MainActivity owner) => _owner = owner;
        public void OnServiceConnected(ComponentName? name, IBinder? service)
        {
            _owner.OnPlaybackServiceConnected(service);
        }
        public void OnServiceDisconnected(ComponentName? name)
        {
            _owner.OnPlaybackServiceDisconnected();
        }
    }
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
    private bool AreNotificationsEnabledNow
    {
        get
        {
            try
            {
                if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu
                    && CheckSelfPermission(PermNotify) != Permission.Granted)
                    return false;
                var manager = GetSystemService(NotificationService) as NotificationManager;
                if (manager == null) return false;
                return manager.AreNotificationsEnabled();
            }
            catch
            {
                return false;
            }
        }
    }
    private bool IsBatteryOptimizationIgnoredNow
    {
        get
        {
            try
            {
                var manager = GetSystemService(PowerService) as PowerManager;
                if (manager == null) return false;
                return Build.VERSION.SdkInt >= BuildVersionCodes.M
                    && manager.IsIgnoringBatteryOptimizations(PackageName ?? string.Empty);
            }
            catch
            {
                return false;
            }
        }
    }
    private AboutDynamicInfo BuildAboutDynamicInfo()
    {
        var settings = _settings;
        int bound = 0;
        if (settings != null)
        {
            if (settings.SwipeUpAction != PlayerGestureAction.None) bound++;
            if (settings.SwipeDownAction != PlayerGestureAction.None) bound++;
            if (settings.SwipeLeftAction != PlayerGestureAction.None) bound++;
            if (settings.SwipeRightAction != PlayerGestureAction.None) bound++;
        }
        PlayerThemeMode stageMode = _stage?.Mode ?? PlayerThemeMode.Default;
        if (_stage == null && settings != null)
        {
            if (Enum.TryParse(settings.ThemeMode, true, out PlayerThemeMode savedMode))
                stageMode = savedMode;
        }
        return new AboutDynamicInfo
        {
            SdkInt = (int)Build.VERSION.SdkInt,
            AudioPermissionGranted = HasAudioPermission,
            NotificationsEnabled = AreNotificationsEnabledNow,
            BatteryOptimizationIgnored = IsBatteryOptimizationIgnoredNow,
            TrackCount = _tracks.Count,
            MountedFolderCount = settings?.MountedFolders.Count ?? 0,
            FolderModeOnly = settings?.FolderModeOnly ?? false,
            GestureEnabled = settings?.GestureSwitchEnabled ?? false,
            GestureBindings = bound,
            GlassEnabled = settings?.GlassEnabled ?? false,
            HideStatusBar = settings?.HideStatusBar ?? false,
            AutoCoverAccent = settings?.AutoCoverAccent ?? false,
            Incognito = settings?.Incognito ?? false,
            CustomFontActive = !string.IsNullOrWhiteSpace(settings?.CustomFontPath),
            CustomFontName = settings?.CustomFontName ?? string.Empty,
            RecentLimit = settings?.RecentLimit ?? 100,
            GuessLimit = settings?.GuessLimit ?? 10,
            ThemeMode = stageMode,
            IsDark = _theme?.Palette?.IsDark ?? settings?.IsDark ?? true,
            FollowSystemTheme = settings?.FollowSystemTheme ?? true
        };
    }
    private bool HasAudioPermission
    {
        get
        {
            try
            {
                if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
                    return CheckSelfPermission(PermMediaAudio) == Permission.Granted;
                return CheckSelfPermission(PermStorage) == Permission.Granted;
            }
            catch
            {
                return false;
            }
        }
    }
    private void EnsureAudioPermission()
    {
        if (HasAudioPermission)
        {
            LoadLibrary();
            return;
        }
        try
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
            {
                RequestPermissions(new[] { PermMediaAudio, PermNotify }, ReqAudio);
                return;
            }
            var prefs = GetSharedPreferences(PermPrefsName, FileCreationMode.Private);
            bool asked = prefs?.GetBoolean(PermStorageAskedKey, false) ?? false;
            if (asked)
            {
                _permissionGuidePending = true;
                return;
            }
            prefs?.Edit()?.PutBoolean(PermStorageAskedKey, true)?.Apply();
            RequestPermissions(new[] { PermStorage }, ReqAudio);
        }
        catch
        {
        }
    }
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode != ReqAudio) return;
        _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        if (HasAudioPermission || HasMountedSource())
        {
            _permissionGuidePending = false;
            LoadLibrary();
            return;
        }
        if (Build.VERSION.SdkInt < BuildVersionCodes.Tiramisu)
        {
            _permissionGuidePending = true;
            ShowStoragePermissionGuide();
        }
    }
    private void ShowStoragePermissionGuide()
    {
        if (IsFinishing || IsDestroyed) return;
        try
        {
            var dialog = new AlertDialog.Builder(this)
                .SetTitle(I18n.StoragePermissionTitle())
                .SetMessage(I18n.StoragePermissionMessage())
                .SetPositiveButton(I18n.StoragePermissionGoSettings(), (_, _) => OpenAppDetailsSettings())
                .SetNegativeButton(I18n.Cancel(), (_, _) => { })
                .Create();
            ShowDialogWithFont(dialog);
        }
        catch
        {
        }
    }
    private void OpenAppDetailsSettings()
    {
        try
        {
            var intent = new Intent(global::Android.Provider.Settings.ActionApplicationDetailsSettings,
                global::Android.Net.Uri.Parse("package:" + PackageName));
            intent.AddFlags(ActivityFlags.NewTask);
            StartActivity(intent);
        }
        catch
        {
            try
            {
                StartActivity(new Intent(global::Android.Provider.Settings.ActionApplicationDetailsSettings));
            }
            catch
            {
            }
        }
    }
    private bool HasMountedSource() => _settings?.MountedFolders.Count > 0;
    private int _reloadGeneration;
    private List<TrackInfo>? _safTracks;
    private string _safSignature = string.Empty;
    private readonly HashSet<long> _artAttempted = new HashSet<long>();
    private void OnLibraryChanged()
    {
        if (IsFinishing || IsDestroyed) return;
        try
        {
            if (_settings?.FolderModeOnly ?? false) LoadFolderModeLibrary();
            else ReloadFromDatabase(false);
        }
        catch { }
    }
    private static string BuildSafSignature(IList<string> mounted)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < mounted.Count; i++)
        {
            string f = mounted[i];
            if (string.IsNullOrWhiteSpace(f)) continue;
            if (!f.StartsWith("content://", StringComparison.OrdinalIgnoreCase)) continue;
            sb.Append(f.TrimEnd('/')).Append('\n');
        }
        return sb.ToString();
    }
    private List<TrackInfo> ScanSafTrees(IList<string> mounted)
    {
        var list = new List<TrackInfo>();
        for (int i = 0; i < mounted.Count; i++)
        {
            string folder = mounted[i];
            if (string.IsNullOrWhiteSpace(folder)) continue;
            if (!folder.StartsWith("content://", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var treeUri = global::Android.Net.Uri.Parse(folder);
                if (treeUri == null) continue;
                list.AddRange(MediaLibrary.ScanTree(this, treeUri));
            }
            catch { }
        }
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            try { MediaLibrary.ApplyFileNameTrackNumber(t); } catch { }
            if (t.CoverBytes != null && t.CoverBytes.Length > 256 * 1024)
            {
                try { t.CoverBytes = MediaLibrary.NormalizeCover(t.CoverBytes); } catch { }
            }
        }
        try { MediaLibrary.EnrichMissingMetadata(this, list); } catch { }
        return list;
    }
    private void LoadLibrary(bool forceScan = false)
    {
        bool folderOnly = _settings?.FolderModeOnly ?? false;
        if (folderOnly)
        {
            if (HasAudioPermission) MusicInfoProvider.CallSyncMediaStoreAudio(this);
            LoadFolderModeLibrary();
            return;
        }
        bool hasMounted = _settings?.MountedFolders.Count > 0;
        if (!HasAudioPermission && !hasMounted)
        {
            if (_tracks.Count == 0) ReloadFromDatabase(false);
            return;
        }
        if (forceScan)
        {
            _settingsPage?.SetScanning(true);
            _safSignature = string.Empty;
            _safTracks = null;
            _artAttempted.Clear();
            MusicInfoProvider.ForceFullResync(this, count =>
            {
                if (IsFinishing || IsDestroyed) return;
                _settingsPage?.SetScanning(false);
                ShowToast(I18n.ScanComplete(count));
            });
        }
        else
        {
            MusicInfoProvider.CallSyncMediaStoreAudio(this);
        }
        ReloadFromDatabase(forceScan);
    }
    private void ReloadFromDatabase(bool forceTreeScan)
    {
        var mounted = _settings?.MountedFolders ?? new List<string>();
        string sig = BuildSafSignature(mounted);
        int generation = ++_reloadGeneration;
        System.Threading.Tasks.Task.Run((System.Action)(() =>
        {
            List<TrackInfo> dbRows;
            try { dbRows = MusicInfoProvider.QueryAll(this); }
            catch { dbRows = new List<TrackInfo>(); }
            if (dbRows.Count == 0 && HasAudioPermission)
            {
                try
                {
                    var direct = MediaLibrary.ScanMediaStore(this);
                    if (direct.Count > 0) dbRows = direct;
                }
                catch { }
            }
            var collected = new List<TrackInfo>(dbRows.Count + 32);
            collected.AddRange(dbRows);
            if (sig.Length > 0)
            {
                List<TrackInfo>? trees;
                if (!forceTreeScan && _safTracks != null && string.Equals(_safSignature, sig, StringComparison.Ordinal))
                    trees = _safTracks;
                else
                    trees = ScanSafTrees(mounted);
                if (trees != null)
                {
                    _safTracks = trees;
                    _safSignature = sig;
                    collected.AddRange(trees);
                }
            }
            else
            {
                _safTracks = null;
                _safSignature = string.Empty;
            }
            RunOnUiThread(() =>
            {
                if (generation != _reloadGeneration) return;
                if (IsFinishing || IsDestroyed) return;
                ApplyLibrary(collected);
            });
        }));
    }
    private void ApplyLibrary(List<TrackInfo> collected)
    {
        ReplaceTracks(collected);
        if (_tracks.Count == 0) RefreshLibraryAfterClear();
        StartAlbumArtPass();
        TryPlayPendingOpen();
    }
    private void LoadFolderModeLibrary()
    {
        var mounted = _settings?.MountedFolders?.ToList() ?? new List<string>();
        int generation = ++_reloadGeneration;
        if (mounted.Count == 0)
        {
            ApplyLibrary(new List<TrackInfo>());
            return;
        }
        _settingsPage?.SetScanning(true);
        System.Threading.Tasks.Task.Run((System.Action)(() =>
        {
            var collected = new List<TrackInfo>();
            try
            {
                for (int i = 0; i < mounted.Count; i++)
                {
                    if (generation != _reloadGeneration) return;
                    string folder = mounted[i];
                    if (string.IsNullOrWhiteSpace(folder)) continue;
                    try
                    {
                        if (folder.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
                        {
                            var treeUri = global::Android.Net.Uri.Parse(folder);
                            if (treeUri != null) collected.AddRange(MediaLibrary.ScanTree(this, treeUri));
                        }
                        else
                        {
                            var part = MusicInfoProvider.QueryFolder(this, folder);
                            if (part.Count == 0) part = new LibraryManager().ScanFolder(folder);
                            collected.AddRange(part);
                        }
                    }
                    catch { }
                }
                for (int i = 0; i < collected.Count; i++)
                {
                    if (generation != _reloadGeneration) return;
                    var t = collected[i];
                    try { MediaLibrary.ApplyFileNameTrackNumber(t); } catch { }
                    if (t.CoverBytes != null && t.CoverBytes.Length > 256 * 1024)
                    {
                        try { t.CoverBytes = MediaLibrary.NormalizeCover(t.CoverBytes); } catch { }
                    }
                }
                try { MediaLibrary.EnrichMissingMetadata(this, collected); } catch { }
            }
            catch { }
            RunOnUiThread(() =>
            {
                if (generation != _reloadGeneration) return;
                if (IsFinishing || IsDestroyed) return;
                _settingsPage?.SetScanning(false);
                ApplyLibrary(collected);
            });
        }));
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
        if (!curPresent)
        {
            if (!MediaLibrary.IsExcludedTrack(cur))
            {
                _tracks.Add(cur);
            }
            else
            {
                _controller.Stop();
                _controller.ResetPlaylist(_tracks);
                _controller.RebaseIndex(string.Empty);
                return;
            }
        }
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
    private void StartAlbumArtPass()
    {
        if (_tracks.Count == 0) return;
        var snapshot = _tracks.ToArray();
        HashSet<long> attempted;
        try { attempted = MusicInfoProvider.GetAttemptedAlbumIds(this); }
        catch { attempted = new HashSet<long>(); }
        var pending = new List<TrackInfo>();
        for (int i = 0; i < snapshot.Length; i++)
        {
            var t = snapshot[i];
            if (t == null || t.MediaStoreAlbumId <= 0) continue;
            if (t.CoverBytes != null && t.CoverBytes.Length > 0) continue;
            if (attempted.Contains(t.MediaStoreAlbumId) || _artAttempted.Contains(t.MediaStoreAlbumId)) continue;
            _artAttempted.Add(t.MediaStoreAlbumId);
            pending.Add(t);
            if (pending.Count >= MediaLibrary.AlbumArtBudget) break;
        }
        if (pending.Count == 0) return;
        System.Threading.Tasks.Task.Run((System.Action)(() =>
        {
            try { MediaLibrary.FillAlbumArt(this, pending, MediaLibrary.AlbumArtBudget); } catch { }
            try { MusicInfoProvider.SaveAlbumArt(this, pending); } catch { }
            var fetched = new Dictionary<long, byte[]>();
            for (int i = 0; i < pending.Count; i++)
            {
                var t = pending[i];
                if (t.CoverBytes != null && t.CoverBytes.Length > 0 && t.MediaStoreAlbumId > 0)
                    fetched[t.MediaStoreAlbumId] = t.CoverBytes;
            }
            if (fetched.Count > 0)
            {
                for (int i = 0; i < snapshot.Length; i++)
                {
                    var t = snapshot[i];
                    if (t == null || t.MediaStoreAlbumId <= 0) continue;
                    if (t.CoverBytes != null && t.CoverBytes.Length > 0) continue;
                    if (fetched.TryGetValue(t.MediaStoreAlbumId, out byte[]? art) && art != null && art.Length > 0)
                        t.CoverBytes = art;
                }
            }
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
        }));
    }
    private void MergeTracks(List<TrackInfo> collected, bool persist)
    {
        var seenPath = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byKey = new Dictionary<string, List<TrackInfo>>();
        foreach (var t in _tracks)
        {
            if (string.IsNullOrWhiteSpace(t.FilePath)) continue;
            seenPath.Add(t.FilePath);
            AddToKeyIndex(byKey, t);
        }
        foreach (var t in collected)
        {
            if (string.IsNullOrWhiteSpace(t.FilePath)) continue;
            if (MediaLibrary.IsExcludedTrack(t)) continue;
            if (!seenPath.Add(t.FilePath)) continue;
            var existing = FindDuplicate(byKey, t);
            if (existing != null)
            {
                MergeMetadata(existing, t);
                continue;
            }
            _tracks.Add(t);
            AddToKeyIndex(byKey, t);
        }
        CollapseDuplicates(byKey);
        if (_countLabel != null) _countLabel.Text = $"0/{_tracks.Count}";
        _controller?.RefreshGaplessHint();
        if ((_controller?.CurrentIndex ?? -1) >= 0) RestorePlaybackView();
        else TryRestoreLastState();
        if (IsLibraryVisible) _libraryPage?.Refresh();
        if (IsSettingsVisible) _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
        _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        if (IsAboutVisible) _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        if (persist && _tracks.Count > 0 && _controller?.CurrentIndex < 0)
            PlaybackKeepAliveService.UpdateNowPlaying(
                _tracks[0].DisplayTitle, _tracks[0].DisplayArtist, _tracks[0].Album,
                _tracks[0].DurationMs, _tracks[0].CoverBytes);
    }
    private static string TrackStem(TrackInfo t)
    {
        var n = System.IO.Path.GetFileNameWithoutExtension(t.FileName);
        if (string.IsNullOrWhiteSpace(n)) n = System.IO.Path.GetFileNameWithoutExtension(t.FilePath ?? string.Empty);
        return (n ?? string.Empty).Trim().ToLowerInvariant();
    }
    private static bool IsFilenameFallback(TrackInfo t)
    {
        if (string.IsNullOrWhiteSpace(t.Title)) return true;
        return string.Equals(t.Title.Trim(), TrackStem(t), StringComparison.OrdinalIgnoreCase);
    }
    private static bool SameSong(TrackInfo a, TrackInfo b)
    {
        if (!string.Equals(TrackStem(a), TrackStem(b), StringComparison.OrdinalIgnoreCase)) return false;
        if (a.DurationMs > 0 && b.DurationMs > 0 && Math.Abs(a.DurationMs - b.DurationMs) > 2000) return false;
        if (a.FileSizeBytes > 0 && b.FileSizeBytes > 0 && a.FileSizeBytes != b.FileSizeBytes) return false;
        return true;
    }
    private static void AddToKeyIndex(Dictionary<string, List<TrackInfo>> byKey, TrackInfo t)
    {
        var key = TrackStem(t);
        if (key.Length == 0) return;
        if (!byKey.TryGetValue(key, out var list))
        {
            list = new List<TrackInfo>();
            byKey[key] = list;
        }
        list.Add(t);
    }
    private static TrackInfo? FindDuplicate(Dictionary<string, List<TrackInfo>> byKey, TrackInfo t)
    {
        var key = TrackStem(t);
        if (key.Length == 0 || !byKey.TryGetValue(key, out var list)) return null;
        foreach (var candidate in list)
        {
            if (ReferenceEquals(candidate, t)) continue;
            if (SameSong(candidate, t)) return candidate;
        }
        return null;
    }
    private static int MetadataScore(TrackInfo t)
    {
        int score = 0;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Artist))) score++;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Album))) score++;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.AlbumArtist))) score++;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Title)) && !IsFilenameFallback(t)) score++;
        if (t.CoverBytes != null && t.CoverBytes.Length > 0) score++;
        return score;
    }
    private static void MergeMetadata(TrackInfo target, TrackInfo other)
    {
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Artist)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Artist)))
            target.Artist = other.Artist;
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.AlbumArtist)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.AlbumArtist)))
            target.AlbumArtist = other.AlbumArtist;
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Composer)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Composer)))
            target.Composer = other.Composer;
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Album)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Album)))
            target.Album = other.Album;
        if (IsFilenameFallback(target) && !IsFilenameFallback(other))
            target.Title = other.Title;
        else if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Title)) &&
                 !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Title)))
            target.Title = other.Title;
        if (target.Year <= 0 && other.Year > 0) target.Year = other.Year;
        if (target.CoverBytes == null && other.CoverBytes != null && other.CoverBytes.Length > 0)
            target.CoverBytes = other.CoverBytes;
    }
    private void CollapseDuplicates(Dictionary<string, List<TrackInfo>> byKey)
    {
        var remove = new HashSet<TrackInfo>();
        foreach (var kv in byKey)
        {
            if (kv.Value.Count < 2) continue;
            TrackInfo best = kv.Value[0];
            foreach (var t in kv.Value)
            {
                if (MetadataScore(t) > MetadataScore(best)) best = t;
            }
            foreach (var t in kv.Value)
            {
                if (ReferenceEquals(t, best)) continue;
                MergeMetadata(best, t);
                remove.Add(t);
            }
        }
        if (remove.Count == 0) return;
        _tracks.RemoveAll(remove.Contains);
    }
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
    private int _basePadTop = -1;
    private int _basePadLeft = -1;
    private int _basePadRight = -1;
    private int _basePadBottom = -1;
    private int _insetTop = -1;
    private int _insetBottom;
    private int _insetLeft;
    private int _insetRight;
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
    private void ToggleRepeat()
    {
        if (_controller == null) return;
        SetPlayMode(_controller.Mode == PlayMode.RepeatOne ? PlayMode.RepeatAll : PlayMode.RepeatOne);
    }
    private void UpdatePlayModeIcons()
    {
        var pal = _theme?.Palette;
        Color normal = PC(pal?.TextSecondary ?? RgbaColor.FromRgb(200, 200, 206));
        Color active = PC(pal?.Accent ?? RgbaColor.FromRgb(224, 124, 48));
        var mode = _controller?.Mode ?? (_settings?.Mode ?? PlayMode.RepeatAll);
        if (_repeatButton != null)
        {
            bool one = mode == PlayMode.RepeatOne;
            _repeatButton.SetIcon(one ? IconKind.LoopOne : IconKind.LoopList);
            _repeatButton.SetTint(one ? active : normal);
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
        RefreshGlassAfterFrame();
    }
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
        _hTrack = track => RunOnUiThread(() => { try { OnTrackChanged(track); } catch { } });
        _hPlay = playing => RunOnUiThread(() => { try { OnPlayStateChanged(playing); } catch { } });
        _hProgress = (pos, total) => RunOnUiThread(() => OnProgress(pos, total));
        _hError = msg => RunOnUiThread(() => { try { ShowPlaybackError(msg); } catch { } });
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
    private volatile int _coverLoadGen;
    private void PersistTrackSwitch(TrackInfo track)
    {
        if (_settings == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
        if (!string.IsNullOrEmpty(_restoreTrackPath)) return;
        _settings.LastTrackPath = track.FilePath;
        _settings.LastPositionMs = 0;
        _settings.LastWasPlaying = _controller?.IsPlaying ?? false;
        var saveTarget = _settings;
        _ = System.Threading.Tasks.Task.Run((System.Action)(() => { try { saveTarget.Save(); } catch { } }));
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
            System.Threading.Tasks.Task.Run((System.Action)(() =>
            {
                var controller = _controller;
                if (controller == null || !ReferenceEquals(controller.CurrentTrack, target)) return;
                try
                {
                    FormatProbe.Fill(this, target);
                    try { MusicInfoProvider.UpdateTrackSpecs(this, target); } catch { }
                    if (controller.CurrentTrack == null || !ReferenceEquals(controller.CurrentTrack, target)) return;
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
            }));
        }
        var theme = _theme;
        bool autoAccent = _settings?.AutoCoverAccent ?? false;
        if (autoAccent && theme != null)
        {
            var coverAccent = ResolveAutoAccent(track.CoverBytes);
            if (coverAccent.HasValue)
            {
                theme.SetAccent(coverAccent.Value);
                ApplyPaletteToViews();
            }
        }
        var coverBytes = track.CoverBytes;
        var targetTrack = track;
        if (_stage != null)
        {
            _stage.Track = track;
            if (coverBytes == null || coverBytes.Length == 0) _stage.Cover = null;
            _stage.Palette = _theme?.Palette;
            _stage.Invalidate();
        }
        int coverGen = ++_coverLoadGen;
        if (coverBytes != null && coverBytes.Length > 0)
        {
            _ = System.Threading.Tasks.Task.Run((System.Action)(() =>
            {
                try
                {
                    if (coverGen != _coverLoadGen) return;
                    System.Threading.Thread.Sleep(60);
                    if (coverGen != _coverLoadGen) return;
                    Bitmap? bmp = DecodeCover(coverBytes);
                    if (coverGen != _coverLoadGen) return;
                    RgbaColor? coverAccent = null;
                    if (autoAccent)
                        coverAccent = ResolveAutoAccent(coverBytes);
                    RunOnUiThread(() =>
                    {
                        try
                        {
                            if (UiGone) return;
                            if (coverGen != _coverLoadGen) return;
                            if (!ReferenceEquals(_controller?.CurrentTrack, targetTrack)) return;
                            if (_stage != null && ReferenceEquals(_stage.Track, targetTrack))
                            {
                                _stage.Cover = bmp;
                                _stage.Palette = _theme?.Palette;
                                _stage.Invalidate();
                            }
                            if (autoAccent && coverAccent.HasValue && _theme != null)
                            {
                                _theme.SetAccent(coverAccent.Value);
                                ApplyPaletteToViews();
                            }
                        }
                        catch { }
                    });
                }
                catch { }
            }));
        }
        UpdateTrackInfo(track);
        RefreshFavoriteTint();
        if (_albumsPage != null) _albumsPage.CurrentPath = track.FilePath;
        if (_artistsPage != null) _artistsPage.CurrentPath = track.FilePath;
        if (IsAlbumsVisible) _albumsPage?.Refresh();
        if (IsArtistsVisible) _artistsPage?.Refresh();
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
        if (total > 0 && pos > total - 1500)
            pos = Math.Max(0, total - 1500);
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
        PersistPlaybackState(pos);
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
        {
            if (playing) _libraryPage?.Refresh();
            SyncLibraryPlayback();
        }
        if (playing && IsPlaylistsVisible) RefreshPlaylistPages();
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
        _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        if (IsAboutVisible) _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
    }
    private void PersistPlaybackState(long? positionOverrideMs = null)
    {
        if (_controller == null || _settings == null) return;
        if (!string.IsNullOrEmpty(_restoreTrackPath)) return;
        var track = _controller.CurrentTrack;
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
        _settings.LastTrackPath = track.FilePath;
        _settings.LastPositionMs = Math.Max(0, positionOverrideMs ?? _controller.GetCurrentPositionMs());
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
    private int Idp(float dp) =>
        (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);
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
            if (_settings?.StayInList != true) CloseLibrary();
        };
        _libraryPage.BackRequested += CloseLibrary;
        _libraryPage.FavoriteToggled += path => ToggleFavoritePath(path);
        _libraryPage.AddToPlaylistRequested += AddTrackToPlaylistRequested;
        _libraryPage.DetailRequested += OpenDetail;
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
        frame.AddView(_artistsPage, new FrameLayout.LayoutParams(
            LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.MatchParent));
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
        _swipeController = new PlayerSwipeController(this, CanUseStageGesture, OnStageSwipe);
        _stage.SetOnTouchListener(_swipeController);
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
        if (track == null) return;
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
    private void HandleOpenIntent(Intent? intent)
    {
        if (intent == null || _openHandled) return;
        string? uriStr = intent.Data?.ToString();
        if (string.IsNullOrWhiteSpace(uriStr))
            uriStr = intent.GetStringExtra(Intent.ExtraStream);
        if (string.IsNullOrWhiteSpace(uriStr)) return;
        _pendingOpenPath = uriStr;
        _openHandled = true;
        TryPlayPendingOpen();
    }
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        _openHandled = false;
        HandleOpenIntent(intent);
    }
    private void TryPlayPendingOpen()
    {
        if (_controller == null || string.IsNullOrWhiteSpace(_pendingOpenPath)) return;
        string target = _pendingOpenPath;
        TrackInfo? match = null;
        foreach (var t in _tracks)
        {
            if (t == null || string.IsNullOrEmpty(t.FilePath)) continue;
            if (string.Equals(t.FilePath, target, StringComparison.OrdinalIgnoreCase)
                || target.Contains(t.FilePath, StringComparison.OrdinalIgnoreCase)
                || t.FilePath.Contains(target, StringComparison.OrdinalIgnoreCase))
            {
                match = t;
                break;
            }
        }
        if (match == null) return;
        _pendingOpenPath = null;
        int idx = _tracks.IndexOf(match);
        if (idx < 0) idx = 0;
        _controller.SetQueue(_tracks, idx);
        _controller.PlayAt(idx);
    }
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
    private List<TrackInfo> ResolvePlaylistTracks(CustomPlaylist playlist)
    {
        var result = new List<TrackInfo>();
        if (playlist == null) return result;
        var byPath = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in _tracks)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) continue;
            byPath[track.FilePath] = track;
        }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in playlist.Paths)
        {
            if (string.IsNullOrWhiteSpace(path) || !seen.Add(path)) continue;
            if (byPath.TryGetValue(path, out var track)) result.Add(track);
        }
        return result;
    }
    private string ResolveTrackFileName(TrackInfo track)
    {
        string path = track.FilePath ?? string.Empty;
        if (path.Length > 0 && _trackFileNameCache.TryGetValue(path, out string? cached))
            return cached;
        string name = string.IsNullOrWhiteSpace(track.FileName) ? string.Empty : track.FileName!.Trim();
        if (name.Length == 0 && path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var uri = global::Android.Net.Uri.Parse(path);
                if (uri != null && ContentResolver != null)
                {
                    var cursor = ContentResolver.Query(uri,
                        new[] { global::Android.Provider.OpenableColumns.DisplayName }, null, null, null);
                    if (cursor != null)
                    {
                        try
                        {
                            if (cursor.MoveToFirst())
                            {
                                int idx = cursor.GetColumnIndex(global::Android.Provider.OpenableColumns.DisplayName);
                                if (idx >= 0)
                                {
                                    string? value = cursor.GetString(idx);
                                    if (!string.IsNullOrWhiteSpace(value)) name = value!.Trim();
                                }
                            }
                        }
                        finally
                        {
                            try { cursor.Close(); } catch { }
                        }
                    }
                }
            }
            catch
            {
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                try
                {
                    var uri = global::Android.Net.Uri.Parse(path);
                    string? seg = uri?.LastPathSegment;
                    if (!string.IsNullOrWhiteSpace(seg))
                    {
                        string decoded = global::System.Net.WebUtility.UrlDecode(seg);
                        decoded = decoded.Replace('\\', '/');
                        int slash = decoded.LastIndexOf('/');
                        if (slash >= 0) decoded = decoded.Substring(slash + 1);
                        if (decoded.Contains('.') && !IsAllDigits(decoded)) name = decoded;
                    }
                }
                catch
                {
                }
            }
            if (string.IsNullOrWhiteSpace(name)) name = track.DisplayTitle;
        }
        else if (name.Length == 0)
        {
            try { name = System.IO.Path.GetFileName(global::System.Net.WebUtility.UrlDecode(path)); }
            catch { name = System.IO.Path.GetFileName(path) ?? string.Empty; }
        }
        name = PlaylistDocument.CleanField(name);
        if (track.FilePath != null && track.FilePath.Length > 0)
        {
            if (_trackFileNameCache.Count > 20000) _trackFileNameCache.Clear();
            _trackFileNameCache[track.FilePath] = name;
        }
        return name;
    }
    private static bool IsAllDigits(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        for (int i = 0; i < value.Length; i++)
        {
            if (!char.IsDigit(value[i])) return false;
        }
        return true;
    }
    private PlaylistDocumentTrack ToDocumentTrack(TrackInfo track)
    {
        return new PlaylistDocumentTrack
        {
            Title = PlaylistDocument.CleanField(track.DisplayTitle),
            Artist = PlaylistDocument.CleanField(track.Artist ?? string.Empty),
            Album = PlaylistDocument.CleanField(track.Album ?? string.Empty),
            DurationMs = Math.Max(0, track.DurationMs),
            FileName = ResolveTrackFileName(track)
        };
    }
    private string ComputePlaylistHash(IList<TrackInfo> tracks)
    {
        var docTracks = new List<PlaylistDocumentTrack>();
        if (tracks != null)
        {
            foreach (var track in tracks)
            {
                if (track != null) docTracks.Add(ToDocumentTrack(track));
            }
        }
        return PlaylistDocument.ComputeSha256(PlaylistDocument.BuildBody(docTracks));
    }
    private void UpdatePlaylistHash(CustomPlaylist playlist)
    {
        if (playlist == null || string.IsNullOrWhiteSpace(playlist.Id)) return;
        if (string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            string hash = ComputePlaylistHash(ResolvePlaylistTracks(playlist));
            PlaylistExportStore.SetHash(FilesDir?.AbsolutePath, playlist.Id, hash);
        }
        catch
        {
        }
    }
    private static string BuildPlaylistExportFileName(string? playlistName)
    {
        string raw = PlaylistDocument.CleanHeaderValue(playlistName);
        if (string.IsNullOrWhiteSpace(raw)) raw = "playlist";
        var sb = new StringBuilder();
        foreach (char c in raw)
        {
            if (char.IsControl(c) || c == '/' || c == '\\' || c == ':' || c == '*' ||
                c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
                sb.Append('_');
            else
                sb.Append(c);
        }
        string clean = sb.ToString().Trim().TrimEnd('.');
        if (clean.Length > 60) clean = clean.Substring(0, 60).Trim();
        if (clean.Length == 0) clean = "playlist";
        return clean + ".m3u";
    }
    private void OpenPlaylistExport(CustomPlaylist playlist)
    {
        if (playlist == null || string.IsNullOrWhiteSpace(playlist.Id)) return;
        if (string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var tracks = ResolvePlaylistTracks(playlist);
            string text = PlaylistTextParser.BuildM3u(playlist.Name, tracks);
            _pendingExportPlaylistId = playlist.Id;
            _pendingExportHash = string.Empty;
            _pendingExportBytes = Encoding.UTF8.GetBytes(text);
            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("audio/x-mpegurl");
            intent.PutExtra(Intent.ExtraTitle, BuildPlaylistExportFileName(playlist.Name));
            StartActivityForResult(intent, ReqExportPlaylist);
        }
        catch
        {
            ClearPendingPlaylistExport();
            ShowToast(I18n.PlaylistExportFailed());
        }
    }
    private void ClearPendingPlaylistExport()
    {
        _pendingExportPlaylistId = null;
        _pendingExportHash = null;
        _pendingExportBytes = null;
    }
    private void FinishPlaylistExport(global::Android.Net.Uri uri)
    {
        try
        {
            byte[]? bytes = _pendingExportBytes;
            string? id = _pendingExportPlaylistId;
            string? hash = _pendingExportHash;
            if (bytes == null || string.IsNullOrWhiteSpace(id))
                throw new Exception();
            System.IO.Stream? output = null;
            try { output = ContentResolver?.OpenOutputStream(uri, "wt"); } catch { }
            if (output == null) output = ContentResolver?.OpenOutputStream(uri, "w");
            if (output == null) throw new Exception();
            using (output)
            {
                output.Write(bytes, 0, bytes.Length);
                output.Flush();
            }
            if (!string.IsNullOrWhiteSpace(hash))
                PlaylistExportStore.SetHash(FilesDir?.AbsolutePath, id!, hash!);
            ClearPendingPlaylistExport();
            ShowToast(I18n.PlaylistExported());
        }
        catch
        {
            ClearPendingPlaylistExport();
            ShowToast(I18n.PlaylistExportFailed());
        }
    }
    private void OpenLogExportPicker()
    {
        try
        {
            var header = new StringBuilder();
            header.AppendLine("App: Skeuo Player 1.0");
            header.AppendLine($"Device: {Build.Model} ({Build.Product})");
            header.AppendLine($"SDK: {Build.VERSION.SdkInt}");
            header.AppendLine("---");
            _pendingLogBytes = Encoding.UTF8.GetBytes(header + AppLog.Export());
            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("text/plain");
            intent.PutExtra(Intent.ExtraTitle, $"skeuo_logs_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            StartActivityForResult(intent, ReqExportLogs);
        }
        catch
        {
            _pendingLogBytes = null;
            ShowToast(I18n.LogsExportFailed());
        }
    }
    private void FinishLogExport(global::Android.Net.Uri uri)
    {
        try
        {
            byte[]? bytes = _pendingLogBytes;
            if (bytes == null) throw new Exception();
            System.IO.Stream? output = null;
            try { output = ContentResolver?.OpenOutputStream(uri, "wt"); } catch { }
            if (output == null) output = ContentResolver?.OpenOutputStream(uri, "w");
            if (output == null) throw new Exception();
            using (output)
            {
                output.Write(bytes, 0, bytes.Length);
                output.Flush();
            }
            _pendingLogBytes = null;
            ShowToast(I18n.LogsExported());
        }
        catch
        {
            _pendingLogBytes = null;
            ShowToast(I18n.LogsExportFailed());
        }
    }
    private void OpenPlaylistImportPicker()
    {
        try
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");
            StartActivityForResult(intent, ReqImportPlaylist);
        }
        catch
        {
            ShowToast(I18n.PlaylistImportFailed());
        }
    }
    private string MakeUniquePlaylistName(string? raw)
    {
        string name = PlaylistDocument.CleanHeaderValue(raw);
        if (name.Length == 0) name = I18n.ImportedPlaylistDefaultName();
        if (name.Length > 80) name = name.Substring(0, 80).Trim();
        if (name.Length == 0) name = I18n.ImportedPlaylistDefaultName();
        if (!PlaylistNameExists(name, null)) return name;
        for (int i = 2; i < 10000; i++)
        {
            string candidate = name + " (" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
            if (!PlaylistNameExists(candidate, null)) return candidate;
        }
        return name + " " + DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    private void ImportPlaylistFromUri(global::Android.Net.Uri uri)
    {
        try
        {
            const int maxBytes = 8 * 1024 * 1024;
            byte[] data;
            using (var input = ContentResolver?.OpenInputStream(uri))
            {
                if (input == null) throw new Exception();
                using var ms = new System.IO.MemoryStream();
                byte[] buffer = new byte[16384];
                int read;
                int total = 0;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        ShowToast(I18n.PlaylistImportTooLarge());
                        return;
                    }
                    ms.Write(buffer, 0, read);
                }
                data = ms.ToArray();
            }
            string text = Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
            var doc = PlaylistDocument.Parse(text, out string _);
            List<PlaylistDocumentTrack> importTracks;
            string importName;
            bool verified = false;
            if (doc != null)
            {
                importTracks = doc.Tracks;
                importName = doc.Name;
                string? localHash = null;
                if (!string.IsNullOrWhiteSpace(doc.Id))
                    localHash = PlaylistExportStore.GetHash(FilesDir?.AbsolutePath, doc.Id);
                bool localMatches = string.IsNullOrWhiteSpace(localHash) ||
                                    string.Equals(localHash, doc.ComputedSha256, StringComparison.OrdinalIgnoreCase);
                verified = doc.HashMatched && doc.CountMatched && localMatches;
            }
            else
            {
                importTracks = PlaylistTextParser.ParseCommon(text, out importName);
                if (importTracks.Count == 0)
                {
                    ShowToast(I18n.PlaylistImportFormatError());
                    return;
                }
            }
            var match = PlaylistImportMatcher.Match(this, _tracks, importTracks);
            string savedName = string.Empty;
            if (match.Paths.Count > 0)
            {
                string uniqueName = MakeUniquePlaylistName(importName);
                var playlist = new CustomPlaylist
                {
                    Id = PlaylistStore.NewId(),
                    Name = uniqueName,
                    CreatedUtcTicks = DateTime.UtcNow.Ticks
                };
                playlist.Paths.AddRange(match.Paths);
                foreach (var p in match.Paths)
                    playlist.AddedTimes[p] = DateTime.UtcNow.Ticks;
                _playlists.Add(playlist);
                SavePlaylists();
                UpdatePlaylistHash(playlist);
                RefreshPlaylistPages();
                savedName = uniqueName;
            }
            var sb = new StringBuilder();
            sb.AppendLine(verified ? I18n.PlaylistImportVerified() : I18n.PlaylistImportChanged());
            sb.AppendLine(I18n.PlaylistImportStats(match.Paths.Count, match.NotFound));
            if (match.Paths.Count == 0)
                sb.AppendLine(I18n.PlaylistImportNoTracks());
            else if (!string.IsNullOrWhiteSpace(savedName))
                sb.AppendLine(I18n.PlaylistImportSavedAs(savedName));
            var dialog = new AlertDialog.Builder(this)
                .SetTitle(I18n.PlaylistImportResultTitle())
                .SetMessage(sb.ToString().TrimEnd())
                .SetPositiveButton(I18n.Pick(), (_, _) => { })
                .Create();
            ShowDialogWithFont(dialog);
        }
        catch
        {
            ShowToast(I18n.PlaylistImportFailed());
        }
    }
    private void RefreshPlaylistPages()
    {
        if (IsPlaylistsVisible) _playlistsPage?.Bind(_tracks, _playlists, _theme?.Palette, BuildGuessTracks());
        if (IsAlbumsVisible) _albumsPage?.Bind(_tracks, _theme?.Palette);
        if (IsArtistsVisible)
        {
            _artistsPage!.CurrentPath = _controller?.CurrentTrack?.FilePath;
            _artistsPage.Bind(_tracks, _theme?.Palette);
        }
    }
    private List<TrackInfo> BuildGuessTracks()
    {
        var result = new List<TrackInfo>();
        if (_settings == null || _settings.Incognito) return result;
        var byPath = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _tracks.Count; i++)
        {
            var t = _tracks[i];
            if (t == null || string.IsNullOrWhiteSpace(t.FilePath)) continue;
            byPath[t.FilePath] = t;
        }
        var top = ListeningStore.GetTopPaths(_settings.GuessLimit);
        for (int i = 0; i < top.Count; i++)
        {
            if (byPath.TryGetValue(top[i], out var track)) result.Add(track);
        }
        return result;
    }
    private void ClearRecentPlays()
    {
        try { ListeningStore.ClearRecent(); } catch { }
        _libraryPage?.Refresh();
        SyncLibraryPlayback();
    }
    private void ClearGuessTracks()
    {
        var dialog = new AlertDialog.Builder(this)
            .SetMessage(I18n.ClearGuessConfirm())
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                try { ListeningStore.ClearStats(); } catch { }
                RefreshPlaylistPages();
                _libraryPage?.Refresh();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }
    private void SyncListeningSettings()
    {
        if (_settings == null) return;
        try
        {
            ListeningStore.Configure(FilesDir?.AbsolutePath, _settings.RecentLimit, _settings.GuessLimit, _settings.Incognito);
            PlaybackHost.ResetListenSegmentClock();
        }
        catch { }
        RefreshPlaylistPages();
        _libraryPage?.Refresh();
        SyncLibraryPlayback();
    }
    private void OpenSoundEffects()
    {
        try
        {
            var intent = new Intent("android.media.action.DISPLAY_AUDIO_EFFECT_CONTROL_PANEL");
            intent.PutExtra("android.media.extra.PACKAGE_NAME", PackageName);
            intent.PutExtra("android.media.extra.CONTENT_TYPE", 0);
            int session = 0;
            try { session = PlaybackHost.Player?.ActiveAudioSessionId ?? 0; } catch { }
            if (session > 0) intent.PutExtra("android.media.extra.AUDIO_SESSION", session);
            var pm = PackageManager;
            var resolved = pm?.ResolveActivity(intent, PackageInfoFlags.MatchDefaultOnly);
            if (resolved != null)
            {
                StartActivity(intent);
                return;
            }
        }
        catch { }
        ShowToast(I18n.SoundEffectsUnavailable());
    }
    private static bool AddPathToPlaylist(CustomPlaylist playlist, string path)
    {
        foreach (var existing in playlist.Paths)
        {
            if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)) return false;
        }
        playlist.Paths.Add(path);
        playlist.AddedTimes[path] = DateTime.UtcNow.Ticks;
        return true;
    }
    private static void RemovePathFromPlaylist(CustomPlaylist playlist, string path)
    {
        playlist.Paths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        playlist.AddedTimes.Remove(path);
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
        var palInput = _theme?.Palette;
        input.SetTextColor(PC(palInput?.TextPrimary ?? RgbaColor.FromRgb(245, 245, 247)));
        input.SetHintTextColor(PC(palInput?.TextMuted ?? RgbaColor.FromRgb(118, 122, 130)));
        var dialog = new AlertDialog.Builder(this)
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
            .Create();
        ShowDialogWithFont(dialog);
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
            UpdatePlaylistHash(playlist);
            RefreshPlaylistPages();
        });
    }
    private void RenamePlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        PromptPlaylistName(I18n.RenamePlaylist(), playlist.Name, name =>
        {
            playlist.Name = name;
            SavePlaylists();
            RefreshPlaylistPages();
        }, playlist);
    }
    private void DeletePlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        var dialog = new AlertDialog.Builder(this)
            .SetMessage(I18n.DeletePlaylistConfirm())
            .SetPositiveButton(I18n.DeletePlaylist(), (_, _) =>
            {
                _playlists.Remove(playlist);
                PlaylistExportStore.Remove(FilesDir?.AbsolutePath, playlist.Id);
                SavePlaylists();
                RefreshPlaylistPages();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }
    private void RemoveTrackFromPlaylist(CustomPlaylist playlist, string path)
    {
        if (playlist == null || string.IsNullOrWhiteSpace(path)) return;
        if (string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        RemovePathFromPlaylist(playlist, path);
        SavePlaylists();
        UpdatePlaylistHash(playlist);
        RefreshPlaylistPages();
    }
    private void ShowPlaylistMenu(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        string[] labels = { I18n.RenamePlaylist(), I18n.ExportPlaylist(), I18n.DeletePlaylist() };
        var dialog = new AlertDialog.Builder(this)
            .SetItems(labels, (_, e) =>
            {
                if (e.Which == 0) RenamePlaylistRequested(playlist);
                else if (e.Which == 1) OpenPlaylistExport(playlist);
                else DeletePlaylistRequested(playlist);
            })
            .Create();
        ShowDialogWithFont(dialog);
    }
    private void AddTracksToPlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        var candidates = new List<TrackInfo>();
        foreach (var track in _tracks)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) continue;
            candidates.Add(track);
        }
        if (candidates.Count == 0) return;
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in playlist.Paths)
        {
            if (!string.IsNullOrWhiteSpace(existing)) selected.Add(existing);
        }
        var root = new LinearLayout(this) { Orientation = global::Android.Widget.Orientation.Vertical };
        root.SetPadding(Idp(16), Idp(12), Idp(16), Idp(8));
        var search = new EditText(this)
        {
            Hint = I18n.SearchHint(),
            TextSize = 14f
        };
        search.SetSingleLine(true);
        var palSearch = _theme?.Palette;
        search.SetTextColor(PC(palSearch?.TextPrimary ?? RgbaColor.FromRgb(245, 245, 247)));
        search.SetHintTextColor(PC(palSearch?.TextMuted ?? RgbaColor.FromRgb(118, 122, 130)));
        var searchParams = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, Idp(42))
        {
            BottomMargin = Idp(8)
        };
        root.AddView(search, searchParams);
        var list = new ListView(this) { ChoiceMode = ChoiceMode.None };
        var adapter = new TrackPickerAdapter(this, candidates, selected);
        list.Adapter = adapter;
        search.TextChanged += (_, _) => adapter.Filter(search.Text ?? string.Empty);
        root.AddView(list, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, Idp(360)));
        var dialog = new AlertDialog.Builder(this)
            .SetTitle(I18n.AddTracks())
            .SetView(root)
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                bool changed = false;
                foreach (var track in candidates)
                {
                    string path = track.FilePath;
                    bool has = PlaylistHasPath(playlist, path);
                    bool isSel = selected.Contains(path);
                    if (isSel && !has)
                    {
                        AddPathToPlaylist(playlist, path);
                        changed = true;
                    }
                    else if (!isSel && has)
                    {
                        RemovePathFromPlaylist(playlist, path);
                        changed = true;
                    }
                }
                if (!changed) return;
                SavePlaylists();
                UpdatePlaylistHash(playlist);
                RefreshPlaylistPages();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }
    private sealed class TrackPickerAdapter : BaseAdapter
    {
        private readonly MainActivity _owner;
        private readonly List<TrackInfo> _all;
        private readonly HashSet<string> _selected;
        private List<TrackInfo> _visible;
        private string _keyword = string.Empty;
        public TrackPickerAdapter(MainActivity owner, List<TrackInfo> all, HashSet<string> selected)
        {
            _owner = owner;
            _all = all;
            _selected = selected;
            _visible = new List<TrackInfo>(all);
        }
        public void Filter(string keyword)
        {
            _keyword = (keyword ?? string.Empty).Trim();
            _visible = _all.Where(Matches).ToList();
            NotifyDataSetChanged();
        }
        private bool Matches(TrackInfo track)
        {
            if (_keyword.Length == 0) return true;
            return Contains(track.DisplayTitle, _keyword)
                || Contains(track.DisplayArtist, _keyword)
                || Contains(track.Album, _keyword);
        }
        private static bool Contains(string? text, string keyword) =>
            (text ?? string.Empty).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        public override int Count => _visible.Count;
        public override Java.Lang.Object? GetItem(int position) => Java.Lang.Integer.ValueOf(position);
        public override long GetItemId(int position) => position;
        public override View GetView(int position, View? convertView, ViewGroup? parent)
        {
            var track = _visible[position];
            var row = new LinearLayout(_owner) { Orientation = global::Android.Widget.Orientation.Horizontal };
            row.SetGravity(GravityFlags.CenterVertical);
            row.SetPadding(_owner.Idp(4), _owner.Idp(8), _owner.Idp(4), _owner.Idp(8));
            row.Clickable = true;
            var check = new CheckBox(_owner) { Checked = _selected.Contains(track.FilePath) };
            check.Clickable = false;
            row.AddView(check, new LinearLayout.LayoutParams(_owner.Idp(36), _owner.Idp(36)));
            var pal = _owner._theme?.Palette;
            var primary = pal?.TextPrimary ?? RgbaColor.FromRgb(245, 245, 247);
            var secondary = pal?.TextSecondary ?? RgbaColor.FromRgb(170, 173, 180);
            var texts = new LinearLayout(_owner) { Orientation = global::Android.Widget.Orientation.Vertical };
            var title = new TextView(_owner) { TextSize = 14f };
            title.Text = track.DisplayTitle;
            title.SetMaxLines(1);
            title.SetTextColor(PC(primary));
            title.Tag = "skeuo-keep";
            texts.AddView(title, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent));
            string artist = track.DisplayArtist;
            if (!string.IsNullOrWhiteSpace(artist))
            {
                var sub = new TextView(_owner) { TextSize = 12f };
                sub.Text = artist;
                sub.SetMaxLines(1);
                sub.SetTextColor(PC(secondary));
                sub.Tag = "skeuo-keep";
                texts.AddView(sub, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent));
            }
            row.AddView(texts, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WrapContent, 1f));
            row.Click += (_, _) =>
            {
                if (!_selected.Remove(track.FilePath)) _selected.Add(track.FilePath);
                check.Checked = _selected.Contains(track.FilePath);
                NotifyDataSetChanged();
            };
            return row;
        }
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
        var dialog = new AlertDialog.Builder(this)
            .SetTitle(I18n.AddToPlaylist())
            .SetItems(names.ToArray(), (_, e) =>
            {
                if (e.Which < _playlists.Count)
                {
                    var playlist = _playlists[e.Which];
                    AddPathToPlaylist(playlist, path);
                    SavePlaylists();
                    UpdatePlaylistHash(playlist);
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
                    UpdatePlaylistHash(playlist);
                    RefreshPlaylistPages();
                });
            })
            .Create();
        ShowDialogWithFont(dialog);
    }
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
            var accent = ResolveAutoAccent(_stage?.Track?.CoverBytes);
            if (accent.HasValue) _theme.SetAccent(accent.Value);
        }
        if (_controller != null) _controller.Mode = _settings.Mode;
        PlaybackMediaSession.Mode = _settings.Mode;
        SyncListeningSettings();
        if (!_settings.GestureSwitchEnabled) _trackFlip?.Cancel();
        I18n.ApplyCode(LanguageRegistry.Detect(SystemLocaleTag()));
        _settingsPage?.Relocalize();
        _aboutPage?.Relocalize();
        _libraryPage?.Relocalize();
        _playlistsPage?.Relocalize();
        _albumsPage?.Relocalize();
        _artistsPage?.Relocalize();
        _detailPage?.Relocalize();
        ApplyTheme();
        ApplyStatusBarVisibility();
        RefreshGlassAfterFrame();
        ApplyCustomFontToViews();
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
                return global::System.Net.WebUtility.UrlDecode(seg!);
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
    private void LoadCustomFont()
    {
        if (_settings == null)
        {
            AppFont.Reset();
            return;
        }
        string path = _settings.CustomFontPath ?? string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            AppFont.Reset();
            return;
        }
        if (!AppFont.Load(path))
        {
            _settings.CustomFontPath = string.Empty;
            _settings.CustomFontName = string.Empty;
            try { _settings.Save(); } catch { }
        }
    }
    private void ApplyCustomFontToViews()
    {
        try { AppFont.ApplyTree(Window?.DecorView); } catch { }
        if (_topBarView != null && _topBarView.Width > 0) FitTopBar();
    }
    private void OpenFontPicker()
    {
        try
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");
            intent.PutExtra(Intent.ExtraMimeTypes, new[]
            {
                "font/ttf", "font/otf", "font/ttc",
                "application/x-font-ttf", "application/x-font-opentype",
                "application/font-sfnt", "application/octet-stream"
            });
            StartActivityForResult(intent, ReqPickFont);
        }
        catch
        {
            ShowToast(I18n.FontPickFailed());
        }
    }
    private string QueryFontDisplayName(global::Android.Net.Uri uri)
    {
        try
        {
            var cursor = ContentResolver?.Query(uri, new[] { global::Android.Provider.OpenableColumns.DisplayName }, null, null, null);
            if (cursor != null)
            {
                try
                {
                    if (cursor.MoveToFirst())
                    {
                        int idx = cursor.GetColumnIndex(global::Android.Provider.OpenableColumns.DisplayName);
                        if (idx >= 0)
                        {
                            string? value = cursor.GetString(idx);
                            if (!string.IsNullOrWhiteSpace(value)) return value!.Trim();
                        }
                    }
                }
                finally
                {
                    try { cursor.Close(); } catch { }
                }
            }
        }
        catch
        {
        }
        try
        {
            string? seg = uri.LastPathSegment;
            if (!string.IsNullOrWhiteSpace(seg))
                return global::System.Net.WebUtility.UrlDecode(seg!);
        }
        catch
        {
        }
        return "font.ttf";
    }
    private void ImportFont(global::Android.Net.Uri uri)
    {
        string? tmp = null;
        string dir = System.IO.Path.Combine(FilesDir!.AbsolutePath, "fonts");
        string previousPath = _settings?.CustomFontPath ?? string.Empty;
        try
        {
            System.IO.Directory.CreateDirectory(dir);
            tmp = System.IO.Path.Combine(dir, "font_import.tmp");
            const long maxBytes = 32L * 1024 * 1024;
            long total = 0;
            bool tooLarge = false;
            using (var input = ContentResolver?.OpenInputStream(uri))
            {
                if (input == null) throw new Exception();
                using var output = System.IO.File.Create(tmp);
                byte[] buffer = new byte[16384];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        tooLarge = true;
                        break;
                    }
                    output.Write(buffer, 0, read);
                }
            }
            if (tooLarge)
            {
                try { System.IO.File.Delete(tmp); } catch { }
                tmp = null;
                ShowToast(I18n.FontTooLarge());
                return;
            }
            if (total < 12) throw new Exception();
            byte[] head = new byte[4];
            using (var fs = System.IO.File.OpenRead(tmp))
            {
                if (fs.Read(head, 0, 4) < 4) throw new Exception();
            }
            string ext;
            if (head[0] == 0x00 && head[1] == 0x01 && head[2] == 0x00 && head[3] == 0x00) ext = ".ttf";
            else if (head[0] == 0x74 && head[1] == 0x72 && head[2] == 0x75 && head[3] == 0x65) ext = ".ttf";
            else if (head[0] == 0x4F && head[1] == 0x54 && head[2] == 0x54 && head[3] == 0x4F) ext = ".otf";
            else if (head[0] == 0x74 && head[1] == 0x74 && head[2] == 0x63 && head[3] == 0x66) ext = ".ttc";
            else throw new Exception();
            string dest = System.IO.Path.Combine(dir, "custom_font_" + DateTime.UtcNow.Ticks.ToString() + ext);
            System.IO.File.Move(tmp, dest);
            tmp = null;
            if (!AppFont.Load(dest))
            {
                try { System.IO.File.Delete(dest); } catch { }
                AppFont.Load(previousPath);
                throw new Exception();
            }
            if (!string.IsNullOrWhiteSpace(previousPath) &&
                !string.Equals(previousPath, dest, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    if (System.IO.File.Exists(previousPath) &&
                        previousPath.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                        System.IO.File.Delete(previousPath);
                }
                catch
                {
                }
            }
            string display = QueryFontDisplayName(uri);
            display = display.Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (display.Length == 0) display = "font.ttf";
            if (_settings != null)
            {
                _settings.CustomFontPath = dest;
                _settings.CustomFontName = display;
                try { _settings.Save(); } catch { }
            }
            ApplyCustomFontToViews();
            _settingsPage?.Relocalize();
            ShowToast(I18n.FontApplied());
        }
        catch
        {
            if (tmp != null)
            {
                try { System.IO.File.Delete(tmp); } catch { }
            }
            ShowToast(I18n.FontInvalid());
        }
    }
    private void ResetCustomFont()
    {
        if (_settings == null) return;
        string oldPath = _settings.CustomFontPath ?? string.Empty;
        _settings.CustomFontPath = string.Empty;
        _settings.CustomFontName = string.Empty;
        try { _settings.Save(); } catch { }
        AppFont.Reset();
        if (!string.IsNullOrWhiteSpace(oldPath))
        {
            try
            {
                string fontDir = System.IO.Path.Combine(FilesDir!.AbsolutePath, "fonts");
                if (System.IO.File.Exists(oldPath) &&
                    oldPath.StartsWith(fontDir, StringComparison.OrdinalIgnoreCase))
                    System.IO.File.Delete(oldPath);
            }
            catch
            {
            }
        }
        ApplyCustomFontToViews();
        _settingsPage?.Relocalize();
        ShowToast(I18n.FontResetDone());
    }
    private void ShowDialogWithFont(AlertDialog dialog)
    {
        dialog.Show();
        try { AppFont.ApplyTree(dialog.Window?.DecorView); } catch { }
        try { ApplyGlassDialog(dialog); } catch { }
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
    private sealed class GlobalLayoutAction : Java.Lang.Object, ViewTreeObserver.IOnGlobalLayoutListener
    {
        private readonly Action _action;
        public GlobalLayoutAction(Action action) => _action = action;
        public void OnGlobalLayout()
        {
            try { _action(); } catch { }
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
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode == ReqExportPlaylist)
        {
            if (resultCode == Result.Ok && data?.Data != null)
                FinishPlaylistExport(data.Data);
            else
                ClearPendingPlaylistExport();
            return;
        }
        if (requestCode == ReqExportLogs)
        {
            if (resultCode == Result.Ok && data?.Data != null)
                FinishLogExport(data.Data);
            else
                _pendingLogBytes = null;
            return;
        }
        if (resultCode != Result.Ok || data?.Data == null) return;
        var pickedUri = data.Data;
        if (pickedUri == null) return;
        if (requestCode == ReqPickFont)
        {
            ImportFont(pickedUri);
            return;
        }
        if (requestCode == ReqImportPlaylist)
        {
            ImportPlaylistFromUri(pickedUri);
            return;
        }
        if (requestCode != ReqPickFolder) return;
        var uri = pickedUri;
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
            _aboutPage?.RefreshDynamic();
            _onboardingView?.RefreshDynamic();
            _safTracks = null;
            _safSignature = string.Empty;
            LoadLibrary(false);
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
            _aboutPage?.RefreshDynamic();
            _onboardingView?.RefreshDynamic();
        }
        _safTracks = null;
        _safSignature = string.Empty;
        LoadLibrary(false);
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
    private void AddCurrentTrackToPlaylist()
    {
        var path = CurrentTrackPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        AddTrackToPlaylistRequested(path);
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
            _owner.PersistPlaybackState(target);
        }
    }
    protected override void OnDestroy()
    {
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
        _swipeController = null;
        _playerPage = null;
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
