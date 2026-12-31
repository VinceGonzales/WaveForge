using System.Windows.Media;
using MusicVisualizer.Visualizations;

namespace MusicVisualizer.Wpf;

// One bounded resource set per active palette. The UI owns all brushes and pens.
internal sealed class Neon(PalettePreset preset)
{
    private readonly Color[] colors = Enumerable.Range(0, 360)
        .Select(i => Rgb(Palette.Animated(preset, i))).ToArray();
    private readonly Stroke?[,,] cache = new Stroke[360, 32, 3];
    public Pen? TraceSignal { get; } = Trace(preset, 2, 1);
    public Pen? TraceGlow { get; } = Trace(preset, 8, .15);
    private static Pen? Trace(PalettePreset preset, double thickness, double opacity)
    {
        if (preset == PalettePreset.Original) return null;
        var gradient = new LinearGradientBrush { EndPoint = new(1, 0), Opacity = opacity };
        for (int i = 0; i <= 32; i++)
            gradient.GradientStops.Add(new(Rgb(Palette.Sample(preset, i / 32d, 0)), i / 32d));
        var pen = new Pen(gradient, thickness);
        pen.Freeze();
        return pen;
    }

    public SpectrumDrawing Spectrum { get; } = new(preset);
    public PalettePreset Preset => preset;
    public static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private readonly Stroke?[,] sceneStrokes = new Stroke[64, 32];
    private readonly Brush?[,] dots = new Brush[64, 32];

    private Color Shade(int index)
    {
        double t = index / 63d;
        return Rgb(Palette.Sample(preset, t, Palette.Animated(PalettePreset.Original, (int)(170 + 162 * t))));
    }

    public Brush Sky { get; } = new SolidColorBrush(Rgb(0x0B1521));
    private Brush? sunset;
    public Brush Sunset
    {
        get
        {
            if (sunset != null) return sunset;
            var gradient = new LinearGradientBrush(Shade(63), Shade(0), 90);
            gradient.GradientStops.Add(new(Shade(32), .52));
            gradient.Freeze();
            return sunset = gradient;
        }
    }

    public Stroke SceneStroke(double position, double intensity)
    {
        int index = (int)Math.Round(Math.Clamp(position, 0, 1) * 63);
        int alpha = (int)Math.Round(Math.Clamp(intensity, 0, 1) * 31);
        return sceneStrokes[index, alpha] ??= new Stroke(Shade(index), alpha / 31d, 1.5);
    }

    public Brush Dot(double position, double intensity)
    {
        int index = (int)Math.Round(Math.Clamp(position, 0, 1) * 63);
        int alpha = (int)Math.Round(Math.Clamp(intensity, 0, 1) * 31);
        if (dots[index, alpha] is { } cached) return cached;
        Color color = Shade(index);
        var brush = new RadialGradientBrush { Opacity = alpha / 31d };
        brush.GradientStops.Add(new(Colors.White, 0));
        brush.GradientStops.Add(new(color, .42));
        color.A = 185;
        brush.GradientStops.Add(new(color, .61));
        color.A = 0;
        brush.GradientStops.Add(new(color, 1));
        brush.Freeze();
        return dots[index, alpha] = brush;
    }

    public Stroke Get(double hue, double intensity, double size)
    {
        int h = (int)ColorCycle.Wrap(hue);
        int alpha = (int)Math.Round(Math.Clamp(intensity, 0, 1) * 31);
        int width = Math.Clamp((int)size, 0, 2);
        return cache[h, alpha, width] ??= new Stroke(colors[h], alpha / 31d, width + .75);
    }

    public sealed class Stroke(Color color, double intensity, double width)
    {
        public Pen Core { get; } = Make(color, intensity, width);
        public Pen Glow { get; } = Make(color, intensity * .15, width * 4.5);

        private static Pen Make(Color color, double intensity, double width)
        {
            color.A = (byte)Math.Round(255 * intensity);
            var pen = new Pen(new SolidColorBrush(color), width)
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        }
    }
}
