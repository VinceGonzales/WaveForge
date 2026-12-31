namespace MusicVisualizer.Visualizations;

public enum PalettePreset { Original, Neon, Rainbow, Fire, Ocean, Retro }

// Packed sRGB stops. Static gradients clamp at their ends, animated hues return
// along the gradient to keep the seam continuous on non-cyclic palettes.
public static class Palette
{
    private static readonly Dictionary<PalettePreset, int[]> ramps = new()
    {
        [PalettePreset.Neon] = [0x00F5FF, 0x247BFF, 0x8B2CFF, 0xFF2EC4],
        [PalettePreset.Rainbow] = [0xFF304F, 0xFF8A00, 0xFFE600, 0x25FF79, 0x00C8FF, 0x884DFF, 0xFF304F],
        [PalettePreset.Fire] = [0xA50B20, 0xFA2716, 0xFF6700, 0xFFB000, 0xFFF1A8],
        [PalettePreset.Ocean] = [0x1453B5, 0x008AD8, 0x00BCEB, 0x19E6CF, 0xB9FFF5],
        [PalettePreset.Retro] = [0x843BE9, 0xD52AD8, 0xFF568A, 0xFF9163, 0xFFE18A]
    };

    public static int Sample(PalettePreset preset, double position, int original)
    {
        if (preset == PalettePreset.Original) return original;
        var stops = ramps[preset];
        double x = Math.Clamp(position, 0, 1) * (stops.Length - 1);
        int i = Math.Min((int)x, stops.Length - 2);
        int Channel(int shift)
        {
            int a = stops[i] >> shift & 255, b = stops[i + 1] >> shift & 255;
            return (int)Math.Round(a + (b - a) * (x - i)) << shift;
        }
        return Channel(16) | Channel(8) | Channel(0);
    }

    public static int Animated(PalettePreset preset, int hue)
    {
        int Channel(int shift)
        {
            double k = (hue / 60d + shift) % 6;
            return (int)(255 - 196 * Math.Clamp(Math.Min(k, 4 - k), 0, 1));
        }
        double t = hue / 360d;
        if (preset != PalettePreset.Rainbow) t = .5 - .5 * Math.Cos(Math.Tau * t);
        return Sample(preset, t, Channel(5) << 16 | Channel(3) << 8 | Channel(1));
    }
}
