using MusicVisualizer.Audio;
using MusicVisualizer.Domain;
using MusicVisualizer.Visualizations;

namespace MusicVisualizer.Tests;

public class ArtTests
{
    private sealed class Clock : TimeProvider
    {
        public long Ms;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Ms;
    }

    [Fact]
    public void SpeedChangesPreservePhaseAndWrap()
    {
        var clock = new Clock();
        var cycle = new ColorCycle(clock);
        clock.Ms = 7500;
        Assert.Equal(90, cycle.Hue);
        cycle.SecondsPerCycle = 5;
        Assert.Equal(90, cycle.Hue);
        clock.Ms += 3750;
        Assert.Equal(0, cycle.Hue);
        cycle.SecondsPerCycle = 120;
        clock.Ms += 150000;
        Assert.Equal(90, cycle.Hue);
        Assert.Equal(345, ColorCycle.Wrap(-735));
        Assert.Throws<ArgumentOutOfRangeException>(() => cycle.SecondsPerCycle = 0);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(60)]
    [InlineData(144)]
    public void HueUsesElapsedTimeAtAnyFrameRate(int fps)
    {
        var clock = new Clock();
        var cycle = new ColorCycle(clock);
        for (int i = 0; i <= fps * 60; i++)
        {
            clock.Ms = i * 1000 / fps;
            Assert.Equal(clock.Ms % 30000 * .012, cycle.Hue, 8);
        }
    }

    private sealed class Canvas : IArtCanvas
    {
        public List<double> Hues = [];
        public List<double> Light = [];
        public List<Vertex> Positions = [];
        public void Trace(ReadOnlySpan<float> heights) => throw new NotSupportedException();
        public void Spectrum(ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style) => throw new NotSupportedException();
        public void Ring(ReadOnlySpan<Vertex> points, double hue, double intensity, double width) =>
            Spark(points[0], points[1], hue, intensity, width);
        public void Spark(Vertex tail, Vertex head, double hue, double intensity, double size)
        {
            Hues.Add(hue);
            Light.Add(intensity);
            Positions.Add(head);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TonesChangeMotionAndLightButNeverHue(bool tunnel)
    {
        Canvas Draw(int hz, int ms)
        {
            var clock = new Clock();
            var analyzer = new Analyzer(48000, clock: clock) { Settings = new(2, .005, 15, 200) };
            analyzer.Push(Enumerable.Range(0, 9600)
                .Select(i => (float)(.6 * Math.Sin(Math.Tau * hz * i / 48000))).ToArray());
            var cycle = new ColorCycle(clock);
            IVisualization effect = tunnel ? new PsychedelicTunnel(cycle, clock) : new ParticleStorm(cycle, clock);
            var canvas = new Canvas();
            clock.Ms = ms;
            effect.Draw(canvas, analyzer.Snapshot());
            return canvas;
        }

        var quiet = Draw(0, 16);
        var later = Draw(0, 64);
        Assert.Equal(tunnel ? 32 : 640, quiet.Hues.Count);
        Assert.NotEqual(quiet.Hues, later.Hues);
        Assert.NotEqual(quiet.Positions, later.Positions);
        foreach (int hz in new[] { 100, 1000, 8000 })
        {
            var loud = Draw(hz, 16);
            Assert.Equal(quiet.Hues, loud.Hues);
            if (hz == 8000) Assert.True(loud.Light.Sum() > quiet.Light.Sum());
            else Assert.NotEqual(quiet.Positions, loud.Positions);
        }
    }
}
