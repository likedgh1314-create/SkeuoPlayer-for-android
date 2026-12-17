using System;
using Android.OS;
using Android.Views;

namespace SkeuoPlayer.Android;

internal sealed class PixelShiftController
{
    private readonly Handler _handler = new Handler(Looper.MainLooper!);
    private readonly Func<float, float> _dpToPx;
    private readonly Func<bool> _canShift;
    private readonly View[] _targets;

    private readonly float _stepPx;
    private readonly float _maxOffsetPx;
    private readonly long _intervalMs;

    private float _currentX;
    private float _currentY;
    private int _dirX = 1;
    private int _dirY = 1;
    private bool _running;

    private readonly Java.Lang.Runnable _tickRunnable;

    public PixelShiftController(
        Func<float, float> dpToPx,
        Func<bool> canShift,
        float stepDp = 1f,
        float maxOffsetDp = 3f,
        long intervalMs = 60_000,
        params View?[] targets)
    {
        _dpToPx = dpToPx;
        _canShift = canShift;
        _stepPx = Math.Max(1f, dpToPx(stepDp));
        _maxOffsetPx = Math.Max(_stepPx, dpToPx(maxOffsetDp));
        _intervalMs = Math.Max(1000L, intervalMs);
        _targets = Array.FindAll(targets, v => v != null)!;

        _tickRunnable = new Java.Lang.Runnable(StepOnce);
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _handler.RemoveCallbacks(_tickRunnable);
        _handler.PostDelayed(_tickRunnable, _intervalMs);
    }

    public void Stop()
    {
        _running = false;
        _handler.RemoveCallbacks(_tickRunnable);
    }

    public void Reset()
    {
        _currentX = 0f;
        _currentY = 0f;
        ApplyOffset();
    }

    private void StepOnce()
    {
        if (!_running) return;

        if (_canShift())
        {
            float nextX = _currentX + _dirX * _stepPx;
            if (nextX > _maxOffsetPx)
            {
                nextX = _maxOffsetPx;
                _dirX = -1;
            }
            else if (nextX < -_maxOffsetPx)
            {
                nextX = -_maxOffsetPx;
                _dirX = 1;
            }

            float nextY = _currentY + _dirY * _stepPx;
            if (nextY > _maxOffsetPx)
            {
                nextY = _maxOffsetPx;
                _dirY = -1;
            }
            else if (nextY < -_maxOffsetPx)
            {
                nextY = -_maxOffsetPx;
                _dirY = 1;
            }

            _currentX = nextX;
            _currentY = nextY;
            ApplyOffset();
        }

        _handler.PostDelayed(_tickRunnable, _intervalMs);
    }

    private void ApplyOffset()
    {
        foreach (var view in _targets)
        {
            if (view == null || !view.IsAttachedToWindow) continue;
            view.TranslationX = _currentX;
            view.TranslationY = _currentY;
        }
    }
}
