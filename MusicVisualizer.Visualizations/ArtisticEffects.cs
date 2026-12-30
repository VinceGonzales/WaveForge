using MusicVisualizer.Domain;

namespace MusicVisualizer.Visualizations;

public abstract class ArtisticEffect(ColorCycle colors, TimeProvider clock) : IVisualization
{
    public abstract string Name { get; }
    private long last = clock.GetTimestamp();
    protected double Time, Rotation, Bass, Mid, Treble, Hue;

    public void Draw(ICanvas canvas, AudioFrame frame)
    {
        if (canvas is not IArtCanvas art) return;
        long now = clock.GetTimestamp();
        // Avoid large physics steps after switching effects or pausing capture.
        double dt = Math.Min(.08, clock.GetElapsedTime(last, now).TotalSeconds);
        last = now;
        Bass = Mid = Treble = 0;
        foreach (var band in frame.Spectrum.Span)
        {
            if (band.CenterHz < 250) Bass = Math.Max(Bass, band.Level);
            else if (band.CenterHz < 4000) Mid = Math.Max(Mid, band.Level);
            else Treble = Math.Max(Treble, band.Level);
        }
        Time += dt;
        Rotation += dt * (.32 + 2.4 * Mid);
        Hue = colors.Hue;
        Render(art, dt);
    }

    protected abstract void Render(IArtCanvas art, double dt);
}

public sealed class PsychedelicTunnel(ColorCycle colors, TimeProvider? clock = null)
    : ArtisticEffect(colors, clock ?? TimeProvider.System)
{
    public override string Name => "Psychedelic Tunnel";

    protected override void Render(IArtCanvas art, double dt)
    {
        Span<Vertex> points = stackalloc Vertex[96];
        for (int i = 0; i < 32; i++)
        {
            double z = (i / 32d + Time * .15) % 1;
            double radius = .11 / (1.025 - z) * (1 + Bass * .52);
            double twist = Rotation + z * (2.6 + Mid * 2);
            double x = .38 * (1 - z) * Math.Sin(Time * .55 + z * 3);
            double y = .28 * (1 - z) * Math.Cos(Time * .72 + z * 4);
            for (int j = 0; j < points.Length; j++)
            {
                double a = Math.Tau * j / points.Length;
                double r = radius * (1 + (.075 + .13 * Mid) * Math.Cos(6 * a)
                    + .045 * Treble * Math.Sin(24 * a + Time * 5));
                var (sin, cos) = Math.SinCos(a + twist);
                points[j] = new(x + r * cos, y + r * sin);
            }
            double fade = Math.Min(1, Math.Min(z * 6, (1 - z) * 26));
            art.Ring(points, ColorCycle.Wrap(Hue + i * 11.25), fade * (.65 + .35 * Treble), .7 + z * z * 2);
        }
    }
}

public sealed class ParticleStorm(ColorCycle colors, TimeProvider? clock = null)
    : ArtisticEffect(colors, clock ?? TimeProvider.System)
{
    public override string Name => "Particle Storm";
    private readonly double[] ages = Enumerable.Range(0, 640).Select(i => i * .618033989 % 1).ToArray();
    private double previousBass, burst;

    protected override void Render(IArtCanvas art, double dt)
    {
        burst = Math.Min(1, burst * Math.Exp(-5 * dt) + Math.Max(0, Bass - previousBass));
        previousBass = Bass;
        for (int i = 0; i < ages.Length; i++)
        {
            double depth = .35 + .65 * (i * .75487766 % 1);
            double speed = (.09 + burst * 1.45) * depth;
            double age = ages[i] = (ages[i] + speed * dt) % 1;
            double angle = (i % 5) * Math.Tau / 5 + .48 * Math.Sin(i * 71)
                + Rotation + age * 5 + .5 * Math.Sin(Time + depth * 6);
            double radius = .035 + age * age * (1.6 + depth);
            double trail = .055 * (.32 + 2.4 * Mid + speed * 5);
            double fade = Math.Min(1, 8 * Math.Min(age, 1 - age));
            double light = .57 + Treble * (.24 + .19 * Math.Sin(i + Time * 9));
            art.Spark(Project(radius * Math.Exp(-speed * .16), angle - trail), Project(radius, angle),
                ColorCycle.Wrap(Hue + i % 5 * 24 + i % 17), fade * light * depth, .55 + depth * depth * 2.1);
        }
    }

    private static Vertex Project(double radius, double angle) =>
        new(1.23 * radius * Math.Cos(angle), .81 * radius * Math.Sin(angle));
}
