# WaveForge

WaveForge is a Windows desktop audio visualizer for the default playback device or microphone. Audio stays in memory. No database, recording file, or external service is required.

## Run on Windows

Install the .NET 10 SDK on Windows 10 or 11. From the repository root in PowerShell run

```powershell
dotnet restore MusicVisualizer.slnx
dotnet build MusicVisualizer.slnx --no-restore
dotnet test MusicVisualizer.Tests --no-build
dotnet run --project MusicVisualizer.Wpf
```

Alternatively, open MusicVisualizer.slnx in a Visual Studio version supporting .NET 10 with the .NET desktop development workload. Set MusicVisualizer.Wpf as the startup project.

1. Choose **System audio**, play audio on your default output and press **Start**. Loopback observes the output mix across applications. Use the **Visualization** dropdown to switch between Waveform, Spectrum · EQ bars, Spectrum · line, and Spectrum · radial without stopping capture.
2. Open **Diagnostics**. The blue trace shows the full raw mono window. The orange lines mark the positive and negative envelope for that window. RMS and peak meters measure the raw signal. The envelope meter follows the processed level.
3. Increase sensitivity for quiet signals. Raise the noise floor just above the idle RMS to reject background noise. Reduce attack for a faster response or increase release for a longer fade. The settings apply as you drag and reset when the app closes.
4. Use **F11** for full screen and **Escape** to return. Press **Stop** before changing sources. For **Microphone**, allow desktop apps under Windows microphone privacy settings and select a working default input in Sound settings.

## How the projects fit together

| Project | Responsibility |
| --- | --- |
| MusicVisualizer.Domain | ProcessingSettings, AudioFrame and drawing contracts shared across projects |
| MusicVisualizer.Audio | NAudio 3.4 WASAPI recorder, format conversion, buffering and analysis |
| MusicVisualizer.Visualizations | Waveform and spectrum effect definitions independent of WPF and capture |
| MusicVisualizer.Wpf | Desktop lifetime, controls, session management and native WPF rendering |
| MusicVisualizer.Tests | Separate xUnit tests for the engine, decoder, waveform and spectrum |

### From packet to frame

Capture configures WasapiRecorderBuilder for the default input or render loopback. Decoder reads little-endian PCM (8, 16, 24 or 32 bit) or IEEE float (32 or 64 bit). Integer samples are centered at zero and divided by 2^(bits − 1). Nonfinite floats contribute zero. Each mono sample is the arithmetic mean of the channels clamped to [−1, 1]. Opposite-phase channels can cancel. Silent packets supply zeros.

Analyzer accumulates complete, non-overlapping windows under a lock. The window size is N = round(sampleRate × windowMs / 1000), normally 960 samples at 48 kHz. A packet can span multiple windows. The recorder owns the packet memory, so decoding finishes inside the callback. Published arrays are never reused. The UI reads only the latest completed frame, keeping memory bounded even if drawing stalls.

For normalized samples x and previous envelope E, the engine computes

```text
RMS    = sqrt(sum(x²) / N)
peak   = max(abs(x))
target = clamp((RMS − noiseFloor) × sensitivity, 0, 1)
Δt     = 1000 × N / sampleRate
τ      = attackMs if target > E, otherwise releaseMs
E_next = target + (E − target) × exp(−Δt / τ)
```

The floor is a linear amplitude threshold. Defaults are 0.005 floor, 2× gain, 15 ms attack and 200 ms release. A zero time constant jumps directly to target. After one time constant about 37% of the old difference remains. Using sample duration makes the response independent of display cadence. When loopback stops sending packets, after a grace period of 120 ms or two windows, whichever is longer, a monotonic clock supplies the missing release time. Partial data is discarded and the raw trace goes flat.

### Spectrum analysis and EQ views

The engine publishes **48 logarithmically spaced frequency bands** alongside each raw waveform and envelope. The frequency range is 20 Hz up to the lesser of 20 kHz and the device's Nyquist frequency (sampleRate / 2). The colors identify bass (20–250 Hz), mids (250 Hz–4 kHz) and treble (4–20 kHz), based on the center frequency of each band.

A rolling 4096-sample FFT is refreshed every analysis window (normally 20 ms). At 48 kHz this looks back about 85 ms and resolves frequencies about 11.7 Hz apart; narrower bass bands share overlapping bin energy rather than implying finer resolution. A Hann window reduces spectral leakage. The FFT changes time-domain samples into complex frequency bins. Squared magnitudes are normalized by FFT length and window energy, doubled for positive-frequency bins except Nyquist, and distributed across the bands in proportion to bin overlap. Taking the square root of the summed powers gives each band's RMS. Initial FFT history is zero-padded while the buffer fills.

Each band applies the same noise floor, sensitivity, attack and release settings as the overall amplitude, but independently. The band noise floor applies to band RMS rather than the whole signal. A large noise floor can therefore suppress quieter frequencies. The three visualization styles use the same smoothed levels; a square-root display curve brings quieter bands into view. These are relative audio levels, not calibrated sound pressure measurements or an equalizer that modifies the sound.

- **EQ bars:** Vertical bars from low to high frequencies, with logarithmic frequency labels.
- **Line:** A continuous frequency trace across the same axis.
- **Radial:** Frequency bands arranged clockwise from the top, with spokes and an outer ring extending with band energy.

The FFT runs on completed audio windows, not the WPF rendering thread. When loopback packets stop, the engine clears the rolling history after the existing grace period, publishes zero band RMS and decays all smoothed levels using the release constant. No extra FFT dependency is required; SpectrumAnalyzer implements a radix-2 FFT using System.Numerics.Complex.

### Reading the WPF code

App.xaml selects the dark theme and opens MainWindow through StartupUri. InitializeComponent loads the XAML tree. The window assigns StudioModel as its DataContext, so child controls resolve bindings against that model. Two-way sliders call property setters that publish a new immutable settings record. The display labels bind directly to slider values. Window events handle device lifetime and full screen. Dispatcher.InvokeAsync brings device failures onto the UI thread and an identity check ignores errors from old sessions.

CompositionTarget.Rendering runs on the UI thread before composition. MainWindow limits updates to a target of 60 FPS, subject to display refresh and UI load. StudioModel.TargetFps and WindowMs configure the rendering target and 20 ms analysis window in code. Scope.Present calls InvalidateVisual to request a redraw. OnRender records a StreamGeometry into the supplied DrawingContext, avoiding a UI control per sample. Stop and close detach the static rendering event and dispose the recorder.

Waveform aligns the trace to a rising zero crossing in the first quarter when available. It interpolates three quarters of the window into 512 points and scales them by envelope / peak. Silence draws a center line. Diagnostics bypass that transformation.

### Adding a visualizer

Implement IVisualization in MusicVisualizer.Visualizations, supply Name and Draw, then add the instance to StudioModel.Visualizations. The selector reads that collection. ICanvas.Trace accepts evenly spaced signed heights between −1 and 1. ICanvas.Spectrum accepts computed SpectrumBand values and a SpectrumStyle. SpectrumDrawing in the WPF host owns the graphics; FrequencySpectrum simply selects a style and forwards the shared bands. For other effects, add the necessary drawing primitives; for future beat events, analyze the raw samples at their recorded sample rate in Audio and extend AudioFrame with the resulting data. Process every window there because rendering can skip frames.

## Validation

Linux can restore and cross-compile with the .NET 10 SDK and NuGet access.

```sh
dotnet build MusicVisualizer.slnx -p:EnableWindowsTargeting=true
dotnet test MusicVisualizer.Tests --no-build
```

The automated suite uses synthetic data and a fake clock. Windows acceptance checks remain necessary.

- Verify the window opens in dark mode, the selector shows all four effects and sliders update labels and the live visualization.
- Compare the bass, midrange and treble regions with low, middle and high test tones; verify all three spectrum views switch live, go quiet on pause, and resize without clipping.
- Play and pause system audio. Check that RMS and peak fall to zero and the envelope decays. Compare diagnostics with the main trace.
- Switch to the microphone and speak. Check quiet-room gating, then test denied permission or a disconnected device and restart after restoring access.
- Exercise F11, Escape, resize, repeated start/stop and close during capture. Check for UI stalls, lingering microphone activity and device errors.
