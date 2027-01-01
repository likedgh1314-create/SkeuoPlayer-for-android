using System;
using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Android.Views;

public interface ILcdFrameSampler
{
    bool Fill(long positionMs, float[] levels, float[] peaks);
}

public enum MonitorKey
{
    Power,
    Mode,
    SeekBack,
    SeekForward
}

public sealed class LcdMonitorStage : View
{
    public const int BandCount = 48;
    private const int KeyCount = 4;
    private const int FrameStepMs = 25;

    private readonly float _density;
    private readonly Paint _paint = new(PaintFlags.AntiAlias);
    private readonly Paint _stroke = new(PaintFlags.AntiAlias);
    private readonly Paint _mono = new(PaintFlags.AntiAlias | PaintFlags.SubpixelText);
    private readonly Paint _ghost = new(PaintFlags.AntiAlias);
    private readonly Paint _fill = new(PaintFlags.AntiAlias);
    private readonly Paint _glow = new(PaintFlags.AntiAlias);
    private readonly Paint _peakPaint = new(PaintFlags.AntiAlias);
    private readonly Paint _line = new(PaintFlags.AntiAlias);

    private readonly RectF _body = new();
    private readonly RectF _screen = new();
    private readonly RectF _glass = new();
    private readonly RectF _content = new();
    private readonly RectF _tmp = new();
    private readonly RectF _rect = new();
    private readonly RectF _barRect = new();
    private readonly Path _glossPath = new();
    private readonly RectF[] _keys = new RectF[KeyCount];
    private readonly string[] _keyLabels = { "PWR", "MODE", "-10", "+10" };
    private readonly float[] _screwAngles = { 0.25f, 1.40f, 2.55f, 0.85f };

    private readonly float[] _level = new float[BandCount];
    private readonly float[] _target = new float[BandCount];
    private readonly float[] _peak = new float[BandCount];
    private readonly float[] _peakHold = new float[BandCount];
    private readonly float[] _demoPhase = new float[BandCount];
    private readonly float[] _frameLevels = new float[BandCount];
    private readonly float[] _framePeaks = new float[BandCount];
    private readonly float[] _frameLevelsNext = new float[BandCount];
    private readonly float[] _framePeaksNext = new float[BandCount];

    private Choreographer? _choreographer;
    private FrameCallback? _frameCallback;
    private bool _attached;
    private bool _frameScheduled;
    private long _lastFrameNanos;
    private float _elapsed;

    private Shader? _bodyShader;
    private Bitmap? _brushedBitmap;
    private Shader? _brushedShader;
    private Shader? _screenShader;
    private Shader? _screenGloss;
    private Shader? _screenVignette;
    private Shader? _keyShader;
    private float _geomW = -1f;
    private float _geomH = -1f;
    private TapeGrade _geomGrade = (TapeGrade)(-1);

    private Bitmap? _staticLayer;
    private Canvas? _staticCanvas;
    private int _staticLeft;
    private int _staticTop;
    private bool _staticDirty = true;
    private bool _staticFailed;

    private float _barW;
    private float _barGap;
    private float _spectrumBottom;
    private float _ledX;
    private float _ledY;

    private string _fitTitle = string.Empty;
    private string _fitArtist = string.Empty;
    private string _tagText = string.Empty;
    private float _titleSize;
    private float _artistSize;
    private float _tagSize;
    private float _textWidth = -1f;
    private bool _textDirty = true;

    private TrackInfo? _track;
    private TapeGrade _grade = TapeGrade.StandardJhf;
    private LcdPalette _palette = LcdPalette.For(TapeGrade.StandardJhf);
    private string _title = string.Empty;
    private string _artist = string.Empty;
    private bool _playing;
    private bool _hasLiveData;
    private bool _exactActive;
    private bool _demoMode = true;
    private int _pressedKey = -1;
    private long _progressMs;
    private long _durationMs;
    private long _durationAtMs;
    private double _renderPos;
    private bool _clockValid;
    private bool _dirty = true;
    private bool _wasExact;

    public LcdMonitorStage(Context context) : base(context)
    {
        _density = Resources?.DisplayMetrics?.Density ?? 2f;
        _stroke.SetStyle(Paint.Style.Stroke);
        _line.SetStyle(Paint.Style.Stroke);
        _mono.SetTypeface(Typeface.Create(Typeface.Monospace, TypefaceStyle.Bold));
        for (int i = 0; i < BandCount; i++) _demoPhase[i] = i * 0.37f;
        for (int i = 0; i < KeyCount; i++) _keys[i] = new RectF();
        Clickable = true;
        _palette = LcdPalette.For(_grade);
    }

    public LcdMonitorStage(Context context, IAttributeSet? attrs) : this(context) { }

    public Func<TrackInfo?>? TrackProvider { get; set; }
    public Func<long>? PositionProvider { get; set; }
    public Func<long>? DurationProvider { get; set; }
    public Func<bool>? PlayingProvider { get; set; }
    public ILcdFrameSampler? FrameSampler { get; set; }

    public bool DemoMode
    {
        get => _demoMode;
        set { _demoMode = value; Wake(); }
    }

    public event Action<MonitorKey>? KeyPressed;

    public void Refresh()
    {
        SyncTrack();
        _dirty = true;
        Wake();
        Invalidate();
    }

    public void ResumeAnimation() => Wake();
    public void SuspendAnimation() => CancelFrame();

    private void SyncTrack()
    {
        TrackInfo? track = null;
        try { track = TrackProvider?.Invoke(); } catch { track = null; }
        if (ReferenceEquals(track, _track)) return;
        _track = track;
        _hasLiveData = false;
        Array.Clear(_target, 0, _target.Length);
        _title = track?.DisplayTitle ?? string.Empty;
        _artist = track?.DisplayArtist ?? string.Empty;
        TapeGrade grade = track == null ? TapeGrade.StandardJhf : GradeResolver.Resolve(track);
        if (grade != _grade)
        {
            _grade = grade;
            _palette = LcdPalette.For(grade);
            _geomGrade = (TapeGrade)(-1);
            _staticDirty = true;
        }
        _textDirty = true;
        _dirty = true;
    }

    private long SafePosition()
    {
        try { return PositionProvider?.Invoke() ?? 0; } catch { return 0; }
    }

    private void RefreshDuration()
    {
        long now = global::Android.OS.SystemClock.ElapsedRealtime();
        if (now - _durationAtMs < 500) return;
        _durationAtMs = now;
        try { _durationMs = DurationProvider?.Invoke() ?? 0; } catch { _durationMs = 0; }
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        _attached = true;
        _choreographer = Choreographer.Instance;
        _frameCallback ??= new FrameCallback(this);
        _lastFrameNanos = 0L;
        Wake();
    }

    protected override void OnDetachedFromWindow()
    {
        CancelFrame();
        _attached = false;
        _choreographer = null;
        _frameCallback = null;
        DisposeShaders();
        DisposeStaticLayer();
        base.OnDetachedFromWindow();
    }

    private void DisposeShaders()
    {
        _bodyShader?.Dispose(); _bodyShader = null;
        _brushedShader?.Dispose(); _brushedShader = null;
        _screenShader?.Dispose(); _screenShader = null;
        _screenGloss?.Dispose(); _screenGloss = null;
        _screenVignette?.Dispose(); _screenVignette = null;
        _keyShader?.Dispose(); _keyShader = null;
        _brushedBitmap?.Dispose(); _brushedBitmap = null;
        _geomW = -1f;
        _geomH = -1f;
    }

    private void DisposeStaticLayer()
    {
        _staticCanvas?.Dispose();
        _staticCanvas = null;
        if (_staticLayer != null)
        {
            _staticLayer.Recycle();
            _staticLayer = null;
        }
        _staticDirty = true;
    }

    protected override void OnVisibilityChanged(View? changedView, ViewStates visibility)
    {
        base.OnVisibilityChanged(changedView, visibility);
        if (visibility == ViewStates.Visible) Wake();
        else CancelFrame();
    }

    private void Wake()
    {
        if (global::Android.OS.Looper.MyLooper() != global::Android.OS.Looper.MainLooper)
        {
            Post(Wake);
            return;
        }
        if (!_attached) return;
        if (!IsShown)
        {
            CancelFrame();
            return;
        }
        ScheduleFrame();
    }

    private void ScheduleFrame()
    {
        if (_frameScheduled || !_attached) return;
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
        if (!_attached || !IsShown) return;
        float dt = _lastFrameNanos > 0L ? (frameTimeNanos - _lastFrameNanos) / 1000000000f : 1f / 60f;
        _lastFrameNanos = frameTimeNanos;
        if (dt <= 0f) dt = 1f / 60f;
        if (dt > 0.1f) dt = 0.1f;
        _elapsed += dt;

        SyncTrack();
        bool playing = false;
        try { playing = PlayingProvider?.Invoke() ?? false; } catch { playing = false; }
        _playing = playing;
        _progressMs = SafePosition();
        RefreshDuration();
        UpdateClock(dt, playing);

        bool needDraw = _dirty || playing;
        _exactActive = false;
        var sampler = FrameSampler;
        if (sampler != null)
        {
            long baseMs = (long)_renderPos;
            bool filled = false;
            try { filled = sampler.Fill(baseMs, _frameLevels, _framePeaks); } catch { filled = false; }
            if (filled)
            {
                _exactActive = true;
                _hasLiveData = true;
                if (!_wasExact)
                {
                    _wasExact = true;
                    _textDirty = true;
                    needDraw = true;
                }
                float frac = (float)(_renderPos - baseMs);
                bool hasNext = false;
                if (frac > 0.004f)
                {
                    try { hasNext = sampler.Fill(baseMs + FrameStepMs, _frameLevelsNext, _framePeaksNext); }
                    catch { hasNext = false; }
                }
                for (int i = 0; i < BandCount; i++)
                {
                    if (hasNext)
                    {
                        _level[i] = _frameLevels[i] + (_frameLevelsNext[i] - _frameLevels[i]) * frac;
                        _peak[i] = _framePeaks[i] + (_framePeaksNext[i] - _framePeaks[i]) * frac;
                    }
                    else
                    {
                        _level[i] = _frameLevels[i];
                        _peak[i] = _framePeaks[i];
                    }
                }
                if (needDraw)
                {
                    _dirty = false;
                    Invalidate();
                }
                if (playing) ScheduleFrame();
                else _lastFrameNanos = 0L;
                return;
            }
        }

        if (_wasExact)
        {
            _wasExact = false;
            _textDirty = true;
            needDraw = true;
        }
        bool demoActive = _demoMode && !_hasLiveData && _playing;
        if (demoActive)
        {
            SynthesizeDemo(dt);
            needDraw = true;
        }
        bool alive = false;
        for (int i = 0; i < BandCount; i++)
        {
            float target = _target[i];
            float current = _level[i];
            float next = target > current
                ? current + (target - current) * Math.Min(1f, dt * 26f)
                : current - (current - target) * Math.Min(1f, dt * 7.5f);
            if (next < 0.004f) next = 0f;
            _level[i] = next;
            if (next > _peak[i])
            {
                _peak[i] = next;
                _peakHold[i] = _elapsed;
            }
            else if (_elapsed - _peakHold[i] > 0.8f)
            {
                _peak[i] -= dt * 0.34f;
                if (_peak[i] < next) _peak[i] = next;
            }
            if (next > 0.001f || _peak[i] > 0.001f) alive = true;
        }
        if (alive) needDraw = true;
        if (needDraw)
        {
            _dirty = false;
            Invalidate();
        }
        if (demoActive || alive || _playing) ScheduleFrame();
        else _lastFrameNanos = 0L;
    }

    private void UpdateClock(float dt, bool playing)
    {
        if (!playing)
        {
            _renderPos = _progressMs;
            _clockValid = false;
            return;
        }
        if (!_clockValid)
        {
            _renderPos = _progressMs;
            _clockValid = true;
            return;
        }
        _renderPos += dt * 1000.0;
        double drift = _progressMs - _renderPos;
        if (Math.Abs(drift) > 220.0)
        {
            _renderPos = _progressMs;
        }
        else
        {
            double correction = drift * 0.12;
            if (correction > 2.5) correction = 2.5;
            if (correction < -2.5) correction = -2.5;
            _renderPos += correction;
        }
        if (_renderPos < 0.0) _renderPos = 0.0;
    }

    private void SynthesizeDemo(float dt)
    {
        for (int i = 0; i < BandCount; i++)
        {
            _demoPhase[i] += dt * (0.9f + i * 0.11f);
            float slow = (float)Math.Sin(_demoPhase[i] * 2.3f + i);
            float fast = (float)Math.Sin(_demoPhase[i] * 7.1f + i * 1.7f);
            float shape = 0.55f + 0.32f * slow + 0.16f * fast;
            float center = (BandCount - 1) * 0.5f;
            float tilt = 1f - Math.Abs(i - center) * (0.055f * 11f / Math.Max(1f, BandCount - 1));
            float value = shape * tilt;
            if (value < 0.02f) value = 0.02f;
            if (value > 1f) value = 1f;
            _target[i] = value;
        }
    }

    private void EnsureBrushedTexture()
    {
        if (_brushedShader != null) return;
        const int bw = 128;
        const int bh = 32;
        var bmp = Bitmap.CreateBitmap(bw, bh, Bitmap.Config.Argb8888!);
        var pixels = new int[bw * bh];
        uint seed = 0x51E1D12Au;
        for (int y = 0; y < bh; y++)
        {
            seed = seed * 1664525u + 1013904223u;
            int rowBias = (int)((seed >> 24) & 0x1F) - 15;
            for (int x = 0; x < bw; x++)
            {
                seed = seed * 1664525u + 1013904223u;
                int streak = (int)((seed >> 26) & 0x0F) - 7;
                int alpha = Math.Max(0, Math.Min(36, 14 + rowBias / 2 + streak));
                pixels[y * bw + x] = Color.Argb(alpha, 255, 255, 255);
            }
        }
        bmp.SetPixels(pixels, 0, bw, 0, 0, bw, bh);
        _brushedBitmap = bmp;
        _brushedShader = new BitmapShader(bmp, Shader.TileMode.Repeat, Shader.TileMode.Repeat);
    }

    private void EnsureGeometry(float w, float h)
    {
        if (_geomW == w && _geomH == h && _geomGrade == _grade && _bodyShader != null) return;
        DisposeShaders();
        EnsureBrushedTexture();

        float pad = _density * 6f;
        float availableW = w - pad * 2f;
        float availableH = h - pad * 2f;
        float bodyW = Math.Min(availableW, availableH * 1.34f);
        float bodyH = bodyW / 1.34f;
        float left = (w - bodyW) / 2f;
        float top = (h - bodyH) / 2f;
        _body.Set(left, top, left + bodyW, top + bodyH);

        float chinH = bodyH * 0.19f;
        float bezel = _density * 3.8f;
        _screen.Set(
            _body.Left + bodyW * 0.055f - bezel,
            _body.Top + bodyH * 0.048f - bezel,
            _body.Right - bodyW * 0.055f + bezel,
            _body.Bottom - chinH + bezel);

        float keyW = Math.Min(bodyW * 0.088f, _density * 42f);
        float keyH = Math.Min(chinH * 0.42f, _density * 22f);
        float keyGap = _density * 5.5f;
        float keyRight = _body.Right - bodyW * 0.06f;
        float keyTop = _body.Bottom - chinH * 0.5f - keyH / 2f + chinH * 0.06f;
        for (int i = 0; i < KeyCount; i++)
        {
            float right = keyRight - (KeyCount - 1 - i) * (keyW + keyGap);
            _keys[i].Set(right - keyW, keyTop, right, keyTop + keyH);
        }

        _bodyShader = new LinearGradient(
            _body.Left, _body.Top, _body.Right, _body.Bottom,
            new[]
            {
                Color.Argb(255, 78, 82, 88).ToArgb(),
                Color.Argb(255, 52, 55, 60).ToArgb(),
                Color.Argb(255, 24, 26, 29).ToArgb()
            },
            new[] { 0f, 0.48f, 1f },
            Shader.TileMode.Clamp);

        _screenShader = new LinearGradient(
            _screen.Left, _screen.Top, _screen.Left, _screen.Bottom,
            _palette.PanelTop, _palette.PanelBottom, Shader.TileMode.Clamp);

        _screenGloss = new LinearGradient(
            _screen.Left, _screen.Top,
            _screen.Left + _screen.Width() * 0.55f, _screen.Top + _screen.Height() * 0.65f,
            new[]
            {
                Color.Argb(56, 255, 255, 255).ToArgb(),
                Color.Argb(18, 255, 255, 255).ToArgb(),
                Color.Argb(0, 255, 255, 255).ToArgb()
            },
            new[] { 0f, 0.42f, 1f },
            Shader.TileMode.Clamp);

        _screenVignette = new RadialGradient(
            _screen.CenterX(), _screen.CenterY(),
            Math.Max(_screen.Width(), _screen.Height()) * 0.72f,
            new[] { Color.Argb(0, 0, 0, 0).ToArgb(), Color.Argb(115, 0, 0, 0).ToArgb() },
            new[] { 0.52f, 1f },
            Shader.TileMode.Clamp);

        _keyShader = new LinearGradient(
            _keys[0].Left, _keys[0].Top, _keys[0].Left, _keys[0].Bottom,
            new[]
            {
                Color.Argb(255, 96, 102, 108).ToArgb(),
                Color.Argb(255, 58, 62, 68).ToArgb(),
                Color.Argb(255, 34, 37, 41).ToArgb()
            },
            new[] { 0f, 0.55f, 1f },
            Shader.TileMode.Clamp);

        _glossPath.Reset();
        _glossPath.MoveTo(_screen.Left, _screen.Top);
        _glossPath.LineTo(_screen.Left + _screen.Width() * 0.78f, _screen.Top);
        _glossPath.LineTo(_screen.Left + _screen.Width() * 0.34f, _screen.Bottom);
        _glossPath.LineTo(_screen.Left, _screen.Bottom);
        _glossPath.Close();

        float glass = Math.Max(1.4f, _density * 1.6f);
        _glass.Set(_screen.Left + glass, _screen.Top + glass, _screen.Right - glass, _screen.Bottom - glass);

        float innerPad = _density * 7.5f;
        _content.Set(_glass.Left + innerPad, _glass.Top + innerPad, _glass.Right - innerPad, _glass.Bottom - innerPad);
        _spectrumBottom = _content.Bottom - _content.Height() * 0.27f;

        _barGap = Math.Max(_density * 1.6f, _content.Width() / (BandCount * 3.2f));
        _barW = (_content.Width() - _barGap * (BandCount - 1)) / BandCount;

        float brandX = _body.Left + bodyW * 0.065f;
        _mono.TextSize = Math.Min(_density * 12f, bodyW * 0.055f);
        float brandW = _mono.MeasureText("SKEUO");
        _mono.TextSize = Math.Min(_density * 8.5f, bodyW * 0.04f);
        string modelName = "LCD-" + BandCount;
        float modelW = _mono.MeasureText(modelName);
        _ledX = brandX + brandW + _density * 6f + modelW + _density * 9f;
        _ledY = _body.Bottom - chinH * 0.42f - _density * 3.4f;

        _geomW = w;
        _geomH = h;
        _geomGrade = _grade;
        _staticDirty = true;
        _textWidth = -1f;
    }

    private void EnsureStaticLayer(float w, float h)
    {
        if (_staticFailed) return;
        int pad = (int)(_density * 14f);
        _staticLeft = Math.Max(0, (int)_body.Left - pad);
        _staticTop = Math.Max(0, (int)_body.Top - pad);
        int right = Math.Min((int)w, (int)Math.Ceiling(_body.Right) + pad);
        int bottom = Math.Min((int)h, (int)Math.Ceiling(_body.Bottom) + pad);
        int iw = Math.Max(1, right - _staticLeft);
        int ih = Math.Max(1, bottom - _staticTop);
        if (!_staticDirty && _staticLayer != null &&
            _staticLayer.Width == iw && _staticLayer.Height == ih) return;
        DisposeStaticLayer();
        try
        {
            _staticLayer = Bitmap.CreateBitmap(iw, ih, Bitmap.Config.Argb8888!);
            _staticCanvas = new Canvas(_staticLayer);
            _staticCanvas.Translate(-_staticLeft, -_staticTop);
        }
        catch
        {
            DisposeStaticLayer();
            _staticFailed = true;
            return;
        }
        var canvas = _staticCanvas;
        if (canvas == null) return;
        canvas.DrawColor(Color.Transparent, PorterDuff.Mode.Clear!);
        float bodyRadius = _body.Width() * 0.032f;
        DrawShadow(canvas, bodyRadius);
        DrawCase(canvas, bodyRadius);
        DrawScreenBase(canvas);
        DrawGhostSegments(canvas);
        DrawChinStatic(canvas, _body.Width(), _body.Height(), _body.Height() * 0.19f);
        DrawScrews(canvas, _body.Width(), _body.Height());
        _staticDirty = false;
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        float w = Width;
        float h = Height;
        if (w <= 0f || h <= 0f) return;
        EnsureGeometry(w, h);
        EnsureStaticLayer(w, h);

        if (_staticLayer != null)
        {
            canvas.DrawBitmap(_staticLayer, _staticLeft, _staticTop, null);
        }
        else
        {
            float bodyRadius = _body.Width() * 0.032f;
            DrawShadow(canvas, bodyRadius);
            DrawCase(canvas, bodyRadius);
            DrawScreenBase(canvas);
            DrawGhostSegments(canvas);
            DrawChinStatic(canvas, _body.Width(), _body.Height(), _body.Height() * 0.19f);
            DrawScrews(canvas, _body.Width(), _body.Height());
        }

        DrawBars(canvas);
        DrawReadout(canvas);
        DrawLed(canvas);
        if (_pressedKey >= 0) DrawKey(canvas, _keys[_pressedKey], _keyLabels[_pressedKey], true);
        DrawGlassGloss(canvas);
    }

    private void DrawShadow(Canvas canvas, float radius)
    {
        _paint.SetShader(null);
        for (int i = 4; i >= 1; i--)
        {
            float d = _density * i * 1.45f;
            _paint.Color = Color.Argb(22 * i, 0, 0, 0);
            _tmp.Set(_body.Left - d * 0.6f, _body.Top + d * 0.45f,
                _body.Right + d * 0.6f, _body.Bottom + d * 1.55f);
            canvas.DrawRoundRect(_tmp, radius + d, radius + d, _paint);
        }
    }

    private void DrawCase(Canvas canvas, float radius)
    {
        _paint.SetShader(_bodyShader);
        canvas.DrawRoundRect(_body, radius, radius, _paint);

        if (_brushedShader != null)
        {
            _paint.SetShader(_brushedShader);
            canvas.DrawRoundRect(_body, radius, radius, _paint);
        }
        _paint.SetShader(null);

        _stroke.StrokeWidth = Math.Max(1.2f, _density * 1.6f);
        _stroke.Color = Color.Argb(95, 225, 232, 240);
        canvas.DrawLine(_body.Left + radius, _body.Top + _density * 1.1f,
            _body.Right - radius, _body.Top + _density * 1.1f, _stroke);

        _stroke.Color = Color.Argb(55, 210, 216, 224);
        canvas.DrawLine(_body.Left + _density * 1.1f, _body.Top + radius,
            _body.Left + _density * 1.1f, _body.Bottom - radius, _stroke);

        _stroke.Color = Color.Argb(165, 8, 9, 11);
        canvas.DrawLine(_body.Left + radius, _body.Bottom - _density * 1.1f,
            _body.Right - radius, _body.Bottom - _density * 1.1f, _stroke);

        _stroke.StrokeWidth = Math.Max(1f, _density * 1.1f);
        _stroke.Color = Color.Argb(145, 118, 124, 132);
        canvas.DrawRoundRect(_body, radius, radius, _stroke);
    }

    private void DrawScreenBase(Canvas canvas)
    {
        float screenRadius = _body.Width() * 0.014f;
        _paint.SetShader(null);
        _paint.Color = Color.Argb(255, 10, 11, 13);
        canvas.DrawRoundRect(_screen, screenRadius, screenRadius, _paint);

        _stroke.StrokeWidth = Math.Max(1f, _density * 1.2f);
        _stroke.Color = Color.Argb(165, 88, 94, 102);
        canvas.DrawRoundRect(_screen, screenRadius, screenRadius, _stroke);

        _paint.SetShader(_screenShader);
        canvas.DrawRoundRect(_glass, screenRadius, screenRadius, _paint);
        _paint.SetShader(null);

        int save = canvas.Save();
        canvas.ClipRect(_glass);
        _fill.Color = Color.Argb(78, 0, 0, 0);
        canvas.DrawRect(_glass.Left, _glass.Top, _glass.Right, _glass.Top + _density * 5.5f, _fill);
        _fill.Color = Color.Argb(44, 0, 0, 0);
        canvas.DrawRect(_glass.Left, _glass.Top, _glass.Left + _density * 4.5f, _glass.Bottom, _fill);

        _line.StrokeWidth = Math.Max(1f, _density * 0.55f);
        _line.Color = Color.Argb(20, 0, 0, 0);
        float step = _density * 2.2f;
        for (float y = _glass.Top; y < _glass.Bottom; y += step)
            canvas.DrawLine(_glass.Left, y, _glass.Right, y, _line);

        if (_screenVignette != null)
        {
            _fill.SetShader(_screenVignette);
            canvas.DrawRect(_glass, _fill);
        }
        _fill.SetShader(null);
        canvas.RestoreToCount(save);
    }

    private void DrawGlassGloss(Canvas canvas)
    {
        if (_screenGloss == null) return;
        int save = canvas.Save();
        canvas.ClipRect(_glass);
        _fill.SetShader(_screenGloss);
        canvas.DrawPath(_glossPath, _fill);
        _fill.SetShader(null);
        canvas.RestoreToCount(save);
    }

    private void DrawGhostSegments(Canvas canvas)
    {
        _ghost.Color = _palette.SegmentDim;
        for (int i = 0; i < BandCount; i++)
        {
            float bx = _content.Left + i * (_barW + _barGap);
            _rect.Set(bx, _content.Top, bx + _barW, _spectrumBottom);
            canvas.DrawRect(_rect, _ghost);
        }
        _line.StrokeWidth = Math.Max(0.7f, _density * 0.4f);
        _line.Color = WithAlpha(_palette.GridLine, 30);
        float pitch = _density * 6.5f;
        for (float y = _spectrumBottom - pitch; y > _content.Top; y -= pitch)
            canvas.DrawLine(_content.Left, y, _content.Right, y, _line);
    }

    private void DrawBars(Canvas canvas)
    {
        if (_barW <= 0f) return;
        _fill.SetShader(null);
        for (int i = 0; i < BandCount; i++)
        {
            float bx = _content.Left + i * (_barW + _barGap);
            _barRect.Set(bx, _content.Top, bx + _barW, _spectrumBottom);
            DrawBar(canvas, _barRect, _level[i], _peak[i]);
        }

        _line.StrokeWidth = Math.Max(1f, _density * 0.85f);
        _line.Color = _palette.GridLine;
        canvas.DrawLine(_content.Left, _spectrumBottom + _density * 1.6f, _content.Right, _spectrumBottom + _density * 1.6f, _line);
    }

    private void DrawBar(Canvas canvas, RectF bar, float level, float peak)
    {
        if (level < 0f) level = 0f;
        if (level > 1f) level = 1f;
        if (peak < 0f) peak = 0f;
        if (peak > 1f) peak = 1f;
        float span = bar.Bottom - bar.Top;
        if (span <= 1f) return;
        float litHeight = level * span;
        float peakHeight = peak * span;
        bool showPeak = peakHeight - litHeight > _density * 2.2f;

        float cx = (bar.Left + bar.Right) * 0.5f;
        float strokeW = Math.Max(1f, bar.Width());
        _line.StrokeWidth = strokeW;

        const int Steps = 4;
        if (litHeight >= 0.8f)
        {
            float litTop = bar.Bottom - litHeight;
            for (int k = 0; k < Steps; k++)
            {
                float t0 = k / (float)Steps;
                float t1 = (k + 1) / (float)Steps;
                float yBottom = bar.Bottom - span * t0;
                float yTop = bar.Bottom - span * t1;
                if (yTop < litTop) yTop = litTop;
                if (yBottom - yTop <= 0.4f) continue;
                _line.Color = Blend(_palette.BarLow, _palette.BarHigh, (t0 + t1) * 0.5f);
                canvas.DrawLine(cx, yTop, cx, yBottom, _line);
            }
            _line.StrokeWidth = Math.Max(0.8f, _density * 0.5f);
            _line.Color = WithAlpha(_palette.Peak, 120);
            canvas.DrawLine(bar.Left, litTop, bar.Right, litTop, _line);
        }

        if (showPeak)
        {
            _line.StrokeWidth = Math.Max(1f, _density * 0.6f);
            _line.Color = WithAlpha(_palette.Peak, 235);
            float peakY = bar.Bottom - peakHeight;
            canvas.DrawLine(bar.Left, peakY, bar.Right, peakY, _line);
        }
    }

    private void EnsureText(float width)
    {
        if (!_textDirty && Math.Abs(_textWidth - width) < 0.5f) return;
        _textWidth = width;
        _textDirty = false;

        float titleSize = Math.Min(_density * 15f, width * 0.085f);
        _titleSize = titleSize;
        _mono.FakeBoldText = true;
        _mono.TextSize = titleSize;
        string title = string.IsNullOrEmpty(_title) ? "SKEUO PLAYER" : _title;
        _fitTitle = FitText(title, _mono, width * 0.76f);

        float artistSize = Math.Min(_density * 10f, width * 0.058f);
        _artistSize = artistSize;
        _mono.FakeBoldText = false;
        _mono.TextSize = artistSize;
        string artist = string.IsNullOrEmpty(_artist) ? "NO TRACK" : _artist;
        _fitArtist = FitText(artist, _mono, width * 0.6f);

        _tagSize = Math.Min(_density * 8f, width * 0.045f);
        _tagText = GradeTag;
    }

    private void DrawReadout(Canvas canvas)
    {
        float left = _content.Left;
        float right = _content.Right;
        float width = right - left;
        EnsureText(width);

        _mono.TextAlign = Paint.Align.Left;
        _mono.FakeBoldText = true;
        _mono.Color = _palette.TextBright;
        _mono.TextSize = _titleSize;
        float titleBaseline = _spectrumBottom + _density * 7.5f + _titleSize;
        canvas.DrawText(_fitTitle, left, titleBaseline, _mono);

        _mono.FakeBoldText = false;
        _mono.Color = _palette.TextDim;
        _mono.TextSize = _artistSize;
        float artistBaseline = titleBaseline + _artistSize + _density * 4f;
        canvas.DrawText(_fitArtist, left, artistBaseline, _mono);

        _mono.FakeBoldText = true;
        _mono.Color = _palette.Tag;
        _mono.TextSize = _tagSize;
        _mono.TextAlign = Paint.Align.Right;
        canvas.DrawText(_tagText, right, titleBaseline, _mono);
        _mono.TextAlign = Paint.Align.Left;
        _mono.FakeBoldText = false;

        float trackTop = Math.Min(artistBaseline + _density * 5.5f, _content.Bottom - _density * 2f);
        float trackH = Math.Max(1.2f, _density * 1.7f);
        _line.StrokeWidth = trackH;
        _line.Color = _palette.GridLine;
        canvas.DrawLine(left, trackTop, right, trackTop, _line);
        if (_durationMs > 0)
        {
            float ratio = Math.Max(0f, Math.Min(1f, (float)_renderPos / (float)_durationMs));
            if (ratio > 0.001f)
            {
                _line.Color = _palette.Tag;
                canvas.DrawLine(left, trackTop, left + width * ratio, trackTop, _line);
            }
        }
    }

    private void DrawChinStatic(Canvas canvas, float bodyW, float bodyH, float chinH)
    {
        float chinTop = _screen.Bottom + _density * 2.4f;
        _stroke.StrokeWidth = Math.Max(1f, _density * 1.1f);
        _stroke.Color = Color.Argb(180, 5, 6, 7);
        canvas.DrawLine(_body.Left + bodyW * 0.06f, chinTop, _body.Right - bodyW * 0.06f, chinTop, _stroke);

        float baseline = _body.Bottom - chinH * 0.42f;
        _mono.TextAlign = Paint.Align.Left;
        _mono.FakeBoldText = true;
        _mono.Color = Color.Argb(236, 224, 218, 208);
        _mono.TextSize = Math.Min(_density * 12f, bodyW * 0.055f);
        float brandX = _body.Left + bodyW * 0.065f;
        canvas.DrawText("SKEUO", brandX, baseline, _mono);
        float brandW = _mono.MeasureText("SKEUO");

        _mono.FakeBoldText = false;
        _mono.Color = Color.Argb(180, 162, 166, 172);
        _mono.TextSize = Math.Min(_density * 8.5f, bodyW * 0.04f);
        canvas.DrawText("LCD-" + BandCount, brandX + brandW + _density * 6f, baseline, _mono);

        _mono.Color = Color.Argb(135, 156, 160, 166);
        _mono.TextSize = _density * 7f;
        _mono.TextAlign = Paint.Align.Right;
        canvas.DrawText(BandCount + "BAND", _keys[0].Left - _density * 6f, baseline, _mono);
        _mono.TextAlign = Paint.Align.Left;

        for (int i = 0; i < KeyCount; i++) DrawKey(canvas, _keys[i], _keyLabels[i], false);
    }

    private void DrawLed(Canvas canvas)
    {
        _paint.SetShader(null);
        _paint.Color = Color.Argb(210, 14, 16, 18);
        canvas.DrawCircle(_ledX, _ledY, _density * 4.8f, _paint);
        _paint.Color = _playing ? Color.Argb(115, 92, 230, 128) : Color.Argb(45, 168, 132, 62);
        canvas.DrawCircle(_ledX, _ledY, _density * 4.1f, _paint);
        _paint.Color = _playing ? Color.Argb(255, 136, 252, 164) : Color.Argb(200, 132, 96, 44);
        canvas.DrawCircle(_ledX, _ledY, _density * 2.1f, _paint);
    }

    private void DrawKey(Canvas canvas, RectF key, string label, bool pressed)
    {
        float radius = _density * 2.8f;
        _paint.SetShader(null);

        _paint.Color = Color.Argb(255, 10, 11, 13);
        _tmp.Set(key.Left - _density * 0.5f, key.Top - _density * 0.4f,
            key.Right + _density * 0.5f, key.Bottom + _density * 1.4f);
        canvas.DrawRoundRect(_tmp, radius + 0.6f, radius + 0.6f, _paint);

        float pressOffset = pressed ? _density * 1.1f : 0f;
        float lip = pressed ? _density * 0.35f : _density * 1.4f;
        _tmp.Set(key.Left, key.Top + pressOffset, key.Right, key.Bottom - lip + pressOffset);
        _paint.SetShader(_keyShader);
        canvas.DrawRoundRect(_tmp, radius, radius, _paint);
        _paint.SetShader(null);

        _stroke.StrokeWidth = Math.Max(0.9f, _density * 0.9f);
        _stroke.Color = Color.Argb(pressed ? 40 : 120, 215, 222, 230);
        canvas.DrawLine(_tmp.Left + radius, _tmp.Top + _density * 0.8f,
            _tmp.Right - radius, _tmp.Top + _density * 0.8f, _stroke);

        if (pressed)
        {
            _paint.Color = Color.Argb(68, 0, 0, 0);
            canvas.DrawRoundRect(_tmp, radius, radius, _paint);
        }

        _mono.TextAlign = Paint.Align.Center;
        _mono.FakeBoldText = false;
        _mono.TextSize = Math.Min(_density * 8f, _tmp.Width() * 0.40f);
        float textY = _tmp.CenterY() + _mono.TextSize * 0.38f;

        _mono.Color = Color.Argb(130, 8, 9, 11);
        canvas.DrawText(label, _tmp.CenterX(), textY + _density * 0.65f, _mono);

        _mono.Color = Color.Argb(pressed ? 195 : 232, 228, 232, 236);
        canvas.DrawText(label, _tmp.CenterX(), textY, _mono);
        _mono.TextAlign = Paint.Align.Left;
    }

    private void DrawScrews(Canvas canvas, float bodyW, float bodyH)
    {
        float insetX = bodyW * 0.026f;
        float insetY = bodyH * 0.034f;
        float r = Math.Max(1.6f, _density * 2.65f);
        float[] xs = { _body.Left + insetX, _body.Right - insetX };
        float[] ys = { _body.Top + insetY, _body.Top + bodyH * 0.30f };
        int idx = 0;
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                float cx = xs[i];
                float cy = ys[j];
                float angle = _screwAngles[idx++ % _screwAngles.Length];

                _paint.SetShader(null);
                _paint.Color = Color.Argb(140, 0, 0, 0);
                canvas.DrawCircle(cx, cy + _density * 0.6f, r + _density * 0.5f, _paint);

                _paint.Color = Color.Argb(255, 22, 24, 27);
                canvas.DrawCircle(cx, cy, r, _paint);

                _stroke.StrokeWidth = Math.Max(1f, _density * 0.85f);
                _stroke.Color = Color.Argb(175, 118, 124, 132);
                canvas.DrawCircle(cx, cy, r, _stroke);

                float dx = (float)Math.Cos(angle) * r * 0.72f;
                float dy = (float)Math.Sin(angle) * r * 0.72f;
                _stroke.StrokeWidth = Math.Max(1f, _density * 0.95f);
                _stroke.Color = Color.Argb(215, 8, 9, 11);
                canvas.DrawLine(cx - dx, cy - dy, cx + dx, cy + dy, _stroke);
            }
        }
    }

    public bool HandleTap(float x, float y)
    {
        float pad = _density * 6f;
        for (int i = 0; i < KeyCount; i++)
        {
            var key = _keys[i];
            if (x >= key.Left - pad && x <= key.Right + pad &&
                y >= key.Top - pad && y <= key.Bottom + pad)
            {
                try { KeyPressed?.Invoke((MonitorKey)i); } catch { }
                Invalidate();
                return true;
            }
        }
        return false;
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e == null) return base.OnTouchEvent(e);
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                {
                    int index = HitKey(e.GetX(), e.GetY());
                    if (index >= 0)
                    {
                        _pressedKey = index;
                        _dirty = true;
                        Invalidate();
                        return true;
                    }
                    return base.OnTouchEvent(e);
                }
            case MotionEventActions.Up:
                {
                    if (_pressedKey >= 0)
                    {
                        var key = (MonitorKey)_pressedKey;
                        int hit = HitKey(e.GetX(), e.GetY());
                        _pressedKey = -1;
                        _dirty = true;
                        Invalidate();
                        if (hit >= 0) KeyPressed?.Invoke(key);
                        return true;
                    }
                    return base.OnTouchEvent(e);
                }
            case MotionEventActions.Cancel:
                {
                    if (_pressedKey >= 0)
                    {
                        _pressedKey = -1;
                        _dirty = true;
                        Invalidate();
                        return true;
                    }
                    return base.OnTouchEvent(e);
                }
        }
        return base.OnTouchEvent(e);
    }

    private int HitKey(float x, float y)
    {
        for (int i = 0; i < KeyCount; i++)
            if (_keys[i].Contains(x, y)) return i;
        return -1;
    }

    private string GradeTag
    {
        get
        {
            string tag = _grade switch
            {
                TapeGrade.HiResMetallic => "HiRes " + BandCount + "BAND",
                TapeGrade.CdUcx => "CD " + BandCount + "BAND",
                _ => "STD " + BandCount + "BAND"
            };
            if (_exactActive) return tag + " · CACHE";
            if (_demoMode && !_hasLiveData) return tag + " · DEMO";
            return tag;
        }
    }

    private static string FitText(string text, Paint paint, float maxWidth)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (paint.MeasureText(text) <= maxWidth) return text;
        const string ellipsis = "…";
        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            string candidate = text.Substring(0, mid).TrimEnd() + ellipsis;
            if (paint.MeasureText(candidate) <= maxWidth) lo = mid;
            else hi = mid - 1;
        }
        if (lo <= 0) return ellipsis;
        return text.Substring(0, lo).TrimEnd() + ellipsis;
    }

    private static Color Blend(Color a, Color b, float t)
    {
        int ai = a.ToArgb();
        int bi = b.ToArgb();
        if (t <= 0f) return a;
        if (t >= 1f) return b;
        int aa = (ai >> 24) & 0xFF, ar = (ai >> 16) & 0xFF, ag = (ai >> 8) & 0xFF, ab = ai & 0xFF;
        int ba = (bi >> 24) & 0xFF, br = (bi >> 16) & 0xFF, bg = (bi >> 8) & 0xFF, bb = bi & 0xFF;
        int a2 = (int)(aa + (ba - aa) * t);
        int r2 = (int)(ar + (br - ar) * t);
        int g2 = (int)(ag + (bg - ag) * t);
        int b2 = (int)(ab + (bb - ab) * t);
        return Color.Argb(a2, r2, g2, b2);
    }

    private static Color WithAlpha(Color color, int alpha)
    {
        if (alpha < 0) alpha = 0;
        if (alpha > 255) alpha = 255;
        int argb = color.ToArgb();
        return Color.Argb(alpha, Color.GetRedComponent(argb), Color.GetGreenComponent(argb), Color.GetBlueComponent(argb));
    }

    private sealed class FrameCallback : global::Java.Lang.Object, Choreographer.IFrameCallback
    {
        private readonly LcdMonitorStage _owner;
        public FrameCallback(LcdMonitorStage owner) => _owner = owner;
        public void DoFrame(long frameTimeNanos) => _owner.HandleFrame(frameTimeNanos);
    }

    private readonly struct LcdPalette
    {
        public readonly Color PanelTop;
        public readonly Color PanelBottom;
        public readonly Color GridLine;
        public readonly Color SegmentDim;
        public readonly Color BarLow;
        public readonly Color BarHigh;
        public readonly Color Peak;
        public readonly Color TextBright;
        public readonly Color TextDim;
        public readonly Color Tag;

        private LcdPalette(Color panelTop, Color panelBottom, Color gridLine, Color segmentDim,
                           Color barLow, Color barHigh, Color peak, Color textBright, Color textDim, Color tag)
        {
            PanelTop = panelTop;
            PanelBottom = panelBottom;
            GridLine = gridLine;
            SegmentDim = segmentDim;
            BarLow = barLow;
            BarHigh = barHigh;
            Peak = peak;
            TextBright = textBright;
            TextDim = textDim;
            Tag = tag;
        }

        public static LcdPalette For(TapeGrade grade)
        {
            switch (grade)
            {
                case TapeGrade.HiResMetallic:
                    return new LcdPalette(
                        Color.Argb(255, 44, 37, 24), Color.Argb(255, 22, 18, 12),
                        Color.Argb(46, 236, 190, 96), Color.Argb(255, 58, 48, 32),
                        Color.Argb(255, 196, 138, 52), Color.Argb(255, 248, 214, 132),
                        Color.Argb(255, 255, 246, 208),
                        Color.Argb(255, 255, 228, 168), Color.Argb(255, 214, 176, 108),
                        Color.Argb(255, 240, 200, 120));
                case TapeGrade.CdUcx:
                    return new LcdPalette(
                        Color.Argb(255, 32, 38, 44), Color.Argb(255, 15, 19, 23),
                        Color.Argb(40, 150, 214, 232), Color.Argb(255, 44, 56, 66),
                        Color.Argb(255, 60, 176, 208), Color.Argb(255, 158, 236, 248),
                        Color.Argb(255, 236, 252, 255),
                        Color.Argb(255, 190, 240, 250), Color.Argb(255, 132, 178, 194),
                        Color.Argb(255, 150, 216, 232));
                default:
                    return new LcdPalette(
                        Color.Argb(255, 30, 36, 30), Color.Argb(255, 14, 18, 15),
                        Color.Argb(38, 168, 214, 108), Color.Argb(255, 40, 50, 40),
                        Color.Argb(255, 118, 178, 68), Color.Argb(255, 196, 238, 120),
                        Color.Argb(255, 236, 255, 196),
                        Color.Argb(255, 200, 240, 152), Color.Argb(255, 138, 170, 118),
                        Color.Argb(255, 168, 214, 122));
            }
        }
    }
}

public sealed class LcdSpectrumAnalyzer
{
    public const int Bands = LcdMonitorStage.BandCount;
    private readonly int _sampleRate;
    private readonly float[] _b0 = new float[Bands];
    private readonly float[] _b2 = new float[Bands];
    private readonly float[] _a1 = new float[Bands];
    private readonly float[] _a2 = new float[Bands];
    private readonly float[] _x1 = new float[Bands];
    private readonly float[] _x2 = new float[Bands];
    private readonly float[] _y1 = new float[Bands];
    private readonly float[] _y2 = new float[Bands];
    private readonly double[] _sum = new double[Bands];
    private readonly double[] _env = new double[Bands];
    private readonly float[] _out = new float[Bands];

    public LcdSpectrumAnalyzer(int sampleRate)
    {
        _sampleRate = Math.Max(8000, sampleRate);
        Reset();
    }

    public void Reset()
    {
        double lo = 55.0;
        double hi = 14000.0;
        const double q = 1.15;
        for (int i = 0; i < Bands; i++)
        {
            double center = lo * Math.Pow(hi / lo, i / (double)(Bands - 1));
            double w0 = 2.0 * Math.PI * center / _sampleRate;
            double alpha = Math.Sin(w0) / (2.0 * q);
            double a0 = 1.0 + alpha;
            _b0[i] = (float)(alpha / a0);
            _b2[i] = (float)(-alpha / a0);
            _a1[i] = (float)(-2.0 * Math.Cos(w0) / a0);
            _a2[i] = (float)((1.0 - alpha) / a0);
            _x1[i] = _x2[i] = _y1[i] = _y2[i] = 0f;
            _sum[i] = 0.0;
            _env[i] = 0.0;
            _out[i] = 0f;
        }
    }

    public float[] Process(short[] pcm, int frames, int channels)
    {
        if (pcm == null || frames <= 0) return _out;
        if (channels < 1) channels = 1;
        for (int n = 0; n < frames; n++)
        {
            int index = n * channels;
            float x = 0f;
            for (int c = 0; c < channels; c++)
            {
                int sample = index + c < pcm.Length ? pcm[index + c] : 0;
                x += sample / 32768f;
            }
            x /= channels;
            for (int b = 0; b < Bands; b++)
            {
                float y = _b0[b] * x + _b2[b] * _x2[b] - _a1[b] * _y1[b] - _a2[b] * _y2[b];
                _x2[b] = _x1[b];
                _x1[b] = x;
                _y2[b] = _y1[b];
                _y1[b] = y;
                _sum[b] += y * y;
            }
        }
        for (int b = 0; b < Bands; b++)
        {
            double rms = Math.Sqrt(_sum[b] / frames);
            _sum[b] = 0.0;
            double db = 20.0 * Math.Log10(rms + 1e-9);
            double level = (db + 52.0) / 50.0;
            if (level < 0.0) level = 0.0;
            if (level > 1.0) level = 1.0;
            double previous = _env[b];
            _env[b] = level > previous ? level : previous * 0.84 + level * 0.16;
            _out[b] = (float)_env[b];
        }
        return _out;
    }
}
