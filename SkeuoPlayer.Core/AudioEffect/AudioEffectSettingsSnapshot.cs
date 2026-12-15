using System;
using System.IO;

namespace SkeuoPlayer.Core.AudioEffect
{
    public sealed class AudioEffectSettingsSnapshot
    {
        public AudioEffectMode Mode { get; init; } = AudioEffectMode.None;
        public bool LosslessRestoreOnlyLossy { get; init; } = true;
        public bool VinylSurfaceNoiseEnabled { get; init; } = true;
        public float VinylDrive { get; init; } = 0.22f;
        public float VinylCrosstalk { get; init; } = 0.085f;
        public float VinylNoiseLevel { get; init; } = 0.0018f;
        public float RestoreIntensity { get; init; } = 0.55f;

        public AudioEffectSettingsSnapshot Clone() => new AudioEffectSettingsSnapshot
        {
            Mode = Mode,
            LosslessRestoreOnlyLossy = LosslessRestoreOnlyLossy,
            VinylSurfaceNoiseEnabled = VinylSurfaceNoiseEnabled,
            VinylDrive = VinylDrive,
            VinylCrosstalk = VinylCrosstalk,
            VinylNoiseLevel = VinylNoiseLevel,
            RestoreIntensity = RestoreIntensity
        };
    }

}
