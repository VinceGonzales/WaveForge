namespace MusicVisualizer.Domain;

public enum AudioSource { SystemAudio, Microphone }

public sealed record ProcessingSettings(double Sensitivity = 2, double NoiseFloor = .005,
    double AttackMs = 15, double ReleaseMs = 200);

public sealed record AudioFrame(ReadOnlyMemory<float> Samples, double Rms, double Peak,
    double Envelope, int SampleRate)
{
    public static readonly AudioFrame Empty = new(ReadOnlyMemory<float>.Empty, 0, 0, 0, 0);
}

// Coordinates are normalized to the viewport. The host owns graphics resources.
public interface ICanvas
{
    void Trace(ReadOnlySpan<float> heights);
}

public interface IVisualization
{
    string Name { get; }
    void Draw(ICanvas canvas, AudioFrame frame);
}
