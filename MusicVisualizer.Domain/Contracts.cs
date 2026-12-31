namespace MusicVisualizer.Domain;

public enum AudioSource { SystemAudio, Microphone }

public sealed record ProcessingSettings(double Sensitivity = 2, double NoiseFloor = .005,
    double AttackMs = 15, double ReleaseMs = 200);

public sealed record AudioFrame(ReadOnlyMemory<float> Samples, double Rms, double Peak,
    double Envelope, int SampleRate)
{
    // Logarithmic frequency bands. Like Samples, published buffers are never mutated.
    public ReadOnlyMemory<SpectrumBand> Spectrum { get; init; }

    public double Pulse { get; init; }
    public static readonly AudioFrame Empty = new(ReadOnlyMemory<float>.Empty, 0, 0, 0, 0);
}

public readonly record struct SpectrumBand(double LowerHz, double UpperHz, double Rms, double Level)
{
    public double CenterHz => Math.Sqrt(LowerHz * UpperHz);
}

public enum SpectrumStyle { Bars, Line, Radial }

// Coordinates are normalized to the viewport. The host owns graphics resources.
public interface ICanvas
{
    void Trace(ReadOnlySpan<float> heights);
    void Spectrum(ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style);
}

public interface IVisualization
{
    string Name { get; }
    void Draw(ICanvas canvas, AudioFrame frame);
}

// Origin at viewport center, one unit is half the shorter side.
public readonly record struct Vertex(double X, double Y);

public interface IArtCanvas : ICanvas
{
    void Ring(ReadOnlySpan<Vertex> points, double hue, double intensity, double width);
    void Spark(Vertex tail, Vertex head, double hue, double intensity, double size);
}

// Scene coordinates are fractions of the viewport. Radii and stroke sizes are in DIPs.
public interface ISceneCanvas : ICanvas
{
    double Width { get; }
    double Height { get; }
    void Bar(double x, double height, double width, double color, double light);
    void Dot(Vertex center, double radius, double color, double light);
    void Horizon(double y, double radius);
    void Ridge(ReadOnlySpan<Vertex> points, double color, double light, bool glow);
}
