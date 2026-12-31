using MusicVisualizer.Audio;
using MusicVisualizer.Domain;
using MusicVisualizer.Visualizations;

namespace MusicVisualizer.Tests;

public class PresentationTests
{
    private sealed class Clock : TimeProvider
    {
        public long Ms;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Ms;
    }

    [Fact]
    public void HalfWindowInterpolatesLevelsAndRetainsRawData()
    {
        var clock = new Clock();
        var analyzer = new Analyzer(48000, clock: clock) { Settings = new(10, 0, 0, 0) };
        analyzer.Push(new float[960]);
        clock.Ms = 20;
        analyzer.Push(Enumerable.Range(0, 960).Select(i => (float)Math.Sin(i * Math.Tau / 480)).ToArray());
        var latest = analyzer.Snapshot();
        Assert.True(latest.Pulse > 0);
        clock.Ms = 30;
        var half = analyzer.Presentation();
        Assert.Equal(latest.Samples, half.Samples);
        Assert.Equal(latest.Pulse, half.Pulse);
        for (int i = 0; i < latest.Spectrum.Length; i++)
            Assert.Equal(latest.Spectrum.Span[i].Level / 2, half.Spectrum.Span[i].Level, 8);
        clock.Ms = 40;
        Assert.Same(latest, analyzer.Presentation());
        clock.Ms = 1500;
        Assert.True(analyzer.Presentation().Pulse < .001);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(144)]
    public void ClockRejectsDuplicatesAndIgnoresPausedTime(int hz)
    {
        var clock = new FrameClock();
        int count = 0;
        for (int i = 0; i <= hz * 10; i++)
        {
            var t = TimeSpan.FromSeconds(i / (double)hz);
            if (clock.Advance(t, 60)) count++;
            Assert.False(clock.Advance(t, 60));
        }
        Assert.InRange(count, 600, 601);
        var last = clock.GetTimestamp();
        clock.Resume();
        Assert.True(clock.Advance(TimeSpan.FromHours(1), 60));
        Assert.Equal(last, clock.GetTimestamp());
    }

    [Fact]
    public void PresetsPreserveOriginalAndWrapAnimatedColors()
    {
        var presets = Enum.GetValues<PalettePreset>();
        Assert.Equal(6, presets.Length);
        Assert.Equal(0x2DD4BF, Palette.Sample(PalettePreset.Original, .25, 0x2DD4BF));
        Assert.Equal(0xFF3B3B, Palette.Animated(PalettePreset.Original, 0));
        Assert.Equal(6, presets.Select(p => Palette.Sample(p, .5, 0)).Distinct().Count());
        foreach (var preset in presets)
        {
            Assert.Equal(Palette.Animated(preset, 0), Palette.Animated(preset, 360));
            Assert.Equal(Palette.Sample(preset, 1, 0), Palette.Sample(preset, 2, 0));
        }
    }

    [Fact]
    public void AllTenEffectsDrawAcrossSilenceAndSaturation()
    {
        var clock = new Clock();
        var effects = VisualizerCatalog.Create(new(clock), clock);
        Assert.Equal(10, effects.Length);
        Assert.Equal(10, effects.Select(v => v.Name).Distinct().Count());
        var canvas = new Canvas();
        var loud = new AudioFrame(new float[960], 1, 1, 1, 48000)
        {
            Spectrum = Enumerable.Repeat(new SpectrumBand(80, 120, 1, 1), 48).ToArray(),
            Pulse = 1
        };
        foreach (var frame in new[] { AudioFrame.Empty, loud, loud, AudioFrame.Empty })
            foreach (var effect in effects)
            {
                canvas.Count = 0;
                clock.Ms += 17;
                effect.Draw(canvas, frame);
                Assert.InRange(canvas.Count, 1, 2304);
            }
    }

    [Fact]
    public void MirrorPairsMatchAndDotGridStaysBoundedAt4K()
    {
        var canvas = new Canvas();
        var frame = AudioFrame.Empty with { Spectrum = new SpectrumBand[] { new(80, 100, 1, 1), new(400, 500, 0, 0) } };
        new Mirror(new Clock()).Draw(canvas, frame);
        Assert.Equal(120, canvas.Count);
        canvas.Count = 0;
        new Dots(new Clock()).Draw(canvas, frame);
        Assert.InRange(canvas.Count, 1, 2304);
    }

    [Fact]
    public void TerrainScrollAndSphereRotationAgreeAcrossFrameRates()
    {
        Canvas Render(int fps)
        {
            var clock = new Clock();
            var terrain = new Terrain(clock);
            var sphere = new Sphere(clock);
            var canvas = new Canvas();
            for (int i = 0; i <= fps; i++)
            {
                clock.Ms = i * 1000 / fps;
                sphere.Draw(canvas, AudioFrame.Empty);
                terrain.Draw(canvas, AudioFrame.Empty);
            }
            return canvas;
        }
        var slow = Render(30);
        var fast = Render(120);
        Assert.Equal(slow.LastDot.X, fast.LastDot.X, 8);
        Assert.Equal(slow.LastDot.Y, fast.LastDot.Y, 8);
        Assert.Equal(slow.LastRow.Y, fast.LastRow.Y, 8);
    }

    [Fact]
    public void SustainedBassDoesNotRetriggerAndNoiseFloorSuppressesOnsets()
    {
        var tone = Enumerable.Range(0, 960).Select(i => (float)(.5 * Math.Sin(i * Math.Tau / 480))).ToArray();
        var analyzer = new Analyzer(48000);
        var gated = new Analyzer(48000) { Settings = new(1, .9, 0, 0) };
        double peak = 0;
        for (int i = 0; i < 100; i++)
        {
            analyzer.Push(tone);
            gated.Push(tone);
            peak = Math.Max(peak, analyzer.Snapshot().Pulse);
            Assert.Equal(0, gated.Snapshot().Pulse);
        }
        Assert.True(peak > .1);
        Assert.True(analyzer.Snapshot().Pulse < .001);
    }

    private sealed class Canvas : IArtCanvas, ISceneCanvas
    {
        public double Width => 3840;
        public double Height => 2160;
        public int Count;
        public Vertex LastDot, LastRow;
        private double left, previousHeight;
        private static void Check(Vertex p) => Assert.True(double.IsFinite(p.X) && double.IsFinite(p.Y));
        public void Trace(ReadOnlySpan<float> heights) => Count++;
        public void Spectrum(ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style) => Count++;
        public void Bar(double x, double height, double width, double color, double light)
        {
            if (Count++ % 2 == 0) (left, previousHeight) = (x, height);
            else
            {
                Assert.Equal(1, x + left, 8);
                Assert.Equal(previousHeight, height);
            }
        }
        public void Dot(Vertex center, double radius, double color, double light)
        {
            LastDot = center;
            Check(center);
            Assert.True(radius > 0);
            Count++;
        }
        public void Horizon(double y, double radius) => Assert.InRange(radius, .1, .2);
        public void Ridge(ReadOnlySpan<Vertex> points, double color, double light, bool glow)
        {
            if (points.Length > 2) LastRow = points[0];
            foreach (var point in points) Check(point);
            Count++;
        }
        public void Ring(ReadOnlySpan<Vertex> points, double hue, double intensity, double width) =>
            Ridge(points, hue, intensity, true);
        public void Spark(Vertex tail, Vertex head, double hue, double intensity, double size)
        {
            Check(tail);
            Check(head);
            Count++;
        }
    }
}
