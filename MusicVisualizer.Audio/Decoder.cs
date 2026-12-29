using System.Buffers.Binary;
using NAudio.Wave;

namespace MusicVisualizer.Audio;

public static class Decoder
{
    public static void Decode(ReadOnlySpan<byte> data, WaveFormat format, Span<float> output)
    {
        if (format is WaveFormatExtensible extended) format = extended.ToStandardWaveFormat();
        int width = format.BitsPerSample / 8;
        if (format.BlockAlign != width * format.Channels || data.Length != output.Length * format.BlockAlign)
            throw new ArgumentException("Invalid audio frame alignment.");
        for (int i = 0; i < output.Length; i++)
        {
            double sum = 0;
            for (int channel = 0; channel < format.Channels; channel++)
            {
                double sample = (format.Encoding, format.BitsPerSample) switch
                {
                    (WaveFormatEncoding.IeeeFloat, 32) => BinaryPrimitives.ReadSingleLittleEndian(data),
                    (WaveFormatEncoding.IeeeFloat, 64) => BinaryPrimitives.ReadDoubleLittleEndian(data),
                    (WaveFormatEncoding.Pcm, 8) => (data[0] - 128) / 128d,
                    (WaveFormatEncoding.Pcm, 16) => BinaryPrimitives.ReadInt16LittleEndian(data) / 32768d,
                    (WaveFormatEncoding.Pcm, 24) => (data[0] | data[1] << 8 | (sbyte)data[2] << 16) / 8388608d,
                    (WaveFormatEncoding.Pcm, 32) => BinaryPrimitives.ReadInt32LittleEndian(data) / 2147483648d,
                    _ => throw new NotSupportedException($"Unsupported device format: {format}")
                };
                if (double.IsFinite(sample)) sum += sample;
                data = data[width..];
            }
            output[i] = (float)Math.Clamp(sum / format.Channels, -1, 1);
        }
    }
}
