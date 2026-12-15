namespace SkeuoPlayer.Core.Audio;

public static class SimpleResampler
{

    public static short[] Resample(short[] pcm, int srcRate, int dstRate, int channels)
    {
        if (pcm == null || pcm.Length == 0) return System.Array.Empty<short>();
        if (srcRate <= 0 || dstRate <= 0 || channels <= 0) return pcm;
        if (srcRate == dstRate) return pcm;

        int srcFrames = pcm.Length / channels;
        if (srcFrames <= 0) return System.Array.Empty<short>();

        int dstFrames = (int)((long)srcFrames * dstRate / srcRate);
        if (dstFrames <= 0) return System.Array.Empty<short>();

        var dst = new short[dstFrames * channels];
        double ratio = (double)srcRate / dstRate;

        for (int o = 0; o < dstFrames; o++)
        {
            double srcPos = o * ratio;
            int i0 = (int)System.Math.Floor(srcPos);
            int i1 = System.Math.Min(i0 + 1, srcFrames - 1);
            double frac = srcPos - i0;

            for (int c = 0; c < channels; c++)
            {
                short s0 = pcm[i0 * channels + c];
                short s1 = pcm[i1 * channels + c];
                double v = s0 + (s1 - s0) * frac;
                dst[o * channels + c] = (short)System.Math.Max(-32768, System.Math.Min(32767, (int)System.Math.Round(v)));
            }
        }

        return dst;
    }
}
