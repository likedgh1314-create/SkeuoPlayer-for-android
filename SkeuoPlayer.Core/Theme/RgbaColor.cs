namespace SkeuoPlayer.Core.Theme;

public struct RgbaColor
{
    public byte A;
    public byte R;
    public byte G;
    public byte B;

    public RgbaColor(byte r, byte g, byte b, byte a = 255)
    {
        R = r; G = g; B = b; A = a;
    }

    public static RgbaColor FromRgb(byte r, byte g, byte b) => new RgbaColor(r, g, b, 255);
    public static RgbaColor FromArgb(byte a, byte r, byte g, byte b) => new RgbaColor(r, g, b, a);

    public static readonly RgbaColor White = new RgbaColor(255, 255, 255, 255);
    public static readonly RgbaColor Black = new RgbaColor(0, 0, 0, 255);

    public override string ToString() => $"A={A} R={R} G={G} B={B}";
}
