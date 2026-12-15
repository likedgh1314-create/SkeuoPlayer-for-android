using System;
using System.IO;
using System.Text;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Core.Logic
{
    public class AudioNormalizer
    {
        public double TargetRms { get; set; } = 0.14;
        public float MaxGain { get; set; } = 4.0f;
        public bool Enabled { get; set; } = true;

        public int SampleRate { get; private set; }

        public int Channels { get; private set; }

        public void Configure(int sampleRate, int channels)
        {
            SampleRate = Math.Max(8000, sampleRate);
            Channels = Math.Max(1, channels);
        }

        public float ComputeGain(short[] pcm)
        {
            if (pcm == null || pcm.Length == 0) return 1f;
            double sum = 0;
            int step = pcm.Length > 2_000_000 ? 3 : 1;
            int count = 0;
            for (int i = 0; i < pcm.Length; i += step)
            {
                double v = pcm[i] / 32768.0;
                sum += v * v;
                count++;
            }
            if (count == 0) return 1f;
            double rms = Math.Sqrt(sum / count);
            if (rms < 1e-5) return 1f;

            float gain = (float)(TargetRms / rms);
            return Math.Max(0.25f, Math.Min(gain, MaxGain));
        }

        public void Apply(short[] pcm, float gain)
        {
            if (pcm == null || Math.Abs(gain - 1f) < 0.005f) return;

            const double kneeStart = 28000.0;
            const double maxVal = 32767.0;
            const double headroom = maxVal - kneeStart;

            for (int i = 0; i < pcm.Length; i++)
            {
                double v = pcm[i] * (double)gain;
                double abs = Math.Abs(v);
                if (abs > kneeStart)
                {
                    double over = abs - kneeStart;
                    double compressed = kneeStart + headroom * (over / (over + headroom));
                    v = v >= 0 ? compressed : -compressed;
                }
                if (v > 32767.0) v = 32767.0;
                else if (v < -32768.0) v = -32768.0;
                pcm[i] = (short)v;
            }
        }
    }

}
