using System;

namespace SkeuoPlayer.Core.Abstractions;

public interface IPlatformTimer : IDisposable
{
    int IntervalMs { get; set; }
    event Action Tick;
    void Start();
    void Stop();
}
