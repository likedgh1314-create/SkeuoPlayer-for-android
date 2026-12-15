using System;
using System.IO;

namespace SkeuoPlayer.Core.AudioEffect
{
    public sealed class MutualAudioEffectCoordinator
    {
        private readonly object _gate = new object();
        private AudioEffectSettingsSnapshot _snapshot = new AudioEffectSettingsSnapshot();
        private string _currentExtension = string.Empty;

        public event Action<AudioEffectMode> ModeChanged;

        public AudioEffectMode CurrentMode
        {
            get { lock (_gate) return _snapshot.Mode; }
        }

        public bool IsVinylEnabled
        {
            get { lock (_gate) return _snapshot.Mode == AudioEffectMode.Vinyl; }
        }

        public bool IsLosslessRestoreEnabled
        {
            get { lock (_gate) return _snapshot.Mode == AudioEffectMode.LosslessRestore; }
        }

        public bool LosslessRestoreOnlyLossy
        {
            get { lock (_gate) return _snapshot.LosslessRestoreOnlyLossy; }
            set
            {
                lock (_gate)
                {
                    _snapshot = new AudioEffectSettingsSnapshot
                    {
                        Mode = _snapshot.Mode,
                        LosslessRestoreOnlyLossy = value,
                        VinylSurfaceNoiseEnabled = _snapshot.VinylSurfaceNoiseEnabled,
                        VinylDrive = _snapshot.VinylDrive,
                        VinylCrosstalk = _snapshot.VinylCrosstalk,
                        VinylNoiseLevel = _snapshot.VinylNoiseLevel,
                        RestoreIntensity = _snapshot.RestoreIntensity
                    };
                }
            }
        }

        public bool VinylSurfaceNoiseEnabled
        {
            get { lock (_gate) return _snapshot.VinylSurfaceNoiseEnabled; }
            set
            {
                lock (_gate)
                {
                    _snapshot = new AudioEffectSettingsSnapshot
                    {
                        Mode = _snapshot.Mode,
                        LosslessRestoreOnlyLossy = _snapshot.LosslessRestoreOnlyLossy,
                        VinylSurfaceNoiseEnabled = value,
                        VinylDrive = _snapshot.VinylDrive,
                        VinylCrosstalk = _snapshot.VinylCrosstalk,
                        VinylNoiseLevel = _snapshot.VinylNoiseLevel,
                        RestoreIntensity = _snapshot.RestoreIntensity
                    };
                }
            }
        }

        public void SetCurrentTrackExtension(string filePath)
        {
            string ext = string.IsNullOrWhiteSpace(filePath)
                ? string.Empty
                : Path.GetExtension(filePath).ToLowerInvariant();
            lock (_gate)
            {
                _currentExtension = ext;
            }
        }

        public AudioEffectMode SetEffectMode(AudioEffectMode mode)
        {
            AudioEffectMode nextMode = Enum.IsDefined(typeof(AudioEffectMode), mode) ? mode : AudioEffectMode.None;
            bool changed = false;

            lock (_gate)
            {
                if (nextMode != _snapshot.Mode)
                {
                    _snapshot = CloneWithMode(_snapshot, nextMode);
                    changed = true;
                }
            }

            if (changed)
                ModeChanged?.Invoke(nextMode);
            return nextMode;
        }

        public AudioEffectMode SetVinylEnabled(bool enabled)
        {
            AudioEffectMode nextMode;
            bool changed = false;

            lock (_gate)
            {
                nextMode = enabled
                    ? AudioEffectMode.Vinyl
                    : (_snapshot.Mode == AudioEffectMode.Vinyl ? AudioEffectMode.None : _snapshot.Mode);

                if (nextMode != _snapshot.Mode)
                {
                    _snapshot = CloneWithMode(_snapshot, nextMode);
                    changed = true;
                }
            }

            if (changed)
                ModeChanged?.Invoke(nextMode);
            return nextMode;
        }

        public AudioEffectMode ToggleVinyl() => SetVinylEnabled(!IsVinylEnabled);

        public AudioEffectMode SetLosslessRestoreEnabled(bool enabled)
        {
            AudioEffectMode nextMode;
            bool changed = false;

            lock (_gate)
            {
                nextMode = enabled
                    ? AudioEffectMode.LosslessRestore
                    : (_snapshot.Mode == AudioEffectMode.LosslessRestore ? AudioEffectMode.None : _snapshot.Mode);

                if (nextMode != _snapshot.Mode)
                {
                    _snapshot = CloneWithMode(_snapshot, nextMode);
                    changed = true;
                }
            }

            if (changed)
                ModeChanged?.Invoke(nextMode);
            return nextMode;
        }

        public AudioEffectMode ToggleLosslessRestore() => SetLosslessRestoreEnabled(!IsLosslessRestoreEnabled);

        public AudioEffectMode DisableAll() => SetEffectMode(AudioEffectMode.None);

        public AudioEffectSettingsSnapshot ReadSnapshot(out string ext)
        {
            lock (_gate)
            {
                ext = _currentExtension;
                return _snapshot.Clone();
            }
        }

        private static AudioEffectSettingsSnapshot CloneWithMode(AudioEffectSettingsSnapshot src, AudioEffectMode mode)
        {
            return new AudioEffectSettingsSnapshot
            {
                Mode = mode,
                LosslessRestoreOnlyLossy = src.LosslessRestoreOnlyLossy,
                VinylSurfaceNoiseEnabled = src.VinylSurfaceNoiseEnabled,
                VinylDrive = src.VinylDrive,
                VinylCrosstalk = src.VinylCrosstalk,
                VinylNoiseLevel = src.VinylNoiseLevel,
                RestoreIntensity = src.RestoreIntensity
            };
        }
    }
}
