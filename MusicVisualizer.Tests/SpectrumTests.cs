using MusicVisualizer.Audio;
using MusicVisualizer.Domain;
using MusicVisualizer.Visualizations;

namespace MusicVisualizer.Tests;

public class SpectrumTests
{
    private sealed class Clock : TimeProvider
    {
        public long Milliseconds { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    private static float[] Tone(int rate, double hz, double amplitude = .6, int milliseconds = 200) =>
        Enumerable.Range(0, rate * milliseconds / 1000)
            .Select(i => (float)(amplitude * Math.Sin(2 * Math.PI * hz * i / rate))).ToArray();

    [Theory]
    [InlineData(48000, 100, 20, 250)]
    [InlineData(48000, 1000, 250, 4000)]
    [InlineData(44100, 8000, 4000, 20000)]
    public void ToneEnergyAppearsInExpectedFrequencyGroup(int rate, int hz, int lower, int upper)
    {
        var analyzer = new Analyzer(rate, clock: new Clock())
            { Settings = new(1, 0, 0, 0) };
        analyzer.Push(Tone(rate, hz));
        var bands = analyzer.Snapshot().Spectrum.ToArray();
        Assert.Equal(48, bands.Length);
        Assert.InRange(bands.MaxBy(b => b.Rms).CenterHz, (double)lower, upper);
        double groupPower = bands.Where(b => b.CenterHz >= lower && b.CenterHz < upper)
            .Sum(b => b.Rms * b.Rms);
        double totalPower = bands.Sum(b => b.Rms * b.Rms);
        Assert.InRange(Math.Sqrt(totalPower), .415, .435); // 0.6 / sqrt(2)
        Assert.True(groupPower / totalPower > .95);
        Assert.All(bands, b => Assert.Equal(b.Rms, b.Level, 8));
    }

    [Fact]
    public void SpectrumIsLogSpacedAndDoesNotExceedNyquist()
    {
        var analyzer = new Analyzer(16000, clock: new Clock());
        analyzer.Push(Tone(16000, 1000));
        var bands = analyzer.Snapshot().Spectrum.ToArray();
        Assert.Equal(20, bands[0].LowerHz, 8);
        Assert.Equal(8000, bands[^1].UpperHz, 8);
        for (int i = 1; i < bands.Length; i++)
        {
            Assert.Equal(bands[i - 1].UpperHz, bands[i].LowerHz, 8);
            Assert.Equal(bands[0].UpperHz / bands[0].LowerHz,
                bands[i].UpperHz / bands[i].LowerHz, 8);
        }
    }

    [Fact]
    public void PacketBoundariesDoNotChangeBandHistoryOrSmoothing()
    {
        var samples = Tone(48000, 180);
        var whole = new Analyzer(48000, clock: new Clock());
        var split = new Analyzer(48000, clock: new Clock());
        whole.Push(samples);
        for (int i = 0; i < samples.Length; i += 317)
            split.Push(samples.AsSpan(i, Math.Min(317, samples.Length - i)));
        Assert.Equal(whole.Snapshot().Spectrum.ToArray(), split.Snapshot().Spectrum.ToArray());
    }

    [Fact]
    public void AttackIsAppliedIndependentlyToEachBand()
    {
        var analyzer = new Analyzer(48000, clock: new Clock())
            { Settings = new(1, 0, 40, 200) };
        analyzer.Push(Tone(48000, 1000, milliseconds: 20));
        var bands = analyzer.Snapshot().Spectrum.ToArray();
        Assert.True(bands.Max(b => b.Rms) > 0);
        foreach (var band in bands)
            Assert.Equal(band.Rms * (1 - Math.Exp(-20d / 40)), band.Level, 8);
    }

    [Fact]
    public void MissingPacketsDecayWithoutMutatingPublishedBands()
    {
        var clock = new Clock();
        var analyzer = new Analyzer(48000, clock: clock)
            { Settings = new(1, 0, 0, 200) };
        analyzer.Push(Tone(48000, 1000));
        var first = analyzer.Snapshot().Spectrum;
        var original = first.ToArray();
        clock.Milliseconds = 320; // after 120 ms grace, one 200 ms release
        var silence = analyzer.Snapshot().Spectrum.ToArray();
        var repeated = analyzer.Snapshot().Spectrum.ToArray();
        for (int i = 0; i < original.Length; i++)
        {
            Assert.Equal(0, silence[i].Rms);
            Assert.Equal(original[i].Level / Math.E, silence[i].Level, 8);
            Assert.Equal(silence[i], repeated[i]);
            Assert.Equal(original[i], first.Span[i]);
        }
        analyzer.Push(new float[960]);
        Assert.All(analyzer.Snapshot().Spectrum.ToArray(), b => Assert.Equal(0, b.Rms, 8));
    }

    [Fact]
    public void LiveGateAndGainAffectOnlyProcessedBandAmplitude()
    {
        var analyzer = new Analyzer(48000, clock: new Clock())
            { Settings = new(2, .1, 0, 0) };
        analyzer.Push(Tone(48000, 1000, .05));
        var quiet = analyzer.Snapshot().Spectrum.ToArray();
        Assert.True(quiet.Max(b => b.Rms) > 0);
        Assert.All(quiet, b => Assert.Equal(0, b.Level));

        analyzer.Settings = new(2, 0, 0, 0);
        analyzer.Push(Tone(48000, 1000, .05));
        Assert.All(analyzer.Snapshot().Spectrum.ToArray(), b =>
            Assert.Equal(Math.Clamp(2 * b.Rms, 0, 1), b.Level, 8));
    }

    [Theory]
    [InlineData(SpectrumStyle.Bars)]
    [InlineData(SpectrumStyle.Line)]
    [InlineData(SpectrumStyle.Radial)]
    public void VisualizerPassesSameAnalyzedBandsToCanvas(SpectrumStyle style)
    {
        var canvas = new Canvas();
        var bands = new SpectrumBand[] { new(20, 40, .2, .3), new(40, 80, .1, .2) };
        new FrequencySpectrum(style).Draw(canvas, AudioFrame.Empty with { Spectrum = bands });
        Assert.Equal(style, canvas.Style);
        Assert.Equal(bands, canvas.Bands);
    }

    private sealed class Canvas : ICanvas
    {
        public SpectrumStyle Style { get; private set; }
        public SpectrumBand[] Bands { get; private set; } = [];
        public void Trace(ReadOnlySpan<float> heights) => throw new NotSupportedException();
        public void Spectrum(ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style)
        {
            Bands = bands.ToArray();
            Style = style;
        }
    }
}
