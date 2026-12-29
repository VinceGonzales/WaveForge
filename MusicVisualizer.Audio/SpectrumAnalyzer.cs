using System.Numerics;
using MusicVisualizer.Domain;

namespace MusicVisualizer.Audio;

/// <summary>
/// Keeps a rolling Hann-windowed FFT independent of the shorter RMS windows.
/// Band RMS uses one-sided power, including fractional overlaps at band edges.
/// </summary>
internal sealed class SpectrumAnalyzer
{
    internal const int FftSize = 4096;
    internal const int BandCount = 48;
    private readonly float[] history = new float[FftSize];
    private readonly double[] window = new double[FftSize];
    private readonly Complex[] fft = new Complex[FftSize];
    private readonly double[] powers = new double[FftSize / 2 + 1];
    private readonly Band[] bands;
    private readonly double powerScale;
    private int cursor;

    private readonly record struct Weight(int Bin, double Fraction);
    private sealed record Band(double LowerHz, double UpperHz, Weight[] Weights);

    public SpectrumAnalyzer(int sampleRate)
    {
        double windowEnergy = 0;
        for (int i = 0; i < FftSize; i++)
        {
            window[i] = .5 - .5 * Math.Cos(2 * Math.PI * i / FftSize);
            windowEnergy += window[i] * window[i];
        }
        powerScale = 1 / (FftSize * windowEnergy);
        double maximum = Math.Min(20000, sampleRate / 2d);
        if (maximum <= 20)
        {
            bands = [];
            return;
        }

        // Allocate logarithmic bands once; the display never needs to calculate an FFT.
        double binWidth = sampleRate / (double)FftSize;
        bands = new Band[BandCount];
        for (int i = 0; i < bands.Length; i++)
        {
            double lower = 20 * Math.Pow(maximum / 20, i / (double)BandCount);
            double upper = 20 * Math.Pow(maximum / 20, (i + 1d) / BandCount);
            List<Weight> weights = [];
            // Distribute each FFT bin's energy by its overlap with the band.
            // DC is omitted; the Nyquist bin occupies a half-width interval.
            int first = Math.Max(1, (int)Math.Floor(lower / binWidth - .5));
            int last = Math.Min(FftSize / 2, (int)Math.Ceiling(upper / binWidth + .5));
            for (int k = first; k <= last; k++)
            {
                double left = (k - .5) * binWidth;
                double right = Math.Min((k + .5) * binWidth, sampleRate / 2d);
                double overlap = Math.Min(upper, right) - Math.Max(lower, left);
                if (overlap > 0) weights.Add(new(k, overlap / (right - left)));
            }
            bands[i] = new(lower, upper, weights.ToArray());
        }
    }

    public void ClearHistory()
    {
        Array.Clear(history);
        cursor = 0;
    }

    public SpectrumBand[] Process(ReadOnlySpan<float> samples, ProcessingSettings settings,
        ReadOnlySpan<SpectrumBand> previous, double elapsedMs)
    {
        if (bands.Length == 0) return [];
        foreach (float sample in samples)
        {
            history[cursor] = sample;
            cursor = (cursor + 1) % FftSize;
        }

        // cursor points at the oldest sample; while warming up, history is zero-padded.
        for (int i = 0; i < FftSize; i++)
            fft[i] = new(history[(cursor + i) % FftSize] * window[i], 0);
        Transform(fft);
        for (int k = 1; k < powers.Length; k++)
        {
            Complex bin = fft[k];
            double factor = k == FftSize / 2 ? 1 : 2;
            powers[k] = (bin.Real * bin.Real + bin.Imaginary * bin.Imaginary) * factor * powerScale;
        }

        var result = new SpectrumBand[bands.Length];
        for (int i = 0; i < result.Length; i++)
        {
            Band band = bands[i];
            double power = 0;
            foreach (Weight weight in band.Weights) power += powers[weight.Bin] * weight.Fraction;
            double rms = Math.Sqrt(power);
            double target = Math.Clamp((rms - settings.NoiseFloor) * settings.Sensitivity, 0, 1);
            double old = previous.Length == result.Length ? previous[i].Level : 0;
            double tau = target > old ? settings.AttackMs : settings.ReleaseMs;
            result[i] = new(band.LowerHz, band.UpperHz, rms,
                Smooth(old, target, elapsedMs, tau));
        }
        return result;
    }

    // Produce a new frame for missing loopback packets; polling must not accumulate decay.
    public static SpectrumBand[] Decay(ReadOnlySpan<SpectrumBand> previous, double elapsedMs, double releaseMs)
    {
        var result = new SpectrumBand[previous.Length];
        for (int i = 0; i < result.Length; i++)
            result[i] = previous[i] with { Rms = 0, Level = Smooth(previous[i].Level, 0, elapsedMs, releaseMs) };
        return result;
    }

    private static double Smooth(double previous, double target, double elapsedMs, double tau) =>
        tau == 0 ? target : target + (previous - target) * Math.Exp(-elapsedMs / tau);

    // In-place radix-2 Cooley–Tukey FFT: bit-reversal followed by butterfly stages.
    private static void Transform(Complex[] values)
    {
        int n = values.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            while ((j & bit) != 0) { j ^= bit; bit >>= 1; }
            j ^= bit;
            if (i < j) (values[i], values[j]) = (values[j], values[i]);
        }
        for (int size = 2; size <= n; size <<= 1)
        {
            double angle = -2 * Math.PI / size;
            Complex step = new(Math.Cos(angle), Math.Sin(angle));
            int half = size / 2;
            for (int start = 0; start < n; start += size)
            {
                Complex twiddle = Complex.One;
                for (int j = 0; j < half; j++)
                {
                    Complex even = values[start + j];
                    Complex odd = values[start + j + half] * twiddle;
                    values[start + j] = even + odd;
                    values[start + j + half] = even - odd;
                    twiddle *= step;
                }
            }
        }
    }
}
