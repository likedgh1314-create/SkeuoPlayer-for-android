using System;
using System.IO;

namespace SkeuoPlayer.Core.AudioEffect
{
    public sealed class LosslessRestoreProcessor
    {
        private static readonly string[] LossyExtensions = { ".mp3", ".aac", ".m4a", ".ogg", ".opus", ".wma" };

        private int _sampleRate;
        private int _channels;

        private double[] _lpState;
        private double[] _prevSample;
        private double _airAlpha;
        private double _rateScale;

        public void Configure(int sampleRate, int channels)
        {
            sampleRate = Math.Max(8000, sampleRate);
            channels = Math.Max(1, channels);
            if (_sampleRate == sampleRate && _channels == channels) return;

            _sampleRate = sampleRate;
            _channels = channels;
            _lpState = new double[channels];
            _prevSample = new double[channels];

            RecalculateBySampleRate(sampleRate);
            ResetState();
        }

        public void ResetState()
        {
            if (_lpState != null) Array.Clear(_lpState, 0, _lpState.Length);
            if (_prevSample != null) Array.Clear(_prevSample, 0, _prevSample.Length);
        }

        public static bool IsLossyExtension(string ext)
        {
            if (string.IsNullOrWhiteSpace(ext)) return false;
            string norm = ext.StartsWith(".") ? ext.ToLowerInvariant() : "." + ext.ToLowerInvariant();
            for (int i = 0; i < LossyExtensions.Length; i++)
            {
                if (LossyExtensions[i] == norm) return true;
            }
            return false;
        }

        private void RecalculateBySampleRate(int fs)
        {
            double fc = Math.Min(7500.0, fs * 0.34);
            double dt = 1.0 / fs;
            double rc = 1.0 / (2.0 * Math.PI * Math.Max(500.0, fc));
            _airAlpha = dt / (rc + dt);

            if (fs <= 44100) _rateScale = 1.05;
            else if (fs <= 48000) _rateScale = 0.92;
            else _rateScale = 0.72;
        }

        public void ProcessInPlace(short[] pcm, int sampleCount, string extension, AudioEffectSettingsSnapshot cfg, float mix)
        {
            if (pcm == null || sampleCount <= 0 || mix <= 0.0001f) return;
            if (cfg.LosslessRestoreOnlyLossy && !IsLossyExtension(extension)) return;

            int ch = Math.Max(1, _channels);
            int frames = sampleCount / ch;
            if (frames <= 0) return;

            double intensity = Math.Max(0.0, Math.Min(1.0, cfg.RestoreIntensity)) * _rateScale;
            double wet = Math.Max(0.0, Math.Min(1.0, mix));
            double dry = 1.0 - wet;

            for (int f = 0; f < frames; f++)
            {
                int baseIdx = f * ch;
                for (int c = 0; c < ch; c++)
                {
                    int idx = baseIdx + c;
                    double x = pcm[idx] / 32768.0;

                    _lpState[c] += _airAlpha * (x - _lpState[c]);
                    double airBand = x - _lpState[c];

                    double delta = x - _prevSample[c];
                    _prevSample[c] = x;
                    double transientBoost = Math.Tanh(delta * 4.5) * 0.14 * intensity;

                    double harmonicOver = Math.Tanh(airBand * 3.0) * 0.22 * intensity;
                    double restored = x + (airBand * 0.55 * intensity) + harmonicOver + transientBoost;

                    if (Math.Abs(restored) > 0.88)
                    {
                        double sign = restored >= 0 ? 1.0 : -1.0;
                        double over = Math.Abs(restored) - 0.88;
                        restored = sign * (0.88 + 0.12 * Math.Tanh(over * 6.0));
                    }

                    double outSample = dry * x + wet * restored;
                    pcm[idx] = ClampToShort(outSample * 32768.0);
                }
            }
        }

        private static short ClampToShort(double v)
        {
            if (v > 32767.0) return 32767;
            if (v < -32768.0) return -32768;
            return (short)Math.Round(v);
        }
    }

}
