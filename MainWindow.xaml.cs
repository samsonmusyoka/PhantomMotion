using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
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
    private readonly DispatcherTimer updateTimer;
    private JigglerEngine engine = null!;
    private OverlayWindow? overlayWindow;
    private bool updateCheckInProgress;
    private bool allowClose;
    private bool isExiting;
    private bool trayHintShown;
    private HwndSource? windowSource;
    private IntPtr windowHandle;
    private const int StopHotkeyId = 0x5132;
    private const uint HotkeyModifiers = 0x0002 | 0x0001 | 0x0004 | 0x4000;

    public MainWindow()
    {
        InitializeComponent();
        MinimumInterval.Text = settings.MinimumIntervalSeconds.ToString();
        MaximumInterval.Text = settings.MaximumIntervalSeconds.ToString();
        PauseOnManualMovement.IsChecked = settings.PauseOnManualMovement;
        KeepDisplayAwake.IsChecked = settings.KeepDisplayAwake;
        AutoTypeEnabled.IsChecked = settings.AutoTypeEnabled;
        AutoTypeText.Text = settings.AutoTypeText;
        TypingSpeed.Value = settings.TypingWordsPerMinute;
        RepeatAutoTypeText.IsChecked = settings.RepeatAutoTypeText;
        OverlayEnabled.IsChecked = settings.OverlayEnabled;
        AutoUpdateEnabled.IsChecked = settings.AutoUpdateEnabled;
        engine = new JigglerEngine(settings);

        trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application,
            Text = "PhantomMotion — stopped",
            Visible = true,
            ContextMenuStrip = new System.Windows.Forms.ContextMenuStrip()
        };
        trayIcon.ContextMenuStrip.Items.Add("Show PhantomMotion", null, (_, _) => RestoreWindow());
        trayIcon.ContextMenuStrip.Items.Add("Minimize to tray", null, (_, _) => MinimizeToTrayNow());
        trayIcon.ContextMenuStrip.Items.Add("Start / Stop", null, async (_, _) => await ToggleAsync());
        trayIcon.ContextMenuStrip.Items.Add("Toggle privacy overlay", null, (_, _) => OverlayEnabled_Click(this, new RoutedEventArgs()));
        trayIcon.ContextMenuStrip.Items.Add("Exit", null, (_, _) => ExitApplication());
        trayIcon.DoubleClick += (_, _) => RestoreWindow();

        refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        refreshTimer.Tick += (_, _) => UpdateStatus();
        refreshTimer.Start();
        updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync(false);
        if (settings.AutoUpdateEnabled)
            updateTimer.Start();
        Loaded += async (_, _) =>
        {
            UpdateSettingsControls();
            SetOverlayEnabled(settings.OverlayEnabled);
            if (settings.AutoUpdateEnabled)
                await CheckForUpdatesAsync(false);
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
        SourceInitialized += (_, _) => RegisterStopHotkey();
    }

    private void UpdateSettingsControls()
    {
        bool running = engine.IsRunning;
        MinimumInterval.IsEnabled = !running;
        MaximumInterval.IsEnabled = !running;
        PauseOnManualMovement.IsEnabled = !running;
        KeepDisplayAwake.IsEnabled = !running;
        AutoTypeEnabled.IsEnabled = !running;
        AutoTypeText.IsEnabled = !running;
        TypingSpeed.IsEnabled = !running;
        RepeatAutoTypeText.IsEnabled = !running;
        StartButton.Content = running ? "Stop automation" : "Start automation";
        StartButton.Background = running
            ? new SolidColorBrush(Color.FromRgb(0xEF, 0x68, 0x68))
            : (Brush)FindResource("AccentBrush");
        StatusDot.Fill = running
            ? new SolidColorBrush(Color.FromRgb(0x25, 0xC2, 0xA0))
            : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
    }

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (TyperPanel is null || MovementPanel is null || OverlayPanel is null)
            return;
        bool showTyper = TyperTab.IsChecked == true;
        bool showOverlay = OverlayTab.IsChecked == true;
        TyperPanel.Visibility = showTyper ? Visibility.Visible : Visibility.Collapsed;
        MovementPanel.Visibility = !showTyper && !showOverlay ? Visibility.Visible : Visibility.Collapsed;
        OverlayPanel.Visibility = showOverlay ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateStatus()
    {
        bool running = engine.IsRunning;
        StatusText.Text = running ? "Running" : "Ready";
        DetailText.Text = running
            ? $"{engine.LastMessage}  •  {engine.Moves} moves  •  {engine.TypedCharacters} chars  •  {engine.Elapsed:hh\\:mm\\:ss}"
            : engine.LastMessage.StartsWith("Error") ? engine.LastMessage : "Press Start when you are ready.";
        trayIcon.Text = running ? $"PhantomMotion — running ({engine.Moves} moves, {engine.TypedCharacters} chars)" : "PhantomMotion — stopped";
        overlayWindow?.UpdateStatus(running, running ? engine.LastMessage : "Privacy overlay active",
            engine.Moves, engine.TypedCharacters, engine.Elapsed);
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
        settings.AutoTypeEnabled = AutoTypeEnabled.IsChecked == true;
        settings.AutoTypeText = AutoTypeText.Text;
        settings.TypingWordsPerMinute = (int)TypingSpeed.Value;
        settings.RepeatAutoTypeText = RepeatAutoTypeText.IsChecked == true;
        if (settings.AutoTypeEnabled && string.IsNullOrWhiteSpace(settings.AutoTypeText))
        {
            MessageBox.Show("Enter some text before enabling the auto typer.", "Text required",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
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

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => MinimizeToTrayNow();

    private void MinimizeToTrayNow()
    {
        if (MinimizeToTray.IsChecked == true)
            Hide();
        else
            WindowState = WindowState.Minimized;
    }

    private void OverlayEnabled_Click(object sender, RoutedEventArgs e)
    {
        if (OverlayEnabled is null || OverlayStatusText is null)
            return;
        try
        {
            SetOverlayEnabled(OverlayEnabled.IsChecked == true);
        }
        catch (Exception ex)
        {
            OverlayEnabled.IsChecked = false;
            OverlayStatusText.Text = $"Could not open the overlay: {ex.Message}";
        }
    }

    private void SetOverlayEnabled(bool enabled)
    {
        settings.OverlayEnabled = enabled;
        settings.Save();
        if (enabled)
        {
            if (overlayWindow is null)
            {
                overlayWindow = new OverlayWindow();
                overlayWindow.Show();
            }
            OverlayStatusText.Text = overlayWindow.CaptureExclusionActive
                ? "Overlay active: always-on-top, click-through, taskbar-hidden, and excluded from screen captures."
                : "Overlay active, but Windows capture exclusion is unavailable on this system.";
            overlayWindow.UpdateStatus(engine.IsRunning,
                engine.IsRunning ? engine.LastMessage : "Privacy overlay active",
                engine.Moves, engine.TypedCharacters, engine.Elapsed);
        }
        else
        {
            overlayWindow?.Close();
            overlayWindow = null;
            OverlayStatusText.Text = "Overlay hidden. Windows 10 2004+ can exclude it from screen captures.";
        }
    }

    private void AutoUpdateEnabled_Click(object sender, RoutedEventArgs e)
    {
        if (AutoUpdateEnabled is null || UpdateStatusText is null)
            return;
        settings.AutoUpdateEnabled = AutoUpdateEnabled.IsChecked == true;
        settings.Save();
        if (settings.AutoUpdateEnabled)
        {
            updateTimer.Start();
            UpdateStatusText.Text = "Automatic update checks are enabled. Checking GitHub…";
            _ = CheckForUpdatesAsync(false);
        }
        else
        {
            updateTimer.Stop();
            UpdateStatusText.Text = "Automatic update checks are disabled. You can still check manually.";
        }
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e) => await CheckForUpdatesAsync(true);

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (updateCheckInProgress)
            return;
        updateCheckInProgress = true;
        CheckUpdatesButton.IsEnabled = false;
        UpdateStatusText.Text = "Checking GitHub for the latest release…";
        try
        {
            var update = await UpdateService.CheckForUpdateAsync(CancellationToken.None);
            if (update is null)
            {
                UpdateStatusText.Text = $"PhantomMotion {UpdateService.Version} is up to date.";
                if (manual)
                    MessageBox.Show($"PhantomMotion {UpdateService.Version} is the latest version.", "Updates",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string notes = update.ReleaseNotes;
            if (notes.Length > 700)
                notes = notes[..700] + "…";
            var answer = MessageBox.Show(
                $"PhantomMotion {update.TagName} is available.\n\n{notes}\n\nDownload, verify, and restart now?",
                "Update available", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (answer != MessageBoxResult.Yes)
            {
                UpdateStatusText.Text = $"Update {update.TagName} is available when you are ready.";
                return;
            }

            UpdateStatusText.Text = "Downloading and verifying the update…";
            string downloadedExecutable = await UpdateService.DownloadAndVerifyAsync(update, CancellationToken.None);
            UpdateStatusText.Text = "Update verified. Restarting…";
            UpdateService.LaunchUpdaterAndRestart(downloadedExecutable);
            ExitApplication();
        }
        catch (Exception ex)
        {
            UpdateStatusText.Text = $"Update check failed: {ex.Message}";
            if (manual)
                MessageBox.Show($"Could not check for updates:\n{ex.Message}", "Update error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            updateCheckInProgress = false;
            CheckUpdatesButton.IsEnabled = true;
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
        updateTimer.Stop();
        overlayWindow?.Close();
        await engine.StopAsync();
        ReleaseStopHotkey();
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
        updateTimer.Stop();
        overlayWindow?.Close();
        await engine.StopAsync();
        ReleaseStopHotkey();
        trayIcon.Visible = false;
        trayIcon.Dispose();
        Application.Current.Shutdown();
    }

    private void RegisterStopHotkey()
    {
        windowHandle = new WindowInteropHelper(this).Handle;
        windowSource = HwndSource.FromHwnd(windowHandle);
        windowSource?.AddHook(WndProc);
        if (!NativeMethods.RegisterHotKey(windowHandle, StopHotkeyId, HotkeyModifiers, 0x78))
            DetailText.Text = "Could not register the global stop hotkey; use the Stop button instead.";
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == 0x0312 && wParam.ToInt32() == StopHotkeyId)
        {
            handled = true;
            if (engine.IsRunning)
                Dispatcher.BeginInvoke(new Action(async () =>
                {
                    await engine.StopAsync();
                    UpdateSettingsControls();
                }));
        }
        return IntPtr.Zero;
    }

    private void ReleaseStopHotkey()
    {
        if (windowHandle != IntPtr.Zero)
            NativeMethods.UnregisterHotKey(windowHandle, StopHotkeyId);
        windowSource?.RemoveHook(WndProc);
    }

}
