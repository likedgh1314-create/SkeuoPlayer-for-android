using System;
using Android.Animation;
using Android.Views;
using Android.Views.Animations;

namespace SkeuoPlayer.Android;

internal sealed class TrackFlipAnimator
{
    private const float FlipAngle = 78f;
    private const long OutDurationMs = 150L;
    private const long InDurationMs = 230L;

    private readonly View _target;
    private Animator? _outAnim;
    private Animator? _inAnim;
    private Action? _onSwap;
    private bool _running;
    private int _token;
    private string _property = "rotationY";
    private float _outAngle;
    private float _inStartAngle;
    private bool _hardwareLayerApplied;
    private LayerType _previousLayerType = LayerType.None;

    public TrackFlipAnimator(View target)
    {
        _target = target;
    }

    public bool IsRunning => _running;

    public bool Play(bool next, bool horizontalAxis, Action onSwap)
    {
        if (_running) return false;

        if (_target.Width <= 0 || _target.Height <= 0)
        {
            try { onSwap?.Invoke(); } catch { }
            return false;
        }

        _running = true;
        int token = ++_token;
        _onSwap = onSwap;
        _property = horizontalAxis ? "rotationY" : "rotationX";

        float sign = next ? 1f : -1f;
        if (horizontalAxis) sign = -sign;
        _outAngle = -FlipAngle * sign;
        _inStartAngle = FlipAngle * sign;

        _target.PivotX = _target.Width * 0.5f;
        _target.PivotY = _target.Height * 0.5f;
        var resources = _target.Resources;
        if (resources != null)
        {
            float density = resources.DisplayMetrics?.Density ?? 1f;
            _target.SetCameraDistance(density * 8000f);
        }

        ResetRotation();
        ApplyHardwareLayer();

        var anim = ObjectAnimator.OfFloat(_target, _property, 0f, _outAngle);
        if (anim == null)
        {
            Finish();
            return false;
        }
        anim.SetDuration(OutDurationMs);
        anim.SetInterpolator(new AccelerateInterpolator(1.15f));
        anim.AddListener(new PhaseListener(this, true, token));
        _outAnim = anim;
        anim.Start();
        return true;
    }

    public void Cancel()
    {
        _token++;
        _running = false;
        _onSwap = null;
        var outAnim = _outAnim;
        var inAnim = _inAnim;
        _outAnim = null;
        _inAnim = null;
        if (outAnim != null)
        {
            try { outAnim.RemoveAllListeners(); } catch { }
            try { outAnim.Cancel(); } catch { }
        }
        if (inAnim != null)
        {
            try { inAnim.RemoveAllListeners(); } catch { }
            try { inAnim.Cancel(); } catch { }
        }
        ResetRotation();
        RestoreHardwareLayer();
    }

    private void HandleOutEnd(int token)
    {
        if (!_running || token != _token) return;
        var finished = _outAnim;
        _outAnim = null;
        if (finished != null)
        {
            try { finished.RemoveAllListeners(); } catch { }
        }

        var swap = _onSwap;
        _onSwap = null;
        try { swap?.Invoke(); } catch { }

        if (!_running || token != _token) return;

        SetRotation(_inStartAngle);
        var anim = ObjectAnimator.OfFloat(_target, _property, _inStartAngle, 0f);
        if (anim == null)
        {
            Finish();
            return;
        }
        anim.SetDuration(InDurationMs);
        anim.SetInterpolator(new DecelerateInterpolator(1.2f));
        anim.AddListener(new PhaseListener(this, false, token));
        _inAnim = anim;
        anim.Start();
    }

    private void HandleInEnd(int token)
    {
        if (!_running || token != _token) return;
        var finished = _inAnim;
        _inAnim = null;
        if (finished != null)
        {
            try { finished.RemoveAllListeners(); } catch { }
        }
        Finish();
    }

    private void HandlePhaseCanceled(int token)
    {
        if (!_running || token != _token) return;
        _running = false;
        _onSwap = null;
        _outAnim = null;
        _inAnim = null;
        ResetRotation();
        RestoreHardwareLayer();
    }

    private void Finish()
    {
        _running = false;
        _onSwap = null;
        _outAnim = null;
        _inAnim = null;
        ResetRotation();
        RestoreHardwareLayer();
    }

    private void ApplyHardwareLayer()
    {
        try
        {
            _previousLayerType = _target.LayerType;
            if (_previousLayerType != LayerType.Hardware)
            {
                _target.SetLayerType(LayerType.Hardware, null);
                _hardwareLayerApplied = true;
            }
        }
        catch
        {
            _hardwareLayerApplied = false;
        }
    }

    private void RestoreHardwareLayer()
    {
        if (!_hardwareLayerApplied) return;
        _hardwareLayerApplied = false;
        try { _target.SetLayerType(_previousLayerType, null); } catch { }
    }

    private void SetRotation(float angle)
    {
        if (_property == "rotationX") _target.RotationX = angle;
        else _target.RotationY = angle;
    }

    private void ResetRotation()
    {
        _target.RotationX = 0f;
        _target.RotationY = 0f;
    }

    private sealed class PhaseListener : AnimatorListenerAdapter
    {
        private readonly TrackFlipAnimator _owner;
        private readonly bool _isOut;
        private readonly int _token;

        public PhaseListener(TrackFlipAnimator owner, bool isOut, int token)
        {
            _owner = owner;
            _isOut = isOut;
            _token = token;
        }

        public override void OnAnimationEnd(Animator animation)
        {
            if (_isOut) _owner.HandleOutEnd(_token);
            else _owner.HandleInEnd(_token);
        }

        public override void OnAnimationCancel(Animator animation)
        {
            _owner.HandlePhaseCanceled(_token);
        }
    }
}
