using System;
using System.Collections.Generic;
using System.Threading;
using Android.Content;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Android;
internal static class PlaybackHost
{
    private static PlaybackController? _controller;
    private static AndroidAudioPlayer? _player;
    private static bool _resumeOnFocus;
    public static readonly List<TrackInfo> Tracks = new List<TrackInfo>();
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
        try
        {
            var s = AppSettings.Load();
            ListeningStore.Initialize(appCtx.FilesDir?.AbsolutePath, s.RecentLimit, s.GuessLimit, s.Incognito);
        }
        catch { }
        StorageEventReceiver.Register(appCtx);
        MusicInfoProvider.RegisterObserver(appCtx);
        MusicInfoProvider.CallSyncMediaStoreAudio(appCtx);
        _player = new AndroidAudioPlayer(appCtx);
        var controller = new PlaybackController(
            Tracks,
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
    private static global::Android.OS.Handler? _mainHandler;
    private static global::Android.OS.Handler MainHandler =>
        _mainHandler ??= new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
    private static void RunOnMain(Action action)
    {
        try
        {
            if (global::Android.OS.Looper.MyLooper() == global::Android.OS.Looper.MainLooper)
            {
                action();
                return;
            }
            MainHandler.Post(action);
        }
        catch { }
    }
    private static void HookAudioFocus(PlaybackController controller, AndroidAudioPlayer player)
    {
        player.FocusLostPermanent += () => RunOnMain(() =>
        {
            _resumeOnFocus = false;
            try { if (controller.IsPlaying) controller.TogglePlayPause(); } catch { }
        });
        player.FocusLostTransient += () => RunOnMain(() =>
        {
            if (!controller.IsPlaying) return;
            _resumeOnFocus = true;
            try { controller.TogglePlayPause(); } catch { }
        });
        player.HeadphonesUnplugged += () => RunOnMain(() =>
        {
            _resumeOnFocus = false;
            if (!controller.IsPlaying) return;
            try { controller.TogglePlayPause(); } catch { }
        });
        player.FocusGained += () => RunOnMain(() =>
        {
            if (!_resumeOnFocus) return;
            _resumeOnFocus = false;
            if (!controller.IsPaused) return;
            try { controller.TogglePlayPause(); } catch { }
        });
    }
    private const long SessionSyncIntervalMs = 300;
    private const long StatePersistIntervalMs = 2500;
    private static long _lastStateSaveMs;
    private static long _lastSessionSyncMs;
    private static int _sessionEpoch;
    private static TrackInfo? _currentTrack;
    private static string? _listenPath;
    private static long _listenSegmentStartMs;
    private static bool _listenCounting;
    private static long _lastListenFlushMs;
    private static void EndListenSegment()
    {
        if (!_listenCounting) return;
        FlushListenSegment();
        _listenCounting = false;
        _listenPath = null;
    }
    private static void FlushListenSegment()
    {
        if (!_listenCounting || string.IsNullOrEmpty(_listenPath)) return;
        long now = global::Android.OS.SystemClock.ElapsedRealtime();
        long delta = now - _listenSegmentStartMs;
        _listenSegmentStartMs = now;
        if (delta <= 0) return;
        if (delta > 600000) delta = 600000;
        try { ListeningStore.AddPlayTime(_listenPath, delta); } catch { }
    }
    private static void BeginListenSegment()
    {
        var track = _currentTrack;
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath))
        {
            EndListenSegment();
            return;
        }
        if (_listenCounting && string.Equals(_listenPath, track.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            FlushListenSegment();
            return;
        }
        EndListenSegment();
        _listenPath = track.FilePath;
        _listenSegmentStartMs = global::Android.OS.SystemClock.ElapsedRealtime();
        _lastListenFlushMs = _listenSegmentStartMs;
        _listenCounting = true;
        try { ListeningStore.RecordTrackStart(_listenPath); } catch { }
    }
    public static void ResetListenSegmentClock()
    {
        RunOnMain(() =>
        {
            if (!_listenCounting) return;
            _listenSegmentStartMs = global::Android.OS.SystemClock.ElapsedRealtime();
            _lastListenFlushMs = _listenSegmentStartMs;
        });
    }
    private static void MaybeFlushListenSegment()
    {
        if (!_listenCounting) return;
        long now = global::Android.OS.SystemClock.ElapsedRealtime();
        if (now - _lastListenFlushMs < 5000) return;
        _lastListenFlushMs = now;
        FlushListenSegment();
    }
    private static int _nowPlayingGen;
    private static int _lastPlayState = -1;
    private static long _lastPlayStateAtMs;
    private static void HookSystemSurface(PlaybackController controller)
    {
        controller.TrackChanged += track =>
        {
            int gen = System.Threading.Interlocked.Increment(ref _nowPlayingGen);
            RunOnMain(() =>
            {
                EndListenSegment();
                _currentTrack = track;
                PersistState();
                try { Widgets.StageWidgets.RequestUpdate(150); } catch { }
                var target = track;
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    try { await System.Threading.Tasks.Task.Delay(120); } catch { }
                    if (gen != System.Threading.Volatile.Read(ref _nowPlayingGen)) return;
                    RunOnMain(() =>
                    {
                        if (gen != System.Threading.Volatile.Read(ref _nowPlayingGen)) return;
                        try
                        {
                            long duration = controller.TotalDurationMs > 0 ? controller.TotalDurationMs : target.DurationMs;
                            PlaybackKeepAliveService.UpdateNowPlaying(
                                target.DisplayTitle, target.DisplayArtist, target.Album, duration, target.CoverBytes);
                        }
                        catch { }
                    });
                });
            });
        };
        controller.PlayStateChanged += playing =>
        {
            RunOnMain(() =>
            {
                var ctx = global::Android.App.Application.Context;
                long now = global::Android.OS.SystemClock.ElapsedRealtime();
                bool changed = _lastPlayState < 0 || (_lastPlayState == 1) != playing;
                bool due = now - _lastPlayStateAtMs >= 300;
                if (!changed && !due)
                {
                    if (!playing) EndListenSegment();
                    PersistState();
                    try { Widgets.StageWidgets.RequestUpdate(150); } catch { }
                    return;
                }
                if (!changed)
                {
                    if (!playing) EndListenSegment();
                    PersistState();
                    try { Widgets.StageWidgets.RequestUpdate(150); } catch { }
                    return;
                }
                _lastPlayState = playing ? 1 : 0;
                _lastPlayStateAtMs = now;
                try
                {
                    if (playing) PlaybackKeepAliveService.StartKeepAlive(ctx);
                    PlaybackKeepAliveService.SetPlaying(ctx, playing, controller.GetCurrentPositionMs());
                }
                catch { }
                if (playing) BeginListenSegment();
                else EndListenSegment();
                PersistState();
                try { Widgets.StageWidgets.RequestUpdate(150); } catch { }
            });
        };
        controller.ProgressChanged += (pos, _) =>
        {
            long now = global::Android.OS.SystemClock.ElapsedRealtime();
            long last = Interlocked.Read(ref _lastSessionSyncMs);
            if (now - last < SessionSyncIntervalMs) return;
            if (Interlocked.CompareExchange(ref _lastSessionSyncMs, now, last) != last) return;
            int epoch = Volatile.Read(ref _sessionEpoch);
            RunOnMain(() =>
            {
                if (epoch != Volatile.Read(ref _sessionEpoch)) return;
                if (controller.IsPlaying) MaybeFlushListenSegment();
                try { PlaybackMediaSession.UpdateState(controller.IsPlaying, pos); } catch { }
                long stamp = global::Android.OS.SystemClock.ElapsedRealtime();
                if (stamp - _lastStateSaveMs >= StatePersistIntervalMs)
                {
                    _lastStateSaveMs = stamp;
                    PersistState();
                }
                try { Widgets.StageWidgets.RequestProgress(); } catch { }
            });
        };
    }
    internal static void NotifySeekRequested(long targetMs)
    {
        Interlocked.Increment(ref _sessionEpoch);
        Interlocked.Exchange(ref _lastSessionSyncMs, global::Android.OS.SystemClock.ElapsedRealtime());
        RunOnMain(() =>
        {
            try { PlaybackMediaSession.UpdateStateImmediate(targetMs); } catch { }
        });
    }
    internal static void NotifySeekCommitted(bool playing, long positionMs)
    {
        Interlocked.Increment(ref _sessionEpoch);
        Interlocked.Exchange(ref _lastSessionSyncMs, global::Android.OS.SystemClock.ElapsedRealtime());
        RunOnMain(() =>
        {
            try { PlaybackMediaSession.UpdateState(playing, positionMs); } catch { }
        });
    }
    public static bool RequestSeek(long targetMs)
    {
        var c = _controller;
        if (c == null) return false;
        long target = Math.Max(0, targetMs);
        NotifySeekRequested(target);
        bool applied = false;
        try { applied = c.SeekTo(target); } catch { }
        NotifySeekCommitted(c.IsPlaying, applied ? target : c.GetCurrentPositionMs());
        return applied;
    }
    private static AppSettings? _settingsCache;
    internal static AppSettings ResolveSettings()
    {
        var live = MainActivity.Current?.Settings;
        if (live != null) return live;
        var cached = _settingsCache;
        if (cached == null)
        {
            cached = AppSettings.Load();
            _settingsCache = cached;
        }
        return cached;
    }
    public static void PersistState()
    {
        if (global::Android.OS.Looper.MyLooper() != global::Android.OS.Looper.MainLooper)
        {
            RunOnMain(PersistState);
            return;
        }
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
            var s = ResolveSettings();
            s.LastTrackPath = track.FilePath;
            s.LastPositionMs = Math.Max(0, c.GetCurrentPositionMs());
            s.LastWasPlaying = c.IsPlaying;
            System.Threading.Tasks.Task.Run(() => { try { s.Save(); } catch { } });
        }
        catch { }
    }
    private static global::Android.OS.Handler? _sleepHandler;
    private static Action? _sleepTickAction;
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
        EnsureSleepHandler();
        _sleepHandler?.RemoveCallbacks(_sleepTickAction);
        _sleepHandler?.PostDelayed(_sleepTickAction!, 500);
        SleepStateChanged?.Invoke();
    }
    public static void StopSleepTimer()
    {
        _sleepActive = false;
        _lastSleepNotifySec = -1;
        _sleepHandler?.RemoveCallbacks(_sleepTickAction);
        SleepStateChanged?.Invoke();
    }
    private static void EnsureSleepHandler()
    {
        if (_sleepHandler != null) return;
        _sleepTickAction = OnSleepTick;
        _sleepHandler = new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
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
            _sleepHandler?.PostDelayed(_sleepTickAction!, 500);
            return;
        }
        _sleepActive = false;
        _lastSleepNotifySec = -1;
        _sleepHandler?.RemoveCallbacks(_sleepTickAction);
        try { if (_controller?.IsPlaying == true) _controller.TogglePlayPause(); } catch { }
        PersistState();
        SleepStateChanged?.Invoke();
    }
    internal static void ShutdownPlaybackOnly()
    {
        System.Threading.Interlocked.Increment(ref _nowPlayingGen);
        EndListenSegment();
        try { ListeningStore.FlushToDisk(); } catch { }
        PersistState();
        StopSleepTimer();
        _resumeOnFocus = false;
        _currentTrack = null;
        _lastPlayState = -1;
        _lastPlayStateAtMs = 0;
        _settingsCache = null;
        Interlocked.Increment(ref _sessionEpoch);
        Interlocked.Exchange(ref _lastSessionSyncMs, 0);
        _lastStateSaveMs = 0;
        try { PlaybackControlDispatcher.CancelPendingSeek(); } catch { }
        StorageEventReceiver.Unregister(global::Android.App.Application.Context);
        MusicInfoProvider.UnregisterObserver();
        try { PlaybackMediaSession.Release(); } catch { }
        try { _controller?.Dispose(); } catch { }
        _controller = null;
        _player = null;
        try { Widgets.StageWidgets.RequestUpdate(0); } catch { }
    }
}
