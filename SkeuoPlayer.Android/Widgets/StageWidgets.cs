using System;
using System.Collections.Generic;
using System.IO;
using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Android.Views;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;
using Path = System.IO.Path;

namespace SkeuoPlayer.Android.Widgets;

public class StageWidgetBase : AppWidgetProvider
{
    internal virtual PlayerThemeMode WidgetMode => PlayerThemeMode.Default;

    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        base.OnUpdate(context, appWidgetManager, appWidgetIds);
        if (context == null) return;
        StageWidgets.OnWidgetUpdate();
    }

    public override void OnEnabled(Context? context)
    {
        base.OnEnabled(context);
        if (context == null) return;
        StageWidgets.OnWidgetEnabled(context);
    }

    public override void OnDisabled(Context? context)
    {
        base.OnDisabled(context);
        if (context == null) return;
        StageWidgets.OnWidgetDisabled(context);
    }

    public override void OnAppWidgetOptionsChanged(Context? context, AppWidgetManager? appWidgetManager,
        int appWidgetId, Bundle? newOptions)
    {
        base.OnAppWidgetOptionsChanged(context, appWidgetManager, appWidgetId, newOptions);
        if (context == null) return;
        StageWidgets.OnWidgetResized();
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context != null && intent != null && StageWidgets.IsWidgetAction(intent.Action))
        {
            StageWidgets.HandleAction(context, intent.Action);
            return;
        }
        base.OnReceive(context, intent);
    }
}

[BroadcastReceiver(Enabled = true, Exported = true, Label = "@string/widget_name_normal")]
[IntentFilter(new[] { AppWidgetManager.ActionAppwidgetUpdate })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_stage_info")]
public sealed class StageWidgetNormal : StageWidgetBase
{
    internal override PlayerThemeMode WidgetMode => PlayerThemeMode.Default;
}

[BroadcastReceiver(Enabled = true, Exported = true, Label = "@string/widget_name_cassette")]
[IntentFilter(new[] { AppWidgetManager.ActionAppwidgetUpdate })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_stage_info")]
public sealed class StageWidgetCassette : StageWidgetBase
{
    internal override PlayerThemeMode WidgetMode => PlayerThemeMode.Cassette;
}

[BroadcastReceiver(Enabled = true, Exported = true, Label = "@string/widget_name_cd")]
[IntentFilter(new[] { AppWidgetManager.ActionAppwidgetUpdate })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_stage_info")]
public sealed class StageWidgetCd : StageWidgetBase
{
    internal override PlayerThemeMode WidgetMode => PlayerThemeMode.Cd;
}

[BroadcastReceiver(Enabled = true, Exported = true, Label = "@string/widget_name_vinyl")]
[IntentFilter(new[] { AppWidgetManager.ActionAppwidgetUpdate })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_stage_info")]
public sealed class StageWidgetVinyl : StageWidgetBase
{
    internal override PlayerThemeMode WidgetMode => PlayerThemeMode.Vinyl;
}

internal static class StageWidgets
{
    private const string ActionPrev = "com.skeuo.player.widget.PREV";
    private const string ActionNext = "com.skeuo.player.widget.NEXT";
    private const string ActionToggle = "com.skeuo.player.widget.TOGGLE";

    private static readonly Type[] ProviderTypes =
    {
        typeof(StageWidgetNormal),
        typeof(StageWidgetCassette),
        typeof(StageWidgetCd),
        typeof(StageWidgetVinyl)
    };

    private static readonly Action TickAction = OnTick;
    private static Handler? _handler;
    private static bool _scheduled;
    private static bool _hasWidgets;
    private static long _lastProbeMs;
    private static long _lastProgressMs;
    private static TrackInfo? _fallbackTrack;
    private static string? _fallbackPath;
    private static string? _cachedCoverKey;
    private static Bitmap? _cachedCoverBitmap;
    private static float _widgetDiscAngle;
    private static float _widgetReelAngle;
    private static long _lastAnimateMs;

    private const float WidgetDiscSpeed = 26f;
    private const float WidgetReelSpeed = 38f;
    private const int WidgetAnimIntervalMs = 120;

    private sealed class WidgetState
    {
        public TrackInfo? Track;
        public Bitmap? Cover;
        public ThemePalette Palette = new ThemePalette();
        public bool Playing;
        public float Fraction;
        public bool CanControl;
        public bool Animate;
        public long PositionMs;
        public long TotalMs;
    }

    private static PlayerThemeMode ModeFor(Type providerType)
    {
        if (providerType == typeof(StageWidgetCassette)) return PlayerThemeMode.Cassette;
        if (providerType == typeof(StageWidgetCd)) return PlayerThemeMode.Cd;
        if (providerType == typeof(StageWidgetVinyl)) return PlayerThemeMode.Vinyl;
        return PlayerThemeMode.Default;
    }

    internal static bool IsWidgetAction(string? action) =>
        action == ActionPrev || action == ActionNext || action == ActionToggle;

    internal static void HandleAction(Context context, string? action)
    {
        var controller = PlaybackHost.Controller;
        if (controller == null || action == null) return;
        try
        {
            if (action == ActionPrev) controller.Previous();
            else if (action == ActionNext) controller.Next(false);
            else if (action == ActionToggle) controller.TogglePlayPause();
        }
        catch { }
        RequestUpdate(150);
    }

    internal static void OnWidgetEnabled(Context context)
    {
        _hasWidgets = true;
        _lastProbeMs = SystemClock.ElapsedRealtime();
        RequestUpdate(0);
    }

    internal static void OnWidgetUpdate()
    {
        _hasWidgets = true;
        _lastProbeMs = SystemClock.ElapsedRealtime();
        RequestUpdate(0);
    }

    internal static void OnWidgetResized()
    {
        _hasWidgets = true;
        _lastProbeMs = SystemClock.ElapsedRealtime();
        RequestUpdate(150);
    }

    internal static void OnWidgetDisabled(Context context)
    {
        var appCtx = context.ApplicationContext ?? context;
        _hasWidgets = ProbeNow(appCtx);
        if (!_hasWidgets)
        {
            try { if (_handler != null && _scheduled) _handler.RemoveCallbacks(TickAction); } catch { }
            _scheduled = false;
            _fallbackTrack = null;
            _fallbackPath = null;
            _cachedCoverKey = null;
            _cachedCoverBitmap = null;
        }
    }

    internal static void RequestUpdate(int delayMs = 150)
    {
        try
        {
            var ctx = global::Android.App.Application.Context;
            if (ctx == null) return;
            if (!_hasWidgets && !ProbeThrottled(ctx)) return;
            Schedule(delayMs);
        }
        catch { }
    }

    internal static void RequestProgress()
    {
        long now = SystemClock.ElapsedRealtime();
        if (now - _lastProgressMs < 2000) return;
        _lastProgressMs = now;
        RequestUpdate(150);
    }

    private static bool ProbeThrottled(Context ctx)
    {
        long now = SystemClock.ElapsedRealtime();
        if (now - _lastProbeMs < 5000) return false;
        _lastProbeMs = now;
        _hasWidgets = ProbeNow(ctx);
        return _hasWidgets;
    }

    private static bool ProbeNow(Context ctx)
    {
        try
        {
            var mgr = AppWidgetManager.GetInstance(ctx);
            if (mgr == null) return false;
            foreach (var type in ProviderTypes)
            {
                var ids = mgr.GetAppWidgetIds(ComponentFor(ctx, type));
                if (ids != null && ids.Length > 0) return true;
            }
        }
        catch { }
        return false;
    }

    private static ComponentName ComponentFor(Context ctx, Type providerType)
    {
        var javaClass = Java.Lang.Class.FromType(providerType);
        return new ComponentName(ctx, javaClass);
    }

    private static float NormalizeWidgetAngle(float angle)
    {
        angle %= 360f;
        return angle < 0f ? angle + 360f : angle;
    }

    private static void Schedule(int delayMs)
    {
        var handler = _handler;
        if (handler == null)
        {
            handler = new Handler(Looper.MainLooper!);
            _handler = handler;
        }
        if (_scheduled) return;
        _scheduled = true;
        try
        {
            if (delayMs <= 0) handler.Post(TickAction);
            else handler.PostDelayed(TickAction, delayMs);
        }
        catch
        {
            _scheduled = false;
        }
    }

    private static void OnTick()
    {
        _scheduled = false;
        try
        {
            var ctx = global::Android.App.Application.Context;
            if (ctx == null) return;
            UpdateAll(ctx, out WidgetState state);

            if (state.Animate && state.Playing && _hasWidgets)
            {
                long now = SystemClock.ElapsedRealtime();
                if (_lastAnimateMs == 0L) _lastAnimateMs = now;
                float dt = Math.Min(0.5f, (now - _lastAnimateMs) / 1000f);
                _lastAnimateMs = now;
                _widgetDiscAngle = NormalizeWidgetAngle(_widgetDiscAngle + WidgetDiscSpeed * dt);
                _widgetReelAngle = NormalizeWidgetAngle(_widgetReelAngle + WidgetReelSpeed * dt);
                Schedule(WidgetAnimIntervalMs);
            }
            else
            {
                _lastAnimateMs = 0L;
            }
        }
        catch { }
    }

    private static WidgetState BuildState(Context ctx)
    {
        var appCtx = ctx.ApplicationContext ?? ctx;
        var state = new WidgetState();
        AppSettings settings;
        try
        {
            if (string.IsNullOrWhiteSpace(AppSettings.SettingsDirectory))
                AppSettings.SettingsDirectory = appCtx.FilesDir?.AbsolutePath;
            settings = AppSettings.Load();
        }
        catch
        {
            settings = new AppSettings();
        }

        var controller = PlaybackHost.Controller;
        TrackInfo? track = controller?.CurrentTrack;
        bool playing = false;
        long pos = 0;
        long total = 0;
        bool canControl = false;

        if (controller != null)
        {
            try { playing = controller.IsPlaying; } catch { }
            try { total = controller.TotalDurationMs; } catch { }
            try { pos = controller.GetCurrentPositionMs(); } catch { }
            int count = 0;
            try { count = controller.Playlist.Count; } catch { }
            canControl = count > 0;
        }

        if (track == null)
        {
            track = ResolveFallbackTrack(appCtx, settings);
            playing = false;
            total = track?.DurationMs ?? 0;
            pos = Math.Max(0, Math.Min(total, settings.LastPositionMs));
        }
        else if (total <= 0)
        {
            total = track.DurationMs;
        }

        state.Track = track;
        state.Playing = playing;
        state.Fraction = total > 0 ? Math.Max(0f, Math.Min(1f, (float)pos / total)) : 0f;
        state.PositionMs = Math.Max(0, pos);
        state.TotalMs = Math.Max(0, total);
        state.CanControl = canControl;
        if (track != null && track.CoverBytes != null && track.CoverBytes.Length > 0)
        {
            string coverKey = track.FilePath ?? track.Title ?? string.Empty;
            if (!string.Equals(coverKey, _cachedCoverKey, StringComparison.Ordinal))
            {
                _cachedCoverKey = coverKey;
                try { _cachedCoverBitmap = CoverArtCache.Decode(track.CoverBytes, 512); }
                catch { _cachedCoverBitmap = null; }
            }
            state.Cover = _cachedCoverBitmap;
        }
        else
        {
            _cachedCoverKey = null;
            _cachedCoverBitmap = null;
        }

        bool dark = settings.IsDark;
        if (settings.FollowSystemTheme)
        {
            try
            {
                int ui = (int)(appCtx.Resources?.Configuration?.UiMode ?? default(global::Android.Content.Res.UiMode));
                int night = ui & 48;
                if (night == 32) dark = true;
                else if (night == 16) dark = false;
            }
            catch { }
        }
        var engine = new ThemeEngine();
        engine.SetDark(dark);
        state.Palette = engine.Palette;
        state.Animate = settings.WidgetAnimationEnabled;
        return state;
    }

    private static TrackInfo? ResolveFallbackTrack(Context ctx, AppSettings settings)
    {
        string? path = settings.LastTrackPath;
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (_fallbackTrack != null && string.Equals(_fallbackPath, path, StringComparison.OrdinalIgnoreCase))
            return _fallbackTrack;

        TrackInfo? found = null;
        try
        {
            var cached = LibraryCache.Load(ctx.FilesDir?.AbsolutePath);
            for (int i = 0; i < cached.Count; i++)
            {
                var t = cached[i];
                if (t != null && string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase))
                {
                    found = t;
                    break;
                }
            }
        }
        catch { }

        if (found == null)
        {
            string name = string.Empty;
            try { name = Path.GetFileName(path) ?? string.Empty; } catch { }
            found = new TrackInfo
            {
                FilePath = path!,
                FileName = name,
                Title = string.IsNullOrWhiteSpace(name) ? "Skeuo Player" : (Path.GetFileNameWithoutExtension(name) ?? name)
            };
        }
        _fallbackTrack = found;
        _fallbackPath = path;
        return found;
    }

    private static void UpdateAll(Context ctx, out WidgetState state)
    {
        var appCtx = ctx.ApplicationContext ?? ctx;
        var mgr = AppWidgetManager.GetInstance(appCtx);
        if (mgr == null)
        {
            state = BuildState(appCtx);
            return;
        }

        state = BuildState(appCtx);
        bool any = false;

        foreach (var type in ProviderTypes)
        {
            int[]? ids = null;
            try { ids = mgr.GetAppWidgetIds(ComponentFor(appCtx, type)); } catch { }
            if (ids == null || ids.Length == 0) continue;
            any = true;
            var mode = ModeFor(type);
            for (int i = 0; i < ids.Length; i++)
            {
                try { UpdateOne(appCtx, mgr, ids[i], type, mode, state); } catch { }
            }
        }

        _hasWidgets = any;
        if (!any)
        {
            _fallbackTrack = null;
            _fallbackPath = null;
            _cachedCoverKey = null;
            _cachedCoverBitmap = null;
        }
    }

    private static void UpdateOne(Context ctx, AppWidgetManager mgr, int widgetId, Type providerType,
        PlayerThemeMode mode, WidgetState state)
    {
        int widthDp = 250;
        int heightDp = 120;
        try
        {
            var options = mgr.GetAppWidgetOptions(widgetId);
            if (options != null)
            {
                int w = options.GetInt(AppWidgetManager.OptionAppwidgetMinWidth, 0);
                int h = options.GetInt(AppWidgetManager.OptionAppwidgetMinHeight, 0);
                if (w > 0) widthDp = w;
                if (h > 0) heightDp = h;
            }
        }
        catch { }

        var views = new RemoteViews(ctx.PackageName, Resource.Layout.widget_stage);
        var bmp = RenderStage(ctx, mode, state, widthDp, heightDp);
        if (bmp != null)
        {
            try { views.SetImageViewBitmap(Resource.Id.widget_stage_image, bmp); } catch { }
        }
        views.SetImageViewResource(Resource.Id.widget_btn_play,
            state.Playing ? Resource.Drawable.ic_widget_pause : Resource.Drawable.ic_widget_play);

        PendingIntent? launchPi = null;
        try
        {
            var launch = ctx.PackageManager?.GetLaunchIntentForPackage(ctx.PackageName ?? string.Empty);
            if (launch != null)
            {
                launch.AddFlags(ActivityFlags.SingleTop);
                launchPi = PendingIntent.GetActivity(ctx, 9100, launch,
                    PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
            }
        }
        catch { }

        if (launchPi != null)
        {
            try { views.SetOnClickPendingIntent(Resource.Id.widget_stage_image, launchPi); } catch { }
        }

        SetControl(ctx, views, providerType, state, Resource.Id.widget_btn_prev, ActionPrev, 9101, launchPi);
        SetControl(ctx, views, providerType, state, Resource.Id.widget_btn_play, ActionToggle, 9102, launchPi);
        SetControl(ctx, views, providerType, state, Resource.Id.widget_btn_next, ActionNext, 9103, launchPi);

        mgr.UpdateAppWidget(widgetId, views);
    }

    private static void SetControl(Context ctx, RemoteViews views, Type providerType, WidgetState state,
        int viewId, string action, int requestCode, PendingIntent? fallback)
    {
        PendingIntent? pi = null;
        if (state.CanControl)
        {
            try
            {
                var intent = new Intent(ctx, providerType);
                intent.SetAction(action);
                pi = PendingIntent.GetBroadcast(ctx, requestCode, intent,
                    PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
            }
            catch { }
        }
        if (pi == null) pi = fallback;
        if (pi != null)
        {
            try { views.SetOnClickPendingIntent(viewId, pi); } catch { }
        }
    }

    private static Bitmap? RenderStage(Context ctx, PlayerThemeMode mode, WidgetState state, int widthDp, int heightDp)
    {
        float density = 1f;
        try { density = ctx.Resources?.DisplayMetrics?.Density ?? 1f; } catch { }
        float scale = Math.Max(1f, Math.Min(2.75f, density));
        float boxW = Math.Max(60, widthDp);
        float boxH = Math.Max(60, heightDp);
        const float stageAspect = 0.75f;
        float stageW = Math.Min(boxW, boxH * stageAspect);
        int width = (int)Math.Round(stageW * scale);
        int height = (int)Math.Round(width / stageAspect);

        const int maxPixels = 150000;
        long pixels = (long)width * height;
        if (pixels > maxPixels)
        {
            double f = Math.Sqrt((double)maxPixels / pixels);
            width = (int)Math.Floor(width * f);
            height = (int)Math.Floor(height * f);
        }
        width = Math.Max(120, Math.Min(width, 360));
        height = Math.Max(160, Math.Min(height, 480));

        StageView? view = null;
        try
        {
            view = new StageView(ctx, null)
            {
                Mode = mode,
                Track = state.Track,
                Cover = state.Cover,
                Palette = state.Palette,
                IsPlaying = state.Playing,
                ProgressFraction = state.Fraction,
                DiscAngle = _widgetDiscAngle,
                ReelAngle = _widgetReelAngle,
                ArmCurrent = state.Fraction,
                CurrentPositionMs = state.PositionMs,
                TotalDurationMs = state.TotalMs
            };
            int wSpec = View.MeasureSpec.MakeMeasureSpec(width, MeasureSpecMode.Exactly);
            int hSpec = View.MeasureSpec.MakeMeasureSpec(height, MeasureSpecMode.Exactly);
            view.Measure(wSpec, hSpec);
            view.Layout(0, 0, width, height);

            var bmp = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888!);
            if (bmp == null) return null;
            using (var canvas = new Canvas(bmp))
            {
                view.Draw(canvas);
            }
            return bmp;
        }
        catch
        {
            return null;
        }
        finally
        {
            try { view?.Dispose(); } catch { }
        }
    }
}
