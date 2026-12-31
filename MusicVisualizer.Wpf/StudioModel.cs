using System.IO;
using MusicVisualizer.Domain;
using MusicVisualizer.Visualizations;

namespace MusicVisualizer.Wpf;

public sealed class StudioModel
{
    private static readonly string preference = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WaveForge", "palette.txt");
    public PalettePreset[] Palettes { get; } = Enum.GetValues<PalettePreset>();
    public event Action? PaletteChanged;
    private PalettePreset palette;
    public PalettePreset Palette
    {
        get => palette;
        set
        {
            if (value == palette) return;
            palette = value;
            PaletteChanged?.Invoke();
        }
    }

    public void SavePalette()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(preference)!);
            File.WriteAllText(preference, palette.ToString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public FrameClock Clock { get; } = new();
    private readonly ColorCycle colors;
    public double ColorPeriod
    {
        get => colors.SecondsPerCycle;
        set => colors.SecondsPerCycle = value;
    }

    public IVisualization[] Visualizations { get; }

    public StudioModel()
    {
        try
        {
            if (File.Exists(preference) && Enum.TryParse<PalettePreset>(File.ReadAllText(preference), out var saved)
                && Enum.IsDefined(saved)) palette = saved;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        colors = new(Clock);
        Visualizations =
            [new Waveform(), new FrequencySpectrum(SpectrumStyle.Bars),
             new FrequencySpectrum(SpectrumStyle.Line), new FrequencySpectrum(SpectrumStyle.Radial),
             new PsychedelicTunnel(colors, Clock), new ParticleStorm(colors, Clock),
            new Mirror(Clock), new Dots(Clock), new Sphere(Clock), new Terrain(Clock)];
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
