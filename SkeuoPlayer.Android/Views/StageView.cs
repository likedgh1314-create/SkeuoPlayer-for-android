using System;
using System.Threading;
using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Android.Views;

public class StageView : View
{
    private readonly Paint _panelPaint;
    private readonly Paint _rimPaint;
    private readonly Paint _titlePaint;
    private readonly Paint _subPaint;
    private readonly Paint _discPaint;
    private readonly Paint _groovePaint;
    private readonly Paint _linePaint;
    private readonly Paint _ledOnPaint;
    private readonly Paint _ledOffPaint;

    private Choreographer? _choreographer;
    private FrameCallback? _frameCallback;
    private bool _attached;
    private bool _frameScheduled;
    private bool _suspended;
    private long _lastFrameNanos;

    private float _discAngle;
    private float _discVelocity;
    private float _reelAngle;
    private float _reelVelocity;

    private float _armCurrent;

    private const float DiscTargetSpeed = 26f;
    private const float ReelTargetSpeed = 38f;
    private const float TickSeconds = 0.03f;

    public PlaybackController? Controller { get; set; }

    private TrackInfo? _track;
    private Bitmap? _cover;
    private ThemePalette? _palette;
    private PlayerThemeMode _mode = PlayerThemeMode.Cd;
    private bool _isPlaying;
    private float _progressFraction;

    public TrackInfo? Track
    {
        get => _track;
        set { _track = value; WakeTimer(); Invalidate(); }
    }

    public Bitmap? Cover
    {
        get => _cover;
        set { _cover = value; Invalidate(); }
    }

    public ThemePalette? Palette
    {
        get => _palette;
        set { _palette = value; Invalidate(); }
    }

    public PlayerThemeMode Mode
    {
        get => _mode;
        set { _mode = value; WakeTimer(); Invalidate(); }
    }

    public bool IsPlaying
    {
        get => _isPlaying;
        set { _isPlaying = value; WakeTimer(); }
    }

    public float ProgressFraction
    {
        get => _progressFraction;
        set { _progressFraction = value; WakeTimer(); }
    }

    public float DiscAngle
    {
        get => _discAngle;
        set => _discAngle = NormalizeAngle(value);
    }

    public float ReelAngle
    {
        get => _reelAngle;
        set => _reelAngle = NormalizeAngle(value);
    }

    public float ArmCurrent
    {
        get => _armCurrent;
        set => _armCurrent = Math.Max(0f, Math.Min(1f, value));
    }

    public long CurrentPositionMs { get; set; }

    public long TotalDurationMs { get; set; }

    private static float NormalizeAngle(float angle)
    {
        angle %= 360f;
        return angle < 0f ? angle + 360f : angle;
    }

    private struct CassetteStyle
    {
        public Color ShellTop;
        public Color ShellBottom;
        public Color GridLine;
        public Color Rim;
        public Color ScrewFace;
        public Color ScrewRim;
        public Color Card;
        public Color TitleText;
        public Color ArtistText;
        public Color IndexText;
        public Color BayTop;
        public Color BayBottom;
        public Color ReelHub;
        public Color SlotTop;
        public Color SlotBottom;
        public Color BadgeBg;
        public Color BadgeText;
        public Color ModelText;
        public Color SonyText;
        public string ModelName;
        public string PositionText;
    }

    public StageView(Context? context, IAttributeSet? attrs) : base(context, attrs)
    {
        _panelPaint = new Paint { AntiAlias = true };
        _panelPaint.SetStyle(Paint.Style.Fill);
        _rimPaint = new Paint { AntiAlias = true };
        _rimPaint.SetStyle(Paint.Style.Stroke);
        _rimPaint.StrokeWidth = 1.5f;
        _titlePaint = new Paint { AntiAlias = true, FakeBoldText = true, TextAlign = Paint.Align.Center };
        _subPaint = new Paint { AntiAlias = true, TextAlign = Paint.Align.Center };
        _discPaint = new Paint { AntiAlias = true };
        _discPaint.SetStyle(Paint.Style.Fill);
        _groovePaint = new Paint { AntiAlias = true };
        _groovePaint.SetStyle(Paint.Style.Stroke);
        _groovePaint.StrokeWidth = 0.8f;
        _linePaint = new Paint { AntiAlias = true };
        _linePaint.SetStyle(Paint.Style.Stroke);
        _linePaint.StrokeWidth = 1f;
        _ledOnPaint = new Paint { AntiAlias = true };
        _ledOnPaint.SetStyle(Paint.Style.Fill);
        _ledOffPaint = new Paint { AntiAlias = true };
        _ledOffPaint.SetStyle(Paint.Style.Fill);
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        _attached = true;
        _choreographer = Choreographer.Instance;
        _frameCallback ??= new FrameCallback(this);
        _lastFrameNanos = 0L;
        WakeTimer();
    }

    protected override void OnVisibilityChanged(View? changedView, ViewStates visibility)
    {
        base.OnVisibilityChanged(changedView, visibility);
        if (visibility == ViewStates.Visible)
        {
            WakeTimer();
        }
        else
        {
            CancelFrame();
        }
    }

    internal void SuspendAnimation()
    {
        _suspended = true;
        CancelFrame();
    }

    internal void ResumeAnimation()
    {
        _suspended = false;
        WakeTimer();
    }

    internal void WakeTimer()
    {
        if (global::Android.OS.Looper.MyLooper() != global::Android.OS.Looper.MainLooper)
        {
            Post(WakeTimer);
            return;
        }
        if (!_attached || _suspended) return;
        if (!IsShown)
        {
            CancelFrame();
            return;
        }
        ScheduleFrame();
    }

    private void ScheduleFrame()
    {
        if (_frameScheduled || !_attached || _suspended) return;
        var choreographer = _choreographer;
        var callback = _frameCallback;
        if (choreographer == null || callback == null) return;
        try
        {
            choreographer.PostFrameCallback(callback);
            _frameScheduled = true;
        }
        catch
        {
            _frameScheduled = false;
        }
    }

    private void CancelFrame()
    {
        var choreographer = _choreographer;
        var callback = _frameCallback;
        if (_frameScheduled && choreographer != null && callback != null)
        {
            try { choreographer.RemoveFrameCallback(callback); } catch { }
        }
        _frameScheduled = false;
        _lastFrameNanos = 0L;
    }

    private void HandleFrame(long frameTimeNanos)
    {
        _frameScheduled = false;
        if (!_attached || _suspended) return;
        if (!IsShown)
        {
            _lastFrameNanos = 0L;
            return;
        }

        long now = frameTimeNanos;
        float dt = _lastFrameNanos > 0L ? (now - _lastFrameNanos) / 1000000000f : TickSeconds;
        _lastFrameNanos = now;
        if (dt <= 0f) dt = 1f / 60f;
        if (dt > 0.1f) dt = 0.1f;
        Tick(dt);
    }

    private void Tick(float dt)
    {
        float scale = dt / TickSeconds;
        float discDecay = (float)Math.Pow(0.94, scale);
        float discBlend = 1f - discDecay;
        float armBlend = 1f - (float)Math.Pow(0.96, scale);

        if (IsPlaying)
        {
            _discVelocity += (DiscTargetSpeed - _discVelocity) * discBlend;
            _reelVelocity += (ReelTargetSpeed - _reelVelocity) * discBlend;
        }
        else
        {
            _discVelocity *= discDecay;
            _reelVelocity *= discDecay;
            if (Math.Abs(_discVelocity) < 0.05f) _discVelocity = 0f;
            if (Math.Abs(_reelVelocity) < 0.05f) _reelVelocity = 0f;
        }

        _discAngle += _discVelocity * dt;
        _reelAngle += _reelVelocity * dt;
        if (_discAngle >= 360f) _discAngle -= 360f;
        if (_reelAngle >= 360f) _reelAngle -= 360f;

        float armTarget = Math.Max(0f, Math.Min(1f, ProgressFraction));
        _armCurrent += (armTarget - _armCurrent) * armBlend;

        bool moving = IsPlaying
                      || Math.Abs(_discVelocity) > 0.01f
                      || Math.Abs(_reelVelocity) > 0.01f
                      || Math.Abs(armTarget - _armCurrent) > 0.0004f;

        if (!moving)
        {
            _discVelocity = 0f;
            _reelVelocity = 0f;
            _armCurrent = armTarget;
            _lastFrameNanos = 0L;
            Invalidate();
            return;
        }

        Invalidate();
        ScheduleFrame();
    }

    protected override void OnDetachedFromWindow()
    {
        CancelFrame();
        _attached = false;
        _choreographer = null;
        _frameCallback = null;
        base.OnDetachedFromWindow();
    }

    private sealed class FrameCallback : global::Java.Lang.Object, Choreographer.IFrameCallback
    {
        private readonly StageView _owner;

        public FrameCallback(StageView owner) => _owner = owner;

        public void DoFrame(long frameTimeNanos) => _owner.HandleFrame(frameTimeNanos);
    }

    private static Color C(RgbaColor c) => Color.Argb(c.A, c.R, c.G, c.B);

    private void ResetStroke()
    {
        _rimPaint.StrokeWidth = 1.5f;
        _rimPaint.SetShader(null);
        _panelPaint.SetShader(null);
        _discPaint.SetShader(null);
        _linePaint.StrokeWidth = 1f;
        _linePaint.SetShader(null);
        _groovePaint.StrokeWidth = 0.8f;
    }

    private static CassetteStyle ResolveCassetteStyle(TapeGrade grade)
    {
        switch (grade)
        {
            case TapeGrade.HiResMetallic:
                return new CassetteStyle
                {
                    ShellTop = Color.Argb(255, 42, 31, 17),
                    ShellBottom = Color.Argb(255, 22, 16, 10),
                    GridLine = Color.Argb(42, 190, 150, 62),
                    Rim = Color.Argb(220, 192, 112, 60),
                    ScrewFace = Color.Argb(255, 96, 74, 40),
                    ScrewRim = Color.Argb(220, 192, 112, 60),
                    Card = Color.Argb(255, 248, 240, 218),
                    TitleText = Color.Argb(255, 50, 36, 16),
                    ArtistText = Color.Argb(255, 120, 86, 30),
                    IndexText = Color.Argb(255, 140, 110, 60),
                    BayTop = Color.Argb(255, 34, 26, 14),
                    BayBottom = Color.Argb(255, 16, 12, 8),
                    ReelHub = Color.Argb(255, 236, 224, 190),
                    SlotTop = Color.Argb(255, 74, 58, 28),
                    SlotBottom = Color.Argb(255, 40, 30, 16),
                    BadgeBg = Color.Argb(255, 28, 20, 10),
                    BadgeText = Color.Argb(255, 236, 200, 110),
                    ModelText = Color.Argb(255, 236, 196, 90),
                    SonyText = Color.Argb(255, 248, 214, 120),
                    ModelName = "HR-46",
                    PositionText = "TYPE IV (METAL) POSITION",
                };
            case TapeGrade.CdUcx:
                return new CassetteStyle
                {
                    ShellTop = Color.Argb(255, 44, 45, 48),
                    ShellBottom = Color.Argb(255, 24, 25, 27),
                    GridLine = Color.Argb(32, 170, 178, 188),
                    Rim = Color.Argb(226, 226, 228, 232),
                    ScrewFace = Color.Argb(255, 84, 86, 90),
                    ScrewRim = Color.Argb(210, 210, 212, 216),
                    Card = Color.Argb(255, 232, 234, 236),
                    TitleText = Color.Argb(255, 34, 35, 38),
                    ArtistText = Color.Argb(255, 78, 80, 86),
                    IndexText = Color.Argb(255, 130, 132, 138),
                    BayTop = Color.Argb(255, 34, 35, 37),
                    BayBottom = Color.Argb(255, 16, 16, 17),
                    ReelHub = Color.Argb(255, 230, 231, 233),
                    SlotTop = Color.Argb(255, 62, 63, 66),
                    SlotBottom = Color.Argb(255, 34, 35, 37),
                    BadgeBg = Color.Argb(255, 24, 25, 27),
                    BadgeText = Color.Argb(255, 214, 216, 220),
                    ModelText = Color.Argb(255, 224, 226, 230),
                    SonyText = Color.Argb(255, 236, 238, 240),
                    ModelName = "CD-UX",
                    PositionText = "TYPE II (CrO2) POSITION",
                };
            default:
                return new CassetteStyle
                {
                    ShellTop = Color.Argb(255, 28, 27, 25),
                    ShellBottom = Color.Argb(255, 16, 15, 14),
                    GridLine = Color.Argb(32, 160, 156, 148),
                    Rim = Color.Argb(130, 120, 118, 114),
                    ScrewFace = Color.Argb(255, 76, 74, 70),
                    ScrewRim = Color.Argb(150, 165, 162, 156),
                    Card = Color.Argb(255, 224, 222, 218),
                    TitleText = Color.Argb(255, 34, 33, 31),
                    ArtistText = Color.Argb(255, 68, 66, 62),
                    IndexText = Color.Argb(255, 88, 86, 82),
                    BayTop = Color.Argb(255, 36, 35, 33),
                    BayBottom = Color.Argb(255, 16, 15, 14),
                    ReelHub = Color.Argb(255, 228, 226, 220),
                    SlotTop = Color.Argb(255, 58, 57, 55),
                    SlotBottom = Color.Argb(255, 34, 33, 31),
                    BadgeBg = Color.Argb(235, 24, 23, 21),
                    BadgeText = Color.Argb(235, 198, 194, 186),
                    ModelText = Color.Argb(215, 168, 164, 156),
                    SonyText = Color.Argb(225, 182, 178, 170),
                    ModelName = "JHF 46",
                    PositionText = "TYPE I (NORMAL) POSITION",
                };
        }
    }

    private void DrawCover(Canvas canvas)
    {
        if (Cover == null || Cover.IsRecycled) return;
        float side = Math.Min(Width, Height) * 0.84f;
        float left = (Width - side) / 2f;
        float top = (Height - side) / 2f;
        var dst = new RectF(left, top, left + side, top + side);

        _discPaint.Color = Color.Argb(255, 34, 34, 36);
        canvas.DrawRect(dst, _discPaint);

        var srcRect = new Rect(0, 0, Cover.Width, Cover.Height);
        var dstRect = new Rect((int)left, (int)top, (int)(left + side), (int)(top + side));
        canvas.DrawBitmap(Cover, srcRect, dstRect, null);

        _rimPaint.Color = Color.Argb(90, 255, 255, 255);
        canvas.DrawRect(dst, _rimPaint);
        ResetStroke();
    }

    protected override void OnDraw(Canvas canvas)
    {
        var pal = Palette ?? new ThemePalette { WindowBg = RgbaColor.FromRgb(18, 18, 20) };

        if (Mode == PlayerThemeMode.Default)
        {
            if (Cover != null) DrawCover(canvas);
            if (Track != null && Track.IsHiRes)
            {
                float side = Math.Min(Width, Height) * 0.84f;
                float left = (Width - side) / 2f;
                float top = (Height - side) / 2f;

                DrawHiresBadge(canvas, new RectF(left, top, left + side, top + side));
            }
            return;
        }

        var bounds = new RectF(8f, 8f, Math.Max(16f, Width - 8f), Math.Max(16f, Height - 8f));
        var grade = Track == null ? TapeGrade.StandardJhf : GradeResolver.Resolve(Track);

        switch (Mode)
        {
            case PlayerThemeMode.Cassette:
                DrawCassetteStage(canvas, bounds, Track, grade);
                break;
            case PlayerThemeMode.Vinyl:
                DrawVinylStage(canvas, bounds, Track, grade, pal);
                break;
            default:
                DrawCdStage(canvas, bounds, Track, grade, pal);
                break;
        }
    }

    private void DrawCdStage(Canvas canvas, RectF body, TrackInfo? track, TapeGrade grade, ThemePalette pal)
    {
        ResetStroke();

        var shadow = new RectF(body.Left + 2.5f, body.Top + 4f, body.Right + 2.5f, body.Bottom + 4f);
        _panelPaint.Color = Color.Argb(58, 0, 0, 0);
        canvas.DrawRoundRect(shadow, 8f, 8f, _panelPaint);

        CdSkin skin = ResolveCdSkin(grade);
        Color accentOrange = skin.KeyAccent;

        _panelPaint.SetShader(new LinearGradient(
            body.Left, body.Top, body.Right, body.Bottom,
            skin.BodyTop, skin.BodyBottom, Shader.TileMode.Clamp));
        canvas.DrawRoundRect(body, 8f, 8f, _panelPaint);
        _panelPaint.SetShader(null);

        if (skin.Sheen > 0)
        {
            int sheenSave = canvas.Save();
            var bodyClip = new Path();
            bodyClip.AddRoundRect(body, 8f, 8f, Path.Direction.Cw);
            canvas.ClipPath(bodyClip);
            _panelPaint.SetShader(new LinearGradient(
                body.Left, body.Top + body.Height() * 0.04f,
                body.Right, body.Top + body.Height() * 0.46f,
                Color.Argb(skin.Sheen, skin.SheenTint.R, skin.SheenTint.G, skin.SheenTint.B),
                Color.Argb(0, skin.SheenTint.R, skin.SheenTint.G, skin.SheenTint.B),
                Shader.TileMode.Clamp));
            canvas.DrawRect(body, _panelPaint);
            _panelPaint.SetShader(null);
            canvas.RestoreToCount(sheenSave);
        }

        _rimPaint.Color = skin.Rim;
        _rimPaint.StrokeWidth = skin.RimWidth;
        canvas.DrawRoundRect(body, 8f, 8f, _rimPaint);

        if (skin.InnerTrim > 0)
        {
            _rimPaint.Color = Color.Argb(skin.InnerTrim, skin.Rim.R, skin.Rim.G, skin.Rim.B);
            _rimPaint.StrokeWidth = 1f;
            canvas.DrawRoundRect(
                new RectF(body.Left + 3.5f, body.Top + 3.5f, body.Right - 3.5f, body.Bottom - 3.5f),
                6f, 6f, _rimPaint);
        }

        float sidePanelW = Math.Max(42f, body.Width() * 0.175f);
        var sidePanel = new RectF(body.Right - sidePanelW, body.Top + 2f, body.Right - 2f, body.Bottom - 2f);
        _panelPaint.Color = Color.Argb(skin.PanelAlpha, 255, 255, 255);
        canvas.DrawRect(sidePanel, _panelPaint);

        _linePaint.Color = skin.PanelDivider;
        _linePaint.StrokeWidth = 1.2f;
        canvas.DrawLine(sidePanel.Left, sidePanel.Top + 4f, sidePanel.Left, sidePanel.Bottom - 4f, _linePaint);

        var deckArea = new RectF(body.Left + 4f, body.Top + 4f, sidePanel.Left - 4f, body.Bottom - 4f);

        float hingeW = Math.Max(8f, deckArea.Width() * 0.042f);
        float hingeH = Math.Max(6f, deckArea.Height() * 0.045f);
        float[] hingeXs =
        {
            deckArea.Left + deckArea.Width() * 0.24f,
            deckArea.Left + deckArea.Width() * 0.68f
        };
        foreach (float hx in hingeXs)
        {
            _panelPaint.Color = Color.Argb(255, 66, 64, 60);
            canvas.DrawRect(hx, body.Top + 1f, hx + hingeW, body.Top + 1f + hingeH, _panelPaint);
        }

        float wellR = Math.Min(deckArea.Width() * 0.43f, deckArea.Height() * 0.41f);
        var wellC = new PointF(deckArea.Left + deckArea.Width() * 0.48f, deckArea.Top + deckArea.Height() * 0.47f);

        _discPaint.Color = Color.Argb(95, 128, 124, 118);
        canvas.DrawCircle(wellC.X + 1.5f, wellC.Y + 2f, wellR + 3f, _discPaint);
        _discPaint.Color = skin.WellFill;
        canvas.DrawCircle(wellC.X, wellC.Y, wellR + 1.5f, _discPaint);
        _rimPaint.Color = Color.Argb(skin.WellRim, 255, 255, 255);
        _rimPaint.StrokeWidth = 1.4f;
        canvas.DrawCircle(wellC.X, wellC.Y, wellR + 1.5f, _rimPaint);

        float sledLeft = wellC.X - wellR * 0.14f;
        float sledTop = wellC.Y - wellR * 0.12f;
        float sledRight = deckArea.Right - 4f;
        float sledBottom = wellC.Y + wellR * 0.88f;
        float cut = Math.Min(wellR * 0.34f, (sledRight - sledLeft) * 0.32f);

        var sledPath = new Path();
        sledPath.MoveTo(sledLeft + wellR * 0.22f, sledTop);
        sledPath.LineTo(sledRight, sledTop);
        sledPath.LineTo(sledRight, sledBottom);
        sledPath.LineTo(sledLeft + cut, sledBottom);
        sledPath.LineTo(sledLeft, sledBottom - cut);
        sledPath.LineTo(sledLeft, sledTop + wellR * 0.22f);
        sledPath.Close();

        _panelPaint.Color = skin.SledFill;
        canvas.DrawPath(sledPath, _panelPaint);
        _rimPaint.Color = Color.Argb(145, 130, 126, 120);
        _rimPaint.StrokeWidth = 1.1f;
        canvas.DrawPath(sledPath, _rimPaint);

        var railSlot = new RectF(wellC.X + wellR * 0.24f, wellC.Y - wellR * 0.06f,
                               sledRight - 6f, wellC.Y + wellR * 0.11f);
        _panelPaint.Color = Color.Argb(255, 68, 66, 62);
        canvas.DrawRect(railSlot, _panelPaint);
        _panelPaint.SetShader(new LinearGradient(
            railSlot.Left + 18f, railSlot.Top, railSlot.Right, railSlot.Bottom,
            Color.Argb(220, 178, 156, 112),
            Color.Argb(220, 118, 102, 74),
            Shader.TileMode.Clamp));
        canvas.DrawRect(railSlot.Left + 18f, railSlot.Top + 1.5f, railSlot.Right - 2f, railSlot.Bottom - 1.5f, _panelPaint);
        _panelPaint.SetShader(null);

        float lensX = railSlot.Left + 12f;
        float lensY = railSlot.CenterY();
        _discPaint.Color = Color.Argb(255, 36, 35, 33);
        canvas.DrawCircle(lensX, lensY, Math.Max(4.5f, wellR * 0.065f), _discPaint);
        _rimPaint.Color = Color.Argb(210, 210, 214, 220);
        _rimPaint.StrokeWidth = 1.1f;
        canvas.DrawCircle(lensX, lensY, Math.Max(3.2f, wellR * 0.045f), _rimPaint);

        float discR = wellR * 0.90f;
        DrawRealisticCdDisc(canvas, wellC, discR, track, grade);

        float hubR = Math.Max(12f, discR * 0.19f);
        _discPaint.Color = skin.HubFill;
        canvas.DrawCircle(wellC.X, wellC.Y, hubR, _discPaint);
        _rimPaint.Color = Color.Argb(165, 148, 144, 138);
        _rimPaint.StrokeWidth = 1.2f;
        canvas.DrawCircle(wellC.X, wellC.Y, hubR, _rimPaint);

        for (int i = 0; i < 6; i++)
        {
            double a = (i * 60.0 - 90.0) * Math.PI / 180.0;
            float dx = wellC.X + (float)Math.Cos(a) * hubR * 0.68f;
            float dy = wellC.Y + (float)Math.Sin(a) * hubR * 0.68f;
            _discPaint.Color = (i % 2 == 0) ? accentOrange : Color.Argb(255, 72, 118, 178);
            canvas.DrawCircle(dx, dy, Math.Max(1.8f, hubR * 0.13f), _discPaint);
        }

        _discPaint.Color = Color.Argb(255, 42, 40, 38);
        canvas.DrawCircle(wellC.X, wellC.Y, Math.Max(2.5f, hubR * 0.22f), _discPaint);

        string[] keySymbols = { "||", "■", "▪", "▶", "▶" };
        float keyStartTop = body.Top + body.Height() * 0.12f;
        float keySpan = body.Height() * 0.56f;
        float keyGap = keySpan / 5f;
        float keyBarW = Math.Max(16f, sidePanel.Width() * 0.56f);
        float keyBarH = Math.Max(7f, Math.Min(11f, body.Height() * 0.036f));
        float keyBarLeft = sidePanel.Right - keyBarW - 4f;

        for (int i = 0; i < 5; i++)
        {
            float ky = keyStartTop + i * keyGap;
            bool isPlayKey = (i == 4);
            bool active = (IsPlaying && i == 4) || (!IsPlaying && i == 1);

            _subPaint.TextAlign = Paint.Align.Center;
            _subPaint.TextSize = Math.Max(8f, Math.Min(11f, sidePanel.Width() * 0.22f));
            _subPaint.Color = isPlayKey ? accentOrange : skin.KeySymbol;
            canvas.DrawText(keySymbols[i], sidePanel.Left + (keyBarLeft - sidePanel.Left) * 0.52f,
                ky + keyBarH * 0.82f, _subPaint);

            var kRect = new RectF(keyBarLeft, ky, keyBarLeft + keyBarW, ky + keyBarH);
            _panelPaint.Color = isPlayKey
                ? (active ? skin.KeyAccentLit : accentOrange)
                : (active ? skin.KeyActive : skin.KeyIdle);
            canvas.DrawRoundRect(kRect, 2.5f, 2.5f, _panelPaint);

            _rimPaint.Color = isPlayKey
                ? Color.Argb(180, 255, 200, 155)
                : Color.Argb(90, 255, 255, 255);
            _rimPaint.StrokeWidth = 0.9f;
            canvas.DrawRoundRect(kRect, 2.5f, 2.5f, _rimPaint);
        }

        float dialSize = Math.Min(sidePanel.Width() * 0.72f, body.Height() * 0.19f);
        float dialLeft = sidePanel.Left + (sidePanel.Width() - dialSize) * 0.55f;

        float dialTop = body.Bottom - dialSize - Math.Max(16f, body.Height() * 0.078f);
        var dialRect = new RectF(dialLeft, dialTop, dialLeft + dialSize, dialTop + dialSize);

        _panelPaint.Color = Color.Argb(85, 0, 0, 0);
        canvas.DrawRoundRect(new RectF(dialRect.Left + 1.5f, dialRect.Top + 2f, dialRect.Right + 1.5f, dialRect.Bottom + 2f),
            3f, 3f, _panelPaint);

        _panelPaint.Color = skin.DialFill;
        canvas.DrawRoundRect(dialRect, 3f, 3f, _panelPaint);
        _rimPaint.Color = Color.Argb(130, 120, 116, 110);
        _rimPaint.StrokeWidth = 1f;
        canvas.DrawRoundRect(dialRect, 3f, 3f, _rimPaint);

        _subPaint.TextAlign = Paint.Align.Center;
        _subPaint.TextSize = Math.Max(8f, dialSize * 0.24f);
        _subPaint.Color = Color.Argb(210, 68, 66, 62);
        canvas.DrawText("+", dialRect.CenterX(), dialRect.Top - 3f, _subPaint);
        float minusY = Math.Min(dialRect.Bottom + dialSize * 0.30f, body.Bottom - 4f);
        canvas.DrawText("-", dialRect.CenterX(), minusY, _subPaint);

        _subPaint.TextAlign = Paint.Align.Left;
        _subPaint.Color = Color.Argb(255, 212, 68, 56);
        _subPaint.TextSize = Math.Max(11f, Math.Min(14f, deckArea.Width() * 0.055f));
        float bottomBaselineY = body.Bottom - Math.Max(8f, body.Height() * 0.032f);
        canvas.DrawText("R300", deckArea.Left + 6f, bottomBaselineY, _subPaint);

        float ledH = Math.Max(22f, Math.Min(30f, body.Height() * 0.115f));
        float ledW = Math.Max(116f, Math.Min(deckArea.Width() * 0.56f, 210f));
        float ledLeft = deckArea.Left + (deckArea.Width() - ledW) * 0.64f;
        if (ledLeft + ledW > deckArea.Right - 4f)
            ledLeft = Math.Max(deckArea.Left + 58f, deckArea.Right - ledW - 4f);
        float ledTop = body.Bottom - ledH - Math.Max(5f, body.Height() * 0.02f);

        var lcd = new RectF(ledLeft, ledTop, ledLeft + ledW, ledTop + ledH);
        _panelPaint.Color = Color.Argb(255, 16, 16, 15);
        canvas.DrawRoundRect(lcd, 4f, 4f, _panelPaint);
        _rimPaint.Color = Color.Argb(220, 112, 108, 100);
        _rimPaint.StrokeWidth = 1.2f;
        canvas.DrawRoundRect(lcd, 4f, 4f, _rimPaint);

        long cur = Controller?.GetCurrentPositionMs() ?? CurrentPositionMs;
        long total = Controller?.TotalDurationMs ?? TotalDurationMs;
        DrawLedClock(canvas, lcd, cur, total, skin.LedOn);

        _subPaint.TextAlign = Paint.Align.Center;
        ResetStroke();
    }

    private void DrawRealisticCdDisc(Canvas canvas, PointF c, float r, TrackInfo? track, TapeGrade grade)
    {
        if (r <= 6f) return;

        CdSkin skin = ResolveCdSkin(grade);

        _discPaint.SetShader(new LinearGradient(
            c.X - r, c.Y - r, c.X + r, c.Y + r,
            skin.DiscLight, skin.DiscDeep, Shader.TileMode.Clamp));
        canvas.DrawCircle(c.X, c.Y, r, _discPaint);
        _discPaint.SetShader(null);

        int saveCount = canvas.Save();
        var discClip = new Path();
        discClip.AddCircle(c.X, c.Y, r * 0.995f, Path.Direction.Cw);
        canvas.ClipPath(discClip);

        _groovePaint.StrokeWidth = 0.75f;
        float grooveStep = Math.Max(2.9f, r * skin.GrooveStep);
        for (float rad = r * 0.30f; rad < r * 0.95f; rad += grooveStep)
        {
            _groovePaint.Color = Color.Argb(skin.GrooveAlpha,
                skin.GrooveTint.R, skin.GrooveTint.G, skin.GrooveTint.B);
            canvas.DrawCircle(c.X, c.Y, rad, _groovePaint);
        }

        _groovePaint.Color = Color.Argb(28, 30, 28, 24);
        _groovePaint.StrokeWidth = Math.Max(2f, r * 0.03f);
        canvas.DrawCircle(c.X, c.Y, r * 0.965f, _groovePaint);

        canvas.Save();
        canvas.Rotate(_discAngle, c.X, c.Y);
        var sheenRect = new RectF(c.X - r, c.Y - r, c.X + r, c.Y + r);

        _discPaint.Color = Color.Argb(skin.SheenArcA, skin.ArcA.R, skin.ArcA.G, skin.ArcA.B);
        canvas.DrawArc(sheenRect, -38f, 40f, true, _discPaint);

        _discPaint.Color = Color.Argb(skin.SheenArcB, skin.ArcB.R, skin.ArcB.G, skin.ArcB.B);
        canvas.DrawArc(sheenRect, 24f, 30f, true, _discPaint);

        _discPaint.Color = Color.Argb(skin.SheenArcC, skin.ArcC.R, skin.ArcC.G, skin.ArcC.B);
        canvas.DrawArc(sheenRect, 148f, 34f, true, _discPaint);

        if (skin.SheenArcHi > 0)
        {
            _groovePaint.Color = Color.Argb(skin.SheenArcHi, 255, 255, 255);
            _groovePaint.StrokeWidth = Math.Max(1.2f, r * 0.014f);
            canvas.DrawArc(new RectF(c.X - r * 0.965f, c.Y - r * 0.965f, c.X + r * 0.965f, c.Y + r * 0.965f),
                -30f, 58f, false, _groovePaint);
        }

        if (skin.Streak > 0)
        {
            _groovePaint.Color = Color.Argb(skin.Streak, 255, 255, 255);
            _groovePaint.StrokeWidth = Math.Max(1f, r * 0.012f);
            canvas.DrawLine(c.X - r * 0.88f, c.Y - r * 0.30f, c.X + r * 0.88f, c.Y + r * 0.24f, _groovePaint);
        }
        canvas.Restore();

        if (Cover != null && !Cover.IsRecycled)
        {
            float artR = r * 0.56f;
            var artRect = new RectF(c.X - artR, c.Y - artR, c.X + artR, c.Y + artR);
            var artClip = new Path();
            artClip.AddCircle(c.X, c.Y, artR, Path.Direction.Cw);
            int artSave = canvas.Save();
            canvas.ClipPath(artClip);
            canvas.DrawBitmap(Cover, new Rect(0, 0, Cover.Width, Cover.Height), artRect, null);
            _discPaint.Color = Color.Argb(skin.CoverVeil, 18, 20, 24);
            canvas.DrawCircle(c.X, c.Y, artR, _discPaint);
            canvas.RestoreToCount(artSave);

            _rimPaint.Color = Color.Argb(skin.CoverRing, 255, 255, 255);
            _rimPaint.StrokeWidth = Math.Max(0.8f, r * 0.008f);
            canvas.DrawCircle(c.X, c.Y, artR, _rimPaint);
        }
        else if (track != null)
        {
            _titlePaint.Color = skin.TitleText;
            DrawFitText(canvas, track.DisplayTitle ?? string.Empty, c.X, c.Y - r * 0.34f,
                r * 1.15f, Math.Max(8.5f, r * 0.088f), _titlePaint);
            _subPaint.Color = skin.SubText;
            DrawFitText(canvas, track.DisplayArtist ?? string.Empty, c.X, c.Y + r * 0.44f,
                r * 1.05f, Math.Max(7.5f, r * 0.072f), _subPaint);
        }

        DrawCdGradeTag(canvas, c, r, skin);

        canvas.RestoreToCount(saveCount);

        _rimPaint.Color = skin.Rim;
        _rimPaint.StrokeWidth = Math.Max(1.3f, r * 0.014f);
        canvas.DrawCircle(c.X, c.Y, r, _rimPaint);

        if (skin.RimInner > 0)
        {
            _rimPaint.Color = Color.Argb(skin.RimInner, skin.Rim.R, skin.Rim.G, skin.Rim.B);
            _rimPaint.StrokeWidth = 1f;
            canvas.DrawCircle(c.X, c.Y, r * 0.975f, _rimPaint);
        }
    }

    private void DrawCdGradeTag(Canvas canvas, PointF c, float r, CdSkin skin)
    {
        if (string.IsNullOrEmpty(skin.DiscTag)) return;

        float ang = 212f * (float)Math.PI / 180f;
        float tagCx = c.X + (float)Math.Cos(ang) * r * 0.78f;
        float tagCy = c.Y + (float)Math.Sin(ang) * r * 0.78f;

        _subPaint.TextAlign = Paint.Align.Center;
        _subPaint.TextSize = Math.Max(6.5f, r * 0.072f);
        float tw = _subPaint.MeasureText(skin.DiscTag);
        float padX = Math.Max(3.5f, r * 0.035f);
        float tagH = _subPaint.TextSize * 1.55f;
        var tag = new RectF(tagCx - tw / 2f - padX, tagCy - tagH / 2f,
                            tagCx + tw / 2f + padX, tagCy + tagH / 2f);

        _panelPaint.Color = skin.DiscTagBg;
        canvas.DrawRoundRect(tag, tagH * 0.28f, tagH * 0.28f, _panelPaint);
        _rimPaint.Color = skin.DiscTagRim;
        _rimPaint.StrokeWidth = 0.9f;
        canvas.DrawRoundRect(tag, tagH * 0.28f, tagH * 0.28f, _rimPaint);

        _subPaint.Color = skin.DiscTagFg;
        canvas.DrawText(skin.DiscTag, tagCx, tagCy + _subPaint.TextSize * 0.35f, _subPaint);
    }

    private void DrawCassetteStage(Canvas canvas, RectF body, TrackInfo? track, TapeGrade grade)
    {
        ResetStroke();
        var st = ResolveCassetteStyle(grade);

        const float HeightToWidth = 1.56f;
        float h = body.Height() * 0.96f;
        float w = h / HeightToWidth;
        if (w > body.Width() * 0.92f)
        {
            w = body.Width() * 0.92f;
            h = w * HeightToWidth;
        }
        if (w < 64f || h < 80f) return;

        float left = body.Left + (body.Width() - w) / 2f;
        float top = body.Top + (body.Height() - h) / 2f;
        var shell = new RectF(left, top, left + w, top + h);
        float cornerR = Math.Max(6f, w * 0.045f);

        _panelPaint.SetShader(new LinearGradient(
            shell.Left, shell.Top, shell.Right, shell.Bottom,
            st.ShellTop,
            st.ShellBottom,
            Shader.TileMode.Clamp));
        canvas.DrawRoundRect(shell, cornerR, cornerR, _panelPaint);
        _panelPaint.SetShader(null);

        int shellSave = canvas.Save();
        var shellClip = new Path();
        shellClip.AddRoundRect(shell, cornerR, cornerR, Path.Direction.Cw);
        canvas.ClipPath(shellClip);

        float gridStep = Math.Max(5f, w * 0.028f);
        _linePaint.Color = st.GridLine;
        _linePaint.StrokeWidth = 0.85f;
        for (float gx = shell.Left + gridStep; gx < shell.Right; gx += gridStep)
            canvas.DrawLine(gx, shell.Top, gx, shell.Bottom, _linePaint);
        for (float gy = shell.Top + gridStep; gy < shell.Bottom; gy += gridStep)
            canvas.DrawLine(shell.Left, gy, shell.Right, gy, _linePaint);

        _groovePaint.Color = Color.Argb(45, 255, 255, 255);
        _groovePaint.StrokeWidth = 0.6f;
        for (float gx = shell.Left + gridStep * 0.5f; gx < shell.Right; gx += gridStep)
        {
            for (float gy = shell.Top + gridStep * 0.5f; gy < shell.Bottom; gy += gridStep)
                canvas.DrawPoint(gx, gy, _groovePaint);
        }

        _rimPaint.Color = st.Rim;
        _rimPaint.StrokeWidth = 1.4f;
        canvas.DrawRoundRect(shell, cornerR, cornerR, _rimPaint);

        float screwInsetX = Math.Max(10f, w * 0.055f);
        float screwInsetY = Math.Max(10f, h * 0.036f);
        float screwR = Math.Max(5.5f, w * 0.034f);
        DrawCrossScrew(canvas, shell.Left + screwInsetX, shell.Top + screwInsetY, screwR, st.ScrewFace, st.ScrewRim);
        DrawCrossScrew(canvas, shell.Right - screwInsetX, shell.Top + screwInsetY, screwR, st.ScrewFace, st.ScrewRim);
        DrawCrossScrew(canvas, shell.Left + screwInsetX, shell.Bottom - screwInsetY, screwR, st.ScrewFace, st.ScrewRim);
        DrawCrossScrew(canvas, shell.Right - screwInsetX, shell.Bottom - screwInsetY, screwR, st.ScrewFace, st.ScrewRim);

        canvas.Save();
        float topSonyX = shell.Left + w * 0.045f;
        float topSonyY = shell.Top + h * 0.115f;
        canvas.Rotate(-90f, topSonyX, topSonyY);
        _subPaint.Color = Color.Argb(180, 155, 152, 146);
        DrawFitText(canvas, "SONY", topSonyX, topSonyY + 3f, h * 0.12f, Math.Max(8.5f, w * 0.033f), _subPaint);
        canvas.Restore();

        float arrowBottomY = shell.Bottom - screwInsetY;
        float upArrowX = shell.Left + screwInsetX;
        _linePaint.Color = Color.Argb(170, 146, 142, 136);
        _linePaint.StrokeWidth = 1.3f;
        canvas.DrawLine(upArrowX, arrowBottomY - h * 0.036f, upArrowX, arrowBottomY - h * 0.008f, _linePaint);
        canvas.DrawLine(upArrowX - 4.5f, arrowBottomY - h * 0.028f, upArrowX, arrowBottomY - h * 0.036f, _linePaint);
        canvas.DrawLine(upArrowX + 4.5f, arrowBottomY - h * 0.028f, upArrowX, arrowBottomY - h * 0.036f, _linePaint);

        _titlePaint.Color = Color.Argb(235, 188, 184, 176);
        DrawFitText(canvas, "A", shell.CenterX(), shell.Bottom - h * 0.022f,
            w * 0.14f, Math.Max(15f, w * 0.072f), _titlePaint);

        float rightArrowX = shell.Right - w * 0.14f;
        float rightArrowY = shell.Bottom - h * 0.032f;
        canvas.DrawLine(rightArrowX - w * 0.085f, rightArrowY, rightArrowX + w * 0.032f, rightArrowY, _linePaint);
        canvas.DrawLine(rightArrowX + w * 0.016f, rightArrowY - 4.5f, rightArrowX + w * 0.032f, rightArrowY, _linePaint);
        canvas.DrawLine(rightArrowX + w * 0.016f, rightArrowY + 4.5f, rightArrowX + w * 0.032f, rightArrowY, _linePaint);

        var card = new RectF(
            shell.Left + w * 0.082f,
            shell.Top + h * 0.072f,
            shell.Left + w * 0.315f,
            shell.Bottom - h * 0.072f);

        _panelPaint.Color = st.Card;
        canvas.DrawRect(card, _panelPaint);

        int cardSave = canvas.Save();
        canvas.ClipRect(card);

        float dividerX = card.Right - card.Width() * 0.16f;
        _linePaint.Color = Color.Argb(180, 140, 138, 134);
        _linePaint.StrokeWidth = 1.1f;
        canvas.DrawLine(dividerX, card.Top + card.Height() * 0.03f, dividerX, card.Bottom - card.Height() * 0.02f, _linePaint);

        string titleText = string.IsNullOrWhiteSpace(track?.DisplayTitle) ? "100% ちゅ～学生（100%中学生）" : track!.DisplayTitle!;
        string artistText = string.IsNullOrWhiteSpace(track?.DisplayArtist) ? "七森中☆ごらく部" : track!.DisplayArtist!;

        canvas.Save();
        float indexCx = card.Left + card.Width() * 0.28f;
        float indexCy = card.Bottom - card.Height() * 0.11f;
        canvas.Rotate(-90f, indexCx, indexCy);
        _subPaint.Color = st.IndexText;
        DrawFitText(canvas, "INDEX", indexCx, indexCy + 4f, card.Height() * 0.16f, Math.Max(9f, card.Width() * 0.18f), _subPaint);
        canvas.Restore();

        canvas.Save();
        float mainCx = card.Left + card.Width() * 0.44f;
        float mainCy = card.CenterY();
        canvas.Rotate(-90f, mainCx, mainCy);
        _titlePaint.Color = st.TitleText;
        DrawFitText(canvas, titleText, mainCx, mainCy + 5f, card.Height() * 0.78f, Math.Max(12f, card.Width() * 0.25f), _titlePaint);
        canvas.Restore();

        canvas.Save();
        float subCx = dividerX - card.Width() * 0.12f;
        float subCy = card.CenterY() + card.Height() * 0.06f;
        canvas.Rotate(-90f, subCx, subCy);
        _subPaint.Color = st.ArtistText;
        DrawFitText(canvas, artistText, subCx, subCy + 4f, card.Height() * 0.56f, Math.Max(10f, card.Width() * 0.18f), _subPaint);
        canvas.Restore();

        canvas.RestoreToCount(cardSave);

        float specX = shell.Left + w * 0.378f;
        canvas.Save();
        float upperSpecY = shell.Top + h * 0.31f;
        canvas.Rotate(-90f, specX, upperSpecY);
        _subPaint.Color = Color.Argb(195, 162, 158, 152);
        DrawFitText(canvas, "46 MINUTES (23 MIN. EACH SIDE)", specX, upperSpecY + 3f, h * 0.38f, Math.Max(8f, w * 0.028f), _subPaint);
        canvas.Restore();

        canvas.Save();
        float lowerSpecY = shell.Top + h * 0.70f;
        canvas.Rotate(-90f, specX, lowerSpecY);
        _subPaint.Color = st.ArtistText;
        DrawFitText(canvas, st.PositionText, specX, lowerSpecY + 3f, h * 0.34f, Math.Max(8f, w * 0.028f), _subPaint);
        canvas.Restore();

        var centerBay = new RectF(
            shell.Left + w * 0.435f,
            shell.Top + h * 0.165f,
            shell.Left + w * 0.625f,
            shell.Bottom - h * 0.165f);

        _panelPaint.SetShader(new LinearGradient(
            centerBay.Left, centerBay.Top, centerBay.Right, centerBay.Bottom,
            st.BayTop,
            st.BayBottom,
            Shader.TileMode.Clamp));
        canvas.DrawRoundRect(centerBay, 4f, 4f, _panelPaint);
        _panelPaint.SetShader(null);

        int baySave = canvas.Save();
        var bayClip = new Path();
        bayClip.AddRoundRect(centerBay, 4f, 4f, Path.Direction.Cw);
        canvas.ClipPath(bayClip);

        float reelCenterX = centerBay.CenterX();
        float topReelY = centerBay.Top + centerBay.Height() * 0.21f;
        float botReelY = centerBay.Bottom - centerBay.Height() * 0.21f;
        float reelRadius = Math.Min(centerBay.Width() * 0.36f, centerBay.Height() * 0.13f);

        float f = Math.Max(0f, Math.Min(1f, ProgressFraction));
        float topRatio = (float)Math.Sqrt(0.95f * 0.95f * (1f - f) + 0.42f * 0.42f * f);
        float botRatio = (float)Math.Sqrt(0.42f * 0.42f * (1f - f) + 0.95f * 0.95f * f);

        DrawVerticalReel(canvas, new PointF(reelCenterX, topReelY), reelRadius, topRatio, showTapePack: true, hubColor: st.ReelHub);
        DrawVerticalReel(canvas, new PointF(reelCenterX, botReelY), reelRadius, botRatio, showTapePack: true, hubColor: st.ReelHub);

        var gridWin = new RectF(
            centerBay.Left + centerBay.Width() * 0.18f,
            centerBay.Top + centerBay.Height() * 0.35f,
            centerBay.Right - centerBay.Width() * 0.18f,
            centerBay.Bottom - centerBay.Height() * 0.35f);

        _discPaint.Color = Color.Argb(215, 58, 57, 55);
        canvas.DrawRect(gridWin, _discPaint);

        int gSave = canvas.Save();
        canvas.ClipRect(gridWin);
        float cell = Math.Max(4.5f, gridWin.Width() / 8f);
        _linePaint.Color = Color.Argb(115, 165, 162, 156);
        _linePaint.StrokeWidth = 0.85f;
        for (float gx = gridWin.Left; gx <= gridWin.Right; gx += cell)
            canvas.DrawLine(gx, gridWin.Top, gx, gridWin.Bottom, _linePaint);
        for (float gy = gridWin.Top; gy <= gridWin.Bottom; gy += cell)
            canvas.DrawLine(gridWin.Left, gy, gridWin.Right, gy, _linePaint);

        float midRuleY = gridWin.CenterY();
        _linePaint.Color = Color.Argb(210, 212, 210, 206);
        _linePaint.StrokeWidth = 1.4f;
        canvas.DrawLine(gridWin.Left, midRuleY, gridWin.Right, midRuleY, _linePaint);

        _linePaint.StrokeWidth = 1.0f;
        for (int k = 1; k <= 5; k++)
        {
            float ty = gridWin.Top + gridWin.Height() * (k / 6f);
            float tickW = (k == 3) ? gridWin.Width() * 0.65f : gridWin.Width() * 0.36f;
            canvas.DrawLine(gridWin.CenterX() - tickW / 2f, ty, gridWin.CenterX() + tickW / 2f, ty, _linePaint);
        }
        canvas.RestoreToCount(gSave);

        _rimPaint.Color = Color.Argb(165, 175, 172, 166);
        _rimPaint.StrokeWidth = 1f;
        canvas.DrawRect(gridWin, _rimPaint);

        canvas.RestoreToCount(baySave);

        var rightSlot = new RectF(
            shell.Left + w * 0.655f,
            shell.Top + h * 0.085f,
            shell.Right - w * 0.082f,
            shell.Bottom - h * 0.085f);

        var nrRect = new RectF(
            rightSlot.Left + rightSlot.Width() * 0.14f,
            rightSlot.Top,
            rightSlot.Right - rightSlot.Width() * 0.04f,
            rightSlot.Top + h * 0.068f);

        _panelPaint.Color = st.Card;
        canvas.DrawRect(nrRect, _panelPaint);
        _rimPaint.Color = Color.Argb(190, 90, 88, 84);
        _rimPaint.StrokeWidth = 1f;
        canvas.DrawRect(nrRect, _rimPaint);

        float onOffSplitX = nrRect.Left + nrRect.Width() * 0.56f;
        canvas.DrawLine(onOffSplitX, nrRect.Top, onOffSplitX, nrRect.Bottom, _linePaint);
        float midOnOffY = nrRect.CenterY();
        canvas.DrawLine(onOffSplitX, midOnOffY, nrRect.Right, midOnOffY, _linePaint);

        _subPaint.Color = Color.Argb(255, 32, 31, 29);
        DrawFitText(canvas, "NOISE", nrRect.Left + (onOffSplitX - nrRect.Left) * 0.5f,
            nrRect.Top + nrRect.Height() * 0.42f, (onOffSplitX - nrRect.Left) * 0.9f,
            Math.Max(6.5f, nrRect.Height() * 0.34f), _subPaint);
        DrawFitText(canvas, "REDUCTION", nrRect.Left + (onOffSplitX - nrRect.Left) * 0.5f,
            nrRect.Top + nrRect.Height() * 0.80f, (onOffSplitX - nrRect.Left) * 0.9f,
            Math.Max(6.5f, nrRect.Height() * 0.34f), _subPaint);

        float rightBoxCx = onOffSplitX + (nrRect.Right - onOffSplitX) * 0.5f;
        DrawFitText(canvas, "ON", rightBoxCx, nrRect.Top + nrRect.Height() * 0.36f,
            (nrRect.Right - onOffSplitX) * 0.85f, Math.Max(6.5f, nrRect.Height() * 0.30f), _subPaint);
        DrawFitText(canvas, "OFF", rightBoxCx, nrRect.Top + nrRect.Height() * 0.82f,
            (nrRect.Right - onOffSplitX) * 0.85f, Math.Max(6.5f, nrRect.Height() * 0.30f), _subPaint);

        var bodySlot = new RectF(
            rightSlot.Left,
            nrRect.Bottom + h * 0.025f,
            rightSlot.Right,
            shell.Bottom - h * 0.115f);

        var slotPath = new Path();
        slotPath.MoveTo(bodySlot.Left, bodySlot.Top + bodySlot.Height() * 0.10f);
        slotPath.LineTo(bodySlot.Left + bodySlot.Width() * 0.26f, bodySlot.Top);
        slotPath.LineTo(bodySlot.Right, bodySlot.Top);
        slotPath.LineTo(bodySlot.Right, bodySlot.Bottom);
        slotPath.LineTo(bodySlot.Left + bodySlot.Width() * 0.26f, bodySlot.Bottom);
        slotPath.LineTo(bodySlot.Left, bodySlot.Bottom - bodySlot.Height() * 0.10f);
        slotPath.Close();

        _panelPaint.SetShader(new LinearGradient(
            bodySlot.Left, bodySlot.Top, bodySlot.Right, bodySlot.Bottom,
            st.SlotTop,
            st.SlotBottom,
            Shader.TileMode.Clamp));
        canvas.DrawPath(slotPath, _panelPaint);
        _panelPaint.SetShader(null);

        _rimPaint.Color = Color.Argb(120, 140, 138, 134);
        _rimPaint.StrokeWidth = 1.2f;
        canvas.DrawPath(slotPath, _rimPaint);

        float holeX = bodySlot.Left + bodySlot.Width() * 0.72f;
        float[] holeYs =
        {
            bodySlot.Top + bodySlot.Height() * 0.24f,
            bodySlot.Top + bodySlot.Height() * 0.37f,
            bodySlot.Top + bodySlot.Height() * 0.67f,
            bodySlot.Top + bodySlot.Height() * 0.80f
        };
        float holeR = Math.Max(5f, bodySlot.Width() * 0.085f);
        foreach (float hy in holeYs)
        {
            _discPaint.Color = Color.Argb(255, 22, 21, 20);
            canvas.DrawCircle(holeX, hy, holeR, _discPaint);
            _rimPaint.Color = Color.Argb(130, 130, 128, 124);
            _rimPaint.StrokeWidth = 1f;
            canvas.DrawCircle(holeX, hy, holeR, _rimPaint);
        }

        float labelX = bodySlot.Left + bodySlot.Width() * 0.42f;
        canvas.Save();
        float jhfY = bodySlot.Top + bodySlot.Height() * 0.28f;
        canvas.Rotate(-90f, labelX, jhfY);
        _titlePaint.Color = st.ModelText;
        DrawFitText(canvas, st.ModelName, labelX, jhfY + 4f, bodySlot.Height() * 0.24f, Math.Max(11f, bodySlot.Width() * 0.14f), _titlePaint);
        canvas.Restore();

        canvas.Save();
        float sonyY = bodySlot.Top + bodySlot.Height() * 0.74f;
        canvas.Rotate(-90f, labelX, sonyY);
        _titlePaint.Color = st.SonyText;
        DrawFitText(canvas, "SONY®", labelX, sonyY + 4f, bodySlot.Height() * 0.26f, Math.Max(12f, bodySlot.Width() * 0.15f), _titlePaint);
        canvas.Restore();

        var badgeRect = new RectF(
            bodySlot.Left + bodySlot.Width() * 0.22f,
            bodySlot.CenterY() - bodySlot.Height() * 0.036f,
            bodySlot.Right - bodySlot.Width() * 0.04f,
            bodySlot.CenterY() + bodySlot.Height() * 0.036f);

        _panelPaint.Color = st.BadgeBg;
        canvas.DrawRect(badgeRect, _panelPaint);
        _rimPaint.Color = st.Rim;
        _rimPaint.StrokeWidth = 0.95f;
        canvas.DrawRect(badgeRect, _rimPaint);

        _subPaint.Color = st.BadgeText;
        DrawFitText(canvas, "Compact Cassette", badgeRect.CenterX() + 4f, badgeRect.CenterY() + 3f,
            badgeRect.Width() * 0.78f, Math.Max(7f, badgeRect.Height() * 0.56f), _subPaint);

        float ptrTipX = bodySlot.Left + bodySlot.Width() * 0.13f;
        float ptrBaseX = bodySlot.Left + bodySlot.Width() * 0.34f;
        float ptrCy = bodySlot.CenterY() - bodySlot.Height() * 0.056f;
        var ptrPath = new Path();
        ptrPath.MoveTo(ptrTipX, ptrCy);
        ptrPath.LineTo(ptrBaseX, ptrCy - 7.5f);
        ptrPath.LineTo(ptrBaseX, ptrCy - 3.8f);
        ptrPath.LineTo(ptrBaseX + 11f, ptrCy - 3.8f);
        ptrPath.LineTo(ptrBaseX + 11f, ptrCy + 3.8f);
        ptrPath.LineTo(ptrBaseX, ptrCy + 3.8f);
        ptrPath.LineTo(ptrBaseX, ptrCy + 7.5f);
        ptrPath.Close();
        _discPaint.Color = Color.Argb(235, 168, 164, 158);
        canvas.DrawPath(ptrPath, _discPaint);

        canvas.RestoreToCount(shellSave);
        ResetStroke();
    }

    private void DrawVerticalReel(Canvas canvas, PointF center, float hubR, float packRatio, bool showTapePack, Color hubColor)
    {
        if (showTapePack)
        {
            float clampedRatio = Math.Max(0.45f, Math.Min(1.05f, packRatio));
            float packR = Math.Max(hubR + 2f, hubR * (1.15f + clampedRatio * 0.55f));
            _discPaint.Color = Color.Argb(255, 22, 20, 18);
            canvas.DrawCircle(center.X, center.Y, packR, _discPaint);

            _groovePaint.Color = Color.Argb(45, 220, 214, 200);
            _groovePaint.StrokeWidth = 0.8f;
            for (float rr = hubR + 2.5f; rr < packR - 1.2f; rr += 2.6f)
                canvas.DrawCircle(center.X, center.Y, rr, _groovePaint);
        }

        _discPaint.Color = hubColor;
        canvas.DrawCircle(center.X, center.Y, hubR, _discPaint);

        canvas.Save();
        canvas.Rotate(_reelAngle, center.X, center.Y);
        _linePaint.Color = Color.Argb(255, 42, 41, 39);
        _linePaint.StrokeWidth = Math.Max(1.6f, hubR * 0.14f);
        for (int i = 0; i < 3; i++)
        {
            double a = i * (Math.PI * 2.0 / 3.0) - Math.PI / 2.0;
            float x1 = center.X + (float)Math.Cos(a) * hubR * 0.25f;
            float y1 = center.Y + (float)Math.Sin(a) * hubR * 0.25f;
            float x2 = center.X + (float)Math.Cos(a) * hubR * 0.92f;
            float y2 = center.Y + (float)Math.Sin(a) * hubR * 0.92f;
            canvas.DrawLine(x1, y1, x2, y2, _linePaint);
        }
        canvas.Restore();

        _discPaint.Color = Color.Argb(255, 24, 23, 21);
        canvas.DrawCircle(center.X, center.Y, hubR * 0.30f, _discPaint);
        _rimPaint.Color = Color.Argb(130, 255, 255, 255);
        _rimPaint.StrokeWidth = 1f;
        canvas.DrawCircle(center.X, center.Y, hubR, _rimPaint);
    }

    private void DrawCrossScrew(Canvas canvas, float cx, float cy, float r, Color face, Color rim)
    {
        _discPaint.Color = face;
        canvas.DrawCircle(cx, cy, r, _discPaint);
        _rimPaint.Color = rim;
        _rimPaint.StrokeWidth = 1.1f;
        canvas.DrawCircle(cx, cy, r, _rimPaint);

        canvas.Save();
        canvas.Rotate(25f, cx, cy);
        _linePaint.Color = Color.Argb(255, 22, 21, 20);
        _linePaint.StrokeWidth = Math.Max(1.2f, r * 0.22f);
        canvas.DrawLine(cx - r * 0.65f, cy, cx + r * 0.65f, cy, _linePaint);
        canvas.DrawLine(cx, cy - r * 0.65f, cx, cy + r * 0.65f, _linePaint);
        canvas.Restore();
    }

    private void DrawVinylStage(Canvas canvas, RectF body, TrackInfo? track, TapeGrade grade, ThemePalette pal)
    {
        ResetStroke();

        float side = Math.Min(body.Width(), body.Height());
        float left = body.Left + (body.Width() - side) / 2f;
        float top = body.Top + (body.Height() - side) / 2f;
        var plinth = new RectF(left, top, left + side, top + side);

        var shadow = new RectF(plinth.Left + 3f, plinth.Top + 5f, plinth.Right + 3f, plinth.Bottom + 5f);
        _panelPaint.Color = Color.Argb(68, 0, 0, 0);
        canvas.DrawRoundRect(shadow, 4f, 4f, _panelPaint);

        _panelPaint.SetShader(new LinearGradient(
            plinth.Left, plinth.Top, plinth.Right, plinth.Bottom,
            Color.Argb(255, 118, 92, 68),
            Color.Argb(255, 62, 46, 34),
            Shader.TileMode.Clamp));
        canvas.DrawRect(plinth, _panelPaint);
        _panelPaint.SetShader(null);

        int woodSave = canvas.Save();
        var plinthClip = new Path();
        plinthClip.AddRect(plinth, Path.Direction.Cw);
        canvas.ClipPath(plinthClip);

        DrawReferenceWoodGrain(canvas, plinth);

        float platterR = side * 0.365f;
        var platterC = new PointF(plinth.Left + side * 0.42f, plinth.Top + side * 0.50f);

        _discPaint.Color = Color.Argb(95, 16, 12, 9);
        canvas.DrawCircle(platterC.X + 3f, platterC.Y + 4f, platterR + 2f, _discPaint);

        VnSkin vs = ResolveVinylSkin(grade);
        Color discLight = vs.DiscLight;
        Color discMid = vs.DiscDeep;
        Color discSwirlDark = vs.SwirlDark;
        Color discSwirlWarm = vs.SwirlWarm;
        Color labelCol = vs.LabelFill;
        Color labelRimCol = vs.LabelRim;
        Color titleCol = vs.TitleText;
        Color artCol = vs.SubText;

        _discPaint.SetShader(new RadialGradient(
            platterC.X - platterR * 0.25f, platterC.Y - platterR * 0.25f, platterR * 1.15f,
            discLight, discMid, Shader.TileMode.Clamp));
        canvas.DrawCircle(platterC.X, platterC.Y, platterR, _discPaint);
        _discPaint.SetShader(null);

        canvas.Save();
        canvas.Rotate(_discAngle, platterC.X, platterC.Y);

        int discClipSave = canvas.Save();
        var discClip = new Path();
        discClip.AddCircle(platterC.X, platterC.Y, platterR * 0.99f, Path.Direction.Cw);
        canvas.ClipPath(discClip);

        for (int s = 0; s < 7; s++)
        {
            float ang = s * 51.4f;
            float dist = platterR * (0.36f + (s % 3) * 0.18f);
            double rad = ang * Math.PI / 180.0;
            float sx = platterC.X + (float)Math.Cos(rad) * dist;
            float sy = platterC.Y + (float)Math.Sin(rad) * dist;
            float sr = platterR * (0.14f + (s % 2) * 0.08f);
            _discPaint.Color = (s % 2 == 0) ? discSwirlWarm : discSwirlDark;
            canvas.DrawCircle(sx, sy, sr, _discPaint);
        }

        _groovePaint.Color = Color.Argb(24, 54, 48, 44);
        _groovePaint.StrokeWidth = 0.75f;
        for (float radCircle = platterR * 0.34f; radCircle < platterR * 0.96f; radCircle += Math.Max(3.6f, platterR * 0.045f))
            canvas.DrawCircle(platterC.X, platterC.Y, radCircle, _groovePaint);

        if (vs.SheenArc > 0)
        {
            var sheenOval = new RectF(platterC.X - platterR, platterC.Y - platterR,
                                      platterC.X + platterR, platterC.Y + platterR);
            _discPaint.Color = Color.Argb(vs.SheenArc, vs.SheenTint.R, vs.SheenTint.G, vs.SheenTint.B);
            canvas.DrawArc(sheenOval, -58f, 46f, true, _discPaint);
            if (vs.SheenArc2 > 0)
            {
                _discPaint.Color = Color.Argb(vs.SheenArc2, vs.SheenTint.R, vs.SheenTint.G, vs.SheenTint.B);
                canvas.DrawArc(sheenOval, 118f, 34f, true, _discPaint);
            }
        }

        canvas.RestoreToCount(discClipSave);
        canvas.Restore();

        _rimPaint.Color = vs.PlatterRim;
        _rimPaint.StrokeWidth = Math.Max(1.2f, platterR * 0.014f);
        canvas.DrawCircle(platterC.X, platterC.Y, platterR * 0.995f, _rimPaint);

        float lr = platterR * 0.27f;
        _discPaint.Color = labelCol;
        canvas.DrawCircle(platterC.X, platterC.Y, lr, _discPaint);
        _rimPaint.Color = labelRimCol;
        _rimPaint.StrokeWidth = 1.1f;
        canvas.DrawCircle(platterC.X, platterC.Y, lr, _rimPaint);

        if (Cover != null && !Cover.IsRecycled)
        {
            float cSide = lr * 1.45f;
            var srcRect = new Rect(0, 0, Cover.Width, Cover.Height);
            var dstRect = new Rect(
                (int)(platterC.X - cSide / 2f), (int)(platterC.Y - cSide / 2f),
                (int)(platterC.X + cSide / 2f), (int)(platterC.Y + cSide / 2f));
            var clipPath = new Path();
            clipPath.AddCircle(platterC.X, platterC.Y, lr * 0.96f, Path.Direction.Cw);
            canvas.Save();
            canvas.ClipPath(clipPath);
            canvas.DrawBitmap(Cover, srcRect, dstRect, null);
            canvas.Restore();
        }
        else if (track != null)
        {
            _titlePaint.Color = titleCol;
            DrawFitText(canvas, track.DisplayTitle ?? string.Empty, platterC.X, platterC.Y + lr * 0.06f,
                lr * 1.65f, Math.Max(8f, platterR * 0.068f), _titlePaint);
            _subPaint.Color = artCol;
            DrawFitText(canvas, track.DisplayArtist ?? string.Empty, platterC.X, platterC.Y + lr * 0.46f,
                lr * 1.55f, Math.Max(7f, platterR * 0.056f), _subPaint);
        }

        DrawTurntableTonearmAndControls(canvas, plinth, platterC, platterR, _armCurrent, grade);

        _rimPaint.Color = Color.Argb(235, 24, 22, 20);
        _rimPaint.StrokeWidth = Math.Max(2.5f, side * 0.012f);
        canvas.DrawRect(plinth, _rimPaint);

        canvas.RestoreToCount(woodSave);
        ResetStroke();
    }

    private void DrawReferenceWoodGrain(Canvas canvas, RectF body)
    {
        float w = body.Width();
        float h = body.Height();
        if (w <= 4f || h <= 4f) return;

        int stripCount = 22;
        float stripW = w / stripCount;
        for (int i = 0; i < stripCount; i++)
        {
            float sx = body.Left + i * stripW;
            var stripRect = new RectF(sx, body.Top, sx + stripW + 0.8f, body.Bottom);

            int mode = i % 4;
            if (mode == 0)
                _panelPaint.Color = Color.Argb(52, 34, 22, 14);
            else if (mode == 1)
                _panelPaint.Color = Color.Argb(44, 154, 126, 98);
            else if (mode == 2)
                _panelPaint.Color = Color.Argb(48, 56, 40, 28);
            else
                _panelPaint.Color = Color.Argb(36, 124, 96, 72);

            canvas.DrawRect(stripRect, _panelPaint);

            float cx = sx + stripW * 0.5f;
            float amp = Math.Max(1.8f, stripW * 0.28f) * ((i % 2 == 0) ? 1f : -1f);
            var ridge = new Path();
            ridge.MoveTo(cx, body.Top - 6f);
            ridge.CubicTo(
                cx + amp, body.Top + h * 0.30f,
                cx - amp, body.Top + h * 0.68f,
                cx + amp * 0.4f, body.Bottom + 6f);

            _linePaint.Color = (i % 2 == 0)
                ? Color.Argb(68, 28, 18, 11)
                : Color.Argb(54, 182, 154, 124);
            _linePaint.StrokeWidth = (i % 3 == 0) ? 1.5f : 0.9f;
            canvas.DrawPath(ridge, _linePaint);
        }

        _groovePaint.StrokeWidth = 0.7f;
        int fiberCount = 48;
        for (int f = 0; f < fiberCount; f++)
        {
            float fx = body.Left + w * ((f + 0.5f) / fiberCount);
            float wiggle = ((f * 13) % 7 - 3) * 1.1f;
            _groovePaint.Color = (f % 2 == 0)
                ? Color.Argb(30, 22, 14, 9)
                : Color.Argb(24, 198, 172, 142);
            canvas.DrawLine(fx + wiggle, body.Top + 2f, fx - wiggle, body.Bottom - 2f, _groovePaint);
        }
        _groovePaint.StrokeWidth = 0.8f;
    }

    private void DrawTurntableTonearmAndControls(Canvas canvas, RectF plinth, PointF platterCenter,
                                                 float platterR, float progress, TapeGrade grade)
    {
        float side = plinth.Width();
        VnSkin vs = ResolveVinylSkin(grade);

        float pivotX = plinth.Left + side * 0.830f;
        float pivotY = plinth.Top + side * 0.200f;

        float armLen = side * 0.360f;
        float dx = platterCenter.X - pivotX;
        float dy = platterCenter.Y - pivotY;
        float axis = (float)Math.Sqrt(dx * dx + dy * dy);
        if (axis < 1f) axis = 1f;

        float baseAng = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
        float p = Math.Max(0f, Math.Min(1f, progress));
        float trackR = platterR * (0.86f - 0.455f * p);

        float cosTheta = (axis * axis + armLen * armLen - trackR * trackR) / (2f * axis * armLen);
        if (cosTheta > 1f) cosTheta = 1f;
        if (cosTheta < -1f) cosTheta = -1f;
        float theta = (float)(Math.Acos(cosTheta) * 180.0 / Math.PI);

        float armAng = baseAng - theta;
        float armRad = armAng * (float)Math.PI / 180f;
        float ux = (float)Math.Cos(armRad);
        float uy = (float)Math.Sin(armRad);

        float stylusX = pivotX + ux * armLen;
        float stylusY = pivotY + uy * armLen;

        _linePaint.Color = Color.Argb(60, 24, 18, 12);
        _linePaint.StrokeWidth = Math.Max(2f, side * 0.012f);
        canvas.DrawLine(pivotX + 2.5f, pivotY + 3.5f, stylusX + 2.5f, stylusY + 3.5f, _linePaint);

        int armSave = canvas.Save();
        canvas.Rotate(armAng, pivotX, pivotY);

        float tubeHalf = side * 0.0085f;
        float cartLen = side * 0.075f;
        float cartHalf = side * 0.022f;
        float cwLen = side * 0.105f;
        float cwBody = side * 0.058f;

        _linePaint.Color = vs.ArmDark;
        _linePaint.StrokeWidth = Math.Max(2f, side * 0.011f);
        canvas.DrawLine(pivotX - cwLen, pivotY, pivotX, pivotY, _linePaint);
        var cwRect = new RectF(pivotX - cwLen, pivotY - side * 0.026f,
                               pivotX - cwLen + cwBody, pivotY + side * 0.026f);
        _panelPaint.Color = vs.CounterWeight;
        canvas.DrawRoundRect(cwRect, side * 0.010f, side * 0.010f, _panelPaint);
        _rimPaint.Color = vs.ArmRim;
        _rimPaint.StrokeWidth = 1f;
        canvas.DrawRoundRect(cwRect, side * 0.010f, side * 0.010f, _rimPaint);
        _discPaint.Color = Color.Argb(70, 255, 255, 255);
        canvas.DrawCircle(pivotX - cwLen + cwBody * 0.35f, pivotY - side * 0.008f, side * 0.008f, _discPaint);

        float restX = pivotX + armLen * 0.12f;
        float restLen = side * 0.055f;
        _linePaint.Color = vs.ArmRim;
        _linePaint.StrokeWidth = Math.Max(1.6f, side * 0.009f);
        canvas.DrawLine(restX, pivotY, restX, pivotY - restLen, _linePaint);
        _panelPaint.Color = vs.RestFill;
        canvas.DrawRoundRect(new RectF(restX - side * 0.010f, pivotY - restLen - side * 0.008f,
                                       restX + side * 0.010f, pivotY - restLen + side * 0.006f),
                             side * 0.004f, side * 0.004f, _panelPaint);

        float liftX0 = pivotX + armLen * 0.30f;
        float liftX1 = pivotX + armLen * 0.36f;
        _panelPaint.Color = vs.HeadFill;
        canvas.DrawRoundRect(new RectF(liftX0, pivotY - tubeHalf - side * 0.005f,
                                       liftX1, pivotY + tubeHalf + side * 0.005f),
                             side * 0.004f, side * 0.004f, _panelPaint);

        _linePaint.Color = vs.ArmBody;
        _linePaint.StrokeWidth = Math.Max(2.6f, side * 0.016f);
        canvas.DrawLine(pivotX + armLen * 0.06f, pivotY, pivotX + armLen * 0.86f, pivotY, _linePaint);
        _linePaint.Color = vs.ArmHighlight;
        _linePaint.StrokeWidth = Math.Max(0.9f, side * 0.005f);
        canvas.DrawLine(pivotX + armLen * 0.06f, pivotY - tubeHalf * 0.45f,
                        pivotX + armLen * 0.86f, pivotY - tubeHalf * 0.45f, _linePaint);

        float ringX0 = pivotX + armLen * 0.76f;
        float ringX1 = pivotX + armLen * 0.82f;
        _panelPaint.Color = vs.HeadFill;
        canvas.DrawRoundRect(new RectF(ringX0, pivotY - tubeHalf - side * 0.005f,
                                      ringX1, pivotY + tubeHalf + side * 0.005f),
                             side * 0.004f, side * 0.004f, _panelPaint);
        _linePaint.Color = vs.ArmRim;
        _linePaint.StrokeWidth = 1f;
        for (int i = 0; i < 3; i++)
        {
            float gx = ringX0 + (ringX1 - ringX0) * (i + 0.5f) / 3f;
            canvas.DrawLine(gx, pivotY - tubeHalf - side * 0.005f,
                            gx, pivotY + tubeHalf + side * 0.005f, _linePaint);
        }

        float cartX0 = pivotX + armLen * 0.86f;
        float cartX1 = pivotX + armLen;
        _panelPaint.Color = vs.HeadFill;
        canvas.DrawRoundRect(new RectF(cartX0, pivotY - cartHalf, cartX1, pivotY + cartHalf),
                             side * 0.006f, side * 0.006f, _panelPaint);
        _rimPaint.Color = vs.HeadRim;
        _rimPaint.StrokeWidth = 1f;
        canvas.DrawRoundRect(new RectF(cartX0, pivotY - cartHalf, cartX1, pivotY + cartHalf),
                             side * 0.006f, side * 0.006f, _rimPaint);
        _linePaint.Color = vs.HeadMark;
        _linePaint.StrokeWidth = Math.Max(1.2f, side * 0.007f);
        canvas.DrawLine(cartX0 + cartLen * 0.30f, pivotY - cartHalf + side * 0.004f,
                        cartX0 + cartLen * 0.30f, pivotY + cartHalf - side * 0.004f, _linePaint);

        var stylusTip = new Path();
        stylusTip.MoveTo(cartX1, pivotY - cartHalf * 0.55f);
        stylusTip.LineTo(cartX1 + side * 0.012f, pivotY);
        stylusTip.LineTo(cartX1, pivotY + cartHalf * 0.55f);
        stylusTip.Close();
        _panelPaint.Color = vs.ArmDark;
        canvas.DrawPath(stylusTip, _panelPaint);

        _discPaint.Color = vs.PivotFill;
        canvas.DrawCircle(pivotX, pivotY, side * 0.057f, _discPaint);
        _rimPaint.Color = vs.PivotRim;
        _rimPaint.StrokeWidth = Math.Max(1.2f, side * 0.007f);
        canvas.DrawCircle(pivotX, pivotY, side * 0.057f, _rimPaint);
        _rimPaint.Color = vs.ArmRim;
        _rimPaint.StrokeWidth = 1f;
        canvas.DrawCircle(pivotX, pivotY, side * 0.034f, _rimPaint);
        _discPaint.Color = vs.PivotCore;
        canvas.DrawCircle(pivotX, pivotY, side * 0.018f, _discPaint);

        _discPaint.Color = vs.PivotFill;
        canvas.DrawCircle(pivotX - side * 0.022f, pivotY + side * 0.034f, side * 0.022f, _discPaint);
        _rimPaint.Color = vs.ArmRim;
        canvas.DrawCircle(pivotX - side * 0.022f, pivotY + side * 0.034f, side * 0.022f, _rimPaint);

        canvas.RestoreToCount(armSave);

        _discPaint.Color = Color.Argb(220, 28, 24, 20);
        canvas.DrawCircle(stylusX, stylusY, Math.Max(1.3f, side * 0.0055f), _discPaint);

        float knobX = plinth.Left + side * 0.800f;
        float knobY = plinth.Top + side * 0.905f;
        float knobR = side * 0.030f;

        _discPaint.Color = Color.Argb(70, 20, 14, 8);
        canvas.DrawCircle(knobX + 1.5f, knobY + 2f, knobR + 1f, _discPaint);
        _discPaint.SetShader(new RadialGradient(knobX - knobR * 0.3f, knobY - knobR * 0.35f, knobR * 1.5f,
            vs.KnobLight, vs.KnobDark, Shader.TileMode.Clamp));
        canvas.DrawCircle(knobX, knobY, knobR, _discPaint);
        _discPaint.SetShader(null);
        _rimPaint.Color = vs.ArmRim;
        _rimPaint.StrokeWidth = Math.Max(1f, side * 0.005f);
        canvas.DrawCircle(knobX, knobY, knobR, _rimPaint);

        _linePaint.Color = vs.KnobMark;
        _linePaint.StrokeWidth = Math.Max(1f, side * 0.006f);
        canvas.DrawLine(knobX, knobY, knobX - knobR * 0.55f, knobY - knobR * 0.55f, _linePaint);
        for (int i = 0; i < 6; i++)
        {
            float ta = (-150f + i * 24f) * (float)Math.PI / 180f;
            canvas.DrawLine(knobX + (float)Math.Cos(ta) * knobR * 0.72f, knobY + (float)Math.Sin(ta) * knobR * 0.72f,
                            knobX + (float)Math.Cos(ta) * knobR * 0.94f, knobY + (float)Math.Sin(ta) * knobR * 0.94f,
                            _linePaint);
        }

    }

    private void DrawFitText(Canvas canvas, string text, float cx, float cy, float maxWidth, float startSize, Paint paint)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 1f) return;
        float prevSize = paint.TextSize;
        float size = Math.Max(6f, startSize);
        paint.TextSize = size;
        float tw = paint.MeasureText(text);
        if (tw > maxWidth && tw > 0f)
            paint.TextSize = Math.Max(6f, size * maxWidth / tw);
        canvas.DrawText(text, cx, cy, paint);
        paint.TextSize = prevSize;
    }

    private void DrawHiresBadge(Canvas canvas, RectF cover)
    {
        const string l1 = "Hi-Res";
        const string l2 = "AUDIO";

        float pad = cover.Width() * 0.05f;
        float w = cover.Width() * 0.20f;
        float h = w * 0.58f;
        float x = cover.Left + pad;
        float y = cover.Bottom - pad - h;
        var rect = new RectF(x, y, x + w, y + h);

        _panelPaint.Color = Color.Argb(255, 18, 18, 20);
        canvas.DrawRoundRect(rect, h * 0.16f, h * 0.16f, _panelPaint);
        _rimPaint.Color = Color.Argb(255, 214, 172, 66);
        _rimPaint.StrokeWidth = Math.Max(1f, h * 0.045f);
        canvas.DrawRoundRect(rect, h * 0.16f, h * 0.16f, _rimPaint);

        _subPaint.TextAlign = Paint.Align.Center;
        float cx = rect.CenterX();
        _subPaint.Color = Color.Argb(255, 226, 182, 70);
        _subPaint.TextSize = h * 0.34f;
        canvas.DrawText(l1, cx, rect.Top + h * 0.40f, _subPaint);
        _subPaint.TextSize = h * 0.23f;
        canvas.DrawText(l2, cx, rect.Top + h * 0.73f, _subPaint);
    }

    private void DrawLedClock(Canvas canvas, RectF lcd, long curMs, long totalMs, Color? onColor = null)
    {
        string cur = FormatClock(curMs);
        string total = FormatClock(totalMs);
        Color on = onColor ?? Color.Argb(255, 228, 198, 96);
        _ledOnPaint.Color = on;
        _ledOffPaint.Color = Color.Argb(255, (int)(on.R * 0.18f), (int)(on.G * 0.17f), (int)(on.B * 0.15f));

        float contentW = lcd.Width() - 18f;
        int charSlots = cur.Length + total.Length + 1;
        float digitW = Math.Max(6f, Math.Min(lcd.Height() * 0.56f, contentW / charSlots - 2f));
        float digitH = Math.Min(lcd.Height() - 6f, digitW * 1.75f);
        float topY = lcd.CenterY() - digitH / 2f;
        float totalDrawnW = cur.Length * (digitW + 2f) + total.Length * (digitW + 2f) + 12f;
        float x = lcd.Left + Math.Max(6f, (lcd.Width() - totalDrawnW) * 0.5f);

        foreach (char ch in cur)
        {
            DrawLedDigit(canvas, ch, x, topY, digitW, digitH);
            x += digitW + 2f;
        }
        _subPaint.TextAlign = Paint.Align.Center;
        _subPaint.Color = Color.Argb(255, 138, 132, 118);
        _subPaint.TextSize = Math.Max(9f, digitH * 0.65f);
        canvas.DrawText("/", x + 3f, lcd.CenterY() + _subPaint.TextSize * 0.35f, _subPaint);
        x += 10f;
        foreach (char ch in total)
        {
            DrawLedDigit(canvas, ch, x, topY, digitW, digitH);
            x += digitW + 2f;
        }
    }

    private static readonly bool[,] Segments =
    {

        { true,  true,  true,  true,  true,  true,  false },
        { false, true,  true,  false, false, false, false },
        { true,  true,  false, true,  true,  false, true  },
        { true,  true,  true,  true,  false, false, true  },
        { false, true,  true,  false, false, true,  true  },
        { true,  false, true,  true,  false, true,  true  },
        { true,  false, true,  true,  true,  true,  true  },
        { true,  true,  true,  false, false, false, false },
        { true,  true,  true,  true,  true,  true,  true  },
        { true,  true,  true,  true,  false, true,  true  },
    };

    private void DrawLedDigit(Canvas canvas, char ch, float x, float y, float w, float h)
    {
        bool lit = ch >= '0' && ch <= '9';
        var paint = lit ? _ledOnPaint : _ledOffPaint;
        if (!lit)
        {
            _subPaint.Color = _ledOnPaint.Color;
            _subPaint.TextAlign = Paint.Align.Left;
            _subPaint.TextSize = Math.Max(8f, h * 0.55f);
            canvas.DrawText(ch.ToString(), x, y + h * 0.78f, _subPaint);
            return;
        }

        int d = ch - '0';
        float t = Math.Max(1.5f, h * 0.12f);
        DrawSegRect(canvas, x + t, y, w - t * 2, t, Segments[d, 0], paint);
        DrawSegRect(canvas, x + t, y + h - t, w - t * 2, t, Segments[d, 3], paint);
        DrawSegRect(canvas, x + t, y + h / 2 - t / 2, w - t * 2, t, Segments[d, 6], paint);
        DrawSegRect(canvas, x, y + t, t, h / 2 - t, Segments[d, 5], paint);
        DrawSegRect(canvas, x + w - t, y + t, t, h / 2 - t, Segments[d, 1], paint);
        DrawSegRect(canvas, x, y + h / 2, t, h / 2 - t, Segments[d, 4], paint);
        DrawSegRect(canvas, x + w - t, y + h / 2, t, h / 2 - t, Segments[d, 2], paint);
    }

    private static void DrawSegRect(Canvas canvas, float l, float t, float w, float h, bool on, Paint paint)
    {
        if (!on) return;
        canvas.DrawRect(l, t, l + w, t + h, paint);
    }

    private readonly struct CdSkin
    {
        public readonly Color BodyTop, BodyBottom, Rim, SheenTint, KeyAccent, KeyAccentLit, KeyActive, KeyIdle, KeySymbol;
        public readonly Color WellFill, HubFill, SledFill, DialFill, LedOn, PanelDivider;
        public readonly Color DiscLight, DiscDeep, GrooveTint, ArcA, ArcB, ArcC, TitleText, SubText;
        public readonly Color DiscTagBg, DiscTagFg, DiscTagRim;
        public readonly float RimWidth, GrooveStep;
        public readonly int Sheen, InnerTrim, PanelAlpha, WellRim, GrooveAlpha;
        public readonly int SheenArcA, SheenArcB, SheenArcC, SheenArcHi, Streak, CoverVeil, CoverRing, RimInner;
        public readonly string DiscTag;

        public CdSkin(Color bodyTop, Color bodyBottom, Color rim, Color sheenTint, float rimWidth,
                      int sheen, int innerTrim, int panelAlpha, int wellRim,
                      Color wellFill, Color hubFill, Color sledFill, Color dialFill, Color ledOn, Color panelDivider,
                      Color keyAccent, Color keyAccentLit, Color keyActive, Color keyIdle, Color keySymbol,
                      Color discLight, Color discDeep, Color grooveTint, int grooveAlpha, float grooveStep,
                      Color arcA, Color arcB, Color arcC,
                      int sheenArcA, int sheenArcB, int sheenArcC, int sheenArcHi, int streak,
                      int coverVeil, int coverRing, int rimInner,
                      Color titleText, Color subText,
                      string discTag, Color discTagBg, Color discTagFg, Color discTagRim)
        {
            BodyTop = bodyTop; BodyBottom = bodyBottom; Rim = rim; SheenTint = sheenTint;
            RimWidth = rimWidth; Sheen = sheen; InnerTrim = innerTrim; PanelAlpha = panelAlpha; WellRim = wellRim;
            WellFill = wellFill; HubFill = hubFill; SledFill = sledFill; DialFill = dialFill; LedOn = ledOn;
            PanelDivider = panelDivider;
            KeyAccent = keyAccent; KeyAccentLit = keyAccentLit; KeyActive = keyActive; KeyIdle = keyIdle; KeySymbol = keySymbol;
            DiscLight = discLight; DiscDeep = discDeep; GrooveTint = grooveTint;
            GrooveAlpha = grooveAlpha; GrooveStep = grooveStep;
            ArcA = arcA; ArcB = arcB; ArcC = arcC;
            SheenArcA = sheenArcA; SheenArcB = sheenArcB; SheenArcC = sheenArcC; SheenArcHi = sheenArcHi; Streak = streak;
            CoverVeil = coverVeil; CoverRing = coverRing; RimInner = rimInner;
            TitleText = titleText; SubText = subText;
            DiscTag = discTag; DiscTagBg = discTagBg; DiscTagFg = discTagFg; DiscTagRim = discTagRim;
        }
    }

    private static CdSkin ResolveCdSkin(TapeGrade grade)
    {
        switch (grade)
        {
            case TapeGrade.HiResMetallic:

                return new CdSkin(
                    Color.Argb(255, 250, 238, 208), Color.Argb(255, 214, 184, 122),
                    Color.Argb(255, 190, 146, 44), Color.Argb(255, 255, 246, 214),
                    2.2f, 86, 92, 92, 175,
                    Color.Argb(255, 246, 230, 194), Color.Argb(255, 250, 238, 210), Color.Argb(255, 240, 222, 184),
                    Color.Argb(255, 32, 26, 14), Color.Argb(255, 236, 198, 92), Color.Argb(150, 176, 132, 36),
                    Color.Argb(255, 196, 148, 42), Color.Argb(255, 226, 174, 58), Color.Argb(255, 92, 70, 20), Color.Argb(255, 46, 36, 16),
                    Color.Argb(230, 34, 26, 12),
                    Color.Argb(255, 250, 238, 206), Color.Argb(255, 178, 140, 62), Color.Argb(255, 168, 126, 52),
                    44, 0.032f,
                    Color.Argb(44, 255, 226, 150), Color.Argb(30, 255, 198, 96), Color.Argb(26, 255, 240, 190),
                    62, 34, 30, 96, 56, 62, 96, 70,
                    Color.Argb(255, 60, 42, 14), Color.Argb(255, 122, 92, 36),
                    "HI-RES 24BIT", Color.Argb(238, 30, 24, 10), Color.Argb(255, 246, 214, 120), Color.Argb(200, 212, 168, 62));
            case TapeGrade.CdUcx:

                return new CdSkin(
                    Color.Argb(255, 236, 241, 246), Color.Argb(255, 190, 202, 214),
                    Color.Argb(255, 150, 166, 182), Color.Argb(255, 240, 250, 255),
                    1.6f, 58, 60, 76, 195,
                    Color.Argb(255, 224, 231, 238), Color.Argb(255, 240, 246, 250), Color.Argb(255, 216, 224, 232),
                    Color.Argb(255, 26, 28, 32), Color.Argb(255, 176, 208, 232), Color.Argb(120, 96, 120, 148),
                    Color.Argb(255, 96, 118, 140), Color.Argb(255, 128, 152, 176), Color.Argb(255, 52, 62, 74), Color.Argb(255, 30, 34, 40),
                    Color.Argb(228, 22, 26, 32),
                    Color.Argb(255, 240, 247, 252), Color.Argb(255, 148, 168, 190), Color.Argb(255, 150, 168, 184),
                    30, 0.044f,
                    Color.Argb(40, 220, 244, 255), Color.Argb(30, 168, 214, 250), Color.Argb(22, 210, 232, 255),
                    54, 30, 26, 78, 44, 74, 84, 58,
                    Color.Argb(255, 30, 38, 48), Color.Argb(255, 96, 112, 128),
                    "CD-UX", Color.Argb(232, 26, 34, 44), Color.Argb(255, 210, 232, 246), Color.Argb(190, 130, 154, 176));
            default:

                return new CdSkin(
                    Color.Argb(255, 228, 226, 221), Color.Argb(255, 200, 197, 191),
                    Color.Argb(255, 158, 154, 147), Color.Argb(255, 236, 232, 224),
                    1.2f, 0, 0, 48, 110,
                    Color.Argb(255, 214, 211, 205), Color.Argb(255, 236, 233, 227), Color.Argb(255, 210, 207, 202),
                    Color.Argb(255, 40, 38, 35), Color.Argb(255, 210, 190, 120), Color.Argb(110, 110, 106, 98),
                    Color.Argb(255, 128, 124, 118), Color.Argb(255, 156, 152, 145), Color.Argb(255, 74, 72, 68), Color.Argb(255, 34, 33, 31),
                    Color.Argb(210, 30, 29, 27),
                    Color.Argb(255, 232, 230, 226), Color.Argb(255, 196, 193, 188), Color.Argb(255, 148, 152, 158),
                    30, 0.052f,
                    Color.Argb(18, 255, 255, 255), Color.Argb(14, 236, 240, 244), Color.Argb(0, 255, 255, 255),
                    20, 12, 0, 22, 0, 96, 0, 0,
                    Color.Argb(255, 42, 40, 37), Color.Argb(255, 118, 114, 108),
                    "", Color.Argb(0, 0, 0, 0), Color.Argb(0, 0, 0, 0), Color.Argb(0, 0, 0, 0));
        }
    }

    private readonly struct VnSkin
    {
        public readonly Color DiscLight, DiscDeep, SwirlDark, SwirlWarm, SheenTint, PlatterRim;
        public readonly Color LabelFill, LabelRim, TitleText, SubText;
        public readonly Color ArmBody, ArmDark, ArmHighlight, ArmRim, CounterWeight;
        public readonly Color HeadFill, HeadRim, HeadMark, PivotFill, PivotRim, PivotCore, RestFill;
        public readonly Color KnobLight, KnobDark, KnobMark, PlateTop, PlateBottom, PlateRim, PlateFg;
        public readonly int SheenArc, SheenArc2;
        public readonly string PlateText;

        public VnSkin(Color discLight, Color discDeep, Color swirlDark, Color swirlWarm, Color sheenTint,
                      Color platterRim, Color labelFill, Color labelRim, Color titleText, Color subText,
                      Color armBody, Color armDark, Color armHighlight, Color armRim, Color counterWeight,
                      Color headFill, Color headRim, Color headMark, Color pivotFill, Color pivotRim, Color pivotCore,
                      Color restFill, Color knobLight, Color knobDark, Color knobMark,
                      Color plateTop, Color plateBottom, Color plateRim, Color plateFg,
                      int sheenArc, int sheenArc2, string plateText)
        {
            DiscLight = discLight; DiscDeep = discDeep; SwirlDark = swirlDark; SwirlWarm = swirlWarm;
            SheenTint = sheenTint; PlatterRim = platterRim;
            LabelFill = labelFill; LabelRim = labelRim; TitleText = titleText; SubText = subText;
            ArmBody = armBody; ArmDark = armDark; ArmHighlight = armHighlight; ArmRim = armRim; CounterWeight = counterWeight;
            HeadFill = headFill; HeadRim = headRim; HeadMark = headMark;
            PivotFill = pivotFill; PivotRim = pivotRim; PivotCore = pivotCore; RestFill = restFill;
            KnobLight = knobLight; KnobDark = knobDark; KnobMark = knobMark;
            PlateTop = plateTop; PlateBottom = plateBottom; PlateRim = plateRim; PlateFg = plateFg;
            SheenArc = sheenArc; SheenArc2 = sheenArc2; PlateText = plateText;
        }
    }

    private static VnSkin ResolveVinylSkin(TapeGrade grade)
    {
        switch (grade)
        {
            case TapeGrade.HiResMetallic:

                return new VnSkin(
                    Color.Argb(255, 246, 232, 200), Color.Argb(255, 208, 182, 132),
                    Color.Argb(62, 138, 96, 40), Color.Argb(72, 226, 168, 78), Color.Argb(255, 255, 232, 176),
                    Color.Argb(255, 186, 140, 46),
                    Color.Argb(255, 208, 168, 96), Color.Argb(255, 96, 68, 26), Color.Argb(255, 40, 30, 14), Color.Argb(255, 118, 88, 42),
                    Color.Argb(255, 198, 158, 88), Color.Argb(255, 120, 88, 40), Color.Argb(255, 255, 236, 190),
                    Color.Argb(255, 74, 52, 20), Color.Argb(255, 226, 186, 104),
                    Color.Argb(255, 236, 208, 150), Color.Argb(255, 128, 96, 36), Color.Argb(255, 88, 66, 26),
                    Color.Argb(255, 214, 182, 122), Color.Argb(255, 150, 112, 44), Color.Argb(255, 96, 70, 26),
                    Color.Argb(255, 178, 138, 66),
                    Color.Argb(255, 250, 226, 172), Color.Argb(255, 138, 100, 42), Color.Argb(255, 74, 52, 20),
                    Color.Argb(255, 244, 220, 168), Color.Argb(255, 194, 152, 66), Color.Argb(255, 146, 108, 38),
                    Color.Argb(255, 46, 32, 12),
                    86, 58, "HI-RES 24BIT");
            case TapeGrade.CdUcx:

                return new VnSkin(
                    Color.Argb(255, 238, 243, 248), Color.Argb(255, 194, 204, 216),
                    Color.Argb(56, 72, 86, 102), Color.Argb(62, 158, 176, 196), Color.Argb(255, 236, 248, 255),
                    Color.Argb(255, 146, 162, 180),
                    Color.Argb(255, 186, 196, 208), Color.Argb(255, 62, 72, 86), Color.Argb(255, 28, 32, 38), Color.Argb(255, 88, 100, 116),
                    Color.Argb(255, 148, 164, 182), Color.Argb(255, 78, 90, 104), Color.Argb(255, 232, 246, 255),
                    Color.Argb(255, 54, 62, 74), Color.Argb(255, 178, 194, 212),
                    Color.Argb(255, 210, 222, 236), Color.Argb(255, 96, 108, 124), Color.Argb(255, 66, 76, 90),
                    Color.Argb(255, 196, 208, 222), Color.Argb(255, 118, 132, 148), Color.Argb(255, 76, 86, 100),
                    Color.Argb(255, 146, 160, 176),
                    Color.Argb(255, 226, 238, 248), Color.Argb(255, 104, 118, 134), Color.Argb(255, 52, 62, 74),
                    Color.Argb(255, 216, 228, 240), Color.Argb(255, 142, 158, 176), Color.Argb(255, 108, 122, 138),
                    Color.Argb(255, 26, 32, 40),
                    58, 34, "COMPACT DISC");
            default:

                return new VnSkin(
                    Color.Argb(255, 196, 190, 182), Color.Argb(255, 146, 140, 132),
                    Color.Argb(44, 66, 58, 54), Color.Argb(46, 132, 118, 108), Color.Argb(255, 238, 234, 226),
                    Color.Argb(255, 112, 106, 98),
                    Color.Argb(255, 172, 164, 146), Color.Argb(255, 84, 78, 66), Color.Argb(255, 34, 32, 30), Color.Argb(255, 82, 78, 70),
                    Color.Argb(255, 150, 144, 136), Color.Argb(255, 68, 64, 58), Color.Argb(255, 226, 222, 214),
                    Color.Argb(255, 56, 52, 46), Color.Argb(255, 168, 160, 148),
                    Color.Argb(255, 206, 200, 190), Color.Argb(255, 88, 82, 74), Color.Argb(255, 62, 58, 52),
                    Color.Argb(255, 190, 184, 174), Color.Argb(255, 108, 102, 94), Color.Argb(255, 70, 66, 60),
                    Color.Argb(255, 140, 134, 124),
                    Color.Argb(255, 212, 206, 196), Color.Argb(255, 92, 86, 78), Color.Argb(255, 46, 44, 40),
                    Color.Argb(255, 198, 192, 180), Color.Argb(255, 136, 130, 120), Color.Argb(255, 98, 92, 84),
                    Color.Argb(255, 32, 30, 27),
                    22, 0, "JHF 46");
        }
    }

    private static string FormatClock(long ms)
    {
        if (ms < 0) ms = 0;
        long totalSec = ms / 1000;
        long m = totalSec / 60;
        long s = totalSec % 60;
        return $"{m:00}:{s:00}";
    }
}
