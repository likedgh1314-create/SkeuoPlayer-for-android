using System;

namespace SkeuoPlayer.Core.Abstractions;

public sealed class StubGlassBackend : IGlassBackend
{
    public event Action BackdropUpdated { add { } remove { } }

    public bool CaptureBackground(int x, int y, int width, int height, out byte[] rgba, out int outW, out int outH)
    {
        rgba = Array.Empty<byte>();
        outW = 0;
        outH = 0;
        return false;
    }

    public void RequestRefresh() { }

    public void Dispose() { }
}
