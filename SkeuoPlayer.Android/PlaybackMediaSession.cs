using System;
using System.Threading;
using System.Threading.Tasks;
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
    private static Bitmap? _art;
    private static long _durationMs;
    private static int _lastPlaying;
    private static volatile bool _settersResolved;
    private static readonly object SetterLock = new object();
    private static Action<PlaybackState.Builder, int>? _setRepeatMode;
    private static Action<PlaybackState.Builder, int>? _setShuffleMode;
    private static global::Android.OS.Handler? _mainHandler;
    private static global::Android.OS.Handler MainHandler =>
        _mainHandler ??= new global::Android.OS.Handler(Looper.MainLooper!);
    private static void DisposeArt(Bitmap? art)
    {
        if (art == null) return;
        try { if (!art.IsRecycled) art.Recycle(); } catch { }
    }
    public static PlayMode Mode { get; set; } = PlayMode.RepeatAll;
    public static MediaSession.Token? Token => _session?.SessionToken;
    internal static Bitmap? CurrentArt => _art;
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
    private static int _metadataGeneration;
    public static void UpdateMetadata(string? title, string? artist, string? album,
                                      long durationMs, byte[]? coverBytes)
    {
        if (_session == null) return;
        int gen = Interlocked.Increment(ref _metadataGeneration);
        var oldArt = _art;
        _art = null;
        ApplyMetadata(title, artist, album, durationMs, null);
        DisposeArt(oldArt);
        if (coverBytes == null || coverBytes.Length == 0) return;
        var coverRef = coverBytes;
        var t = title;
        var a = artist;
        var al = album;
        var dur = durationMs;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(70);
                if (gen != Volatile.Read(ref _metadataGeneration)) return;
                var art = DecodeCoverBitmap(coverRef);
                if (art == null) return;
                if (gen != Volatile.Read(ref _metadataGeneration))
                {
                    DisposeArt(art);
                    return;
                }
                MainHandler.Post(() =>
                {
                    if (gen != Volatile.Read(ref _metadataGeneration))
                    {
                        DisposeArt(art);
                        return;
                    }
                    var oldArt = _art;
                    _art = art;
                    ApplyMetadata(t, a, al, dur, art);
                    DisposeArt(oldArt);
                    PlaybackKeepAliveService.RefreshNotificationIfActive();
                });
            }
            catch
            {
            }
        });
    }
    private static void ApplyMetadata(string? title, string? artist, string? album,
                                      long durationMs, Bitmap? art)
    {
        var session = _session;
        if (session == null) return;
        try
        {
            Interlocked.Exchange(ref _durationMs, Math.Max(0, durationMs));
            var builder = new MediaMetadata.Builder();
            builder.PutString(MediaMetadata.MetadataKeyTitle, title ?? string.Empty);
            builder.PutString(MediaMetadata.MetadataKeyArtist, artist ?? string.Empty);
            builder.PutString(MediaMetadata.MetadataKeyAlbum, album ?? string.Empty);
            builder.PutLong(MediaMetadata.MetadataKeyDuration, Math.Max(0, durationMs));
            if (art != null) builder.PutBitmap(MediaMetadata.MetadataKeyAlbumArt, art);
            session.SetMetadata(builder.Build());
        }
        catch
        {
        }
    }
    public static void UpdateState(bool playing, long positionMs)
    {
        var session = _session;
        if (session == null) return;
        try
        {
            Interlocked.Exchange(ref _lastPlaying, playing ? 1 : 0);
            var builder = new PlaybackState.Builder();
            builder.SetActions(AllActions);
            builder.SetState(
                playing ? PlaybackStateCode.Playing : PlaybackStateCode.Paused,
                ClampPosition(positionMs),
                playing ? 1f : 0f);
            EnsureSetters();
            _setRepeatMode?.Invoke(builder, (int)ToPlatformRepeatMode(Mode));
            _setShuffleMode?.Invoke(builder, Mode == PlayMode.Shuffle ? 2 : 0);
            session.SetPlaybackState(builder.Build());
        }
        catch
        {
        }
    }
    internal static void UpdateStateImmediate(long positionMs)
    {
        UpdateState(Volatile.Read(ref _lastPlaying) == 1, positionMs);
    }
    private static long ClampPosition(long positionMs)
    {
        if (positionMs < 0) return 0;
        long duration = Interlocked.Read(ref _durationMs);
        return duration > 0 && positionMs > duration ? duration : positionMs;
    }
    private static void EnsureSetters()
    {
        if (_settersResolved) return;
        lock (SetterLock)
        {
            if (_settersResolved) return;
            _setRepeatMode = ResolveIntSetter(typeof(PlaybackState.Builder), "SetRepeatMode");
            _setShuffleMode = ResolveIntSetter(typeof(PlaybackState.Builder), "SetShuffleMode");
            _settersResolved = true;
        }
    }
    private static Action<PlaybackState.Builder, int>? ResolveIntSetter(Type type, string methodName)
    {
        try
        {
            foreach (var mi in type.GetMethods())
            {
                if (!string.Equals(mi.Name, methodName, StringComparison.Ordinal)) continue;
                var ps = mi.GetParameters();
                if (ps.Length != 1) continue;
                var pt = ps[0].ParameterType;
                if (pt == typeof(int))
                {
                    try
                    {
                        return (Action<PlaybackState.Builder, int>)Delegate.CreateDelegate(
                            typeof(Action<PlaybackState.Builder, int>), mi);
                    }
                    catch
                    {
                        var captured = mi;
                        return (b, v) =>
                        {
                            try { captured.Invoke(b, new object[] { v }); } catch { }
                        };
                    }
                }
                if (pt.IsEnum)
                {
                    var captured = mi;
                    var enumType = pt;
                    return (b, v) =>
                    {
                        try { captured.Invoke(b, new[] { Enum.ToObject(enumType, v) }); } catch { }
                    };
                }
            }
        }
        catch
        {
        }
        return null;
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
            Interlocked.Exchange(ref _lastPlaying, 0);
            Interlocked.Exchange(ref _durationMs, 0);
            DisposeArt(_art);
            _art = null;
        }
    }
    internal static Bitmap? DecodeCoverBitmap(byte[]? bytes)
    {
        return CoverArtCache.Decode(bytes, 512);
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
                long target = ClampPosition(pos);
                PlaybackHost.NotifySeekRequested(target);
                var intent = new Intent(PlaybackKeepAliveService.ActionSeek);
                intent.PutExtra(PlaybackKeepAliveService.ExtraSeekMs, target);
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
