namespace MusicVisualizer.Visualizations;

public sealed class ColorCycle
{
    private readonly TimeProvider clock;
    private long origin;
    private double phase;
    private double period = 30;

    public ColorCycle(TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        origin = this.clock.GetTimestamp();
    }

    public double SecondsPerCycle
    {
        get => period;
        set
        {
            if (!(value >= 5 && value <= 120)) throw new ArgumentOutOfRangeException(nameof(value));
            long now = clock.GetTimestamp();
            phase = At(now);
            origin = now;
            period = value;
        }
    }

    private double At(long now) => Wrap(phase + 360 * clock.GetElapsedTime(origin, now).TotalSeconds / period);
    public double Hue => At(clock.GetTimestamp());
    public static double Wrap(double degrees) => degrees - 360 * Math.Floor(degrees / 360);
}
