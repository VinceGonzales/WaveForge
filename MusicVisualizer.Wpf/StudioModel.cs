using MusicVisualizer.Domain;
using MusicVisualizer.Visualizations;

namespace MusicVisualizer.Wpf;

public sealed class StudioModel
{
    private readonly ColorCycle colors = new();
    public double ColorPeriod
    {
        get => colors.SecondsPerCycle;
        set => colors.SecondsPerCycle = value;
    }

    public IVisualization[] Visualizations { get; }

    public StudioModel()
    {
        Visualizations =
            [new Waveform(), new FrequencySpectrum(SpectrumStyle.Bars),
             new FrequencySpectrum(SpectrumStyle.Line), new FrequencySpectrum(SpectrumStyle.Radial),
             new PsychedelicTunnel(colors), new ParticleStorm(colors)];
        selected = Visualizations[0];
    }

    private IVisualization selected;
    public IVisualization Selected
    {
        get => selected;
        set
        {
            if (value == null || ReferenceEquals(selected, value)) return;
            selected = value;
            VisualizationChanged?.Invoke();
        }
    }
    public event Action? VisualizationChanged;
    public int WindowMs { get; init; } = 20;
    public int TargetFps { get; init; } = 60;
    public ProcessingSettings Settings { get; private set; } = new();
    public event Action<ProcessingSettings>? Changed;

    private void Update(ProcessingSettings settings)
    {
        Settings = settings;
        Changed?.Invoke(settings);
    }

    public double Gain
    {
        get => Settings.Sensitivity;
        set => Update(Settings with { Sensitivity = value });
    }

    public double Floor
    {
        get => Settings.NoiseFloor;
        set => Update(Settings with { NoiseFloor = value });
    }

    public double Attack
    {
        get => Settings.AttackMs;
        set => Update(Settings with { AttackMs = value });
    }

    public double Release
    {
        get => Settings.ReleaseMs;
        set => Update(Settings with { ReleaseMs = value });
    }
}
