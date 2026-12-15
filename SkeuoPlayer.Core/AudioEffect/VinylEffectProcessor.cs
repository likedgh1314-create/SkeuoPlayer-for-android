using System;
using System.IO;

namespace SkeuoPlayer.Core.AudioEffect
{
    public sealed class VinylEffectProcessor
    {
        private int _sampleRate;
        private int _channels;

        private double _resX1L, _resX2L, _resY1L, _resY2L;
        private double _resX1R, _resX2R, _resY1R, _resY2R;
        private double _b0, _b1, _b2, _a1, _a2;

        private double _wowPhase;
        private double _wowInc;

        private double _pinkB0, _pinkB1, _pinkB2;
        private uint _rngState = 0x5A17C39Du;

        public void Configure(int sampleRate, int channels)
        {
            sampleRate = Math.Max(8000, sampleRate);
            channels = Math.Max(1, channels);
            if (_sampleRate == sampleRate && _channels == channels) return;

            _sampleRate = sampleRate;
            _channels = channels;
            RecalculateCoefficients(sampleRate);
            ResetState();
        }

        public void ResetState()
        {
            _resX1L = _resX2L = _resY1L = _resY2L = 0.0;
            _resX1R = _resX2R = _resY1R = _resY2R = 0.0;
            _pinkB0 = _pinkB1 = _pinkB2 = 0.0;
            _wowPhase = 0.0;
        }

        private void RecalculateCoefficients(int fs)
        {
            double fc = Math.Min(42.0, fs * 0.015);
            double q = 1.35;
            double omega = 2.0 * Math.PI * fc / fs;
            double sinW = Math.Sin(omega);
            double cosW = Math.Cos(omega);
            double alpha = sinW / (2.0 * q);

            double a0 = 1.0 + alpha;
            _b0 = (alpha * 0.45) / a0;
            _b1 = 0.0;
            _b2 = (-alpha * 0.45) / a0;
            _a1 = (-2.0 * cosW) / a0;
            _a2 = (1.0 - alpha) / a0;

            _wowInc = (2.0 * Math.PI * 0.65) / fs;
        }

        public void ProcessInPlace(short[] pcm, int sampleCount, AudioEffectSettingsSnapshot cfg, float mix)
        {
            if (pcm == null || sampleCount <= 0 || mix <= 0.0001f) return;
            int ch = Math.Max(1, _channels);
            int frames = sampleCount / ch;
            if (frames <= 0) return;

            double drive = Math.Max(0.0, Math.Min(0.65, cfg.VinylDrive));
            double crosstalk = Math.Max(0.0, Math.Min(0.25, cfg.VinylCrosstalk));
            double noiseAmp = cfg.VinylSurfaceNoiseEnabled ? Math.Max(0.0, Math.Min(0.008, cfg.VinylNoiseLevel)) : 0.0;
            double wet = Math.Max(0.0, Math.Min(1.0, mix));
            double dry = 1.0 - wet;

            if (ch >= 2)
            {
                for (int f = 0; f < frames; f++)
                {
                    int idx = f * ch;
                    double inL = pcm[idx] / 32768.0;
                    double inR = pcm[idx + 1] / 32768.0;

                    _wowPhase += _wowInc;
                    if (_wowPhase > Math.PI * 2.0) _wowPhase -= Math.PI * 2.0;
                    double subtleBias = 0.004 * Math.Sin(_wowPhase);

                    double resL = _b0 * inL + _b1 * _resX1L + _b2 * _resX2L - _a1 * _resY1L - _a2 * _resY2L;
                    _resX2L = _resX1L; _resX1L = inL; _resY2L = _resY1L; _resY1L = resL;

                    double resR = _b0 * inR + _b1 * _resX1R + _b2 * _resX2R - _a1 * _resY1R - _a2 * _resY2R;
                    _resX2R = _resX1R; _resX1R = inR; _resY2R = _resY1R; _resY1R = resR;

                    double xl = inL + subtleBias + resL * 0.25;
                    double xr = inR + subtleBias + resR * 0.25;
                    double warmL = xl + drive * (xl * xl * 0.35);
                    double warmR = xr + drive * (xr * xr * 0.35);

                    double crossL = (1.0 - crosstalk) * warmL + crosstalk * warmR;
                    double crossR = (1.0 - crosstalk) * warmR + crosstalk * warmL;

                    double nL = 0.0, nR = 0.0;
                    if (noiseAmp > 0.0)
                    {
                        nL = NextSoftSurfaceNoise() * noiseAmp;
                        nR = NextSoftSurfaceNoise() * noiseAmp;
                    }

                    double outL = dry * inL + wet * (crossL + nL);
                    double outR = dry * inR + wet * (crossR + nR);

                    pcm[idx] = ClampToShort(outL * 32768.0);
                    pcm[idx + 1] = ClampToShort(outR * 32768.0);

                    for (int c = 2; c < ch; c++)
                    {
                        double inC = pcm[idx + c] / 32768.0;
                        double outC = dry * inC + wet * (inC + drive * 0.12 * inC * inC);
                        pcm[idx + c] = ClampToShort(outC * 32768.0);
                    }
                }
            }
            else
            {
                for (int f = 0; f < frames; f++)
                {
                    double inM = pcm[f] / 32768.0;
                    _wowPhase += _wowInc;
                    if (_wowPhase > Math.PI * 2.0) _wowPhase -= Math.PI * 2.0;

                    double resM = _b0 * inM + _b1 * _resX1L + _b2 * _resX2L - _a1 * _resY1L - _a2 * _resY2L;
                    _resX2L = _resX1L; _resX1L = inM; _resY2L = _resY1L; _resY1L = resM;

                    double xm = inM + 0.003 * Math.Sin(_wowPhase) + resM * 0.25;
                    double warmM = xm + drive * (xm * xm * 0.35);
                    double nM = noiseAmp > 0.0 ? NextSoftSurfaceNoise() * noiseAmp : 0.0;
                    double outM = dry * inM + wet * (warmM + nM);

                    pcm[f] = ClampToShort(outM * 32768.0);
                }
            }
        }

        private double NextSoftSurfaceNoise()
        {
            _rngState ^= _rngState << 13;
            _rngState ^= _rngState >> 17;
            _rngState ^= _rngState << 5;
            double white = ((_rngState & 0xFFFFFF) / 8388608.0) - 1.0;

            _pinkB0 = 0.99765 * _pinkB0 + white * 0.0990460;
            _pinkB1 = 0.96300 * _pinkB1 + white * 0.2965164;
            _pinkB2 = 0.57000 * _pinkB2 + white * 1.0526913;
            return (_pinkB0 + _pinkB1 + _pinkB2 + white * 0.1848) * 0.22;
        }

        private static short ClampToShort(double v)
        {
            if (v > 32767.0) return 32767;
            if (v < -32768.0) return -32768;
            return (short)Math.Round(v);
        }
    }

}
