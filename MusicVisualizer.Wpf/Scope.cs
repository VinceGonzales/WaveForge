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
        var canvas = new TraceCanvas(dc, w, h, visualization == null, VisualTreeHelper.GetDpi(this).PixelsPerDip);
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

    private sealed class TraceCanvas(DrawingContext dc, double width, double height, bool diagnostic, double pixelsPerDip) : ICanvas
    {
        public void Spectrum(ReadOnlySpan<SpectrumBand> bands, SpectrumStyle style) =>
            SpectrumDrawing.Draw(dc, width, height, pixelsPerDip, bands, style);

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
            if (!diagnostic) dc.DrawGeometry(null, Glow, line);
            dc.DrawGeometry(null, diagnostic ? Raw : Signal, line);
        }
    }
}
