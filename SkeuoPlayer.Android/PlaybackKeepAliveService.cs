using System;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Android;

[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
public sealed class PlaybackKeepAliveService : Service
{
    public sealed class LocalBinder : Binder
    {
        private readonly PlaybackKeepAliveService _service;
        public LocalBinder(PlaybackKeepAliveService service) => _service = service;
        public PlaybackKeepAliveService Service => _service;
        public PlaybackController? Controller => _service.Controller;
    }

    private readonly LocalBinder _binder;
    private bool _foreground;
    private PowerManager.WakeLock? _wakeLock;
    private PowerManager.WakeLock? _timedWakeLock;
    private global::Android.OS.Handler? _handler;
    private Action? _backgroundAction;
    private Action? _shutdownAction;
    private Action? _dismissAction;
    private const int BackgroundDelayMs = 2000;
    private const int ShutdownDelayMs = 10000;
    private const long ExtendWakeLockMs = 5000;
    private const int NotificationDismissMs = 1800000;

    public PlaybackController? Controller => PlaybackHost.Controller;

    public PlaybackKeepAliveService()
    {
        _binder = new LocalBinder(this);
    }
    private const string ChannelId = "skeuo_playback";
    private const int NotificationId = 0x5CE0;

    public const string ActionPrev = "skeuo.player.PREV";
    public const string ActionNext = "skeuo.player.NEXT";
    public const string ActionToggle = "skeuo.player.TOGGLE";
    public const string ActionPlay = "skeuo.player.PLAY";
    public const string ActionPause = "skeuo.player.PAUSE";
    public const string ActionStop = "skeuo.player.STOP";
    public const string ActionSeek = "skeuo.player.SEEK";
    public const string ActionRepeatMode = "skeuo.player.REPEAT";
    public const string ActionShuffleMode = "skeuo.player.SHUFFLE";
    public const string ActionSetMode = "skeuo.player.SET_MODE";
    public const string ExtraModeValue = "skeuo.player.MODE_VALUE";
    public const string ExtraSeekMs = "skeuo.player.SEEK_MS";

    private static PlaybackKeepAliveService? _instance;
    private static bool _playing;
    private static string _title = string.Empty;
    private static string _artist = string.Empty;
    private static string _album = string.Empty;
    private static long _durationMs;

    public static void StartKeepAlive(Context? ctx)
    {
        if (_instance?._foreground == true) return;
        if (ctx == null) return;
        try
        {
            var intent = new Intent(ctx, typeof(PlaybackKeepAliveService));
            if (Build.VERSION.SdkInt >= BuildVersionCodes.O) ctx.StartForegroundService(intent);
            else ctx.StartService(intent);
        }
        catch
        {

        }
    }

    public static void StopKeepAlive(Context? ctx)
    {
        _playing = false;
        if (_instance != null) _instance._foreground = false;
        if (ctx == null) return;
        try { ctx.StopService(new Intent(ctx, typeof(PlaybackKeepAliveService))); }
        catch { }
    }

    public static void StopPlaybackService(Context? ctx)
    {
        _playing = false;
        var inst = _instance;
        if (inst != null)
        {
            inst._foreground = false;
            try
            {
                inst._handler?.RemoveCallbacks(inst._backgroundAction);
                inst._handler?.RemoveCallbacks(inst._shutdownAction);
                inst._handler?.RemoveCallbacks(inst._dismissAction);
                inst.ReleaseWakeLocks();
                inst.StopForeground(true);
                var manager = inst.GetSystemService(NotificationService) as NotificationManager;
                manager?.Cancel(NotificationId);
            }
            catch { }
        }
        try { PlaybackMediaSession.Release(); } catch { }
        if (ctx == null)
        {
            try { inst?.StopSelf(); } catch { }
            return;
        }
        try { ctx.StopService(new Intent(ctx, typeof(PlaybackKeepAliveService))); }
        catch { }
    }

    public static void UpdateNowPlaying(string? title, string? artist, string? album,
                                        long durationMs, byte[]? cover)
    {
        _title = title ?? string.Empty;
        _artist = artist ?? string.Empty;
        _album = album ?? string.Empty;
        _durationMs = durationMs;

        PlaybackMediaSession.Ensure(global::Android.App.Application.Context);
        PlaybackMediaSession.UpdateMetadata(_title, _artist, _album, _durationMs, cover);
        if (_instance?._foreground == true) _instance.RefreshNotification();
    }

    internal static void RefreshNotificationIfActive()
    {
        if (_instance?._foreground == true)
        {
            try { _instance.RefreshNotification(); } catch { }
        }
    }

    public static void SetPlaying(Context? ctx, bool playing, long positionMs)
    {
        _playing = playing;
        PlaybackMediaSession.UpdateState(playing, positionMs);

        if (playing) StartKeepAlive(ctx);
        if (_instance == null) return;
        if (_instance._foreground) _instance.RefreshNotification();
        if (!playing) _instance.ScheduleBackgroundTransition();
    }

    public override void OnCreate()
    {
        base.OnCreate();
        _instance = this;
        _handler = new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
        _backgroundAction = OnBackgroundTransition;
        _shutdownAction = OnShutdownCheck;
        _dismissAction = OnNotificationDismiss;
        try
        {
            var pm = GetSystemService(PowerService) as PowerManager;
            if (pm != null)
            {
                _wakeLock = pm.NewWakeLock(WakeLockFlags.Partial, "SkeuoPlayer:playback");
                _wakeLock?.SetReferenceCounted(false);
                _timedWakeLock = pm.NewWakeLock(WakeLockFlags.Partial, "SkeuoPlayer:timed");
                _timedWakeLock?.SetReferenceCounted(false);
            }
        }
        catch { }
        try
        {
            if (string.IsNullOrWhiteSpace(AppSettings.SettingsDirectory))
                AppSettings.SettingsDirectory = FilesDir?.AbsolutePath;
            var settings = AppSettings.Load();
            var controller = PlaybackHost.Ensure(this, settings.Mode);
            controller.Volume = settings.Volume;
        }
        catch { }
    }

    public override IBinder? OnBind(Intent? intent) => _binder;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent == null)
        {
            if (_playing)
            {
                EnsureForeground();
                return StartCommandResult.Sticky;
            }
            StopSelf();
            return StartCommandResult.NotSticky;
        }

        string? action = intent.Action;
        bool control = !string.IsNullOrEmpty(action) && IsControlAction(action);

        _instance = this;
        EnsureForeground();

        if (control)
        {
            PlaybackControlDispatcher.Post(intent, this);
        }

        return StartCommandResult.Sticky;
    }

    private void EnsureForeground()
    {
        try
        {
            _handler?.RemoveCallbacks(_backgroundAction);
            _handler?.RemoveCallbacks(_shutdownAction);
            _handler?.RemoveCallbacks(_dismissAction);
            CreateChannel();
            var notification = BuildNotification();
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
                StartForeground(NotificationId, notification, ForegroundService.TypeMediaPlayback);
            else
                StartForeground(NotificationId, notification);
            _foreground = true;
            try
            {
                if (_wakeLock != null && !_wakeLock.IsHeld) _wakeLock.Acquire();
            }
            catch { }
        }
        catch
        {

        }
    }

    private void ScheduleBackgroundTransition()
    {
        try
        {
            _handler?.RemoveCallbacks(_backgroundAction);
            _handler?.PostDelayed(_backgroundAction!, BackgroundDelayMs);
        }
        catch { }
    }

    private void OnBackgroundTransition()
    {
        if (_playing || !_foreground) return;
        bool wasHeld = false;
        try
        {
            StopForeground(false);
            _foreground = false;
        }
        catch { }
        try
        {
            if (_wakeLock != null && _wakeLock.IsHeld)
            {
                wasHeld = true;
                _wakeLock.Release();
            }
        }
        catch { }
        if (wasHeld)
        {
            try
            {
                if (_timedWakeLock != null && !_timedWakeLock.IsHeld)
                    _timedWakeLock.Acquire(ExtendWakeLockMs);
            }
            catch { }
        }
        try
        {
            _handler?.RemoveCallbacks(_dismissAction);
            _handler?.PostDelayed(_dismissAction!, NotificationDismissMs);
        }
        catch { }
        try
        {
            _handler?.RemoveCallbacks(_shutdownAction);
            _handler?.PostDelayed(_shutdownAction!, ShutdownDelayMs);
        }
        catch { }
    }

    private void OnShutdownCheck()
    {
        if (_playing || _foreground) return;
        try { StopSelf(); } catch { }
    }

    private void OnNotificationDismiss()
    {
        if (_playing || _foreground) return;
        try
        {
            var manager = GetSystemService(NotificationService) as NotificationManager;
            manager?.Cancel(NotificationId);
        }
        catch { }
    }

    private void ReleaseWakeLocks()
    {
        try
        {
            if (_wakeLock != null && _wakeLock.IsHeld) _wakeLock.Release();
        }
        catch { }
        try
        {
            if (_timedWakeLock != null && _timedWakeLock.IsHeld) _timedWakeLock.Release();
        }
        catch { }
    }

    private static bool IsControlAction(string action)
    {
        switch (action)
        {
            case ActionPrev:
            case ActionNext:
            case ActionToggle:
            case ActionPlay:
            case ActionPause:
            case ActionStop:
            case ActionSeek:
            case ActionRepeatMode:
            case ActionShuffleMode:
            case ActionSetMode:
                return true;
            default:
                return false;
        }
    }

    public override void OnTaskRemoved(Intent? rootIntent)
    {
        try { PlaybackHost.Shutdown(this); } catch { }
        base.OnTaskRemoved(rootIntent);
    }

    public override void OnDestroy()
    {
        if (_instance == this) _instance = null;
        _foreground = false;
        try
        {
            _handler?.RemoveCallbacks(_backgroundAction);
            _handler?.RemoveCallbacks(_shutdownAction);
            _handler?.RemoveCallbacks(_dismissAction);
        }
        catch { }
        ReleaseWakeLocks();
        try { StopForeground(true); } catch { }
        try { PlaybackHost.ShutdownPlaybackOnly(); } catch { }
        _title = string.Empty;
        _artist = string.Empty;
        _album = string.Empty;
        _durationMs = 0;
        base.OnDestroy();
    }

    private void RefreshNotification()
    {
        try
        {
            var manager = GetSystemService(NotificationService) as NotificationManager;
            manager?.Notify(NotificationId, BuildNotification());
        }
        catch { }
    }

    private void CreateChannel()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O) return;
        var manager = GetSystemService(NotificationService) as NotificationManager;
        if (manager == null) return;

        var channel = new NotificationChannel(ChannelId, I18n.NotificationChannelName(), NotificationImportance.Low)
        {
            Description = I18n.NotificationChannelDesc()
        };
        manager.CreateNotificationChannel(channel);
    }

    private Notification BuildNotification()
    {
        var builder = Build.VERSION.SdkInt >= BuildVersionCodes.O
            ? new Notification.Builder(this, ChannelId)
            : new Notification.Builder(this);

        string title = string.IsNullOrWhiteSpace(_title) ? "Skeuo Player" : _title;
        string text = string.IsNullOrWhiteSpace(_artist)
            ? (_playing ? I18n.NotificationPlaying() : I18n.NotPlaying())
            : _artist;

        builder.SetContentTitle(title)
               .SetContentText(text)
               .SetSmallIcon(Resource.Drawable.ic_stat_player)
               .SetOngoing(_playing)
               .SetOnlyAlertOnce(true);

        var large = PlaybackMediaSession.CurrentArt;
        if (large != null && !large.IsRecycled) builder.SetLargeIcon(large);

        builder.AddAction(global::Android.Resource.Drawable.IcMediaPrevious,
            I18n.ActionPrev(), BuildActionPendingIntent(ActionPrev, 1));
        builder.AddAction(_playing
                ? global::Android.Resource.Drawable.IcMediaPause
                : global::Android.Resource.Drawable.IcMediaPlay,
            _playing ? I18n.ActionPause() : I18n.ActionPlay(),
            BuildActionPendingIntent(ActionToggle, 2));
        builder.AddAction(global::Android.Resource.Drawable.IcMediaNext,
            I18n.ActionNext(), BuildActionPendingIntent(ActionNext, 3));

        builder.AddAction(Resource.Drawable.ic_repeat,
            I18n.ModeCycleAction(), BuildActionPendingIntent(ActionRepeatMode, 4));

        builder.AddAction(Resource.Drawable.ic_stop,
            I18n.ActionStop(), BuildActionPendingIntent(ActionStop, 5));

        try
        {
            var launch = PackageManager?.GetLaunchIntentForPackage(PackageName ?? string.Empty);
            if (launch != null)
            {
                launch.AddFlags(ActivityFlags.SingleTop);
                var pending = PendingIntent.GetActivity(this, 0, launch,
                    PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
                if (pending != null) builder.SetContentIntent(pending);
            }
        }
        catch { }

        var token = PlaybackMediaSession.Token;
        if (token != null)
        {
            try
            {
                var style = new Notification.MediaStyle();
                style.SetMediaSession(token);

        style.SetShowActionsInCompactView(new[] { 0, 1, 2 });
                builder.SetStyle(style);
            }
            catch { }
        }

        return builder.Build();
    }

    private PendingIntent BuildActionPendingIntent(string action, int requestCode)
    {
        var intent = new Intent(this, typeof(PlaybackKeepAliveService));
        intent.SetAction(action);
        return PendingIntent.GetService(this, requestCode, intent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
    }

}
