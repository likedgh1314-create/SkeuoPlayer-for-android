using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Core.Rendering;

public sealed class SketchStageState
{
    public PlayerThemeMode Mode { get; set; }
    public TrackInfo Track { get; set; }
    public TapeGrade Grade { get; set; }
    public float AngleDeg { get; set; }
    public float ArmPos { get; set; }
    public float ArmLift { get; set; }
    public bool IsPlaying { get; set; }
    public ThemePalette Palette { get; set; }

    public int BoundsX { get; set; }
    public int BoundsY { get; set; }
    public int BoundsWidth { get; set; }
    public int BoundsHeight { get; set; }
}

public interface ISketchRenderer
{

    void RenderStage(SketchStageState state, object canvas);
}
