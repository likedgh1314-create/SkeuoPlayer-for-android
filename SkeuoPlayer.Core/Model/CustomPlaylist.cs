using System;
using System.Collections.Generic;
namespace SkeuoPlayer.Core.Model;
public sealed class CustomPlaylist
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long CreatedUtcTicks { get; set; }
    public List<string> Paths { get; } = new List<string>();
    public Dictionary<string, long> AddedTimes { get; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
}
