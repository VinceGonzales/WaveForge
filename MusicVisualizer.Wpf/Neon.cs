using System.Windows.Media;

namespace MusicVisualizer.Wpf;

// UI-thread cache of frozen HSV strokes, shared across frames and effects.
internal sealed class Neon
{
    private static readonly Neon?[,,] Palette = new Neon[360, 16, 3];
    public Pen Glow { get; }
    public Pen Core { get; }

    public static Neon Get(double hue, double intensity, double size)
    {
        int h = (int)hue, alpha = (int)Math.Round(intensity * 15), width = (int)size;
        return Palette[h, alpha, width] ??= new Neon(h, alpha, width + .75);
    }

    private Neon(int hue, int alpha, double width)
    {
        byte Channel(int shift)
        {
            double k = (hue / 60d + shift) % 6;
            return (byte)(255 - 196 * Math.Clamp(Math.Min(k, 4 - k), 0, 1));
        }

        Pen Stroke(int opacity, double thickness)
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)opacity, Channel(5), Channel(3), Channel(1)));
            var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        }

        Glow = Stroke(alpha * 3, width * 4);
        Core = Stroke(alpha * 17, width);
    }
}
