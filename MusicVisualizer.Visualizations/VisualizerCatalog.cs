using MusicVisualizer.Domain;

namespace MusicVisualizer.Visualizations;

public static class VisualizerCatalog
{
    public static IVisualization[] Create(ColorCycle colors, TimeProvider clock) =>
            [new Waveform(), new FrequencySpectrum(SpectrumStyle.Bars),
            new FrequencySpectrum(SpectrumStyle.Line), new FrequencySpectrum(SpectrumStyle.Radial),
            new PsychedelicTunnel(colors, clock), new ParticleStorm(colors, clock),
            new Mirror(clock), new Dots(clock), new Sphere(clock), new Terrain(clock)];
}
