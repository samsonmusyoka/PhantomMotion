using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;

namespace PhantomMotion;

public partial class MainWindow : Window
{
    private readonly JigglerSettings settings = JigglerSettings.Load();
    private readonly System.Windows.Forms.NotifyIcon trayIcon;
    private readonly DispatcherTimer refreshTimer;
    private JigglerEngine engine = null!;
    private bool allowClose;
    private bool isExiting;
    private bool trayHintShown;

    public MainWindow()
    {
        InitializeComponent();
        MinimumInterval.Text = settings.MinimumIntervalSeconds.ToString();
        MaximumInterval.Text = settings.MaximumIntervalSeconds.ToString();
        PauseOnManualMovement.IsChecked = settings.PauseOnManualMovement;
        KeepDisplayAwake.IsChecked = settings.KeepDisplayAwake;
        engine = new JigglerEngine(settings);

        trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application,
            Text = "PhantomMotion — stopped",
            Visible = true,
            ContextMenuStrip = new System.Windows.Forms.ContextMenuStrip()
        };
        trayIcon.ContextMenuStrip.Items.Add("Show PhantomMotion", null, (_, _) => RestoreWindow());
        trayIcon.ContextMenuStrip.Items.Add("Start / Stop", null, async (_, _) => await ToggleAsync());
        trayIcon.ContextMenuStrip.Items.Add("Exit", null, (_, _) => ExitApplication());
        trayIcon.DoubleClick += (_, _) => RestoreWindow();

        refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        refreshTimer.Tick += (_, _) => UpdateStatus();
        refreshTimer.Start();
        Loaded += (_, _) =>
        {
            UpdateSettingsControls();
        };
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized && MinimizeToTray.IsChecked == true)
            {
                Hide();
                WindowState = WindowState.Normal;
            }
        };
        Closing += OnClosing;
    }

    private void UpdateSettingsControls()
    {
        bool running = engine.IsRunning;
        MinimumInterval.IsEnabled = !running;
        MaximumInterval.IsEnabled = !running;
        PauseOnManualMovement.IsEnabled = !running;
        KeepDisplayAwake.IsEnabled = !running;
        StartButton.Content = running ? "Stop jiggling" : "Start jiggling";
        StartButton.Background = running
            ? new SolidColorBrush(Color.FromRgb(0xEF, 0x68, 0x68))
            : (Brush)FindResource("AccentBrush");
        StatusDot.Fill = running
            ? new SolidColorBrush(Color.FromRgb(0x25, 0xC2, 0xA0))
            : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
    }

    private void UpdateStatus()
    {
        bool running = engine.IsRunning;
        StatusText.Text = running ? "Running" : "Ready";
        DetailText.Text = running
            ? $"{engine.LastMessage}  •  {engine.Moves} moves  •  {engine.Elapsed:hh\\:mm\\:ss}"
            : engine.LastMessage.StartsWith("Error") ? engine.LastMessage : "Press Start when you are ready.";
        trayIcon.Text = running ? $"PhantomMotion — running ({engine.Moves} moves)" : "PhantomMotion — stopped";
    }

    private bool TryReadSettings()
    {
        if (!int.TryParse(MinimumInterval.Text, out int minimum) ||
            !int.TryParse(MaximumInterval.Text, out int maximum) ||
            minimum < 1 || maximum > 3600 || minimum > maximum)
        {
            MessageBox.Show("Enter a valid interval from 1 to 3600 seconds. The minimum must not exceed the maximum.",
                "Invalid interval", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        settings.MinimumIntervalSeconds = minimum;
        settings.MaximumIntervalSeconds = maximum;
        settings.PauseOnManualMovement = PauseOnManualMovement.IsChecked == true;
        settings.KeepDisplayAwake = KeepDisplayAwake.IsChecked == true;
        return true;
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e) => await ToggleAsync();

    private async Task ToggleAsync()
    {
        try
        {
            if (engine.IsRunning)
            {
                await engine.StopAsync();
            }
            else
            {
                if (!TryReadSettings())
                    return;
                settings.Save();
                engine = new JigglerEngine(settings);
                engine.Start();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not update PhantomMotion: {ex.Message}", "PhantomMotion",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            UpdateSettingsControls();
        }
    }

    private void RestoreWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        if (!trayHintShown)
        {
            trayHintShown = true;
            DetailText.Text = "Tip: use Start / Stop here or from the tray menu.";
        }
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (isExiting)
            return;
        if (!allowClose && MinimizeToTray.IsChecked == true)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        e.Cancel = true;
        isExiting = true;
        allowClose = true;
        refreshTimer.Stop();
        await engine.StopAsync();
        trayIcon.Visible = false;
        trayIcon.Dispose();
        Application.Current.Shutdown();
    }

    private async void ExitApplication()
    {
        if (isExiting)
            return;
        isExiting = true;
        allowClose = true;
        refreshTimer.Stop();
        await engine.StopAsync();
        trayIcon.Visible = false;
        trayIcon.Dispose();
        Application.Current.Shutdown();
    }

}
