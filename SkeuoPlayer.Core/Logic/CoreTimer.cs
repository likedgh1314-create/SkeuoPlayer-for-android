using System;
using System.Threading;
using SkeuoPlayer.Core.Abstractions;

namespace SkeuoPlayer.Core.Logic;

public sealed class CoreTimer : IPlatformTimer
{
    private readonly object _gate = new object();
    private Timer _timer;
    private int _intervalMs = 100;
    private bool _running;
    private bool _disposed;
    private int _ticking;

    public event Action Tick;

    public int IntervalMs
    {
        get { lock (_gate) return _intervalMs; }
        set { lock (_gate) { _intervalMs = Math.Max(1, value); if (_running) RestartLocked(); } }
    }

    public CoreTimer() { }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _running) return;
            _running = true;
            RestartLocked();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _running = false;
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }

    private void RestartLocked()
    {
        _timer?.Dispose();
        _timer = new Timer(_ => OnTick(), null, _intervalMs, _intervalMs);
    }

    private void OnTick()
    {
        if (_disposed) return;
        if (Interlocked.Exchange(ref _ticking, 1) == 1) return;
        try { Tick?.Invoke(); }
        catch { }
        finally { Interlocked.Exchange(ref _ticking, 0); }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _running = false;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
