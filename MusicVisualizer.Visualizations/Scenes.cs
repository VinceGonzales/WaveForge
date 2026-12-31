using MusicVisualizer.Domain;

namespace MusicVisualizer.Visualizations;

public abstract class Scene(TimeProvider clock) : IVisualization
{
    private long? last;
    public abstract string Name { get; }

    public void Draw(ICanvas canvas, AudioFrame frame)
    {
        if (canvas is not ISceneCanvas view || view.Width < 2 || view.Height < 2) return;
        long now = clock.GetTimestamp();
        double dt = Math.Clamp(clock.GetElapsedTime(last ?? now, now).TotalSeconds, 0, .08);
        last = now;
        Render(view, frame, dt);
    }

    protected abstract void Render(ISceneCanvas view, AudioFrame frame, double dt);

    protected static double Level(AudioFrame frame, double position)
    {
        var bands = frame.Spectrum.Span;
        if (bands.IsEmpty) return 0;
        double x = Math.Clamp(position, 0, 1) * (bands.Length - 1);
        int i = (int)x;
        double a = bands[i].Level, b = bands[Math.Min(i + 1, bands.Length - 1)].Level;
        return Math.Sqrt(Math.Clamp(a + (b - a) * (x - i), 0, 1));
    }
}

public sealed class Mirror(TimeProvider clock) : Scene(clock)
{
    public override string Name => "Mirror";
    protected override void Render(ISceneCanvas view, AudioFrame frame, double dt)
    {
        int half = Math.Clamp((int)(view.Width / 16), 1, 60);
        for (int i = 0; i < half; i++)
        {
            double t = (i + .5) / half;
            double v = Level(frame, t);
            double height = .01 + .91 * v;
            double width = .31 * view.Width / half;
            view.Bar(.5 - .5 * t, height, width, t, .42 + .58 * v);
            view.Bar(.5 + .5 * t, height, width, t, .42 + .58 * v);
        }
    }
}

public sealed class Dots(TimeProvider clock) : Scene(clock)
{
    public override string Name => "Dots";
    protected override void Render(ISceneCanvas view, AudioFrame frame, double dt)
    {
        double pitch = Math.Max(12, Math.Sqrt(view.Width * view.Height / 2304));
        int columns = Math.Clamp((int)(view.Width / pitch), 1, 144);
        int rows = Math.Clamp((int)(view.Height / pitch), 1, 64);
        double radius = .47 * Math.Min(view.Width / columns, view.Height / rows);
        for (int x = 0; x < columns; x++)
        {
            double level = Level(frame, x / (double)Math.Max(1, columns - 1)) * rows;
            for (int y = 0; y < rows; y++)
            {
                double light = Math.Clamp(level - y, 0, 1);
                view.Dot(new((x + .5) / columns, 1 - (y + .5) / rows),
                    radius, y / (double)Math.Max(1, rows - 1), .08 + .92 * light);
            }
        }
    }
}

public sealed class Sphere(TimeProvider clock) : Scene(clock)
{
    private const int Count = 1000;
    private static readonly (double X, double Y, double Z)[] points = Enumerable.Range(0, Count)
        .Select(i =>
        {
            double y = (2d * i + 1) / Count - 1;
            double r = Math.Sqrt(1 - y * y);
            var (s, c) = Math.SinCos(i * Math.PI * (3 - Math.Sqrt(5)));
            return (r * c, y, r * s);
        }).ToArray();
    private double angle, time, pulse;
    public override string Name => "Sphere";

    protected override void Render(ISceneCanvas view, AudioFrame frame, double dt)
    {
        time += dt;
        pulse += (frame.Pulse - pulse) * (1 - Math.Exp(-dt / .035));
        angle += dt * (.3 + Level(frame, .47) + 1.6 * pulse);
        var (sy, cy) = Math.SinCos(angle);
        var (sx, cx) = Math.SinCos(.42 + .28 * Math.Sin(time * .35));
        double size = Math.Min(view.Width, view.Height);
        double baseRadius = .28 + .035 * frame.Envelope + .02 * pulse;
        foreach (var (x, y, z) in points)
        {
            double latitude = Math.Abs(y);
            double v = Level(frame, latitude * .9);
            double r = baseRadius + .07 * v;
            double rotated = cy * z - sy * x;
            double depth = sx * y + cx * rotated;
            double scale = r / (1 + depth * r * .8);
            var center = new Vertex(.5 + (cy * x + sy * z) * scale * size / view.Width,
                .5 + (cx * y - sx * rotated) * scale * size / view.Height);
            view.Dot(center, Math.Clamp(size / 125, 2, 9) * (.72 + .55 * v - .23 * depth),
                latitude, (.62 - .34 * depth) * (.72 + .28 * pulse + .16 * v));
        }
    }
}
