using System;

namespace SkeuoPlayer.Core.Abstractions;

public interface IGlassBackend : IDisposable
{

    bool CaptureBackground(int x, int y, int width, int height, out byte[] rgba, out int outW, out int outH);

    event Action BackdropUpdated;

    void RequestRefresh();
}
