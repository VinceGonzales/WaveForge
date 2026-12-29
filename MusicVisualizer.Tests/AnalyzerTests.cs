using MusicVisualizer.Domain;
using MusicVisualizer.Audio;
using NAudio.Wave;

namespace MusicVisualizer.Tests;

public class AnalyzerTests
{
    private sealed class Clock : TimeProvider
    {
        public long Milliseconds { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    [Fact]
    public void PacketsCanSplitWindowsWithoutChangingPublishedSamples()
    {
        var analyzer = new Analyzer(200, clock: new Clock());
        analyzer.Push([1, 0]);
        Assert.Equal(AudioFrame.Empty, analyzer.Snapshot());
        analyzer.Push([-.5f, 0, 1]);
        var first = analyzer.Snapshot();
        analyzer.Push([1, 1, 1]);
        Assert.Equal(Math.Sqrt(1.25 / 4), first.Rms, 8);
        Assert.Equal(1, first.Peak);
        Assert.Equal(-.5f, first.Samples.Span[2]);
        Assert.Equal(1, analyzer.Snapshot().Rms);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(40)]
    public void TimeConstantsAreIndependentOfWindowSize(int ms)
    {
        var analyzer = new Analyzer(1000, ms, new Clock());
        analyzer.Push(Enumerable.Repeat(1f, 40).ToArray());
        double level = 1 - Math.Exp(-40d / 15);
        Assert.Equal(level, analyzer.Snapshot().Envelope, 8);
        analyzer.Push(new float[200]);
        Assert.Equal(level / Math.E, analyzer.Snapshot().Envelope, 8);
    }

    [Fact]
    public void LiveGateAndGainDoNotChangeRawSignal()
    {
        var analyzer = new Analyzer(50, clock: new Clock()) { Settings = new(2, .3, 0, 0) };
        analyzer.Push([.25f]);
        Assert.Equal(0, analyzer.Snapshot().Envelope);
        analyzer.Settings = analyzer.Settings with { NoiseFloor = .125 };
        analyzer.Push([.25f]);
        Assert.Equal(.25, analyzer.Snapshot().Envelope);
        Assert.Equal(.25, analyzer.Snapshot().Rms);
    }

    [Fact]
    public void MissingLoopbackPacketsDecayOnceAndDiscardPartialWindow()
    {
        var clock = new Clock();
        var analyzer = new Analyzer(100, clock: clock) { Settings = new(AttackMs: 0) };
        analyzer.Push([1, 1, 1]);
        clock.Milliseconds = 320;
        Assert.Equal(0, analyzer.Snapshot().Peak);
        Assert.Equal(1 / Math.E, analyzer.Snapshot().Envelope, 8);
        analyzer.Push([0]);
        Assert.Equal(0, analyzer.Snapshot().Peak);
    }

    [Fact]
    public void DecoderAveragesStereoAndSignExtends24Bit()
    {
        float[] result = new float[1];
        Decoder.Decode([0, 128, 0, 64], new WaveFormat(48000, 16, 2), result);
        Assert.Equal(-.25f, result[0]);
        Decoder.Decode([0, 0, 128], new WaveFormat(48000, 24, 1), result);
        Assert.Equal(-1f, result[0]);
    }

    [Fact]
    public void FloatPacketsAreFiniteAndBounded()
    {
        float[] result = new float[2];
        Decoder.Decode([.. BitConverter.GetBytes(float.NaN), .. BitConverter.GetBytes(2f)],
            WaveFormat.CreateIeeeFloatWaveFormat(44100, 1), result);
        Assert.Equal(new float[] { 0, 1 }, result);
    }
}
