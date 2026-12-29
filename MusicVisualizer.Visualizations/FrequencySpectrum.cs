using MusicVisualizer.Domain;

namespace MusicVisualizer.Visualizations;

/// <summary>All spectrum styles consume the same precomputed audio bands.</summary>
public sealed class FrequencySpectrum(SpectrumStyle style) : IVisualization
{
    public string Name => style switch
    {
        SpectrumStyle.Bars => "Spectrum · EQ bars",
        SpectrumStyle.Line => "Spectrum · line",
        SpectrumStyle.Radial => "Spectrum · radial",
        _ => "Spectrum"
    };

    public void Draw(ICanvas canvas, AudioFrame frame) => canvas.Spectrum(frame.Spectrum.Span, style);
}
