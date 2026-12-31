using MusicVisualizer.Domain;

namespace MusicVisualizer.Visualizations;

public sealed class Terrain(TimeProvider clock) : Scene(clock)
{
    private const int Rows = 48, Columns = 80;
    private readonly double[,] history = new double[Rows, Columns];
    private readonly double[] previous = new double[Columns];
    private int head;
    private double phase;
    public override string Name => "Terrain";

    protected override void Render(ISceneCanvas view, AudioFrame frame, double dt)
    {
        // Sample a fixed 40 Hz history even if several rows fall in one display frame.
        double travel = dt * 40;
        phase += travel;
        int count = (int)phase;
        phase -= count;
        for (int x = 0; x < Columns; x++)
        {
            double edge = Math.Abs(2d * x / (Columns - 1) - 1);
            double elevation = Level(frame, (1 - edge) * .9) * (.22 + .78 * edge);
            for (int j = 0; j < count; j++)
            {
                double age = (phase + j) / travel;
                history[(head + count - j) % Rows, x] = elevation + age * (previous[x] - elevation);
            }
            previous[x] = elevation;
        }
        head = (head + count) % Rows;

        view.Horizon(.32, .12 + .02 * frame.Envelope);
        Span<Vertex> ridge = stackalloc Vertex[Columns];
        Span<Vertex> behind = stackalloc Vertex[Columns];
        Span<Vertex> link = stackalloc Vertex[2];
        for (int row = Rows - 1; row >= 0; row--)
        {
            double distance = (row + phase) / Rows;
            double scale = 1 / (1 + distance * 7);
            double light = (1 - distance) * Math.Min(1, row + phase);
            int index = (head + Rows - row) % Rows;
            for (int x = 0; x < Columns; x++)
            {
                double u = x / (Columns - 1d);
                ridge[x] = new(.5 + (u - .5) * 1.6 * scale,
                    .32 + scale * (.79 - history[index, x] * .96));
                if (row < Rows - 1 && x % 8 == 4)
                {
                    link[0] = behind[x];
                    link[1] = ridge[x];
                    view.Ridge(link, 1 - distance, light * .38, false);
                }
            }
            view.Ridge(ridge, 1 - distance, light, row < 14);
            ridge.CopyTo(behind);
        }
    }
}
