using MusicVisualizer.Domain;

namespace MusicVisualizer.Audio;

public sealed class Analyzer
{
    private readonly Lock gate = new();
    private readonly int rate;
    private readonly int size;
    private readonly TimeProvider clock;
    private readonly float[] silence;
    private readonly SpectrumAnalyzer spectrum;
    private bool gapCleared;
    private float[] pending;
    private int count;
    private long lastInput;
    private AudioFrame latest = AudioFrame.Empty;
    private volatile ProcessingSettings settings = new();

    public Analyzer(int sampleRate, int windowMs = 20, TimeProvider? clock = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowMs);
        rate = sampleRate;
        size = Math.Max(1, (int)Math.Round(rate * windowMs / 1000d));
        pending = new float[size];
        silence = new float[size];
        spectrum = new SpectrumAnalyzer(rate);
        this.clock = clock ?? TimeProvider.System;
        lastInput = this.clock.GetTimestamp();
    }

    public ProcessingSettings Settings
    {
        get => settings;
        set
        {
            if (!(value.Sensitivity >= 0 && double.IsFinite(value.Sensitivity)
                && value.NoiseFloor is >= 0 and <= 1
                && value.AttackMs is >= 0 and < double.PositiveInfinity
                && value.ReleaseMs is >= 0 and < double.PositiveInfinity))
                throw new ArgumentOutOfRangeException(nameof(value));
            settings = value;
        }
    }

    public void Push(ReadOnlySpan<float> mono)
    {
        if (mono.IsEmpty) return;
        lock (gate)
        {
            var now = clock.GetTimestamp();
            latest = WithSilence(now);
            lastInput = now;
            gapCleared = false;
            while (!mono.IsEmpty)
            {
                int take = Math.Min(size - count, mono.Length);
                mono[..take].CopyTo(pending.AsSpan(count));
                mono = mono[take..];
                count += take;
                if (count != size) continue;

                latest = Analyze(pending, settings);
                // Published buffers are never reused while a reader might hold them.
                pending = new float[size];
                count = 0;
            }
        }
    }

    public AudioFrame Snapshot()
    {
        lock (gate) return WithSilence(clock.GetTimestamp());
    }

    // Loopback can stop delivering packets. Derive decay from the last input
    // timestamp, so polling more often never applies the same decay twice.
    private AudioFrame WithSilence(long now)
    {
        double gap = clock.GetElapsedTime(lastInput, now).TotalMilliseconds;
        double missing = gap - Math.Max(120, 2000d * size / rate);
        if (missing <= 0) return latest;
        if (!gapCleared)
        {
            count = 0;
            spectrum.ClearHistory();
            gapCleared = true;
        }
        var options = settings;
        return new(silence, 0, 0, Smooth(latest.Envelope, 0, missing, options.ReleaseMs), rate)
        {
            Spectrum = SpectrumAnalyzer.Decay(latest.Spectrum.Span, missing, options.ReleaseMs)
        };
    }

    private AudioFrame Analyze(float[] samples, ProcessingSettings options)
    {
        double energy = 0, peak = 0;
        foreach (double sample in samples)
        {
            energy += sample * sample;
            peak = Math.Max(peak, Math.Abs(sample));
        }
        double rms = Math.Sqrt(energy / size);
        double target = Math.Clamp((rms - options.NoiseFloor) * options.Sensitivity, 0, 1);
        double tau = target > latest.Envelope ? options.AttackMs : options.ReleaseMs;
        double elapsed = 1000d * size / rate;
        return new(samples, rms, peak, Smooth(latest.Envelope, target, elapsed, tau), rate)
        {
            Spectrum = spectrum.Process(samples, options, latest.Spectrum.Span, elapsed)
        };
    }

    private static double Smooth(double previous, double target, double elapsed, double tau) =>
        tau == 0 ? target : target + (previous - target) * Math.Exp(-elapsed / tau);
}
