namespace MusicVisualizer.Visualizations;

// Advance only on accepted compositor ticks. Repainting a paused view costs no simulation time.
public sealed class FrameClock : TimeProvider
{
    private long ticks;
    private TimeSpan? last;
    private TimeSpan deadline;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => ticks;
    public void Resume() => last = null;

    public bool Advance(TimeSpan now, int fps)
    {
        var step = TimeSpan.FromSeconds(1d / fps);
        var tolerance = TimeSpan.FromMilliseconds(.5);
        if (last is { } previous)
        {
            if (now <= previous || now + tolerance < deadline) return false;
            ticks += Math.Min((now - previous).Ticks, TimeSpan.TicksPerMillisecond * 80);
        }
        if (last == null || now - deadline >= step) deadline = now;
        deadline += step;
        last = now;
        return true;
    }
}
