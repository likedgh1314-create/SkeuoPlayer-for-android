using System;

namespace SkeuoPlayer.Core.Model;

public sealed class NegotiatedAudioFormat
{
    public Guid Subtype { get; set; }
    public int BitsPerSample { get; set; }
    public int SampleRate { get; set; }
    public int Channels { get; set; }

    public NegotiatedAudioFormat Clone() => new NegotiatedAudioFormat
    {
        Subtype = Subtype,
        BitsPerSample = BitsPerSample,
        SampleRate = SampleRate,
        Channels = Channels
    };
}
