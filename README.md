<div align="center">

<!-- App Icon -->
<img src="./icon.png" alt="Skeuo Player Icon" width="128" height="128" style="border-radius: 26px; box-shadow: 0 12px 28px rgba(0,0,0,0.35);" />

# 🎧 Skeuo Player

**A Tactile Skeuomorphic Hi-Res Audio Player for Android**  
*Built on .NET 11 (`net11.0-android`) with Custom 2D Hardware-Accelerated Canvas Rendering*

[![Platform](https://img.shields.io/badge/Platform-Android%207.0%2B%20(API%2024)-3DDC84?style=flat-square&logo=android&logoColor=white)]()
[![Framework](https://img.shields.io/badge/.NET-11.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)]()
[![Audio](https://img.shields.io/badge/Audio-Hi--Res%20%7C%20FLAC%20%7C%20WAV%20%7C%20DSD-D6AC42?style=flat-square)]()
[![UI](https://img.shields.io/badge/UI-Liquid%20Glass%20%26%20Skeuomorphism-E07C30?style=flat-square)]()

</div>

---

## 📖 Overview

**Skeuo Player** brings back the nostalgic, mechanical charm of classic portable audio hardware—inspired by iconic Sony Walkman cassette decks, Discman portable CD players, and wooden-plinth vinyl turntables—paired with a modern **Liquid Glass** translucent UI and a custom-engineered PCM DSP audio pipeline.

Rather than relying on heavy cross-platform UI frameworks, Skeuo Player is built directly on **native Android Views and custom `Canvas` drawing** via .NET for Android, delivering silky-smooth 33fps/60fps physics-based animations (inertia spin-up and coast-down for discs and tape reels) with minimal memory overhead.

---

## 📸 Interface Preview

<div align="center">
  <table>
    <tr>
      <td align="center" width="33%">
        <img src="./1.png" alt="Preview 1" width="100%" style="border-radius: 12px;" /><br/>
        <sub><b>1</b></sub>
      </td>
      <td align="center" width="33%">
        <img src="./2.png" alt="Preview 2" width="100%" style="border-radius: 12px;" /><br/>
        <sub><b>2</b></sub>
      </td>
      <td align="center" width="33%">
        <img src="./3.png" alt="Preview 3" width="100%" style="border-radius: 12px;" /><br/>
        <sub><b>3</b></sub>
      </td>
    </tr>
    <tr>
      <td align="center" width="33%">
        <img src="./4.png" alt="Preview 4" width="100%" style="border-radius: 12px;" /><br/>
        <sub><b>4</b></sub>
      </td>
      <td align="center" width="33%">
        <img src="./5.png" alt="Preview 5" width="100%" style="border-radius: 12px;" /><br/>
        <sub><b>5</b></sub>
      </td>
      <td align="center" width="33%">
        <img src="./6.png" alt="Preview 6" width="100%" style="border-radius: 12px;" /><br/>
        <sub><b>6</b></sub>
      </td>
    </tr>
  </table>
</div>

---

## ✨ Key Features

### 🎛️ 1. Four Tactile Playback Stages (`StageView`)
Switch seamlessly between four distinct visual stages with physics-simulated rotational inertia:
* **Portable CD Deck (`Cd`):** Features a mechanical laser sled, optical lens, tactile transport keys, volume dial, rotating disc with dynamic specular reflections, and a retro **7-segment LED digital timer**.
* **Cassette Tape Deck (`Cassette`):** Vertical Walkman-style cassette shell complete with cross-head screws, vertical index card, Noise Reduction switch indicator, and **dual rotating reels** whose tape-pack radii dynamically transfer from the supply reel to the take-up reel based on track progress[cite: 4].
* **Vinyl Turntable (`Vinyl`):** Procedural rosewood-grain plinth, grooved platter, and an **articulated tonearm** (counterweight, lift lever, cartridge, and stylus) that physically tracks inward across the record grooves as the song progresses[cite: 4].
* **Default Cover Mode (`Default`):** Clean, modern rounded album artwork showcase with an official **Hi-Res AUDIO** gold badge for high-resolution tracks[cite: 4].

### 🏆 2. Automatic Audio-Grade Skinning (`GradeResolver`)
The player inspects the audio header and stream metadata (`FormatProbe`) to automatically dress the hardware deck in three distinct material tiers:
1. **Hi-Res Metallic (`HR-46` / `HI-RES 24BIT`):** Triggered by $\ge 88.2\text{ kHz}$ sample rate or $\ge 24\text{-bit}$ lossless audio (FLAC, WAV, AIFF, ALAC, APE, DSD, etc.). Renders a luxurious champagne-gold metallic chassis and accents[cite: 4].
2. **Chrome / Studio (`CD-UX` / `Type II CrO2`):** Triggered by standard CD-quality lossless ($16\text{-bit}/44.1\text{ kHz}$) or high-bitrate ($320\text{ kbps}$) tracks. Renders a brushed silver-slate studio finish[cite: 4].
3. **Standard Normal (`JHF 46` / `Type I`):** Triggered by standard compressed audio, featuring a classic warm graphite/ivory retro aesthetic[cite: 4].

### 🎚️ 3. Custom DSP & Audio Effect Pipeline (`SkeuoPlayer.Core.AudioEffect`)
Built-in real-time 16-bit PCM signal processing with smooth crossfade transitions (`AudioEffectPipeline`) and mutually exclusive mode coordination (`MutualAudioEffectCoordinator`)[cite: 4]:
* **Vinyl Analog Simulation (`VinylEffectProcessor`):** Simulates turntable warmth via subtle low-frequency wow/flutter pitch modulation, resonant 2nd-order IIR body filter, even-harmonic saturation drive, stereo crosstalk, and pink-noise surface crackle[cite: 4].
* **Lossless Air & Transient Restoration (`LosslessRestoreProcessor`):** Designed for lossy formats (MP3, AAC, M4A, OGG, Opus, WMA); applies high-frequency air-band excitation, harmonic overtone synthesis, transient enhancement, and soft-knee limiting[cite: 4].
* **RMS Loudness Normalizer (`AudioNormalizer`):** Computes track RMS energy and applies dynamic gain with a soft-knee limiter above `28000` PCM amplitude to prevent clipping[cite: 4].

### 🫧 4. Liquid Glass UI & Adaptive Color Engine
* **Real-Time Backdrop Blur (`AndroidGlassEngine`):** Downsamples the root view, applies multi-pass horizontal/vertical box blurs, boosts color saturation ($1.16\times$), and adds a subtle top specular glow for a frosted glass aesthetic[cite: 4].
* **Cover-Art Accent Extraction (`PickAccent`):** Samples album artwork pixels in HSV color space to dynamically tint UI controls, progress bars, and active states to match the currently playing album[cite: 4].
* **Trilingual Localization (`I18n`):** Instant hot-switching between **English (`EnUs`)**, **Simplified Chinese (`ZhCn`)**, and **Japanese (`JaJp`)**[cite: 4].

### 📂 5. Smart Media Library & System Integration
* **Dual Scanning Engine:** Combines Android `MediaStore` queries with Storage Access Framework (`ACTION_OPEN_DOCUMENT_TREE`) directory mounting, persistent URI permissions, and a fast TSV disk cache (`SKLIB3`)[cite: 4].
* **Multi-Format Header Probe:** Direct binary header parsing for FLAC `STREAMINFO`, WAV `RIFF/fmt`, ID3v2 (with UTF-8/UTF-16/GBK fallback), and MP4/M4A atoms (`moov/udta/meta/ilst`)[cite: 4].
* **Background Keep-Alive & MediaSession:** Full Android `MediaSession` lock-screen controls, notification artwork, headphone unplug auto-pause (`ACTION_AUDIO_BECOMING_NOISY`), transient audio focus ducking, and a configurable **Sleep Timer** ($1\text{–}600\text{ min}$)[cite: 4].

---

## 🏗️ Project Architecture

```text
SkeuoPlayer/
├── SkeuoPlayer.Core/                 # Platform-agnostic C# core library (.NET 11)
│   ├── Abstractions/                 # IAudioPlayer, IGlassBackend, IPlatformTimer
│   ├── Audio/                        # Linear PCM SimpleResampler
│   ├── AudioEffect/                  # Vinyl DSP, Lossless Restore, Crossfade Pipeline
│   ├── Logic/                        # PlaybackController, GradeResolver, AudioNormalizer
│   ├── Metadata/                     # Binary parsers for ID3v2, FLAC, WAV, MP4 atoms
│   ├── Model/                        # TrackInfo, AppSettings, PlayMode, TapeGrade
│   └── Theme/                        # ThemeEngine, ColorUtil (HSV), Trilingual I18n
│
└── SkeuoPlayer.Android/              # Native Android application (net11.0-android)
    ├── Audio/                        # AndroidAudioPlayer, MediaCodec decoder, FormatProbe, LibraryCache
    ├── Glass/                        # AndroidGlassEngine (Multi-pass Box Blur & Glow)
    ├── Views/                        # StageView, LibraryPage, SettingsPage, IconButton, GlassToggle
    ├── MainActivity.cs               # Activity lifecycle, permissions, UI orchestration
    ├── PlaybackHost.cs               # Singleton playback state, audio focus & sleep timer
    ├── PlaybackKeepAliveService.cs   # Foreground MediaPlayback service & WakeLock
    └── PlaybackMediaSession.cs       # Lock-screen MediaMetadata & transport callbacks
