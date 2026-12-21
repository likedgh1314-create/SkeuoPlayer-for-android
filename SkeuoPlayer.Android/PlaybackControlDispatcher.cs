using System;
using Android.Content;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Android;
internal static class PlaybackControlDispatcher
{
    private static global::Android.OS.Handler? _handler;
    private static global::Android.OS.Handler MainHandler =>
        _handler ??= new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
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
        var pending = intent;
        try
        {
            MainHandler.PostDelayed(() =>
            {
                try { Dispatch(pending, ctx); } catch { }
            }, 0);
        }
        catch
        {
            try { Dispatch(pending, ctx); } catch { }
        }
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
                controller.SeekTo(intent.GetLongExtra(PlaybackKeepAliveService.ExtraSeekMs, 0));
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
