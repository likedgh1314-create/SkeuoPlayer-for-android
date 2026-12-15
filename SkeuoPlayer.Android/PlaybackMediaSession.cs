using System;
using Android.Content;
using Android.Graphics;
using Android.Media;
using Android.Media.Session;
using Android.OS;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Android;

internal static class PlaybackMediaSession
{

    private const long ActStop = 1L;
    private const long ActPause = 2L;
    private const long ActPlay = 4L;
    private const long ActSkipForward = 16L;
    private const long ActSkipBackward = 32L;
    private const long ActSetRepeatMode = 64L;
    private const long ActSeekTo = 256L;
    private const long ActPlayPause = 512L;
    private const long ActSetShuffleMode = 16384L;

    private const long AllActions = ActStop | ActPause | ActPlay | ActSkipForward
                                     | ActSkipBackward | ActSeekTo | ActPlayPause
                                     | ActSetRepeatMode | ActSetShuffleMode;

    private const string CommandSetRepeatMode = "android.media.session.action.SET_REPEAT_MODE";
    private const string CommandSetShuffleMode = "android.media.session.action.SET_SHUFFLE_MODE";
    private const string ExtraRepeatMode = "android.media.session.extra.REPEAT_MODE";
    private const string ExtraShuffleMode = "android.media.session.extra.SHUFFLE_MODE";

    private static MediaSession? _session;
    private static SessionCallback? _callback;

    public static PlayMode Mode { get; set; } = PlayMode.RepeatAll;

    public static MediaSession.Token? Token => _session?.SessionToken;

    public static void Ensure(Context? ctx)
    {
        if (_session != null || ctx == null) return;
        try
        {
            _callback = new SessionCallback();
            _session = new MediaSession(ctx, "SkeuoPlayer");

            _session.SetFlags(MediaSessionFlags.HandlesMediaButtons | MediaSessionFlags.HandlesTransportControls);

            try
            {
                var attrs = new AudioAttributes.Builder()
                    .SetUsage(AudioUsageKind.Media)
                    .SetContentType(AudioContentType.Music)
                    .Build();
                _session.SetPlaybackToLocal(attrs);
            }
            catch { }

            _session.SetCallback(_callback);
            _session.Active = true;
        }
        catch
        {

            _session = null;
        }
    }

    public static void UpdateMetadata(string? title, string? artist, string? album,
                                      long durationMs, byte[]? coverBytes)
    {
        if (_session == null) return;
        try
        {
            var builder = new MediaMetadata.Builder();
            builder.PutString(MediaMetadata.MetadataKeyTitle, title ?? string.Empty);
            builder.PutString(MediaMetadata.MetadataKeyArtist, artist ?? string.Empty);
            builder.PutString(MediaMetadata.MetadataKeyAlbum, album ?? string.Empty);
            builder.PutLong(MediaMetadata.MetadataKeyDuration, Math.Max(0, durationMs));

            var art = DecodeCoverBitmap(coverBytes);
            if (art != null) builder.PutBitmap(MediaMetadata.MetadataKeyAlbumArt, art);

            _session.SetMetadata(builder.Build());
        }
        catch
        {

        }
    }

    public static void UpdateState(bool playing, long positionMs)
    {
        if (_session == null) return;
        try
        {
            var builder = new PlaybackState.Builder();
            builder.SetActions(AllActions);
            builder.SetState(
                playing ? PlaybackStateCode.Playing : PlaybackStateCode.Paused,
                Math.Max(0, positionMs),
                playing ? 1f : 0f);

            InvokeIfPresent(builder, "SetRepeatMode", (int)ToPlatformRepeatMode(Mode));
            InvokeIfPresent(builder, "SetShuffleMode",
                Mode == PlayMode.Shuffle ? 2  : 0 );

            _session.SetPlaybackState(builder.Build());
        }
        catch
        {

        }
    }

    private static int ToPlatformRepeatMode(PlayMode mode)
    {
        switch (mode)
        {
            case PlayMode.RepeatOne: return 1;
            case PlayMode.Shuffle: return 1;
            default: return 2;
        }
    }

    private static void InvokeIfPresent(object target, string methodName, int value)
    {
        try
        {
            foreach (var mi in target.GetType().GetMethods())
            {
                if (!string.Equals(mi.Name, methodName, StringComparison.Ordinal)) continue;
                var ps = mi.GetParameters();
                if (ps.Length != 1) continue;

                var pt = ps[0].ParameterType;
                object arg;
                if (pt == typeof(int)) arg = value;
                else if (pt.IsEnum) arg = Enum.ToObject(pt, value);
                else continue;

                mi.Invoke(target, new[] { arg });
                return;
            }
        }
        catch
        {

        }
    }

    public static void Release()
    {
        try
        {
            if (_session != null)
            {
                _session.Active = false;
                _session.SetCallback(null!);
                _session.Release();
            }
        }
        catch { }
        finally
        {
            _session = null;
            _callback = null;
        }
    }

    internal static Bitmap? DecodeCoverBitmap(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0) return null;
        try
        {
            var opts = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, opts);
            int w = opts.OutWidth;
            int h = opts.OutHeight;
            if (w <= 0 || h <= 0) return null;

            int sample = 1;
            while (w / (sample * 2) >= 512 && h / (sample * 2) >= 512) sample *= 2;

            var real = new BitmapFactory.Options { InSampleSize = sample };
            return BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, real);
        }
        catch
        {
            return null;
        }
    }

    private sealed class SessionCallback : MediaSession.Callback
    {
        public override void OnPlay() => Send(PlaybackKeepAliveService.ActionPlay);

        public override void OnPause() => Send(PlaybackKeepAliveService.ActionPause);

        public override void OnSkipToNext() => Send(PlaybackKeepAliveService.ActionNext);

        public override void OnSkipToPrevious() => Send(PlaybackKeepAliveService.ActionPrev);

        public override void OnStop() => Send(PlaybackKeepAliveService.ActionStop);

        public override void OnSeekTo(long pos)
        {
            try
            {
                var intent = new Intent(PlaybackKeepAliveService.ActionSeek);
                intent.PutExtra(PlaybackKeepAliveService.ExtraSeekMs, pos);
                PlaybackControlDispatcher.Post(intent, global::Android.App.Application.Context);
            }
            catch { }
        }

        public override void OnCommand(string? command, Bundle? args, ResultReceiver? cb)
        {
            try
            {
                if (string.Equals(command, CommandSetRepeatMode, StringComparison.Ordinal))
                {
                    int repeat = args?.GetInt(ExtraRepeatMode, 2) ?? 2;
                    int shuffle = Mode == PlayMode.Shuffle ? 2 : 0;
                    SendSetMode(repeat, shuffle);
                    return;
                }
                if (string.Equals(command, CommandSetShuffleMode, StringComparison.Ordinal))
                {
                    int shuffle = args?.GetInt(ExtraShuffleMode, 0) ?? 0;
                    int repeat = (int)ToPlatformRepeatMode(Mode);
                    SendSetMode(repeat, shuffle);
                    return;
                }
            }
            catch { }

            base.OnCommand(command, args, cb);
        }

        private static void SendSetMode(int repeat, int shuffle)
        {
            try
            {
                var intent = new Intent(PlaybackKeepAliveService.ActionSetMode);
                intent.PutExtra(PlaybackKeepAliveService.ExtraModeValue, ResolveMode(repeat, shuffle));
                PlaybackControlDispatcher.Post(intent, global::Android.App.Application.Context);
            }
            catch { }
        }

        private static int ResolveMode(int repeat, int shuffle)
        {
            if (shuffle == 2) return (int)PlayMode.Shuffle;
            if (repeat == 1) return (int)PlayMode.RepeatOne;
            return (int)PlayMode.RepeatAll;
        }

        private static void Send(string action)
        {
            try
            {
                PlaybackControlDispatcher.PostAction(action, global::Android.App.Application.Context);
            }
            catch { }
        }
    }
}
