using MusicVisualizer.Domain;

namespace MusicVisualizer.Visualizations;

public abstract class ArtisticEffect(ColorCycle colors, TimeProvider clock) : IVisualization
{
    public abstract string Name { get; }
    private long last = clock.GetTimestamp();
    protected double Time, Rotation, Bass, Mid, Treble, Hue, Pulse;

    protected static double Follow(double value, double target, double dt, double tau) =>
        target + (value - target) * Math.Exp(-dt / tau);

    public void Draw(ICanvas canvas, AudioFrame frame)
    {
        if (canvas is not IArtCanvas art) return;
        long now = clock.GetTimestamp();
        // Avoid large physics steps after switching effects or pausing capture.
        double dt = Math.Min(.08, clock.GetElapsedTime(last, now).TotalSeconds);
        last = now;
        double bass = 0, mid = 0, high = 0;
        foreach (var band in frame.Spectrum.Span)
        {
            if (band.CenterHz < 250) bass = Math.Max(bass, band.Level);
            else if (band.CenterHz < 4000) mid = Math.Max(mid, band.Level);
            else high = Math.Max(high, band.Level);
        }
        Bass = Follow(Bass, bass, dt, .035);
        Mid = Follow(Mid, mid, dt, .05);
        Treble = Follow(Treble, high, dt, .025);
        Pulse = Follow(Pulse, frame.Pulse, dt, .025);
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
    private static readonly (double Sin, double Cos, double Petal, double Wave, double Offset)[] circle =
        Enumerable.Range(0, 144).Select(i =>
        {
            double a = i * Math.Tau / 144;
            return (Math.Sin(a), Math.Cos(a), Math.Cos(6 * a), Math.Sin(24 * a), Math.Cos(24 * a));
        }).ToArray();

    public override string Name => "Psychedelic Tunnel";

    protected override void Render(IArtCanvas art, double dt)
    {
        Span<Vertex> points = stackalloc Vertex[circle.Length];
        var (phaseSin, phaseCos) = Math.SinCos(Time * 5);
        for (int i = 0; i < 32; i++)
        {
            double z = (i / 32d + Time * .15) % 1;
            double radius = .11 / (1.025 - z) * (1 + Bass * .52);
            double twist = Rotation + z * (2.6 + Mid * 2);
            double x = .38 * (1 - z) * Math.Sin(Time * .55 + z * 3);
            double y = .28 * (1 - z) * Math.Cos(Time * .72 + z * 4);
            var (st, ct) = Math.SinCos(twist);
            for (int j = 0; j < points.Length; j++)
            {
                var p = circle[j];
                double r = radius * (1 + (.075 + .13 * Mid) * p.Petal
                    + .045 * Treble * (p.Wave * phaseCos + p.Offset * phaseSin));
                points[j] = new(x + r * (p.Cos * ct - p.Sin * st), y + r * (p.Sin * ct + p.Cos * st));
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
    private static readonly (double Depth, double Angle, double Hue)[] seeds =
        Enumerable.Range(0, 640).Select(i => (.35 + .65 * (i * .75487766 % 1),
            i % 5 * Math.Tau / 5 + .48 * Math.Sin(i * 71), (double)(i % 5 * 24 + i % 17))).ToArray();
    private double burst, velocity;

    protected override void Render(IArtCanvas art, double dt)
    {
        burst = Follow(burst, Pulse, dt, Pulse > burst ? .02 : .09);
        velocity = Follow(velocity, .09 + burst * 1.25 + Bass * .2, dt, .035);
        for (int i = 0; i < ages.Length; i++)
        {
            var (depth, offset, tint) = seeds[i];
            double speed = velocity * depth;
            double age = ages[i] = (ages[i] + speed * dt) % 1;
            double angle = offset
                + Rotation + age * 5 + .5 * Math.Sin(Time + depth * 6);
            double radius = .035 + age * age * (1.6 + depth);
            double trail = .045 * (.32 + 2.4 * Mid + speed * 5);
            double fade = Math.Min(1, 8 * Math.Min(age, 1 - age));
            double light = .57 + Treble * (.24 + .19 * Math.Sin(i + Time * 9));
            art.Spark(Project(radius * Math.Exp(-speed * .16), angle - trail), Project(radius, angle),
                ColorCycle.Wrap(Hue + tint), fade * light * depth, .55 + depth * depth * 2.1);
        }
    }

    private static Vertex Project(double radius, double angle) =>
        new(1.23 * radius * Math.Cos(angle), .81 * radius * Math.Sin(angle));
}
