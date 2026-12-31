using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MusicVisualizer.Audio;
using MusicVisualizer.Domain;

namespace MusicVisualizer.Wpf;

public partial class MainWindow : Window
{
    private readonly StudioModel model = new();
    private Capture? capture;
    private TimeSpan nextMeters;
    private WindowState previousState;
    private bool full;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = model;
        Display.SetPalette(model.Palette);
        model.PaletteChanged += () => Display.SetPalette(model.Palette);
        model.Changed += settings =>
        {
            if (capture != null) capture.Analyzer.Settings = settings;
        };
        model.VisualizationChanged += () => Present(capture?.Analyzer.Snapshot() ?? AudioFrame.Empty);
        Present(AudioFrame.Empty);
    }

    private void Start(object sender, RoutedEventArgs e)
    {
        try
        {
            var source = SourceBox.SelectedIndex == 0 ? AudioSource.SystemAudio : AudioSource.Microphone;
            var session = new Capture(source, model.WindowMs);
            capture = session;
            session.Analyzer.Settings = model.Settings;
            session.Failed += message => Dispatcher.InvokeAsync(() =>
            {
                if (capture == session) EndSession(message);
            });
            session.Start();
            StartButton.IsEnabled = SourceBox.IsEnabled = false;
            StopButton.IsEnabled = true;
            Status.Text = "Listening · Stop to change the audio source";
            model.Clock.Resume();
            nextMeters = TimeSpan.Zero;
            CompositionTarget.Rendering += RenderFrame;
        }
        catch (Exception error)
        {
            EndSession(error.Message);
        }
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (capture == null || !model.Clock.Advance(now, model.TargetFps)) return;
        bool update = now >= nextMeters;
        if (update) nextMeters = now + TimeSpan.FromMilliseconds(48);
        Present(capture.Analyzer.Presentation(), update);
    }

    private void Present(AudioFrame frame, bool update = true)
    {
        Display.Present(frame, model.Selected);
        if (!update) return;
        if (Diagnostics.IsChecked == true) Detail.Present(frame, null);
        Rms.Value = frame.Rms;
        Peak.Value = frame.Peak;
        Level.Value = frame.Envelope;
    }

    private void Stop(object sender, RoutedEventArgs e) => EndSession();

    private void EndSession(string? error = null)
    {
        CompositionTarget.Rendering -= RenderFrame;
        var old = capture;
        capture = null;
        try { old?.Dispose(); }
        catch (Exception ex) { error ??= ex.Message; }
        StartButton.IsEnabled = SourceBox.IsEnabled = true;
        StopButton.IsEnabled = false;
        Status.Text = error == null ? "Stopped" : $"Check audio device and permissions · {error}";
        Present(AudioFrame.Empty);
    }

    protected override void OnClosed(EventArgs e)
    {
        EndSession();
        model.SavePalette();
        base.OnClosed(e);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (!e.IsRepeat && (e.Key == Key.F11 || (full && e.Key == Key.Escape)))
        {
            ToggleFull(this, e);
            e.Handled = true;
        }
    }

    private void ToggleFull(object sender, RoutedEventArgs e)
    {
        if (!full) previousState = WindowState;
        full = !full;
        WindowState = WindowState.Normal;
        WindowStyle = full ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        ResizeMode = full ? ResizeMode.NoResize : ResizeMode.CanResize;
        WindowState = full ? WindowState.Maximized : previousState;
        Adjustments.Visibility = full ? Visibility.Collapsed : Visibility.Visible;
    }
}
