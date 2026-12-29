using MusicVisualizer.Domain;
using MusicVisualizer.Visualizations;

namespace MusicVisualizer.Tests;

public class WaveformTests
{
    private sealed class Canvas : ICanvas
    {
        public float[] Points { get; private set; } = [];
        public void Trace(ReadOnlySpan<float> heights) => Points = heights.ToArray();
        public void Spectrum(ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style) => throw new NotSupportedException();
    }

    [Fact]
    public void TraceTracksEnvelopeAndClearsOnSilence()
    {
        var canvas = new Canvas();
        var effect = new Waveform();
        effect.Draw(canvas, new(new float[] { -1, 1, -1, 1 }, 1, 1, .4, 48000));
        Assert.Equal(.4f, canvas.Points[0]);
        Assert.True(canvas.Points.Min() < -.39f);
        Assert.All(canvas.Points, point => Assert.InRange(point, -.4f, .4f));
        effect.Draw(canvas, AudioFrame.Empty);
        Assert.All(canvas.Points, point => Assert.Equal(0, point));
    }
}
