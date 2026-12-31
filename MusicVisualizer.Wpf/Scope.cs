using MusicVisualizer.Visualizations;
using System.Windows;
using System.Windows.Media;
using MusicVisualizer.Domain;

namespace MusicVisualizer.Wpf;

public sealed class Scope : FrameworkElement
{
    private static readonly Pen GridLine = new(Brushes.DarkSlateGray, .6);
    private static readonly Pen Signal = new(Brushes.Turquoise, 2);
    private static readonly Pen Glow = new(new SolidColorBrush(Color.FromArgb(32, 64, 224, 208)), 8);
    private static readonly Pen Raw = new(Brushes.LightSteelBlue, 1);
    private static readonly Pen Envelope = new(Brushes.Orange, 2);
    private Neon inks = new(PalettePreset.Original);
    public void SetPalette(PalettePreset preset)
    {
        if (inks.Preset == preset) return;
        inks = new(preset);
        InvalidateVisual();
    }

    private AudioFrame frame = AudioFrame.Empty;
    private IVisualization? visualization;

    public void Present(AudioFrame next, IVisualization? effect)
    {
        frame = next;
        visualization = effect;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        var canvas = new TraceCanvas(inks, dc, w, h, visualization == null, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (visualization != null)
            visualization.Draw(canvas, frame);
        else
        {
            canvas.Trace(frame.Samples.Span);
            foreach (int sign in new[] { -1, 1 })
            {
                double y = h * (.5 + sign * .46 * frame.Envelope);
                dc.DrawLine(Envelope, new(0, y), new(w, y));
            }
        }
    }

    private sealed class TraceCanvas(Neon inks, DrawingContext dc, double width, double height, bool diagnostic, double pixelsPerDip) : IArtCanvas, ISceneCanvas
    {
        public double Width => width;
        public double Height => height;
        private Point Screen(Vertex v) => new(v.X * width, v.Y * height);

        public void Bar(double x, double fraction, double size, double color, double light)
        {
            var pen = inks.SceneStroke(color, light);
            var bounds = new Rect(x * width - size / 2, height * (1 - fraction) / 2, size, fraction * height);
            dc.DrawRoundedRectangle(pen.Core.Brush, pen.Glow, bounds, size / 2, size / 2);
        }

        public void Dot(Vertex center, double radius, double color, double light) =>
            dc.DrawEllipse(inks.Dot(color, light), null, Screen(center), radius, radius);

        public void Horizon(double y, double radius)
        {
            double r = Math.Min(width, height) * radius;
            var center = new Point(width / 2, height * y - .25 * r);
            dc.DrawEllipse(inks.Dot(.75, .21), null, center, 3 * r, 2.2 * r);
            dc.DrawEllipse(inks.Sunset, null, center, r, r);
            var shade = inks.Sky;
            for (int i = 0; i < 6; i++)
                dc.DrawRectangle(shade, null, new Rect(center.X - r, center.Y + r * (.02 + .17 * i),
                    2 * r, r * (.025 + .012 * i)));
            dc.DrawRectangle(shade, null, new Rect(0, height * y + .75 * r, width, height * (1 - y) - .75 * r));
        }

        public void Ridge(ReadOnlySpan<Vertex> points, double color, double light, bool glow)
        {
            if (light < .016) return;
            var ink = inks.SceneStroke(color, light);
            if (points.Length == 2)
            {
                dc.DrawLine(ink.Core, Screen(points[0]), Screen(points[1]));
                return;
            }
            var geometry = new StreamGeometry();
            using (var path = geometry.Open())
            {
                path.BeginFigure(Screen(points[0]), false, false);
                foreach (var point in points[1..]) path.LineTo(Screen(point), true, true);
            }
            geometry.Freeze();
            if (glow) dc.DrawGeometry(null, ink.Glow, geometry);
            dc.DrawGeometry(null, ink.Core, geometry);
        }

        private Point Map(Vertex v) => new((width + v.X * Math.Min(width, height)) / 2, (height + v.Y * Math.Min(width, height)) / 2);

        public void Ring(ReadOnlySpan<Vertex> points, double hue, double intensity, double thickness)
        {
            var geometry = new StreamGeometry();
            using (var path = geometry.Open())
            {
                path.BeginFigure(Map(points[0]), false, true);
                foreach (var v in points[1..]) path.LineTo(Map(v), true, true);
            }
            geometry.Freeze();
            var ink = inks.Get(hue, intensity, thickness);
            dc.DrawGeometry(null, ink.Glow, geometry);
            dc.DrawGeometry(null, ink.Core, geometry);
        }

        public void Spark(Vertex tail, Vertex head, double hue, double intensity, double size)
        {
            if (intensity < .016) return;
            Point a = Map(tail), b = Map(head);
            double pad = size * 6;
            if (Math.Max(a.X, b.X) < -pad || Math.Min(a.X, b.X) > width + pad ||
                Math.Max(a.Y, b.Y) < -pad || Math.Min(a.Y, b.Y) > height + pad) return;
            var ink = inks.Get(hue, intensity, size);
            dc.DrawLine(ink.Glow, a, b);
            dc.DrawLine(ink.Core, a, b);
            dc.DrawEllipse(ink.Core.Brush, null, b, size, size);
        }

        public void Spectrum(ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style) =>
            inks.Spectrum.Draw(dc, width, height, pixelsPerDip, bands, style);

        public void Trace(ReadOnlySpan<float> heights)
        {
            for (int i = 1; i < 12; i++)
                dc.DrawLine(GridLine, new(width * i / 12, 0), new(width * i / 12, height));
            for (int i = 1; i < 8; i++)
                dc.DrawLine(GridLine, new(0, height * i / 8), new(width, height * i / 8));

            if (heights.Length < 2) return;
            var line = new StreamGeometry();
            using (var path = line.Open())
            {
                for (int i = 0; i < heights.Length; i++)
                {
                    var point = new Point(width * i / (heights.Length - 1), height * (.5 - .46 * heights[i]));
                    if (i == 0) path.BeginFigure(point, false, false);
                    else path.LineTo(point, true, true);
                }
            }
            line.Freeze();
            if (diagnostic) dc.DrawGeometry(null, Raw, line);
            else
            {
                dc.DrawGeometry(null, inks.TraceGlow ?? Glow, line);
                dc.DrawGeometry(null, inks.TraceSignal ?? Signal, line);
            }
        }
    }
}
