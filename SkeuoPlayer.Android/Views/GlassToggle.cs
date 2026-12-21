using System;
using Android.Content;
using Android.Graphics;
using Android.Views;
namespace SkeuoPlayer.Android.Views;
public sealed class GlassToggle : View
{
    private bool _checked;
    private readonly Paint _track = new Paint { AntiAlias = true };
    private readonly Paint _knob = new Paint { AntiAlias = true };
    private readonly Paint _rim = new Paint { AntiAlias = true };
    public Color OnColor { get; set; } = Color.Argb(255, 224, 168, 74);
    public Color OffColor { get; set; } = Color.Argb(90, 140, 140, 148);
    public Color KnobColor { get; set; } = Color.Argb(255, 250, 250, 252);
    public Color RimColor { get; set; } = Color.Argb(70, 255, 255, 255);
    public event Action<bool>? CheckedChanged;
    public GlassToggle(Context context) : base(context)
    {
        Clickable = true;
        Focusable = true;
        PressTricks.Attach(this);
    }
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
        }
    }
    public void SetCheckedSilently(bool value) => Checked = value;
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        SetMeasuredDimension((int)Dp(46), (int)Dp(27));
    }
    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        float w = Width;
        float h = Height;
        if (w <= 0 || h <= 0) return;
        float r = h / 2f;
        _track.Color = _checked ? OnColor : OffColor;
        canvas.DrawRoundRect(new RectF(0, 0, w, h), r, r, _track);
        if (!_checked)
        {
            _rim.Color = RimColor;
            _rim.SetStyle(Paint.Style.Stroke);
            _rim.StrokeWidth = Math.Max(1f, Dp(1f));
            canvas.DrawRoundRect(new RectF(0.5f, 0.5f, w - 0.5f, h - 0.5f), r, r, _rim);
        }
        float inset = Dp(3.2f);
        float knobR = r - inset;
        float knobX = _checked ? w - r : r;
        _knob.Color = KnobColor;
        canvas.DrawCircle(knobX, r, knobR, _knob);
    }
    public void Toggle()
    {
        Checked = !Checked;
        CheckedChanged?.Invoke(Checked);
    }
    private float Dp(float v)
    {
        var dm = Resources?.DisplayMetrics;
        return (dm?.Density ?? 1f) * v;
    }
}
