using System;
using System.Collections.Generic;
using System.Threading;
using Android.Content;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Android;

internal static class PlaybackHost
{
    private static PlaybackController? _controller;
    private static AndroidAudioPlayer? _player;
    private static bool _resumeOnFocus;

    public static readonly List<TrackInfo> Tracks = new List<TrackInfo>();

    public static bool Ready => _controller != null;
    public static PlaybackController? Controller => _controller;
    public static AndroidAudioPlayer? Player => _player;

    public static PlaybackController Ensure(Context context, PlayMode mode)
    {
        if (_controller != null && _player != null) return _controller;

        var appCtx = context.ApplicationContext ?? context;
        try
        {
            if (string.IsNullOrWhiteSpace(AppSettings.SettingsDirectory))
                AppSettings.SettingsDirectory = appCtx.FilesDir?.AbsolutePath;
        }
        catch { }

        _player = new AndroidAudioPlayer(appCtx);
        var controller = new PlaybackController(
            Tracks,
            new AudioNormalizer(),
            new MutualAudioEffectCoordinator(),
            _player,
            new CoreTimer())
        {
            Mode = mode
        };

        HookAudioFocus(controller, _player);
        HookSystemSurface(controller);
        _controller = controller;
        return controller;
    }

    private static void HookAudioFocus(PlaybackController controller, AndroidAudioPlayer player)
    {
        player.FocusLostPermanent += () =>
        {
            _resumeOnFocus = false;
            try { controller.Stop(); } catch { }
        };

        player.FocusLostTransient += () =>
        {
            if (!controller.IsPlaying) return;
            _resumeOnFocus = true;
            try { controller.TogglePlayPause(); } catch { }
        };

        player.HeadphonesUnplugged += () =>
        {
            _resumeOnFocus = false;
            if (!controller.IsPlaying) return;
            try { controller.TogglePlayPause(); } catch { }
        };

        player.FocusGained += () =>
        {
            if (!_resumeOnFocus) return;
            _resumeOnFocus = false;
            if (!controller.IsPaused) return;
            try { controller.TogglePlayPause(); } catch { }
        };
    }

    private static long _lastStateSaveMs;
    private static long _lastSessionSyncMs;
    private static TrackInfo? _currentTrack;

    private static void HookSystemSurface(PlaybackController controller)
    {
        controller.TrackChanged += track =>
        {
            _currentTrack = track;
            try
            {
                long duration = controller.TotalDurationMs > 0 ? controller.TotalDurationMs : track.DurationMs;
                PlaybackKeepAliveService.UpdateNowPlaying(
                    track.DisplayTitle, track.DisplayArtist, track.Album, duration, track.CoverBytes);
            }
            catch { }
            PersistState();
        };

        controller.PlayStateChanged += playing =>
        {
            var ctx = global::Android.App.Application.Context;
            try
            {
                if (playing) PlaybackKeepAliveService.StartKeepAlive(ctx);
                PlaybackKeepAliveService.SetPlaying(ctx, playing, controller.GetCurrentPositionMs());
            }
            catch { }
            PersistState();
        };

        controller.ProgressChanged += (pos, _) =>
        {
            long now = global::Android.OS.SystemClock.ElapsedRealtime();
            if (now - _lastSessionSyncMs < 900) return;
            _lastSessionSyncMs = now;
            try { PlaybackMediaSession.UpdateState(controller.IsPlaying, pos); } catch { }

            if (now - _lastStateSaveMs >= 2500)
            {
                _lastStateSaveMs = now;
                PersistState();
            }
        };
    }

    public static void PersistState()
    {
        try
        {
            var c = _controller;
            if (c == null) return;
            var track = _currentTrack;
            if (track == null)
            {
                int idx = c.CurrentIndex;
                if (idx < 0 || idx >= Tracks.Count) return;
                track = Tracks[idx];
            }
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
            var s = MainActivity.Current?.Settings ?? AppSettings.Load();
            s.LastTrackPath = track.FilePath;
            s.LastPositionMs = Math.Max(0, c.GetCurrentPositionMs());
            s.LastWasPlaying = c.IsPlaying;
            s.Save();
        }
        catch { }
    }

    private static Timer? _sleepTimer;
    private static long _sleepDeadlineMs;
    private static bool _sleepActive;
    private static long _lastSleepNotifySec = -1;

    public static event Action? SleepStateChanged;

    public static bool SleepActive => _sleepActive;
    public static long RemainingMs => _sleepActive
        ? Math.Max(0, _sleepDeadlineMs - global::Android.OS.SystemClock.ElapsedRealtime())
        : 0;

    public static void StartSleepTimer(long minutes)
    {
        long clamped = Math.Max(1, Math.Min(600, minutes));
        _sleepDeadlineMs = global::Android.OS.SystemClock.ElapsedRealtime() + clamped * 60000L;
        _sleepActive = true;
        _lastSleepNotifySec = -1;
        if (_sleepTimer == null)
            _sleepTimer = new Timer(_ => OnSleepTick(), null, 500, 500);
        else
            _sleepTimer.Change(500, 500);
        SleepStateChanged?.Invoke();
    }

    public static void StopSleepTimer()
    {
        _sleepActive = false;
        _lastSleepNotifySec = -1;
        if (_sleepTimer != null)
            _sleepTimer.Change(Timeout.Infinite, Timeout.Infinite);
        SleepStateChanged?.Invoke();
    }

    private static void OnSleepTick()
    {
        if (!_sleepActive) return;
        long remaining = RemainingMs;
        if (remaining > 0)
        {
            long sec = remaining / 1000;
            if (sec != _lastSleepNotifySec)
            {
                _lastSleepNotifySec = sec;
                SleepStateChanged?.Invoke();
            }
            return;
        }

        _sleepActive = false;
        _lastSleepNotifySec = -1;
        if (_sleepTimer != null)
            _sleepTimer.Change(Timeout.Infinite, Timeout.Infinite);
        try { if (_controller?.IsPlaying == true) _controller.TogglePlayPause(); } catch { }
        PersistState();
        SleepStateChanged?.Invoke();
    }

    public static void Shutdown(Context? ctx)
    {
        PersistState();
        StopSleepTimer();
        _resumeOnFocus = false;
        _currentTrack = null;
        try { PlaybackKeepAliveService.StopKeepAlive(ctx); } catch { }
        try { PlaybackMediaSession.Release(); } catch { }
        try { _controller?.Dispose(); } catch { }
        _controller = null;
        _player = null;
    }
}
