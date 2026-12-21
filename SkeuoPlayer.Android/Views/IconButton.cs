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
    ShuffleSony,
    Playlist,
    Album,
    Library,
    Artist,
    MoveUp,
    MoveDown,
    Remove,
    Plus
}
public sealed class IconButton : View
{
    private Paint _paint = null!;
    private Paint _fillPaint = null!;
    private Paint _ringPaint = null!;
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
        _paint.Color = Tint;
        _paint.StrokeWidth = Math.Max(1f, StrokePx);
        _fillPaint.Color = Tint;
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
        }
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
        _ringPaint.Color = TransportRingColor ?? Tint;
        _ringPaint.StrokeWidth = ringStroke;
        canvas.DrawCircle(cx, cy, ringRadius, _ringPaint);
    }
    private void DrawSonyPlay(Canvas canvas, float cx, float cy, float s)
    {
        DrawTransportRing(canvas, cx, cy, s, out float r);
        float triH = r * 0.72f;
        float triW = r * 0.62f;
        float shiftX = r * 0.06f;
        var p = new Path();
        p.MoveTo(cx - triW * 0.42f + shiftX, cy - triH * 0.5f);
        p.LineTo(cx - triW * 0.42f + shiftX, cy + triH * 0.5f);
        p.LineTo(cx + triW * 0.58f + shiftX, cy);
        p.Close();
        canvas.DrawPath(p, _fillPaint);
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
        float cr = Math.Max(1.2f, barW * 0.22f);
        canvas.DrawRoundRect(new RectF(cx - halfSpan, topY, cx - halfSpan + barW, botY), cr, cr, _fillPaint);
        canvas.DrawRoundRect(new RectF(cx + halfSpan - barW, topY, cx + halfSpan, botY), cr, cr, _fillPaint);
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
        canvas.DrawRoundRect(new RectF(startX, topY, startX + barW, botY), barW * 0.25f, barW * 0.25f, _fillPaint);
        float triLeft = startX + barW + gap;
        var p = new Path();
        p.MoveTo(triLeft, cy);
        p.LineTo(triLeft + triW, topY);
        p.LineTo(triLeft + triW, botY);
        p.Close();
        canvas.DrawPath(p, _fillPaint);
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
        var p = new Path();
        p.MoveTo(startX + triW, cy);
        p.LineTo(startX, topY);
        p.LineTo(startX, botY);
        p.Close();
        canvas.DrawPath(p, _fillPaint);
        float barLeft = startX + triW + gap;
        canvas.DrawRoundRect(new RectF(barLeft, topY, barLeft + barW, botY), barW * 0.25f, barW * 0.25f, _fillPaint);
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
        var p = new Path();
        p.MoveTo(gapA, t);
        p.LineTo(r - cr, t);
        p.QuadTo(r, t, r, t + cr);
        p.LineTo(r, b - cr);
        p.QuadTo(r, b, r - cr, b);
        p.LineTo(l + cr, b);
        p.QuadTo(l, b, l, b - cr);
        p.LineTo(l, t + cr);
        p.QuadTo(l, t, l + cr, t);
        p.LineTo(gapB, t);
        var head = new Path();
        head.MoveTo(gapA - s * 0.01f, t);
        head.LineTo(gapA + s * 0.105f, t - s * 0.072f);
        head.LineTo(gapA + s * 0.105f, t + s * 0.072f);
        head.Close();
        int save = canvas.Save();
        if (mirrored)
        {
            canvas.Scale(-1f, 1f, x + s * 0.5f, y + s * 0.5f);
        }
        canvas.DrawPath(p, _paint);
        canvas.DrawPath(head, _fillPaint);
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
    private void DrawSonyShuffle(Canvas canvas, float x, float y, float s)
    {
        float l = x + s * 0.14f;
        float r = x + s * 0.86f;
        float top = y + s * 0.25f;
        float bot = y + s * 0.75f;
        var down = new Path();
        down.MoveTo(l, top);
        down.CubicTo(l + s * 0.27f, top, l + s * 0.27f, bot, r, bot);
        var up = new Path();
        up.MoveTo(l, bot);
        up.CubicTo(l + s * 0.27f, bot, l + s * 0.27f, top, r, top);
        canvas.DrawPath(down, _paint);
        canvas.DrawPath(up, _paint);
        float head = s * 0.105f;
        canvas.DrawLine(r, bot, r - head, bot - head * 0.78f, _paint);
        canvas.DrawLine(r, bot, r - head, bot + head * 0.78f, _paint);
        canvas.DrawLine(r, top, r - head, top - head * 0.78f, _paint);
        canvas.DrawLine(r, top, r - head, top + head * 0.78f, _paint);
    }
    private void DrawStar(Canvas canvas, float cx, float cy, float r, bool filled)
    {
        var p = new Path();
        for (int i = 0; i < 10; i++)
        {
            double rad = -Math.PI / 2.0 + i * Math.PI / 5.0;
            float rr = i % 2 == 0 ? r : r * 0.44f;
            float px = cx + (float)Math.Cos(rad) * rr;
            float py = cy + (float)Math.Sin(rad) * rr;
            if (i == 0) p.MoveTo(px, py);
            else p.LineTo(px, py);
        }
        p.Close();
        canvas.DrawPath(p, filled ? _fillPaint : _paint);
    }
    private void DrawQueue(Canvas canvas, float x, float y, float s)
    {
        float dotX = x + s * 0.20f;
        float lineStartX = x + s * 0.34f;
        float lineEndX = x + s * 0.82f;
        float dotR = Math.Max(1.6f, s * 0.042f);
        for (int i = 0; i < 3; i++)
        {
            float rowY = y + s * (0.26f + i * 0.24f);
            canvas.DrawCircle(dotX, rowY, dotR, _fillPaint);
            canvas.DrawLine(lineStartX, rowY, lineEndX, rowY, _paint);
        }
    }
    private void DrawImport(Canvas canvas, float x, float y, float s)
    {
        float trayLeft = x + s * 0.22f;
        float trayRight = x + s * 0.78f;
        float trayTop = y + s * 0.56f;
        float trayBot = y + s * 0.76f;
        var tray = new Path();
        tray.MoveTo(trayLeft, trayTop);
        tray.LineTo(trayLeft, trayBot);
        tray.LineTo(trayRight, trayBot);
        tray.LineTo(trayRight, trayTop);
        canvas.DrawPath(tray, _paint);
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
        canvas.DrawCircle(cx, cy, r * 0.45f, _paint);
        canvas.DrawCircle(cx, cy, Math.Max(1.8f, r * 0.16f), _fillPaint);
    }
    private void DrawSunMoon(Canvas canvas, float cx, float cy, float r)
    {
        canvas.DrawCircle(cx, cy, r * 0.48f, _paint);
        for (int i = 0; i < 8; i++)
        {
            double ang = i * Math.PI / 4.0;
            float inner = r * 0.70f;
            float outer = r * 0.96f;
            float x1 = cx + (float)Math.Cos(ang) * inner;
            float y1 = cy + (float)Math.Sin(ang) * inner;
            float x2 = cx + (float)Math.Cos(ang) * outer;
            float y2 = cy + (float)Math.Sin(ang) * outer;
            canvas.DrawLine(x1, y1, x2, y2, _paint);
        }
    }
    private void DrawGlass(Canvas canvas, float cx, float cy, float r)
    {
        var p = new Path();
        p.MoveTo(cx, cy - r * 0.95f);
        p.CubicTo(cx + r * 0.72f, cy - r * 0.05f, cx + r * 0.62f, cy + r * 0.78f, cx, cy + r * 0.78f);
        p.CubicTo(cx - r * 0.62f, cy + r * 0.78f, cx - r * 0.72f, cy - r * 0.05f, cx, cy - r * 0.95f);
        p.Close();
        canvas.DrawPath(p, _paint);
    }
    private void DrawBack(Canvas canvas, float x, float y, float s)
    {
        float midY = y + s * 0.50f;
        float tipX = x + s * 0.20f;
        float tailX = x + s * 0.82f;
        canvas.DrawLine(tipX, midY, tailX, midY, _paint);
        float wing = s * 0.22f;
        canvas.DrawLine(tipX, midY, tipX + wing, midY - wing, _paint);
        canvas.DrawLine(tipX, midY, tipX + wing, midY + wing, _paint);
    }
    private void DrawSettings(Canvas canvas, float cx, float cy, float r)
    {
        float inner = r * 0.60f;
        for (int i = 0; i < 8; i++)
        {
            double ang = Math.PI * 2.0 * i / 8.0;
            float cos = (float)Math.Cos(ang);
            float sin = (float)Math.Sin(ang);
            canvas.DrawLine(cx + cos * inner, cy + sin * inner,
                            cx + cos * r * 0.96f, cy + sin * r * 0.96f, _paint);
        }
        canvas.DrawCircle(cx, cy, inner, _paint);
        canvas.DrawCircle(cx, cy, r * 0.24f, _paint);
    }
    private void DrawSort(Canvas canvas, float x, float y, float s)
    {
        float dotX = x + s * 0.16f;
        float lineStart = x + s * 0.32f;
        float dotR = Math.Max(1.6f, s * 0.045f);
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
        var rect = new RectF(l, t, r, b);
        canvas.DrawRoundRect(rect, cr, cr, _paint);
        float lineStart = l + s * 0.14f;
        float lineEnd = r - s * 0.14f;
        for (int i = 0; i < 3; i++)
        {
            float rowY = t + s * (0.24f + i * 0.18f);
            canvas.DrawLine(lineStart, rowY, lineEnd, rowY, _paint);
        }
    }
    private void DrawAlbum(Canvas canvas, float x, float y, float s)
    {
        float l = x + s * 0.18f;
        float r = x + s * 0.82f;
        float t = y + s * 0.16f;
        float b = y + s * 0.84f;
        float cr = s * 0.14f;
        var rect = new RectF(l, t, r, b);
        canvas.DrawRoundRect(rect, cr, cr, _paint);
        float cx = x + s * 0.50f;
        float cy = y + s * 0.50f;
        canvas.DrawCircle(cx, cy, s * 0.17f, _paint);
        canvas.DrawCircle(cx, cy, Math.Max(1.6f, s * 0.045f), _fillPaint);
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
                canvas.DrawRoundRect(new RectF(rx, ry, rx + cell, ry + cell),
                    cell * 0.22f, cell * 0.22f, _paint);
            }
        }
    }
    private void DrawArtist(Canvas canvas, float x, float y, float s)
    {
        float cx = x + s * 0.50f;
        float headR = s * 0.16f;
        float headCy = y + s * 0.30f;
        canvas.DrawCircle(cx, headCy, headR, _paint);
        float shoulderTop = y + s * 0.58f;
        float shoulderBot = y + s * 0.82f;
        float shoulderW = s * 0.30f;
        var shoulder = new Path();
        shoulder.MoveTo(cx - shoulderW, shoulderBot);
        shoulder.QuadTo(cx - shoulderW, shoulderTop, cx, shoulderTop);
        shoulder.QuadTo(cx + shoulderW, shoulderTop, cx + shoulderW, shoulderBot);
        canvas.DrawPath(shoulder, _paint);
    }
    private void DrawChevron(Canvas canvas, float cx, float cy, float s, bool up)
    {
        float half = s * 0.26f;
        float wing = s * 0.22f;
        var p = new Path();
        if (up)
        {
            p.MoveTo(cx - wing, cy + half * 0.55f);
            p.LineTo(cx, cy - half * 0.55f);
            p.LineTo(cx + wing, cy + half * 0.55f);
        }
        else
        {
            p.MoveTo(cx - wing, cy - half * 0.55f);
            p.LineTo(cx, cy + half * 0.55f);
            p.LineTo(cx + wing, cy - half * 0.55f);
        }
        canvas.DrawPath(p, _paint);
    }
    private void DrawRemove(Canvas canvas, float cx, float cy, float s)
    {
        float arm = s * 0.26f;
        float w = Math.Max(2f, s * 0.07f);
        canvas.DrawRoundRect(new RectF(cx - arm, cy - w * 0.5f, cx + arm, cy + w * 0.5f),
            w * 0.5f, w * 0.5f, _paint);
        canvas.DrawRoundRect(new RectF(cx - w * 0.5f, cy - arm, cx + w * 0.5f, cy + arm),
            w * 0.5f, w * 0.5f, _paint);
    }
    private void DrawPlus(Canvas canvas, float cx, float cy, float s)
    {
        float r = s * 0.40f;
        _ringPaint.Color = Tint;
        _ringPaint.StrokeWidth = Math.Max(1.5f, StrokePx);
        canvas.DrawCircle(cx, cy, r, _ringPaint);
        float arm = r * 0.52f;
        float w = Math.Max(2f, r * 0.16f);
        canvas.DrawRoundRect(new RectF(cx - arm, cy - w * 0.5f, cx + arm, cy + w * 0.5f),
            w * 0.5f, w * 0.5f, _fillPaint);
        canvas.DrawRoundRect(new RectF(cx - w * 0.5f, cy - arm, cx + w * 0.5f, cy + arm),
            w * 0.5f, w * 0.5f, _fillPaint);
    }
}
