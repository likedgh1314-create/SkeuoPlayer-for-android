using System;
using System.IO;

namespace SkeuoPlayer.Core.AudioEffect
{
    public sealed class AudioEffectPipeline
    {
        private readonly MutualAudioEffectCoordinator _coordinator;
        private readonly VinylEffectProcessor _vinyl = new VinylEffectProcessor();
        private readonly LosslessRestoreProcessor _restore = new LosslessRestoreProcessor();

        private AudioEffectMode _lastActiveMode = AudioEffectMode.None;
        private float _vinylMix;
        private float _restoreMix;

        public AudioEffectPipeline(MutualAudioEffectCoordinator coordinator)
        {
            _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        }

        public void Reset()
        {
            _vinyl.ResetState();
            _restore.ResetState();
            _lastActiveMode = AudioEffectMode.None;
            _vinylMix = 0f;
            _restoreMix = 0f;
        }

        public void ProcessPcmChunk(short[] pcm, int sampleCount, int sampleRate, int channels)
        {
            if (pcm == null || sampleCount <= 0) return;

            _vinyl.Configure(sampleRate, channels);
            _restore.Configure(sampleRate, channels);

            AudioEffectSettingsSnapshot snap = _coordinator.ReadSnapshot(out string ext);
            AudioEffectMode targetMode = snap.Mode;

            if (targetMode != _lastActiveMode)
            {
                if (targetMode == AudioEffectMode.Vinyl)
                    _vinyl.ResetState();
                else if (targetMode == AudioEffectMode.LosslessRestore)
                    _restore.ResetState();
                _lastActiveMode = targetMode;
            }

            float step = Math.Max(0.04f, Math.Min(1.0f, (sampleCount / (float)Math.Max(1, channels)) / (Math.Max(8000, sampleRate) * 0.012f)));

            float targetVinyl = targetMode == AudioEffectMode.Vinyl ? 1f : 0f;
            float targetRestore = targetMode == AudioEffectMode.LosslessRestore ? 1f : 0f;

            _vinylMix = MoveTowards(_vinylMix, targetVinyl, step);
            _restoreMix = MoveTowards(_restoreMix, targetRestore, step);

            if (_vinylMix > 0.0001f)
                _vinyl.ProcessInPlace(pcm, sampleCount, snap, _vinylMix);

            if (_restoreMix > 0.0001f)
                _restore.ProcessInPlace(pcm, sampleCount, ext, snap, _restoreMix);
        }

        private static float MoveTowards(float cur, float target, float maxDelta)
        {
            if (Math.Abs(target - cur) <= maxDelta) return target;
            return cur + Math.Sign(target - cur) * maxDelta;
        }
    }

}
