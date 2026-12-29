using MusicVisualizer.Domain;

namespace MusicVisualizer.Visualizations;

public sealed class Waveform : IVisualization
{
    public string Name => "Waveform";
    private readonly float[] trace = new float[512];

    public void Draw(ICanvas canvas, AudioFrame frame)
    {
        var samples = frame.Samples.Span;
        if (samples.Length < 4 || frame.Peak == 0)
        {
            Array.Clear(trace);
        }
        else
        {
            // Trigger on a rising zero crossing to stabilize periodic signals.
            int margin = samples.Length / 4;
            int start = 0;
            for (int i = 1; i <= margin; i++)
            {
                if (samples[i - 1] <= 0 && samples[i] > 0)
                {
                    start = i;
                    break;
                }
            }
            double gain = frame.Envelope / frame.Peak;
            for (int i = 0; i < trace.Length; i++)
            {
                double position = start + i * (samples.Length - margin - 1d) / (trace.Length - 1);
                int left = Math.Min((int)position, samples.Length - 2);
                double value = samples[left] + (samples[left + 1] - samples[left]) * (position - left);
                trace[i] = (float)(value * gain);
            }
        }
        canvas.Trace(trace);
    }
}
