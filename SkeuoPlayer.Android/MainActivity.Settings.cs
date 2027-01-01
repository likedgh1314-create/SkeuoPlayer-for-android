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
        if (requestCode == ReqDeleteTrack)
        {
            string? pending = _pendingDeletePath;
            _pendingDeletePath = null;
            if (string.IsNullOrWhiteSpace(pending)) return;
            if (CheckSelfPermission(PermWrite) == Permission.Granted) DeleteTrackNow(pending!);
            else ShowToast(I18n.DeleteFailed());
            return;
        }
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

    private void HandleOpenIntent(Intent? intent)
    {
        if (intent == null || _openHandled) return;
        string? uriStr = intent.Data?.ToString();
        if (string.IsNullOrWhiteSpace(uriStr))
            uriStr = ExtractStreamUri(intent)?.ToString();
        if (string.IsNullOrWhiteSpace(uriStr)) return;
        _pendingOpenPath = uriStr;
        _openHandled = true;
        TryPlayPendingOpen();
    }

    private static string? ExtractStreamUri(Intent intent)
    {
        try
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
            {
                var typed = intent.GetParcelableExtra(Intent.ExtraStream, Java.Lang.Class.FromType(typeof(global::Android.Net.Uri)));
                if (typed is global::Android.Net.Uri typedUri) return typedUri.ToString();
            }
            else
            {
                if (intent.GetParcelableExtra(Intent.ExtraStream) is global::Android.Net.Uri streamUri)
                    return streamUri.ToString();
            }
        }
        catch { }
        try
        {
            var clip = intent.ClipData;
            if (clip != null && clip.ItemCount > 0)
            {
                var itemUri = clip.GetItemAt(0)?.Uri;
                if (itemUri != null) return itemUri.ToString();
            }
        }
        catch { }
        return null;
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
        for (int i = 0; i < _tracks.Count; i++)
        {
            var t = _tracks[i];
            if (t == null || string.IsNullOrEmpty(t.FilePath)) continue;
            if (string.Equals(t.FilePath, target, StringComparison.OrdinalIgnoreCase))
            {
                match = t;
                break;
            }
        }
        if (match == null)
        {
            string targetName = System.IO.Path.GetFileName(target) ?? string.Empty;
            if (targetName.Length > 0)
            {
                for (int i = 0; i < _tracks.Count; i++)
                {
                    var t = _tracks[i];
                    if (t == null || string.IsNullOrEmpty(t.FilePath)) continue;
                    string name = string.IsNullOrWhiteSpace(t.FileName)
                        ? System.IO.Path.GetFileName(t.FilePath)
                        : t.FileName;
                    if (string.Equals(name, targetName, StringComparison.OrdinalIgnoreCase))
                    {
                        match = t;
                        break;
                    }
                }
            }
        }
        _pendingOpenPath = null;
        if (match != null)
        {
            int idx = _tracks.IndexOf(match);
            if (idx < 0) idx = 0;
            _controller.SetQueue(_tracks, idx);
            _controller.PlayAt(idx);
            return;
        }
        string singleName = System.IO.Path.GetFileName(target);
        if (string.IsNullOrWhiteSpace(singleName)) singleName = "audio";
        var single = new TrackInfo { FilePath = target, FileName = singleName };
        _controller.SetQueue(new List<TrackInfo> { single }, 0);
        _controller.PlayAt(0);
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

    private void TakeFolderPermission(global::Android.Net.Uri? uri)
    {
        if (uri == null) return;
        var both = ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission;
        try
        {
            ContentResolver?.TakePersistableUriPermission(uri, both);
            return;
        }
        catch { }
        try { ContentResolver?.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission); }
        catch { }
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
        intent.AddFlags(ActivityFlags.GrantReadUriPermission
            | ActivityFlags.GrantWriteUriPermission
            | ActivityFlags.GrantPersistableUriPermission
            | ActivityFlags.GrantPrefixUriPermission);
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

    private sealed class GlobalLayoutAction : Java.Lang.Object, ViewTreeObserver.IOnGlobalLayoutListener
    {
        private readonly Action _action;
        public GlobalLayoutAction(Action action) => _action = action;
        public void OnGlobalLayout()
        {
            try { _action(); } catch { }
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
        if (requestCode == ReqDeleteTrack)
        {
            string? pendingDelete = _pendingDeletePath;
            _pendingDeletePath = null;
            if (string.IsNullOrWhiteSpace(pendingDelete)) return;
            if (resultCode == Result.Ok) DeleteTrackNow(pendingDelete!);
            return;
        }
        if (requestCode == ReqTreeForDelete)
        {
            string? pendingTree = _pendingDeletePath;
            _pendingDeletePath = null;
            if (string.IsNullOrWhiteSpace(pendingTree)) return;
            if (resultCode != Result.Ok || data?.Data == null) return;
            var tree = data.Data;
            TakeFolderPermission(tree);
            if (_settings != null)
            {
                try
                {
                    _settings.AddMountedFolder(tree.ToString());
                    _settings.Save();
                }
                catch { }
            }
            var treeOutcome = AudioFileDeleter.DeleteUnderTree(this, tree, pendingTree);
            if (treeOutcome == AudioDeleteOutcome.Deleted)
            {
                AfterTrackDeleted(pendingTree!);
                return;
            }
            ShowToast(I18n.DeleteFailed());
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
            TakeFolderPermission(uri);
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

}
