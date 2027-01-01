using System;
using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;

namespace SkeuoPlayer.Android.Views;

public enum IconKind
{
    Play,
    Pause,
    Prev,
    Next,
    Shuffle,
    Repeat,
    Star,
    Queue,
    Import,
    Stage,
    FavoriteOn,
    SunMoon,
    Glass,
    Back,
    Sort,
    Settings,
    LoopList,
    LoopOne,
    LoopStop,
    ShuffleSony,
    Playlist,
    Album,
    Library,
    Artist,
    MoveUp,
    MoveDown,
    Remove,
    Plus,
    SortAsc,
    SortDesc
}

public sealed class IconButton : View
{
    private Paint _paint = null!;
    private Paint _fillPaint = null!;
    private Paint _ringPaint = null!;
    private Paint _accentPaint = null!;
    private Paint _highlightPaint = null!;

    private readonly Path _path = new();
    private readonly Path _auxPath = new();
    private readonly RectF _rect = new();

    private IconKind _kind = IconKind.Play;

    public Color Tint { get; set; } = Color.White;
    public float StrokePx { get; set; } = 4f;
    public float TransportRingStrokePx { get; set; } = 0f;
    public Color? TransportRingColor { get; set; }
    public bool IsPrimaryTransport { get; set; } = false;

    public IconButton(Context? context) : base(context)
    {
        Init();
    }

    public IconButton(Context? context, IAttributeSet? attrs) : base(context, attrs)
    {
        Init();
    }

    private void Init()
    {
        _paint = new Paint
        {
            AntiAlias = true,
            StrokeWidth = 4f,
            StrokeCap = Paint.Cap.Round,
            StrokeJoin = Paint.Join.Round
        };
        _paint.SetStyle(Paint.Style.Stroke);

        _fillPaint = new Paint { AntiAlias = true };
        _fillPaint.SetStyle(Paint.Style.Fill);

        _ringPaint = new Paint
        {
            AntiAlias = true,
            StrokeCap = Paint.Cap.Round,
            StrokeJoin = Paint.Join.Round
        };
        _ringPaint.SetStyle(Paint.Style.Stroke);

        _accentPaint = new Paint
        {
            AntiAlias = true,
            StrokeCap = Paint.Cap.Round,
            StrokeJoin = Paint.Join.Round
        };
        _accentPaint.SetStyle(Paint.Style.Stroke);

        _highlightPaint = new Paint { AntiAlias = true };
        _highlightPaint.SetStyle(Paint.Style.Stroke);

        Clickable = true;
        SetBackgroundColor(Color.Transparent);
        PressTricks.Attach(this);
    }

    public void SetIcon(IconKind kind)
    {
        _kind = kind;
        Invalidate();
    }

    public void SetTint(Color tint)
    {
        Tint = tint;
        Invalidate();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);

        float stroke = Math.Max(1f, StrokePx);
        _paint.Color = Tint;
        _paint.StrokeWidth = stroke;

        _fillPaint.Color = Tint;

        _accentPaint.Color = WithAlpha(Tint, 0.42f);
        _accentPaint.StrokeWidth = Math.Max(1f, stroke * 0.62f);

        _highlightPaint.Color = Color.Argb(56, 255, 255, 255);
        _highlightPaint.StrokeWidth = Math.Max(1f, stroke * 0.45f);

        float w = Width;
        float h = Height;
        float m = Math.Min(w, h);
        if (m <= 0f) return;

        float pad = m * 0.08f;
        float left = pad;
        float top = pad;
        float size = Math.Max(4f, m - pad * 2f);
        float cx = w / 2f;
        float cy = h / 2f;

        switch (_kind)
        {
            case IconKind.Play:
                DrawSonyPlay(canvas, cx, cy, size);
                break;
            case IconKind.Pause:
                DrawSonyPause(canvas, cx, cy, size);
                break;
            case IconKind.Prev:
                DrawSonyPrev(canvas, cx, cy, size);
                break;
            case IconKind.Next:
                DrawSonyNext(canvas, cx, cy, size);
                break;
            case IconKind.Shuffle:
            case IconKind.ShuffleSony:
                DrawSonyShuffle(canvas, left, top, size);
                break;
            case IconKind.Repeat:
            case IconKind.LoopList:
                DrawSonyLoopTrack(canvas, left, top, size, mirrored: false, oneMark: false);
                break;
            case IconKind.Star:
                DrawStar(canvas, cx, cy, size * 0.42f, filled: false);
                break;
            case IconKind.FavoriteOn:
                DrawStar(canvas, cx, cy, size * 0.42f, filled: true);
                break;
            case IconKind.Queue:
                DrawQueue(canvas, left, top, size);
                break;
            case IconKind.Import:
                DrawImport(canvas, left, top, size);
                break;
            case IconKind.Stage:
                DrawStage(canvas, cx, cy, size * 0.43f);
                break;
            case IconKind.SunMoon:
                DrawSunMoon(canvas, cx, cy, size * 0.41f);
                break;
            case IconKind.Glass:
                DrawGlass(canvas, cx, cy, size * 0.42f);
                break;
            case IconKind.Back:
                DrawBack(canvas, left, top, size);
                break;
            case IconKind.Sort:
                DrawSort(canvas, left, top, size);
                break;
            case IconKind.Settings:
                DrawSettings(canvas, cx, cy, size * 0.46f);
                break;
            case IconKind.LoopOne:
                DrawSonyLoopTrack(canvas, left, top, size, mirrored: true, oneMark: true);
                break;
            case IconKind.LoopStop:
                DrawSonyLoopTrack(canvas, left, top, size, mirrored: false, oneMark: false);
                DrawStopMark(canvas, left, top, size);
                break;
            case IconKind.Playlist:
                DrawPlaylist(canvas, left, top, size);
                break;
            case IconKind.Album:
                DrawAlbum(canvas, left, top, size);
                break;
            case IconKind.Library:
                DrawLibrary(canvas, left, top, size);
                break;
            case IconKind.Artist:
                DrawArtist(canvas, left, top, size);
                break;
            case IconKind.MoveUp:
                DrawChevron(canvas, cx, cy, size, up: true);
                break;
            case IconKind.MoveDown:
                DrawChevron(canvas, cx, cy, size, up: false);
                break;
            case IconKind.Remove:
                DrawRemove(canvas, cx, cy, size);
                break;
            case IconKind.Plus:
                DrawPlus(canvas, cx, cy, size);
                break;
            case IconKind.SortAsc:
                DrawSortDirection(canvas, left, top, size, descending: false);
                break;
            case IconKind.SortDesc:
                DrawSortDirection(canvas, left, top, size, descending: true);
                break;
        }
    }

    private static Color WithAlpha(Color color, float factor)
    {
        int a = Math.Clamp((int)(color.A * factor), 0, 255);
        return Color.Argb(a, color.R, color.G, color.B);
    }

    private void DrawTransportRing(Canvas canvas, float cx, float cy, float size, out float ringRadius)
    {
        bool primary = IsPrimaryTransport;
        float radiusRatio = primary ? 0.58f : 0.52f;
        float baseStroke = Math.Max(1.5f, StrokePx);
        float ringStroke = TransportRingStrokePx > 0f
            ? TransportRingStrokePx
            : Math.Max(baseStroke * 0.78f, size * 0.038f);

        ringRadius = Math.Max(6f, size * radiusRatio - ringStroke * 0.5f);
        Color ringColor = TransportRingColor ?? Tint;

        _ringPaint.Color = WithAlpha(ringColor, primary ? 0.24f : 0.16f);
        _ringPaint.StrokeWidth = ringStroke * 1.45f;
        canvas.DrawCircle(cx, cy, ringRadius, _ringPaint);

        _ringPaint.Color = ringColor;
        _ringPaint.StrokeWidth = ringStroke;
        canvas.DrawCircle(cx, cy, ringRadius, _ringPaint);

        _rect.Set(cx - ringRadius, cy - ringRadius, cx + ringRadius, cy + ringRadius);
        canvas.DrawArc(_rect, -145f, 105f, false, _highlightPaint);
    }

    private void DrawSonyPlay(Canvas canvas, float cx, float cy, float s)
    {
        DrawTransportRing(canvas, cx, cy, s, out float r);
        float triH = r * 0.72f;
        float triW = r * 0.62f;
        float shiftX = r * 0.06f;

        float x0 = cx - triW * 0.42f + shiftX;
        float y0 = cy - triH * 0.5f;
        float y1 = cy + triH * 0.5f;
        float x2 = cx + triW * 0.58f + shiftX;

        _path.Reset();
        _path.MoveTo(x0, y0);
        _path.LineTo(x0, y1);
        _path.LineTo(x2, cy);
        _path.Close();

        canvas.DrawPath(_path, _fillPaint);
        canvas.DrawPath(_path, _paint);
    }

    private void DrawSonyPause(Canvas canvas, float cx, float cy, float s)
    {
        DrawTransportRing(canvas, cx, cy, s, out float r);
        float barH = r * 0.68f;
        float barW = Math.Max(3.5f, r * 0.22f);
        float gap = Math.Max(4.5f, r * 0.25f);
        float halfSpan = barW + gap * 0.5f;
        float topY = cy - barH * 0.5f;
        float botY = cy + barH * 0.5f;
        float cr = Math.Max(1.6f, barW * 0.34f);

        _rect.Set(cx - halfSpan, topY, cx - halfSpan + barW, botY);
        canvas.DrawRoundRect(_rect, cr, cr, _fillPaint);
        canvas.DrawLine(_rect.Left + cr, topY + 1.2f, _rect.Right - cr, topY + 1.2f, _highlightPaint);

        _rect.Set(cx + halfSpan - barW, topY, cx + halfSpan, botY);
        canvas.DrawRoundRect(_rect, cr, cr, _fillPaint);
        canvas.DrawLine(_rect.Left + cr, topY + 1.2f, _rect.Right - cr, topY + 1.2f, _highlightPaint);
    }

    private void DrawSonyPrev(Canvas canvas, float cx, float cy, float s)
    {
        DrawTransportRing(canvas, cx, cy, s, out float r);
        float spanH = r * 0.62f;
        float barW = Math.Max(2.6f, r * 0.12f);
        float triW = r * 0.36f;
        float gap = r * 0.065f;
        float totalW = barW + gap + triW;
        float startX = cx - totalW * 0.5f;
        float topY = cy - spanH * 0.5f;
        float botY = cy + spanH * 0.5f;

        _rect.Set(startX, topY, startX + barW, botY);
        canvas.DrawRoundRect(_rect, barW * 0.4f, barW * 0.4f, _fillPaint);

        float triLeft = startX + barW + gap;
        _path.Reset();
        _path.MoveTo(triLeft, cy);
        _path.LineTo(triLeft + triW, topY);
        _path.LineTo(triLeft + triW, botY);
        _path.Close();
        canvas.DrawPath(_path, _fillPaint);
        canvas.DrawPath(_path, _paint);
    }

    private void DrawSonyNext(Canvas canvas, float cx, float cy, float s)
    {
        DrawTransportRing(canvas, cx, cy, s, out float r);
        float spanH = r * 0.62f;
        float barW = Math.Max(2.6f, r * 0.12f);
        float triW = r * 0.36f;
        float gap = r * 0.065f;
        float totalW = triW + gap + barW;
        float startX = cx - totalW * 0.5f;
        float topY = cy - spanH * 0.5f;
        float botY = cy + spanH * 0.5f;

        _path.Reset();
        _path.MoveTo(startX + triW, cy);
        _path.LineTo(startX, topY);
        _path.LineTo(startX, botY);
        _path.Close();
        canvas.DrawPath(_path, _fillPaint);
        canvas.DrawPath(_path, _paint);

        float barLeft = startX + triW + gap;
        _rect.Set(barLeft, topY, barLeft + barW, botY);
        canvas.DrawRoundRect(_rect, barW * 0.4f, barW * 0.4f, _fillPaint);
    }

    private void DrawSonyLoopTrack(Canvas canvas, float x, float y, float s, bool mirrored, bool oneMark)
    {
        float l = x + s * 0.14f;
        float r = x + s * 0.86f;
        float t = y + s * 0.25f;
        float b = y + s * 0.75f;
        float cr = s * 0.17f;
        float gapA = l + s * 0.29f;
        float gapB = l + s * 0.57f;

        _path.Reset();
        _path.MoveTo(gapA, t);
        _path.LineTo(r - cr, t);
        _path.QuadTo(r, t, r, t + cr);
        _path.LineTo(r, b - cr);
        _path.QuadTo(r, b, r - cr, b);
        _path.LineTo(l + cr, b);
        _path.QuadTo(l, b, l, b - cr);
        _path.LineTo(l, t + cr);
        _path.QuadTo(l, t, l + cr, t);
        _path.LineTo(gapB, t);

        _auxPath.Reset();
        _auxPath.MoveTo(gapA - s * 0.01f, t);
        _auxPath.LineTo(gapA + s * 0.105f, t - s * 0.072f);
        _auxPath.LineTo(gapA + s * 0.105f, t + s * 0.072f);
        _auxPath.Close();

        int save = canvas.Save();
        if (mirrored)
        {
            canvas.Scale(-1f, 1f, x + s * 0.5f, y + s * 0.5f);
        }
        canvas.DrawPath(_path, _paint);
        canvas.DrawPath(_auxPath, _fillPaint);
        canvas.RestoreToCount(save);

        if (oneMark)
        {
            _fillPaint.TextAlign = Paint.Align.Center;
            _fillPaint.FakeBoldText = true;
            _fillPaint.TextSize = Math.Max(6f, s * 0.30f);
            canvas.DrawText("1", x + s * 0.50f, y + s * 0.62f, _fillPaint);
            _fillPaint.FakeBoldText = false;
        }
    }

    private void DrawStopMark(Canvas canvas, float x, float y, float s)
    {
        float half = s * 0.085f;
        float cx = x + s * 0.50f;
        float cy = y + s * 0.585f;
        _rect.Set(cx - half, cy - half, cx + half, cy + half);
        canvas.DrawRect(_rect, _fillPaint);
    }
    private void DrawSonyShuffle(Canvas canvas, float x, float y, float s)
    {
        float l = x + s * 0.14f;
        float r = x + s * 0.86f;
        float top = y + s * 0.25f;
        float bot = y + s * 0.75f;

        _path.Reset();
        _path.MoveTo(l, top);
        _path.CubicTo(l + s * 0.27f, top, l + s * 0.27f, bot, r, bot);

        _auxPath.Reset();
        _auxPath.MoveTo(l, bot);
        _auxPath.CubicTo(l + s * 0.27f, bot, l + s * 0.27f, top, r, top);

        canvas.DrawPath(_path, _paint);
        canvas.DrawPath(_auxPath, _paint);

        float head = s * 0.105f;
        canvas.DrawLine(r, bot, r - head, bot - head * 0.78f, _paint);
        canvas.DrawLine(r, bot, r - head, bot + head * 0.78f, _paint);
        canvas.DrawLine(r, top, r - head, top - head * 0.78f, _paint);
        canvas.DrawLine(r, top, r - head, top + head * 0.78f, _paint);
    }

    private void DrawStar(Canvas canvas, float cx, float cy, float r, bool filled)
    {
        _path.Reset();
        for (int i = 0; i < 10; i++)
        {
            double rad = -Math.PI / 2.0 + i * Math.PI / 5.0;
            float rr = i % 2 == 0 ? r : r * 0.44f;
            float px = cx + (float)Math.Cos(rad) * rr;
            float py = cy + (float)Math.Sin(rad) * rr;
            if (i == 0) _path.MoveTo(px, py);
            else _path.LineTo(px, py);
        }
        _path.Close();

        if (filled)
        {
            canvas.DrawPath(_path, _fillPaint);
            canvas.DrawPath(_path, _highlightPaint);
        }
        else
        {
            canvas.DrawPath(_path, _paint);
            canvas.DrawPath(_path, _accentPaint);
        }
    }

    private void DrawQueue(Canvas canvas, float x, float y, float s)
    {
        float dotX = x + s * 0.20f;
        float lineStartX = x + s * 0.34f;
        float lineEndX = x + s * 0.82f;
        float dotR = Math.Max(1.8f, s * 0.048f);

        for (int i = 0; i < 3; i++)
        {
            float rowY = y + s * (0.26f + i * 0.24f);
            float endX = i == 2 ? lineStartX + (lineEndX - lineStartX) * 0.76f : lineEndX;
            canvas.DrawCircle(dotX, rowY, dotR, _fillPaint);
            canvas.DrawLine(lineStartX, rowY, endX, rowY, _paint);
        }
    }

    private void DrawImport(Canvas canvas, float x, float y, float s)
    {
        float trayLeft = x + s * 0.22f;
        float trayRight = x + s * 0.78f;
        float trayTop = y + s * 0.56f;
        float trayBot = y + s * 0.76f;
        float cr = s * 0.06f;

        _path.Reset();
        _path.MoveTo(trayLeft, trayTop);
        _path.LineTo(trayLeft, trayBot - cr);
        _path.QuadTo(trayLeft, trayBot, trayLeft + cr, trayBot);
        _path.LineTo(trayRight - cr, trayBot);
        _path.QuadTo(trayRight, trayBot, trayRight, trayBot - cr);
        _path.LineTo(trayRight, trayTop);
        canvas.DrawPath(_path, _paint);

        float midX = x + s * 0.50f;
        float arrowTop = y + s * 0.20f;
        float arrowTipY = y + s * 0.62f;
        float wingY = y + s * 0.46f;
        float wingSpan = s * 0.15f;

        canvas.DrawLine(midX, arrowTop, midX, arrowTipY, _paint);
        canvas.DrawLine(midX - wingSpan, wingY, midX, arrowTipY, _paint);
        canvas.DrawLine(midX + wingSpan, wingY, midX, arrowTipY, _paint);
    }

    private void DrawStage(Canvas canvas, float cx, float cy, float r)
    {
        canvas.DrawCircle(cx, cy, r, _paint);
        canvas.DrawCircle(cx, cy, r * 0.45f, _accentPaint);
        canvas.DrawCircle(cx, cy, Math.Max(2.0f, r * 0.18f), _fillPaint);
    }

    private void DrawSunMoon(Canvas canvas, float cx, float cy, float r)
    {
        canvas.DrawCircle(cx, cy, r * 0.48f, _paint);
        canvas.DrawCircle(cx, cy, r * 0.24f, _fillPaint);

        for (int i = 0; i < 8; i++)
        {
            double ang = i * Math.PI / 4.0;
            float inner = r * 0.70f;
            float outer = r * 0.96f;
            float x1 = cx + (float)Math.Cos(ang) * inner;
            float y1 = cy + (float)Math.Sin(ang) * inner;
            float x2 = cx + (float)Math.Cos(ang) * outer;
            float y2 = cy + (float)Math.Sin(ang) * outer;
            canvas.DrawLine(x1, y1, x2, y2, i % 2 == 0 ? _paint : _accentPaint);
        }
    }

    private void DrawGlass(Canvas canvas, float cx, float cy, float r)
    {
        _path.Reset();
        _path.MoveTo(cx, cy - r * 0.95f);
        _path.CubicTo(cx + r * 0.72f, cy - r * 0.05f, cx + r * 0.62f, cy + r * 0.78f, cx, cy + r * 0.78f);
        _path.CubicTo(cx - r * 0.62f, cy + r * 0.78f, cx - r * 0.72f, cy - r * 0.05f, cx, cy - r * 0.95f);
        _path.Close();

        canvas.DrawPath(_path, _paint);
        _rect.Set(cx - r * 0.34f, cy - r * 0.42f, cx + r * 0.08f, cy + r * 0.46f);
        canvas.DrawArc(_rect, 165f, 75f, false, _highlightPaint);
    }

    private void DrawBack(Canvas canvas, float x, float y, float s)
    {
        float midY = y + s * 0.50f;
        float tipX = x + s * 0.20f;
        float tailX = x + s * 0.82f;
        float wing = s * 0.22f;

        canvas.DrawLine(tipX, midY, tailX, midY, _paint);
        canvas.DrawLine(tipX, midY, tipX + wing, midY - wing, _paint);
        canvas.DrawLine(tipX, midY, tipX + wing, midY + wing, _paint);
    }

    private void DrawSettings(Canvas canvas, float cx, float cy, float r)
    {
        const int teeth = 8;
        const double step = Math.PI * 2.0 / teeth;

        float outerR = r;
        float rootR = r * 0.73f;
        float boreOuterR = r * 0.36f;
        float boreInnerR = r * 0.17f;

        const double halfTop = step * 0.155;
        const double halfRoot = step * 0.255;

        _path.Reset();
        for (int i = 0; i < teeth; i++)
        {
            double baseAngle = -Math.PI / 2.0 + i * step;

            double a0 = baseAngle - halfRoot;
            double a1 = baseAngle - halfTop;
            double a2 = baseAngle + halfTop;
            double a3 = baseAngle + halfRoot;
            double aNextRoot = baseAngle + step - halfRoot;

            float x0 = cx + (float)Math.Cos(a0) * rootR;
            float y0 = cy + (float)Math.Sin(a0) * rootR;
            float x1 = cx + (float)Math.Cos(a1) * outerR;
            float y1 = cy + (float)Math.Sin(a1) * outerR;
            float x2 = cx + (float)Math.Cos(a2) * outerR;
            float y2 = cy + (float)Math.Sin(a2) * outerR;
            float x3 = cx + (float)Math.Cos(a3) * rootR;
            float y3 = cy + (float)Math.Sin(a3) * rootR;

            if (i == 0)
                _path.MoveTo(x0, y0);
            else
                _path.LineTo(x0, y0);

            _path.LineTo(x1, y1);
            _path.LineTo(x2, y2);
            _path.LineTo(x3, y3);

            _rect.Set(cx - rootR, cy - rootR, cx + rootR, cy + rootR);
            float startDeg = (float)(a3 * 180.0 / Math.PI);
            float sweepDeg = (float)((aNextRoot - a3) * 180.0 / Math.PI);
            _path.ArcTo(_rect, startDeg, sweepDeg, false);
        }
        _path.Close();

        _fillPaint.Color = WithAlpha(Tint, 0.14f);
        canvas.DrawPath(_path, _fillPaint);
        _fillPaint.Color = Tint;

        canvas.DrawPath(_path, _paint);

        _rect.Set(cx - outerR * 0.90f, cy - outerR * 0.90f, cx + outerR * 0.90f, cy + outerR * 0.90f);
        canvas.DrawArc(_rect, -140f, 100f, false, _highlightPaint);

        canvas.DrawCircle(cx, cy, boreOuterR, _paint);
        canvas.DrawCircle(cx, cy, boreInnerR, _paint);
        canvas.DrawCircle(cx, cy, Math.Max(1.2f, r * 0.06f), _fillPaint);
    }

    private void DrawSortDirection(Canvas canvas, float x, float y, float s, bool descending)
    {
        float left = x + s * 0.14f;
        for (int i = 0; i < 3; i++)
        {
            float rowY = y + s * (0.28f + i * 0.22f);
            float len = descending
                ? s * (0.46f - i * 0.13f)
                : s * (0.20f + i * 0.13f);
            canvas.DrawLine(left, rowY, left + len, rowY, _paint);
        }
        float ax = x + s * 0.76f;
        float topY = y + s * 0.22f;
        float botY = y + s * 0.78f;
        canvas.DrawLine(ax, topY, ax, botY, _paint);
        float ah = s * 0.13f;
        float aw = s * 0.12f;
        _path.Reset();
        if (descending)
        {
            _path.MoveTo(ax - aw, botY - ah);
            _path.LineTo(ax, botY);
            _path.LineTo(ax + aw, botY - ah);
        }
        else
        {
            _path.MoveTo(ax - aw, topY + ah);
            _path.LineTo(ax, topY);
            _path.LineTo(ax + aw, topY + ah);
        }
        canvas.DrawPath(_path, _paint);
    }

    private void DrawSort(Canvas canvas, float x, float y, float s)
    {
        float dotX = x + s * 0.16f;
        float lineStart = x + s * 0.32f;
        float dotR = Math.Max(1.7f, s * 0.048f);

        for (int i = 0; i < 3; i++)
        {
            float rowY = y + s * (0.26f + i * 0.24f);
            float len = s * (0.54f - i * 0.12f);
            canvas.DrawCircle(dotX, rowY, dotR, _fillPaint);
            canvas.DrawLine(lineStart, rowY, lineStart + len, rowY, _paint);
        }
    }

    private void DrawPlaylist(Canvas canvas, float x, float y, float s)
    {
        float l = x + s * 0.18f;
        float r = x + s * 0.82f;
        float t = y + s * 0.16f;
        float b = y + s * 0.84f;
        float cr = s * 0.13f;

        _rect.Set(l, t, r, b);
        canvas.DrawRoundRect(_rect, cr, cr, _paint);

        float lineStart = l + s * 0.14f;
        float lineEnd = r - s * 0.14f;
        for (int i = 0; i < 3; i++)
        {
            float rowY = t + s * (0.24f + i * 0.18f);
            float endX = i == 2 ? lineStart + (lineEnd - lineStart) * 0.68f : lineEnd;
            canvas.DrawLine(lineStart, rowY, endX, rowY, i == 0 ? _paint : _accentPaint);
        }
    }

    private void DrawAlbum(Canvas canvas, float x, float y, float s)
    {
        float l = x + s * 0.18f;
        float r = x + s * 0.82f;
        float t = y + s * 0.16f;
        float b = y + s * 0.84f;
        float cr = s * 0.14f;

        _rect.Set(l, t, r, b);
        canvas.DrawRoundRect(_rect, cr, cr, _paint);

        float cx = x + s * 0.50f;
        float cy = y + s * 0.50f;
        canvas.DrawCircle(cx, cy, s * 0.24f, _accentPaint);
        canvas.DrawCircle(cx, cy, s * 0.17f, _paint);
        canvas.DrawCircle(cx, cy, Math.Max(1.8f, s * 0.05f), _fillPaint);
    }

    private void DrawLibrary(Canvas canvas, float x, float y, float s)
    {
        float cell = s * 0.20f;
        float gapX = s * 0.10f;
        float gapY = s * 0.12f;
        float startX = x + (s - (cell * 3 + gapX * 2)) * 0.5f;
        float startY = y + (s - (cell * 2 + gapY)) * 0.5f;

        for (int row = 0; row < 2; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                float rx = startX + col * (cell + gapX);
                float ry = startY + row * (cell + gapY);
                _rect.Set(rx, ry, rx + cell, ry + cell);
                canvas.DrawRoundRect(_rect, cell * 0.26f, cell * 0.26f,
                    (row + col) % 2 == 0 ? _paint : _accentPaint);
            }
        }
    }

    private void DrawArtist(Canvas canvas, float x, float y, float s)
    {
        float cx = x + s * 0.50f;
        float headR = s * 0.16f;
        float headCy = y + s * 0.30f;

        canvas.DrawCircle(cx, headCy, headR, _paint);
        canvas.DrawCircle(cx, headCy, headR * 0.72f, _accentPaint);

        float shoulderTop = y + s * 0.58f;
        float shoulderBot = y + s * 0.82f;
        float shoulderW = s * 0.30f;

        _path.Reset();
        _path.MoveTo(cx - shoulderW, shoulderBot);
        _path.QuadTo(cx - shoulderW, shoulderTop, cx, shoulderTop);
        _path.QuadTo(cx + shoulderW, shoulderTop, cx + shoulderW, shoulderBot);
        canvas.DrawPath(_path, _paint);
    }

    private void DrawChevron(Canvas canvas, float cx, float cy, float s, bool up)
    {
        float half = s * 0.26f;
        float wing = s * 0.22f;

        _path.Reset();
        if (up)
        {
            _path.MoveTo(cx - wing, cy + half * 0.55f);
            _path.LineTo(cx, cy - half * 0.55f);
            _path.LineTo(cx + wing, cy + half * 0.55f);
        }
        else
        {
            _path.MoveTo(cx - wing, cy - half * 0.55f);
            _path.LineTo(cx, cy + half * 0.55f);
            _path.LineTo(cx + wing, cy - half * 0.55f);
        }
        canvas.DrawPath(_path, _paint);
    }

    private void DrawRemove(Canvas canvas, float cx, float cy, float s)
    {
        float arm = s * 0.26f;
        float w = Math.Max(2f, s * 0.07f);
        float cr = w * 0.5f;

        _rect.Set(cx - arm, cy - w * 0.5f, cx + arm, cy + w * 0.5f);
        canvas.DrawRoundRect(_rect, cr, cr, _fillPaint);

        _rect.Set(cx - w * 0.5f, cy - arm, cx + w * 0.5f, cy + arm);
        canvas.DrawRoundRect(_rect, cr, cr, _fillPaint);
    }

    private void DrawPlus(Canvas canvas, float cx, float cy, float s)
    {
        float r = s * 0.40f;
        _ringPaint.Color = Tint;
        _ringPaint.StrokeWidth = Math.Max(1.5f, StrokePx);
        canvas.DrawCircle(cx, cy, r, _ringPaint);

        _rect.Set(cx - r, cy - r, cx + r, cy + r);
        canvas.DrawArc(_rect, -145f, 100f, false, _highlightPaint);

        float arm = r * 0.52f;
        float w = Math.Max(2f, r * 0.16f);
        float cr = w * 0.5f;

        _rect.Set(cx - arm, cy - w * 0.5f, cx + arm, cy + w * 0.5f);
        canvas.DrawRoundRect(_rect, cr, cr, _fillPaint);

        _rect.Set(cx - w * 0.5f, cy - arm, cx + w * 0.5f, cy + arm);
        canvas.DrawRoundRect(_rect, cr, cr, _fillPaint);
    }
}
