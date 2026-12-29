using System.Runtime.Versioning;
using MusicVisualizer.Domain;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MusicVisualizer.Audio;

[SupportedOSPlatform("windows")]
public sealed class Capture : IDisposable
{
    private readonly WasapiRecorder device;
    private readonly WaveFormat format;
    private float[] mono = [];
    private bool disposed;
    public Analyzer Analyzer { get; }
    public event Action<string>? Failed;

    public Capture(AudioSource source, int windowMs = 20)
    {
        var builder = new WasapiRecorderBuilder().WithBufferLength(20);
        if (source == AudioSource.SystemAudio) builder = builder.WithLoopbackCapture();
        device = builder.Build();
        try
        {
            format = device.WaveFormat;
            Analyzer = new(format.SampleRate, windowMs);
            device.DataAvailable += (buffer, flags, _, _) =>
                Receive(buffer, (flags & AudioClientBufferFlags.Silent) != 0);
            device.RecordingStopped += Stopped;
        }
        catch
        {
            device.Dispose();
            throw;
        }
    }

    public void Start() => device.StartRecording();

    private void Stopped(object? sender, StoppedEventArgs e) =>
        Failed?.Invoke(e.Exception?.Message ?? "Device stopped. Check the default audio device.");

    private void Receive(ReadOnlySpan<byte> data, bool silent)
    {
        try
        {
            int frames = data.Length / format.BlockAlign;
            if (mono.Length < frames) mono = new float[frames];
            if (silent) Array.Clear(mono, 0, frames);
            else Decoder.Decode(data, format, mono.AsSpan(0, frames));
            Analyzer.Push(mono.AsSpan(0, frames));
        }
        catch (Exception error)
        {
            Failed?.Invoke(error.Message);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        device.RecordingStopped -= Stopped;
        try { device.StopRecording(); }
        finally { device.Dispose(); }
    }
}
