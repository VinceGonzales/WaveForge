using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MusicVisualizer.Domain;

namespace MusicVisualizer.Wpf;

using MusicVisualizer.Visualizations;

internal sealed class SpectrumDrawing(PalettePreset preset)
{
    private readonly Brush Bass = Shade(preset, .05, 0x2DD4BF);
    private readonly Brush Mids = Shade(preset, .5, 0x60A5FA);
    private readonly Brush Treble = Shade(preset, .95, 0xC084FC);
    private static readonly Brush Labels = CreateBrush("#A6BED1");
    private static readonly Pen Guide = CreatePen(CreateBrush("#35475C"), 1);
    private static Brush Shade(PalettePreset preset, double t, int fallback)
    {
        var brush = new SolidColorBrush(Neon.Rgb(Palette.Sample(preset, t, fallback)));
        brush.Freeze();
        return brush;
    }

    private readonly Pen?[] lines = new Pen[256];
    private readonly Dictionary<string, FormattedText> labels = [];
    private double labelDpi;
    private static readonly double[] ticks = [20, 100, 1000, 10000];
    private static readonly Typeface Typeface = new("Segoe UI");

    public void Draw(DrawingContext dc, double width, double height, double dpi,
        ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style)
    {
        if (width < 80 || height < 70) return;
        // Use an amplitude compression curve so quiet bands remain visible.
        // 0 is silence and 1 is the maximum processed band level, not calibrated SPL.
        double maxHz = bands.IsEmpty ? 20000 : bands[^1].UpperHz;
        DrawLegend(dc, width, height, dpi);
        if (style == SpectrumStyle.Radial)
        {
            DrawRadial(dc, width, height - 32, bands);
            return;
        }

        double left = 18, right = width - 18, top = 14, bottom = height - 57;
        if (bottom <= top) return;
        double plotWidth = right - left, plotHeight = bottom - top;
        for (int i = 0; i <= 4; i++)
        {
            double y = bottom - plotHeight * i / 4;
            dc.DrawLine(Guide, new(left, y), new(right, y));
        }

        // Mark familiar frequencies along the logarithmic horizontal axis.
        foreach (double hz in ticks)
        {
            if (hz >= maxHz || hz > maxHz * .8) continue;
            double x = left + plotWidth * Math.Log(hz / 20) / Math.Log(maxHz / 20);
            DrawTick(dc, x, bottom, Hz(hz), dpi, width);
        }
        DrawTick(dc, right, bottom, Hz(maxHz), dpi, width);

        if (bands.IsEmpty) return;
        double slot = plotWidth / bands.Length;
        Point previous = default;
        for (int i = 0; i < bands.Length; i++)
        {
            SpectrumBand band = bands[i];
            double x = left + slot * (i + .5);
            double barHeight = VisualLevel(band.Level) * plotHeight;
            var point = new Point(x, bottom - barHeight);
            if (style == SpectrumStyle.Bars)
            {
                if (barHeight > 0)
                {
                    double barWidth = slot * .74;
                    dc.DrawRoundedRectangle(BandPen(band.CenterHz).Brush, null,
                        new Rect(x - barWidth / 2, point.Y, barWidth, barHeight), 2, 2);
                }
            }
            else
            {
                if (i > 0) dc.DrawLine(BandPen(band.CenterHz), previous, point);
                previous = point;
            }
        }
    }

    private void DrawRadial(DrawingContext dc, double width, double height,
        ReadOnlySpan<SpectrumBand> bands)
    {
        double outer = Math.Min(width, height) * .46;
        if (outer <= 0) return;
        double inner = outer * .38;
        double travel = outer - inner;
        var center = new Point(width / 2, height / 2);
        for (int i = 0; i <= 4; i++)
        {
            double radius = inner + travel * i / 4;
            dc.DrawEllipse(null, Guide, center, radius, radius);
        }
        if (bands.IsEmpty) return;

        Point first = default, previous = default;
        for (int i = 0; i < bands.Length; i++)
        {
            SpectrumBand band = bands[i];
            double angle = 2 * Math.PI * i / bands.Length - Math.PI / 2;
            double magnitude = VisualLevel(band.Level);
            var start = Polar(center, angle, inner);
            var end = Polar(center, angle, inner + travel * magnitude);
            Pen pen = BandPen(band.CenterHz);
            if (magnitude > 0) dc.DrawLine(pen, start, end);
            if (i == 0) first = end;
            else dc.DrawLine(pen, previous, end);
            previous = end;
        }
        dc.DrawLine(BandPen(bands[0].CenterHz), previous, first);
    }

    private static Point Polar(Point center, double angle, double radius) =>
        new(center.X + Math.Cos(angle) * radius, center.Y + Math.Sin(angle) * radius);

    private static double VisualLevel(double level) => Math.Sqrt(Math.Clamp(level, 0, 1));
    private Pen BandPen(double hz)
    {
        if (preset == PalettePreset.Original)
        {
            int group = hz < 250 ? 0 : hz < 4000 ? 1 : 2;
            return lines[group] ??= CreatePen(group == 0 ? Bass : group == 1 ? Mids : Treble, 2);
        }
        int index = (int)(255 * Math.Clamp(Math.Log(hz / 20) / Math.Log(1000), 0, 1));
        return lines[index] ??= CreatePen(Shade(preset, index / 255d, 0), 2);
    }

    private void DrawLegend(DrawingContext dc, double width, double height, double dpi)
    {
        string[] names = width >= 430
            ? ["Bass  20–250 Hz", "Mids  250 Hz–4 kHz", "Treble  4–20 kHz"]
            : ["Bass", "Mids", "Treble"];
        Brush[] colors = [Bass, Mids, Treble];
        for (int i = 0; i < names.Length; i++)
        {
            var text = Label(names[i], 11, colors[i], dpi);
            double x = width * (i + .5) / 3 - text.Width / 2;
            dc.DrawText(text, new Point(x, height - 22));
        }
    }

    private void DrawTick(DrawingContext dc, double x, double y, string value, double dpi, double width)
    {
        dc.DrawLine(Guide, new(x, y), new(x, y + 4));
        var text = Label(value, 10, Labels, dpi);
        dc.DrawText(text, new Point(Math.Clamp(x - text.Width / 2, 0, Math.Max(0, width - text.Width)), y + 6));
    }

    private static string Hz(double hz) => hz >= 1000
        ? (hz / 1000).ToString("0.#", CultureInfo.InvariantCulture) + " kHz"
        : hz.ToString("0", CultureInfo.InvariantCulture) + " Hz";

    private FormattedText Label(string value, double size, Brush brush, double dpi)
    {
        if (dpi != labelDpi || labels.Count >= 32)
        {
            labels.Clear();
            labelDpi = dpi;
        }
        if (labels.TryGetValue(value, out var text)) return text;
        return labels[value] = new(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            Typeface, size, brush, dpi);
    }

    private static Brush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(Brush brush, double width)
    {
        var pen = new Pen(brush, width);
        pen.Freeze();
        return pen;
    }
}
