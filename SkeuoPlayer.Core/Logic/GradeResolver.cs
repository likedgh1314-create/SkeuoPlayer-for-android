using System;
using System.Collections.Generic;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Core.Logic;

public static class GradeResolver
{

    private static readonly HashSet<string> _losslessExt = new(StringComparer.OrdinalIgnoreCase)
    {
        ".flac", ".wav", ".aiff", ".aif", ".ape", ".alac", ".dsf", ".dff", ".wv", ".tta", ".tak"
    };

    private static readonly HashSet<string> _lossyExt = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".aac", ".m4a", ".mp4", ".ogg", ".oga", ".opus", ".wma"
    };

    public const int HiResMinSampleRate = 88200;
    public const int HiResMinBits = 24;

    private const int LossyHighQualityKbps = 320;

    public static bool IsHiResSpec(int sampleRate, int bitsPerSample)
    {
        if (sampleRate >= HiResMinSampleRate) return true;
        if (bitsPerSample >= HiResMinBits) return true;
        return false;
    }

    public static TapeGrade Resolve(TrackInfo track)
    {
        if (track == null) return TapeGrade.StandardJhf;

        string ext = track.Extension;
        string codec = (track.SourceCodec ?? string.Empty).ToLowerInvariant();

        int rate = track.SourceSampleRate > 0 ? track.SourceSampleRate : track.SampleRate;
        int bits = track.SourceBitsPerSample > 0 ? track.SourceBitsPerSample : track.BitsPerSample;
        int br = track.SourceBitrateKbps;
        int ch = track.SourceChannels > 0 ? track.SourceChannels : track.Channels;
        _ = ch;

        bool lossless = _losslessExt.Contains(ext) || IsLosslessCodec(codec);
        bool lossy = _lossyExt.Contains(ext) || IsLossyCodec(codec);

        if (!lossless && (ext == ".m4a" || ext == ".mp4" || ext == ".alac"))
        {
            if (bits >= HiResMinBits || rate >= HiResMinSampleRate) lossless = true;
        }

        if (!lossless && !lossy)
        {
            if (bits >= HiResMinBits || rate >= HiResMinSampleRate) lossless = true;
            else return TapeGrade.StandardJhf;
        }

        if (lossless)
        {
            if (IsHiResSpec(rate, bits)) return TapeGrade.HiResMetallic;

            if (rate <= 0 && bits <= 0 && br >= 1400) return TapeGrade.HiResMetallic;

            return TapeGrade.CdUcx;
        }

        if (br >= LossyHighQualityKbps) return TapeGrade.CdUcx;
        return TapeGrade.StandardJhf;
    }

    private static bool IsLosslessCodec(string codec)
    {
        if (string.IsNullOrEmpty(codec)) return false;
        return codec.Contains("flac", StringComparison.Ordinal)
            || codec.Contains("alac", StringComparison.Ordinal)
            || codec.Contains("lpcm", StringComparison.Ordinal)
            || codec.Contains("ape", StringComparison.Ordinal)
            || codec.Contains("dsd", StringComparison.Ordinal)
            || codec.Contains("truehd", StringComparison.Ordinal);
    }

    private static bool IsLossyCodec(string codec)
    {
        if (string.IsNullOrEmpty(codec)) return false;
        return codec.Contains("mpeg", StringComparison.Ordinal)
            || codec.Contains("aac", StringComparison.Ordinal)
            || codec.Contains("mp4a", StringComparison.Ordinal)
            || codec.Contains("vorbis", StringComparison.Ordinal)
            || codec.Contains("opus", StringComparison.Ordinal)
            || codec.Contains("amr", StringComparison.Ordinal)
            || codec.Contains("wma", StringComparison.Ordinal);
    }
}
