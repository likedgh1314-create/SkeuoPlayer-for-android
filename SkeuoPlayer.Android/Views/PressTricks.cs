using Android.Views;
using Android.Views.Animations;
namespace SkeuoPlayer.Android.Views;
internal static class PressTricks
{
    private const float PressScale = 0.90f;
    private const long PressInMs = 70L;
    private const long PressOutMs = 150L;
    private static readonly View.IOnTouchListener Listener = new PressListener();
    public static void Attach(View? view)
    {
        if (view == null) return;
        try { view.SetOnTouchListener(Listener); } catch { }
    }
    private sealed class PressListener : Java.Lang.Object, View.IOnTouchListener
    {
        public bool OnTouch(View? v, MotionEvent? e)
        {
            if (v == null || e == null) return false;
            try
            {
                switch (e.ActionMasked)
                {
                    case MotionEventActions.Down:
                        v.Animate().Cancel();
                        v.Animate().ScaleX(PressScale).ScaleY(PressScale).SetDuration(PressInMs).Start();
                        break;
                    case MotionEventActions.Up:
                    case MotionEventActions.Cancel:
                        v.Animate().Cancel();
                        v.Animate().ScaleX(1f).ScaleY(1f).SetDuration(PressOutMs)
                            .SetInterpolator(new OvershootInterpolator(1.6f)).Start();
                        break;
                }
            }
            catch { }
            return false;
        }
    }
}
