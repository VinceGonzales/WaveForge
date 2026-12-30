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

1. Choose **System audio**, play audio on your default output and press **Start**. Loopback observes the output mix across applications. Use the **Visualization** dropdown to switch between Waveform, Spectrum · EQ bars, Spectrum · line, Spectrum · radial, Psychedelic Tunnel and Particle Storm without stopping capture.
2. Open **Diagnostics**. The blue trace shows the full raw mono window. The orange lines mark the positive and negative envelope for that window. RMS and peak meters measure the raw signal. The envelope meter follows the processed level.
3. Adjust the four audio [visualization controls](#visualization-controls) to tune the response in real time.
4. Use **F11** for full screen and **Escape** to return. Press **Stop** before changing sources. For **Microphone**, allow desktop apps under Windows microphone privacy settings and select a working default input in Sound settings.

## Artistic visualizers

Press **Start** to animate either effect. Both continue moving and changing color during silence while capture is running. Each uses the strongest processed band in each frequency range, so Sensitivity, Noise Floor, Attack and Release still apply.

| Frequency range | Psychedelic Tunnel | Particle Storm |
| --- | --- | --- |
| Bass below 250 Hz | Expands and contracts the glowing rings as they approach | Rising bass sends particles surging outward |
| Midrange from 250 Hz to below 4 kHz | Twists, rotates and reshapes the tunnel | Accelerates the spiral and lengthens trails |
| Treble from 4 kHz up | Adds fine ripples and brightens edges | Makes the particle heads and trails sparkle |

**Psychedelic Tunnel** uses 32 rotating rings that grow in perspective along a winding path. **Particle Storm** sends 640 particles through five spiral arms. Particles fade out at the edge and reappear near the center.

### Dynamic Color Engine

Move **Color Cycle Speed** right for faster transitions or left for slower ones. The readout shows seconds per full cycle, from 5 to 120 seconds, with a default of 30. This setting affects both artistic effects and leaves Waveform and the EQ styles unchanged.

The shared ColorCycle uses elapsed monotonic time to advance through 360 degrees of HSV hue. Changing speed preserves the current hue and applies the new rate immediately. Each ring or particle adds a fixed offset. Audio and frame rate never determine hue. The WPF host caches frozen pens for the glow and core strokes.

## Visualization controls

The four audio sliders control how the visualization responds to incoming audio. They apply live to the overall waveform envelope and independently to each of the 48 spectrum bands. They do not change the volume, equalization, or sound of the playback device or microphone. Settings are reset to the defaults when WaveForge closes.

| Control | Default | Slider range | What it changes |
| --- | ---: | ---: | --- |
| **Sensitivity** | 2× | 0.1×–20× | How large the visual response is for a given audio level. |
| **Noise floor** | 0.005 | 0–0.100 | The minimum normalized RMS level needed for a visual response. |
| **Attack** | 15 ms | 0–250 ms | How quickly the processed visual level rises when audio becomes louder. |
| **Release** | 200 ms | 0–1,500 ms | How gradually the processed visual level falls when audio becomes quieter. |

### Sensitivity (visual gain)

Sensitivity multiplies the audio level remaining after the noise floor is subtracted.

- **Increase:** Quiet voices, subtle instruments and weak frequency bands produce larger waveforms or taller bars.
- **Decrease:** Loud passages have smaller visual amplitudes and more room for changes in dynamics.
- **Too high:** The processed level reaches its maximum (1.0), so loud sounds can appear to have the same intensity.

For example, with an RMS of 0.10 and a noise floor of 0.005, 2× sensitivity produces a target level of 0.19; 5× produces 0.475. Attack and release determine how quickly the displayed level approaches that target.

### Noise floor (background-noise threshold)

The noise floor is subtracted from the measured RMS before sensitivity is applied. Audio at or below this threshold has a zero target level. It is a linear normalized amplitude value, not a decibel measurement.

- **Increase:** Reduces visual movement from quiet background noise, such as fans or microphone hiss.
- **Decrease:** Preserves subtle sounds and quieter frequency bands.
- **Too high:** Quiet speech or musical details may disappear from the visualization entirely.

When using a microphone, observe the raw RMS meter in a quiet room and raise the noise floor just above that baseline. For the spectrum modes, the floor is applied to each band's RMS rather than the total RMS, so a lower floor may reveal quieter bands. Raising sensitivity cannot restore a signal that is already below the floor.

### Attack (rise time)

Attack controls how quickly the envelope or an individual spectrum band approaches a higher target level.

- **Short attack:** Responds quickly to drum hits, sudden accents and the start of speech.
- **Long attack:** Produces a gentler rise and less abrupt movement, but short transients may appear weaker.
- **0 ms:** The processed level jumps to the new higher target at the next audio analysis update.

Attack is an exponential time constant, not a fixed ramp duration. With the default 15 ms attack, approximately 63% of a sudden upward change is reached after one time constant in the smoothing model. The normal 20 ms analysis interval and rendering cadence also affect when the change becomes visible.

### Release (fall time)

Release controls how quickly the envelope or an individual spectrum band approaches a lower target level.

- **Short release:** Levels drop quickly, producing tight, sharply defined rhythmic movement.
- **Long release:** Bars and rings settle more gradually, creating a fluid, lingering effect between beats.
- **0 ms:** The processed level drops to the new lower target at the next analysis update.

With the default 200 ms release, approximately 37% of the difference remains after one time constant, and about 5% remains after three time constants (600 ms). Release smooths the processed amplitude, not the raw waveform samples: when the input is silent, the waveform trace can flatten even while the envelope or spectrum levels decay. If system audio stops delivering packets, the existing silence grace period applies before missing-packet decay begins.

### Suggested starting settings

These are examples to experiment with, not built-in presets. Adjust sensitivity and the noise floor for your particular audio source.

| Desired response | Sensitivity | Noise floor | Attack | Release |
| --- | ---: | ---: | ---: | ---: |
| Balanced (default) | 2× | 0.005 | 15 ms | 200 ms |
| Fast, beat-reactive music | 3× | 0.002 | 5 ms | 100 ms |
| Smooth, flowing visual effects | 2× | 0.002 | 60 ms | 450 ms |
| Microphone and speech | 4× | 0.010 | 20 ms | 150 ms |

**Tip:** Start with the defaults, enable Diagnostics, and adjust one slider at a time. Set the noise floor first, then the sensitivity; tune attack and release last to achieve the motion you want. The raw RMS and peak meters remain unchanged by the four controls, while the envelope meter shows the processed result.

## How the projects fit together

| Project | Responsibility |
| --- | --- |
| MusicVisualizer.Domain | ProcessingSettings, AudioFrame and drawing contracts shared across projects |
| MusicVisualizer.Audio | NAudio 3.4 WASAPI recorder, format conversion, buffering and analysis |
| MusicVisualizer.Visualizations | Waveform, spectrum, artistic effects and color timing independent of WPF and capture |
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

- Verify the window opens in dark mode, the selector shows all six effects and sliders update labels and the live visualization.
- Compare the bass, midrange and treble regions with low, middle and high test tones; verify all three spectrum views switch live, go quiet on pause, and resize without clipping.
- Play and pause system audio. Check that RMS and peak fall to zero and the envelope decays. Compare diagnostics with the main trace.
- Switch to the microphone and speak. Check quiet-room gating, then test denied permission or a disconnected device and restart after restoring access.
- Exercise F11, Escape, resize, repeated start/stop and close during capture. Check for UI stalls, lingering microphone activity and device errors.
