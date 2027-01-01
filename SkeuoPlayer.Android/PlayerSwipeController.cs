using System;
using Android.Content;
using Android.Views;
namespace SkeuoPlayer.Android;
internal enum PlayerSwipeDirection
{
    Up,
    Down,
    Left,
    Right
}
internal sealed class PlayerSwipeController : Java.Lang.Object, View.IOnTouchListener
{
    private const float MinHorizontalThresholdDp = 72f;
    private const float MaxHorizontalThresholdDp = 200f;
    private const float HorizontalTriggerRatio = 0.22f;
    private const float MinVerticalThresholdDp = 68f;
    private const float MaxVerticalThresholdDp = 180f;
    private const float VerticalTriggerRatio = 0.20f;
    private const float AxisDominanceRatio = 1.25f;
    private const float EdgeInsetDp = 14f;
    private const float VerticalInsetDp = 10f;
    private const float EdgeWidthRatio = 0.04f;
    private const float EdgeHeightRatio = 0.035f;
    private const long MaxSwipeDurationMs = 1100L;
    private const long TapMaxMs = 420L;
    private readonly Func<bool> _canInteract;
    private readonly Action<PlayerSwipeDirection> _onSwipe;
    private readonly float _density;
    private readonly float _touchSlop;
    private readonly float _edgeInsetPx;
    private readonly float _verticalInsetPx;
    private bool _tracking;
    private bool _rejected;
    private int _activePointerId;
    private float _downX;
    private float _downY;
    private long _downTime;
    public Action<float, float>? TapSink { get; set; }
    public PlayerSwipeController(Context context, Func<bool> canInteract, Action<PlayerSwipeDirection> onSwipe)
    {
        _canInteract = canInteract;
        _onSwipe = onSwipe;
        _density = context.Resources?.DisplayMetrics?.Density ?? 1f;
        var config = ViewConfiguration.Get(context);
        _touchSlop = config != null ? config.ScaledTouchSlop : 8f * _density;
        _edgeInsetPx = EdgeInsetDp * _density;
        _verticalInsetPx = VerticalInsetDp * _density;
    }
    public bool OnTouch(View? v, MotionEvent? e)
    {
        if (v == null || e == null) return false;
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                ResetState();
                if (!CanStart(v, e)) return false;
                _activePointerId = e.GetPointerId(0);
                _downX = e.GetX();
                _downY = e.GetY();
                _downTime = e.EventTime;
                _tracking = true;
                return true;
            case MotionEventActions.PointerDown:
                if (_tracking)
                {
                    _tracking = false;
                    _rejected = true;
                }
                return true;
            case MotionEventActions.Move:
                if (!_tracking) return false;
                if (e.PointerCount > 1)
                {
                    _tracking = false;
                    _rejected = true;
                    return true;
                }
                int moveIndex = e.FindPointerIndex(_activePointerId);
                if (moveIndex < 0)
                {
                    _tracking = false;
                    _rejected = true;
                    return true;
                }
                if (e.EventTime - _downTime > MaxSwipeDurationMs)
                {
                    _tracking = false;
                    _rejected = true;
                }
                return true;
            case MotionEventActions.Up:
                if (!_tracking) return false;
                bool fire = false;
                bool rejected = _rejected;
                PlayerSwipeDirection direction = PlayerSwipeDirection.Left;
                float upX = 0f;
                float upY = 0f;
                float dx = 0f;
                float dy = 0f;
                long elapsed = -1L;
                if (!_rejected && e.PointerCount <= 1)
                {
                    int upIndex = e.FindPointerIndex(_activePointerId);
                    if (upIndex >= 0)
                    {
                        upX = e.GetX(upIndex);
                        upY = e.GetY(upIndex);
                        dx = upX - _downX;
                        dy = upY - _downY;
                        elapsed = e.EventTime - _downTime;
                        if (elapsed >= 0 && elapsed <= MaxSwipeDurationMs)
                            fire = TryResolveSwipe(v, dx, dy, out direction);
                    }
                }
                ResetState();
                if (fire)
                {
                    try { _onSwipe?.Invoke(direction); } catch { }
                }
                else if (!rejected && elapsed >= 0 && elapsed <= TapMaxMs &&
                         Math.Abs(dx) <= _touchSlop * 2.5f && Math.Abs(dy) <= _touchSlop * 2.5f)
                {
                    var sink = TapSink;
                    if (sink != null) { try { sink(upX, upY); } catch { } }
                }
                return true;
            case MotionEventActions.Cancel:
                ResetState();
                return true;
            default:
                return _tracking;
        }
    }
    private bool CanStart(View view, MotionEvent e)
    {
        try
        {
            if (!_canInteract()) return false;
        }
        catch
        {
            return false;
        }
        int width = view.Width;
        int height = view.Height;
        if (width <= 0 || height <= 0) return false;
        if (e.PointerCount != 1) return false;
        float x = e.GetX();
        float y = e.GetY();
        float insetX = Math.Max(_edgeInsetPx, width * EdgeWidthRatio);
        float insetY = Math.Max(_verticalInsetPx, height * EdgeHeightRatio);
        return x >= insetX && x <= width - insetX && y >= insetY && y <= height - insetY;
    }
    private bool TryResolveSwipe(View view, float dx, float dy, out PlayerSwipeDirection direction)
    {
        direction = PlayerSwipeDirection.Left;
        float absX = Math.Abs(dx);
        float absY = Math.Abs(dy);
        bool horizontalDominant = absX >= absY * AxisDominanceRatio;
        bool verticalDominant = absY >= absX * AxisDominanceRatio;
        if (!horizontalDominant && !verticalDominant) return false;
        if (horizontalDominant)
        {
            if (absX < ComputeThreshold(true, view)) return false;
            direction = dx < 0f ? PlayerSwipeDirection.Left : PlayerSwipeDirection.Right;
            return true;
        }
        if (absY < ComputeThreshold(false, view)) return false;
        direction = dy > 0f ? PlayerSwipeDirection.Down : PlayerSwipeDirection.Up;
        return true;
    }
    private float ComputeThreshold(bool horizontal, View view)
    {
        float dimension = horizontal ? view.Width : view.Height;
        float ratioPx = dimension * (horizontal ? HorizontalTriggerRatio : VerticalTriggerRatio);
        float maxPx = (horizontal ? MaxHorizontalThresholdDp : MaxVerticalThresholdDp) * _density;
        float minPx = (horizontal ? MinHorizontalThresholdDp : MinVerticalThresholdDp) * _density;
        ratioPx = Math.Min(ratioPx, maxPx);
        return Math.Max(_touchSlop * 2f, Math.Max(minPx, ratioPx));
    }
    private void ResetState()
    {
        _tracking = false;
        _rejected = false;
        _activePointerId = -1;
        _downX = 0f;
        _downY = 0f;
        _downTime = 0L;
    }
}
