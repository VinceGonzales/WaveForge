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
    private TimeSpan lastRender;
    private WindowState previousState;
    private bool full;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = model;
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
            lastRender = TimeSpan.Zero;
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
        var period = TimeSpan.FromSeconds(1d / model.TargetFps);
        if (capture == null || now - lastRender < period) return;
        lastRender = now - lastRender > period * 2 ? now : lastRender + period;
        Present(capture.Analyzer.Snapshot());
    }

    private void Present(AudioFrame frame)
    {
        Display.Present(frame, model.Selected);
        Detail.Present(frame, null);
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
