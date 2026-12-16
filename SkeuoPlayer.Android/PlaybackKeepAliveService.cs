using System;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Android;

[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
public sealed class PlaybackKeepAliveService : Service
{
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
    private static byte[]? _cover;
    private static byte[]? _cachedCoverRef;
    private static Bitmap? _cachedCoverBmp;

    private PowerManager.WakeLock? _wakeLock;

    public static void StartKeepAlive(Context? ctx)
    {

        if (_instance != null) return;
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
        if (ctx == null) return;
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
        _cover = cover;

        PlaybackMediaSession.Ensure(global::Android.App.Application.Context);
        PlaybackMediaSession.UpdateMetadata(_title, _artist, _album, _durationMs, _cover);
        _instance?.RefreshNotification();
    }

    public static void SetPlaying(Context? ctx, bool playing, long positionMs)
    {
        _playing = playing;
        PlaybackMediaSession.UpdateState(playing, positionMs);

        if (_instance == null)
        {
            if (playing) StartKeepAlive(ctx);
            return;
        }

        _instance.ApplyPlayState();
        _instance.RefreshNotification();
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent == null)
        {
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
            CreateChannel();
            StartForeground(NotificationId, BuildNotification());
            ApplyPlayState();
        }
        catch
        {

        }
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
        ReleaseWakeLock();
        if (_instance == this) _instance = null;
        try { StopForeground(true); } catch { }
        base.OnDestroy();
    }

    private static Bitmap? CoverBitmap(byte[]? cover)
    {
        if (cover == null || cover.Length == 0) return null;
        if (ReferenceEquals(_cachedCoverRef, cover) && _cachedCoverBmp != null && !_cachedCoverBmp.IsRecycled)
            return _cachedCoverBmp;

        var decoded = PlaybackMediaSession.DecodeCoverBitmap(cover);
        _cachedCoverRef = cover;
        _cachedCoverBmp = decoded;
        return decoded;
    }

    private void ApplyPlayState()
    {
        if (_playing) AcquireWakeLock();
        else ReleaseWakeLock();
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

        var large = CoverBitmap(_cover);
        if (large != null) builder.SetLargeIcon(large);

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

    private void AcquireWakeLock()
    {
        if (_wakeLock?.IsHeld == true) return;
        try
        {
            var power = GetSystemService(PowerService) as PowerManager;
            if (power == null) return;
            _wakeLock ??= power.NewWakeLock(WakeLockFlags.Partial, "SkeuoPlayer:Playback");
            if (_wakeLock == null) return;
            _wakeLock.SetReferenceCounted(false);
            _wakeLock.Acquire();
        }
        catch
        {
            _wakeLock = null;
        }
    }

    private void ReleaseWakeLock()
    {
        try
        {
            if (_wakeLock?.IsHeld == true) _wakeLock.Release();
        }
        catch { }
        finally
        {
            try { _wakeLock?.Dispose(); } catch { }
            _wakeLock = null;
        }
    }
}
