using System;
using Android.Content;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Android;
internal static class PlaybackControlDispatcher
{
    private const int SeekCoalesceDelayMs = 100;
    private static global::Android.OS.Handler? _handler;
    private static global::Android.OS.Handler MainHandler =>
        _handler ??= new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
    private static readonly object SeekLock = new object();
    private static Intent? _pendingSeekIntent;
    private static Context? _pendingSeekContext;
    private static readonly Action SeekFlushAction = FlushPendingSeek;
    public static void PostAction(string? action, Context? ctx)
    {
        if (string.IsNullOrEmpty(action)) return;
        var intent = new Intent(action);
        Post(intent, ctx);
    }
    public static void Post(Intent? intent, Context? ctx)
    {
        if (intent == null) return;
        if (string.IsNullOrEmpty(intent.Action)) return;
        if (string.Equals(intent.Action, PlaybackKeepAliveService.ActionSeek, StringComparison.Ordinal))
        {
            PostSeek(intent, ctx);
            return;
        }
        Intent? carriedSeek;
        Context? carriedCtx;
        lock (SeekLock)
        {
            carriedSeek = _pendingSeekIntent;
            carriedCtx = _pendingSeekContext;
            _pendingSeekIntent = null;
            _pendingSeekContext = null;
        }
        var pending = intent;
        try
        {
            MainHandler.PostDelayed(() =>
            {
                try
                {
                    if (carriedSeek != null) Dispatch(carriedSeek, carriedCtx);
                    Dispatch(pending, ctx);
                }
                catch { }
            }, 0);
        }
        catch
        {
            try
            {
                if (carriedSeek != null) Dispatch(carriedSeek, carriedCtx);
                Dispatch(pending, ctx);
            }
            catch { }
        }
    }
    private static void PostSeek(Intent intent, Context? ctx)
    {
        try
        {
            lock (SeekLock)
            {
                _pendingSeekIntent = intent;
                _pendingSeekContext = ctx;
            }
            var handler = MainHandler;
            handler.RemoveCallbacks(SeekFlushAction);
            handler.PostDelayed(SeekFlushAction, SeekCoalesceDelayMs);
        }
        catch
        {
            lock (SeekLock)
            {
                _pendingSeekIntent = null;
                _pendingSeekContext = null;
            }
            try { Dispatch(intent, ctx); } catch { }
        }
    }
    private static void FlushPendingSeek()
    {
        Intent? intent;
        Context? ctx;
        lock (SeekLock)
        {
            intent = _pendingSeekIntent;
            ctx = _pendingSeekContext;
            _pendingSeekIntent = null;
            _pendingSeekContext = null;
        }
        if (intent == null) return;
        try { _handler?.RemoveCallbacks(SeekFlushAction); } catch { }
        Dispatch(intent, ctx);
    }
    public static void CancelPendingSeek()
    {
        try
        {
            lock (SeekLock)
            {
                _pendingSeekIntent = null;
                _pendingSeekContext = null;
            }
            _handler?.RemoveCallbacks(SeekFlushAction);
        }
        catch { }
    }
    public static void Dispatch(Intent? intent, Context? ctx)
    {
        if (intent == null) return;
        string? action = intent.Action;
        if (action == null) return;
        var controller = PlaybackHost.Controller;
        if (controller == null) return;
        switch (action)
        {
            case PlaybackKeepAliveService.ActionPrev:
                controller.Previous();
                break;
            case PlaybackKeepAliveService.ActionNext:
                controller.Next(false);
                break;
            case PlaybackKeepAliveService.ActionToggle:
                controller.TogglePlayPause();
                break;
            case PlaybackKeepAliveService.ActionPlay:
                if (!controller.IsPlaying) controller.TogglePlayPause();
                break;
            case PlaybackKeepAliveService.ActionPause:
                if (controller.IsPlaying) controller.TogglePlayPause();
                break;
            case PlaybackKeepAliveService.ActionStop:
                controller.Stop();
                PlaybackKeepAliveService.StopPlaybackService(ctx);
                break;
            case PlaybackKeepAliveService.ActionSeek:
                long target = intent.GetLongExtra(PlaybackKeepAliveService.ExtraSeekMs, 0);
                if (target < 0) target = 0;
                bool applied = controller.SeekTo(target);
                PlaybackHost.NotifySeekCommitted(controller.IsPlaying,
                    applied ? target : controller.GetCurrentPositionMs());
                break;
            case PlaybackKeepAliveService.ActionRepeatMode:
            case PlaybackKeepAliveService.ActionShuffleMode:
                ApplyMode(controller, controller.CycleMode());
                break;
            case PlaybackKeepAliveService.ActionSetMode:
                int raw = intent.GetIntExtra(PlaybackKeepAliveService.ExtraModeValue, (int)PlayMode.RepeatAll);
                var forced = (PlayMode)raw;
                if (forced != PlayMode.RepeatAll && forced != PlayMode.RepeatOne
                    && forced != PlayMode.Shuffle && forced != PlayMode.StopAfter)
                    forced = PlayMode.RepeatAll;
                ApplyMode(controller, forced);
                break;
        }
    }
    private static void ApplyMode(PlaybackController controller, PlayMode mode)
    {
        controller.Mode = mode;
        PlaybackMediaSession.Mode = mode;
        try { PlaybackMediaSession.UpdateState(controller.IsPlaying, controller.GetCurrentPositionMs()); } catch { }
        var settings = MainActivity.Current?.Settings ?? AppSettings.Load();
        settings.Mode = mode;
        try { settings.Save(); } catch { }
        MainActivity.Current?.ApplyExternalMode(mode);
    }
}