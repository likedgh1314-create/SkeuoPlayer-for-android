using System;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.OS;

namespace SkeuoPlayer.Android.Scheduling;

public enum CpuScheduleTier
{
    Eco,
    Balanced,
    Performance
}

public sealed class CpuScheduleState
{
    public CpuScheduleTier Tier { get; }
    public int Cores { get; }
    public bool Foreground { get; }
    public bool ScreenOn { get; }
    public bool OverlayVisible { get; }
    public bool Scrolling { get; }
    public bool TrackSwitching { get; }
    public bool PowerSave { get; }
    public bool ThermalThrottled { get; }
    public int AnimationIntervalMs { get; }
    public int ProgressIntervalMs { get; }
    public int MaxBackgroundWorkers { get; }

    public bool SuspendStageAnimation => !Foreground || !ScreenOn || OverlayVisible;

    public bool DeferBackgroundWork => !Foreground || !ScreenOn || PowerSave || ThermalThrottled || Scrolling || TrackSwitching;

    public CpuScheduleState(
        CpuScheduleTier tier,
        int cores,
        bool foreground,
        bool screenOn,
        bool overlayVisible,
        bool scrolling,
        bool trackSwitching,
        bool powerSave,
        bool thermalThrottled,
        int animationIntervalMs,
        int progressIntervalMs,
        int maxBackgroundWorkers)
    {
        Tier = tier;
        Cores = cores;
        Foreground = foreground;
        ScreenOn = screenOn;
        OverlayVisible = overlayVisible;
        Scrolling = scrolling;
        TrackSwitching = trackSwitching;
        PowerSave = powerSave;
        ThermalThrottled = thermalThrottled;
        AnimationIntervalMs = animationIntervalMs;
        ProgressIntervalMs = progressIntervalMs;
        MaxBackgroundWorkers = maxBackgroundWorkers;
    }

    public bool SameAs(CpuScheduleState other)
    {
        if (other == null) return false;
        return Tier == other.Tier
            && Cores == other.Cores
            && Foreground == other.Foreground
            && ScreenOn == other.ScreenOn
            && OverlayVisible == other.OverlayVisible
            && Scrolling == other.Scrolling
            && TrackSwitching == other.TrackSwitching
            && PowerSave == other.PowerSave
            && ThermalThrottled == other.ThermalThrottled
            && AnimationIntervalMs == other.AnimationIntervalMs
            && ProgressIntervalMs == other.ProgressIntervalMs
            && MaxBackgroundWorkers == other.MaxBackgroundWorkers;
    }
}

public static class CpuSchedule
{
    private const string ActionThermalStatusChanged = "android.os.action.THERMAL_STATUS_CHANGED";

    private static readonly object _gate = new object();
    private static readonly int Cores = Math.Max(1, global::System.Environment.ProcessorCount);

    private static bool _initialized;
    private static Context? _appContext;
    private static PowerManager? _powerManager;
    private static BroadcastReceiver? _systemReceiver;
    private static bool _foreground = true;
    private static bool _screenOn = true;
    private static bool _overlayVisible;
    private static bool _scrolling;
    private static bool _trackSwitching;
    private static bool _powerSave;
    private static bool _thermalThrottled;
    private static Timer? _switchTimer;
    private static int _activeWorkers;
    private static volatile CpuScheduleState _current = CreateDefaultState();

    public static event Action? Changed;

    public static CpuScheduleState Current => _current;

    private static CpuScheduleState CreateDefaultState()
    {
        return BuildStateFor(true, true, false, false, false, false, false);
    }

    private static CpuScheduleState BuildStateFor(
        bool foreground,
        bool screenOn,
        bool overlayVisible,
        bool scrolling,
        bool trackSwitching,
        bool powerSave,
        bool thermalThrottled)
    {
        var tier = Cores <= 4 ? CpuScheduleTier.Eco
                 : Cores < 12 ? CpuScheduleTier.Balanced
                 : CpuScheduleTier.Performance;

        if (!foreground || !screenOn || powerSave || thermalThrottled)
            tier = CpuScheduleTier.Eco;
        else if ((scrolling || trackSwitching) && tier == CpuScheduleTier.Performance)
            tier = CpuScheduleTier.Balanced;

        int animationIntervalMs = tier == CpuScheduleTier.Performance ? 16
                                : tier == CpuScheduleTier.Balanced ? 33
                                : 50;
        int progressIntervalMs = tier == CpuScheduleTier.Performance ? 100
                               : tier == CpuScheduleTier.Balanced ? 140
                               : 220;
        if (!foreground || !screenOn)
            progressIntervalMs = 500;
        else if (powerSave || thermalThrottled)
            progressIntervalMs = 320;
        else if (scrolling || trackSwitching)
            progressIntervalMs = Math.Max(progressIntervalMs, 180);

        int maxWorkers = tier == CpuScheduleTier.Performance ? 2
                       : tier == CpuScheduleTier.Balanced ? 1
                       : 1;
        if (!foreground || !screenOn)
            maxWorkers = 1;

        return new CpuScheduleState(
            tier,
            Cores,
            foreground,
            screenOn,
            overlayVisible,
            scrolling,
            trackSwitching,
            powerSave,
            thermalThrottled,
            animationIntervalMs,
            progressIntervalMs,
            maxWorkers);
    }

    private static CpuScheduleState BuildStateLocked()
    {
        return BuildStateFor(
            _foreground,
            _screenOn,
            _overlayVisible,
            _scrolling,
            _trackSwitching,
            _powerSave,
            _thermalThrottled);
    }

    private static bool RecomputeLocked()
    {
        var next = BuildStateLocked();
        if (_current.SameAs(next)) return false;
        _current = next;
        Monitor.PulseAll(_gate);
        return true;
    }

    public static void WaitForBackgroundWork()
    {
        lock (_gate)
        {
            while (_current.DeferBackgroundWork)
                Monitor.Wait(_gate, 500);
        }
    }

    private static void RaiseIf(bool changed)
    {
        if (!changed) return;
        var handler = Changed;
        if (handler == null) return;
        try { handler(); }
        catch { }
    }

    public static void Initialize(Context? context)
    {
        if (context == null) return;

        bool changed = false;
        lock (_gate)
        {
            if (!_initialized)
            {
                _initialized = true;
                _appContext = context.ApplicationContext ?? context;
                _powerManager = _appContext.GetSystemService(Context.PowerService) as PowerManager;
                RegisterSystemReceiverLocked();
            }
            RefreshSystemStateLocked(context.ApplicationContext ?? context);
            changed = RecomputeLocked();
        }
        RaiseIf(changed);
    }

    public static void RefreshSystemState(Context? context)
    {
        bool changed;
        lock (_gate)
        {
            RefreshSystemStateLocked(context ?? _appContext);
            changed = RecomputeLocked();
        }
        RaiseIf(changed);
    }

    private static void RefreshSystemStateLocked(Context? context)
    {
        if (_powerManager == null && context != null)
            _powerManager = context.GetSystemService(Context.PowerService) as PowerManager;

        try
        {
            if (_powerManager != null)
            {
                _screenOn = _powerManager.IsInteractive;
                _powerSave = _powerManager.IsPowerSaveMode;
                if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
                {
                    var thermal = _powerManager.CurrentThermalStatus;
                    _thermalThrottled = thermal == ThermalStatus.Moderate
                                     || thermal == ThermalStatus.Severe
                                     || thermal == ThermalStatus.Critical
                                     || thermal == ThermalStatus.Emergency
                                     || thermal == ThermalStatus.Shutdown;
                }
            }
        }
        catch
        {
        }
    }

    private static void RegisterSystemReceiverLocked()
    {
        if (_appContext == null || _systemReceiver != null) return;
        try
        {
            var filter = new IntentFilter();
            filter.AddAction("android.os.action.POWER_SAVE_MODE_CHANGED");
            filter.AddAction(ActionThermalStatusChanged);
            filter.AddAction(Intent.ActionScreenOff);
            filter.AddAction(Intent.ActionScreenOn);

            var receiver = new SystemStateReceiver();
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
                _appContext.RegisterReceiver(receiver, filter, global::Android.Content.ReceiverFlags.NotExported);
            else
                _appContext.RegisterReceiver(receiver, filter);
            _systemReceiver = receiver;
        }
        catch
        {
            _systemReceiver = null;
        }
    }

    public static void SetForeground(bool foreground)
    {
        bool changed;
        lock (_gate)
        {
            _foreground = foreground;
            if (foreground) RefreshSystemStateLocked(_appContext);
            changed = RecomputeLocked();
        }
        RaiseIf(changed);
    }

    public static void SetOverlayVisible(bool visible)
    {
        bool changed;
        lock (_gate)
        {
            if (_overlayVisible == visible) return;
            _overlayVisible = visible;
            changed = RecomputeLocked();
        }
        RaiseIf(changed);
    }

    public static void SetListScrolling(bool scrolling)
    {
        bool changed;
        lock (_gate)
        {
            if (_scrolling == scrolling) return;
            _scrolling = scrolling;
            changed = RecomputeLocked();
        }
        RaiseIf(changed);
    }

    public static void NotifyTrackSwitch(int holdMs = 900)
    {
        bool changed;
        lock (_gate)
        {
            if (!_trackSwitching)
            {
                _trackSwitching = true;
                changed = RecomputeLocked();
            }
            else
            {
                changed = false;
            }

            if (_switchTimer == null)
                _switchTimer = new Timer(_ => EndTrackSwitch(), null, Timeout.Infinite, Timeout.Infinite);
            try { _switchTimer.Change(Math.Max(200, holdMs), Timeout.Infinite); }
            catch { }
        }
        RaiseIf(changed);
    }

    private static void EndTrackSwitch()
    {
        bool changed;
        lock (_gate)
        {
            if (!_trackSwitching) return;
            _trackSwitching = false;
            changed = RecomputeLocked();
        }
        RaiseIf(changed);
    }

    public static void RunBackground(Action action, bool deferrable)
    {
        if (action == null) return;

        Task.Run(async () =>
        {
            await AcquireWorkerAsync(deferrable).ConfigureAwait(false);
            try
            {
                action();
            }
            catch
            {
            }
            finally
            {
                Interlocked.Decrement(ref _activeWorkers);
            }
        });
    }

    private static async Task AcquireWorkerAsync(bool deferrable)
    {
        while (true)
        {
            var state = _current;
            if (deferrable && state.DeferBackgroundWork)
            {
                await Task.Delay(180).ConfigureAwait(false);
                continue;
            }

            int max = Math.Max(1, state.MaxBackgroundWorkers);
            int active = Volatile.Read(ref _activeWorkers);
            if (active < max && Interlocked.CompareExchange(ref _activeWorkers, active + 1, active) == active)
                return;

            await Task.Delay(50).ConfigureAwait(false);
        }
    }

    private sealed class SystemStateReceiver : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            string? action = intent?.Action;
            if (action == Intent.ActionScreenOff)
            {
                SetScreenOn(false);
                return;
            }
            if (action == Intent.ActionScreenOn)
            {
                SetScreenOn(true);
                return;
            }
            RefreshSystemState(context ?? _appContext);
        }
    }

    private static void SetScreenOn(bool on)
    {
        bool changed;
        lock (_gate)
        {
            if (_screenOn == on) return;
            _screenOn = on;
            changed = RecomputeLocked();
        }
        RaiseIf(changed);
    }
}