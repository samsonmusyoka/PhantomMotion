using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using Clipboard = System.Windows.Clipboard;
using DragEventArgs = System.Windows.DragEventArgs;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;

namespace PhantomMotion;

public partial class MainWindow : Window
{
    private readonly JigglerSettings settings = JigglerSettings.Load();
    private readonly System.Windows.Forms.NotifyIcon trayIcon;
    private readonly DispatcherTimer refreshTimer;
    private readonly DispatcherTimer updateTimer;
    private JigglerEngine engine = null!;
    private OverlayWindow? overlayWindow;
    private ScreenshotResult? lastScreenshot;
    private readonly ChatStore chatStore = new();
    private ChatSession activeChat = null!;
    private readonly ObservableCollection<AttachmentItem> attachments = [];
    private readonly ObservableCollection<CodeBlock> codeBlocks = [];
    private bool assistantBusy;
    private CancellationTokenSource? geminiCancellation;
    private bool isFullOverlayMode;
    private bool updateCheckInProgress;
    private bool allowClose;
    private bool isExiting;
    private bool trayHintShown;
    private bool hasNormalWindowBounds;
    private bool applyingOverlayStyles;
    private double normalWindowLeft;
    private double normalWindowTop;
    private double normalWindowWidth = 560;
    private double normalWindowHeight = 650;
    private HwndSource? windowSource;
    private IntPtr windowHandle;
    private const int StopHotkeyId = 0x5132;
    private const uint HotkeyModifiers = 0x0002 | 0x0001 | 0x0004 | 0x4000;
    private string? activeStopHotkey;

    public bool FullOverlayCaptureExclusionActive { get; private set; }
    public bool FullOverlayToolWindowActive { get; private set; }

    public MainWindow(bool startInFullOverlay = false, bool ignoreSavedOverlay = false)
    {
        InitializeComponent();
        MinimumInterval.Text = settings.MinimumIntervalSeconds.ToString();
        MaximumInterval.Text = settings.MaximumIntervalSeconds.ToString();
        PauseOnManualMovement.IsChecked = settings.PauseOnManualMovement;
        KeepDisplayAwake.IsChecked = settings.KeepDisplayAwake;
        AutoTypeEnabled.IsChecked = settings.AutoTypeEnabled;
        AutoTypeText.Text = settings.AutoTypeText;
        TypingSpeed.Value = settings.TypingWordsPerMinute;
        TypingDwell.Value = settings.TypingDwellMilliseconds;
        TypingBurstMode.IsChecked = settings.TypingBurstMode;
        TypingCorrection.Value = settings.TypingCorrectionPercent;
        RepeatAutoTypeText.IsChecked = settings.RepeatAutoTypeText;
        OverlayEnabled.IsChecked = settings.OverlayEnabled;
        AutoUpdateEnabled.IsChecked = settings.AutoUpdateEnabled;
        GeminiModel.Text = settings.GeminiModel;
        GeminiPrompt.Text = settings.GeminiPrompt;
        GeminiKeyStatusText.Text = SecretStore.HasKey
            ? "API key saved securely for this Windows user."
            : "No API key saved.";
        chatStore.Load();
        activeChat = chatStore.Sessions.Count > 0
            ? chatStore.ActiveSession ?? chatStore.NewChat()
            : chatStore.NewChat();
        AttachmentList.ItemsSource = attachments;
        CodeBlockList.ItemsSource = codeBlocks;
        LoadActiveChat();
        LogService.Info("PhantomMotion started.");
        isFullOverlayMode = startInFullOverlay || (!ignoreSavedOverlay && settings.FullOverlayMode);
        FullOverlayModeEnabled.IsChecked = isFullOverlayMode;
        if (isFullOverlayMode)
        {
            normalWindowLeft = (SystemParameters.PrimaryScreenWidth - normalWindowWidth) / 2;
            normalWindowTop = (SystemParameters.PrimaryScreenHeight - normalWindowHeight) / 2;
            hasNormalWindowBounds = true;
            ConfigureFullOverlayWindow();
        }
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
        trayIcon.ContextMenuStrip.Items.Add("Toggle full-window overlay", null, (_, _) => ToggleFullOverlayMode());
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
            UpdateFullOverlayStatus();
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
        SourceInitialized += (_, _) =>
        {
            RegisterStopHotkey();
            if (isFullOverlayMode)
                ApplyFullOverlayPrivacyStyles();
        };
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
        TypingDwell.IsEnabled = !running;
        TypingBurstMode.IsEnabled = !running;
        TypingCorrection.IsEnabled = !running;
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
        if (TyperPanel is null || MovementPanel is null || OverlayPanel is null || AssistantPanel is null)
            return;
        bool showTyper = TyperTab.IsChecked == true;
        bool showOverlay = OverlayTab.IsChecked == true;
        bool showAssistant = AssistantTab.IsChecked == true;
        TyperPanel.Visibility = showTyper ? Visibility.Visible : Visibility.Collapsed;
        MovementPanel.Visibility = !showTyper && !showOverlay && !showAssistant ? Visibility.Visible : Visibility.Collapsed;
        OverlayPanel.Visibility = showOverlay ? Visibility.Visible : Visibility.Collapsed;
        AssistantPanel.Visibility = showAssistant ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateStatus()
    {
        EnsureFullOverlayStyles();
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
        settings.TypingDwellMilliseconds = (int)TypingDwell.Value;
        settings.TypingBurstMode = TypingBurstMode.IsChecked == true;
        settings.TypingCorrectionPercent = (int)TypingCorrection.Value;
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

    private async void CaptureScreenshotButton_Click(object sender, RoutedEventArgs e) => await CaptureScreenshotAsync();

    private async void CaptureAndAskButton_Click(object sender, RoutedEventArgs e)
    {
        if (await CaptureScreenshotAsync())
            await AskGeminiAsync();
    }

    private async Task<bool> CaptureScreenshotAsync()
    {
        if (assistantBusy)
            return false;
        assistantBusy = true;
        CaptureScreenshotButton.IsEnabled = false;
        AskGeminiButton.IsEnabled = false;
        CaptureIndicator.Visibility = Visibility.Visible;
        CaptureStatusText.Text = "CAPTURING SCREEN — visible capture in progress.";
        try
        {
            await Task.Delay(350);
            ScreenshotResult result = await ScreenshotService.CaptureAsync(CancellationToken.None);
            lastScreenshot = result;
            using var stream = new MemoryStream(result.PngBytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            ScreenshotPreviewImage.Source = image;
            ScreenshotPreviewBorder.Visibility = Visibility.Visible;
            CaptureStatusText.Text = $"Captured {result.Width}×{result.Height}. Saved locally: {result.FilePath}";
            GeminiStatusText.Text = "Screenshot ready. Add a prompt and choose Ask Gemini.";
            await Task.Delay(350);
            return true;
        }
        catch (Exception ex)
        {
            CaptureStatusText.Text = $"Screenshot failed: {ex.Message}";
            return false;
        }
        finally
        {
            CaptureIndicator.Visibility = Visibility.Collapsed;
            CaptureScreenshotButton.IsEnabled = true;
            AskGeminiButton.IsEnabled = true;
            assistantBusy = false;
        }
    }

    private void SaveGeminiKeyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string key = GeminiApiKey.Password;
            if (string.IsNullOrWhiteSpace(key))
            {
                GeminiKeyStatusText.Text = "Enter an API key before saving.";
                return;
            }
            SecretStore.Save(key);
            GeminiApiKey.Clear();
            GeminiKeyStatusText.Text = "API key saved securely with Windows DPAPI for this user.";
        }
        catch (Exception ex)
        {
            GeminiKeyStatusText.Text = $"Could not save the key: {ex.Message}";
        }
    }

    private void ClearGeminiKeyButton_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show("Remove the saved Gemini API key from this Windows user profile?",
            "Clear API key", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
            return;
        try
        {
            SecretStore.Clear();
            GeminiApiKey.Clear();
            GeminiKeyStatusText.Text = "Saved API key removed.";
        }
        catch (Exception ex)
        {
            GeminiKeyStatusText.Text = $"Could not clear the key: {ex.Message}";
        }
    }

    private async void AskGeminiButton_Click(object sender, RoutedEventArgs e) => await AskGeminiAsync();

    private async Task AskGeminiAsync()
    {
        if (assistantBusy)
            return;
        string? key = SecretStore.Load();
        if (string.IsNullOrWhiteSpace(key))
        {
            GeminiStatusText.Text = "Save a Gemini API key first.";
            return;
        }
        string model = GeminiModel.Text.Trim();
        if (string.IsNullOrWhiteSpace(model))
            model = GeminiService.DefaultModel;
        string prompt = GeminiPrompt.Text.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
            prompt = lastScreenshot is null
                ? "Answer the following question concisely."
                : "Read the screenshot and answer the question concisely.";
        var images = new List<byte[]>();
        if (lastScreenshot is not null)
            images.Add(lastScreenshot.PngBytes);
        images.AddRange(attachments.Where(item => item.ImagePng is not null).Select(item => item.ImagePng!));
        if (images.Count > 8)
        {
            GeminiStatusText.Text = "A maximum of 8 images can be sent per request.";
            return;
        }
        string requestPrompt = AttachmentService.BuildPrompt(prompt, attachments);
        settings.GeminiModel = model;
        settings.GeminiPrompt = prompt;
        settings.Save();

        assistantBusy = true;
        CaptureScreenshotButton.IsEnabled = false;
        AskGeminiButton.IsEnabled = false;
        SaveGeminiKeyButton.IsEnabled = false;
        ClearGeminiKeyButton.IsEnabled = false;
        GeminiStatusText.Text = images.Count > 0 ? "Sending the visible screenshot and context to Gemini…" : "Sending your question to Gemini…";
        geminiCancellation?.Dispose();
        geminiCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(65));
        try
        {
            string answer = await GeminiService.AskAsync(key, model, requestPrompt, images, geminiCancellation.Token);
            GeminiAnswer.Text = answer;
            chatStore.Append(activeChat, "user", requestPrompt);
            chatStore.Append(activeChat, "assistant", answer);
            UpdateCodeBlocks(answer);
            UpdateChatNavigation();
            LogService.Info("Gemini request completed and saved to the active chat.");
            GeminiStatusText.Text = "Answer received. You can copy it or load it into Auto Typer.";
            AnswerActionStatusText.Text = "Answer ready. Nothing is typed until you choose Use in Auto Typer and Start automation.";
        }
        catch (OperationCanceledException)
        {
            GeminiStatusText.Text = "Gemini request timed out or was canceled.";
        }
        catch (Exception ex)
        {
            GeminiStatusText.Text = $"Gemini request failed: {ex.Message}";
            LogService.Warn("Gemini request failed.");
        }
        finally
        {
            CaptureScreenshotButton.IsEnabled = true;
            AskGeminiButton.IsEnabled = true;
            SaveGeminiKeyButton.IsEnabled = true;
            ClearGeminiKeyButton.IsEnabled = true;
            assistantBusy = false;
        }
    }

    private void CopyAnswerButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(GeminiAnswer.Text))
        {
            AnswerActionStatusText.Text = "There is no answer to copy yet.";
            return;
        }
        try
        {
            Clipboard.SetText(GeminiAnswer.Text);
            AnswerActionStatusText.Text = "Answer copied to the clipboard.";
        }
        catch (Exception ex)
        {
            AnswerActionStatusText.Text = $"Could not copy the answer: {ex.Message}";
        }
    }

    private void TypeAnswerButton_Click(object sender, RoutedEventArgs e) => LoadAnswerIntoAutoTyper();

    internal void LoadAnswerIntoAutoTyper()
    {
        LoadTextIntoAutoTyper(GeminiAnswer.Text, "Answer");
    }

    private void LoadTextIntoAutoTyper(string text, string label)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            AnswerActionStatusText.Text = $"There is no {label.ToLowerInvariant()} to load yet.";
            return;
        }
        if (engine.IsRunning)
        {
            AnswerActionStatusText.Text = "Stop the current automation before loading an answer.";
            return;
        }
        AutoTypeText.Text = text;
        AutoTypeEnabled.IsChecked = true;
        RepeatAutoTypeText.IsChecked = false;
        settings.AutoTypeText = text;
        settings.AutoTypeEnabled = true;
        settings.RepeatAutoTypeText = false;
        settings.Save();
        TyperTab.IsChecked = true;
        AnswerActionStatusText.Text = $"{label} loaded into Auto Typer. Click Start automation when ready; a 3-second countdown runs first.";
    }

    private void LoadActiveChat()
    {
        if (activeChat is null)
            return;
        GeminiAnswer.Text = activeChat.Messages.LastOrDefault(message => message.Role == "assistant")?.Text ?? "";
        UpdateCodeBlocks(GeminiAnswer.Text);
        UpdateChatNavigation();
    }

    private void UpdateChatNavigation()
    {
        if (activeChat is null)
            return;
        int index = chatStore.Sessions.FindIndex(session => session.Id == activeChat.Id);
        ChatTitleText.Text = activeChat.Title;
        ChatCountText.Text = $"{Math.Max(0, index) + 1} / {chatStore.Sessions.Count}";
    }

    private void NewChatButton_Click(object sender, RoutedEventArgs e)
    {
        activeChat = chatStore.NewChat();
        attachments.Clear();
        lastScreenshot = null;
        ScreenshotPreviewBorder.Visibility = Visibility.Collapsed;
        CaptureStatusText.Text = "No screenshot captured.";
        LoadActiveChat();
        LogService.Info("Created a new chat.");
    }

    private void PreviousChatButton_Click(object sender, RoutedEventArgs e) => MoveChat(-1);

    private void NextChatButton_Click(object sender, RoutedEventArgs e) => MoveChat(1);

    private void MoveChat(int direction)
    {
        int index = chatStore.Sessions.FindIndex(session => session.Id == activeChat.Id);
        int next = Math.Clamp(index + direction, 0, chatStore.Sessions.Count - 1);
        if (next < 0 || next >= chatStore.Sessions.Count)
            return;
        activeChat = chatStore.Sessions[next];
        chatStore.SetActive(activeChat.Id);
        LoadActiveChat();
    }

    private void DeleteChatButton_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show("Delete this saved chat from this device?", "Delete chat",
            MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
            return;
        chatStore.Delete(activeChat.Id);
        activeChat = chatStore.Sessions.Count > 0
            ? chatStore.ActiveSession ?? chatStore.NewChat()
            : chatStore.NewChat();
        LoadActiveChat();
        LogService.Info("Deleted a chat.");
    }

    private async void SnipRegionButton_Click(object sender, RoutedEventArgs e)
    {
        if (assistantBusy)
            return;
        assistantBusy = true;
        try
        {
            var snip = new RegionCaptureWindow { Owner = this };
            if (snip.ShowDialog() == true && snip.SelectedBounds is not null)
            {
                ScreenshotResult result = await ScreenshotService.CaptureRegionAsync(snip.SelectedBounds.Value, CancellationToken.None);
                lastScreenshot = result;
                ShowScreenshotPreview(result);
                CaptureStatusText.Text = $"Snip captured {result.Width}×{result.Height}. Saved locally: {result.FilePath}";
                GeminiStatusText.Text = "Region captured. Add a prompt and choose Ask Gemini.";
                LogService.Info("Captured a screen region.");
            }
        }
        catch (Exception ex)
        {
            CaptureStatusText.Text = $"Region capture failed: {ex.Message}";
        }
        finally
        {
            assistantBusy = false;
        }
    }

    private void AttachmentDropZone_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void AttachmentDropZone_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths)
            return;
        try
        {
            var loaded = await AttachmentService.LoadAsync(paths, CancellationToken.None);
            foreach (var item in loaded)
                attachments.Add(item);
            GeminiStatusText.Text = loaded.Count > 0
                ? $"{loaded.Count} attachment(s) ready. They will be included with your next question."
                : "No supported files were found. Use images, text, or code files.";
            LogService.Info($"Loaded {loaded.Count} attachment(s).");
        }
        catch (Exception ex)
        {
            GeminiStatusText.Text = $"Could not load attachments: {ex.Message}";
        }
    }

    private void RemoveAttachmentButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: AttachmentItem item })
            attachments.Remove(item);
    }

    private void CodeBlockList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        CodeBlockText.Text = (CodeBlockList.SelectedItem as CodeBlock)?.Code ?? "";
    }

    private void UpdateCodeBlocks(string answer)
    {
        codeBlocks.Clear();
        foreach (var block in CodeExtractor.Extract(answer))
            codeBlocks.Add(block);
        CodeBlockList.SelectedIndex = codeBlocks.Count > 0 ? 0 : -1;
    }

    private void CopyCodeButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CodeBlockText.Text))
        {
            AnswerActionStatusText.Text = "There is no code block to copy yet.";
            return;
        }
        Clipboard.SetText(CodeBlockText.Text);
        AnswerActionStatusText.Text = "Code copied to the clipboard.";
    }

    private void TypeCodeButton_Click(object sender, RoutedEventArgs e) =>
        LoadTextIntoAutoTyper(CodeBlockText.Text, "Code");

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow { Owner = this };
        about.ShowDialog();
    }

    private void ShowScreenshotPreview(ScreenshotResult result)
    {
        using var stream = new MemoryStream(result.PngBytes);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        ScreenshotPreviewImage.Source = image;
        ScreenshotPreviewBorder.Visibility = Visibility.Visible;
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

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!isFullOverlayMode || e.ChangedButton != MouseButton.Left || IsInsideButton(e.OriginalSource as DependencyObject))
            return;
        DragMove();
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Button)
                return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    private void FullOverlayMode_Checked(object sender, RoutedEventArgs e) => FullOverlayModeChanged(true);

    private void FullOverlayMode_Unchecked(object sender, RoutedEventArgs e) => FullOverlayModeChanged(false);

    private void FullOverlayModeChanged(bool enabled)
    {
        if (engine is null || FullOverlayModeEnabled is null || FullOverlayStatusText is null)
            return;
        ToggleFullOverlayMode(enabled);
    }

    private void OverlayReturnButton_Click(object sender, RoutedEventArgs e)
    {
        FullOverlayModeEnabled.IsChecked = false;
        ToggleFullOverlayMode(false);
    }

    private void HeaderOverlayButton_Click(object sender, RoutedEventArgs e) => ToggleFullOverlayMode();

    private void ToggleFullOverlayMode() => ToggleFullOverlayMode(!isFullOverlayMode);

    private void ToggleFullOverlayMode(bool enabled)
    {
        if (enabled == isFullOverlayMode)
            return;
        try
        {
            Hide();
            if (enabled)
            {
                if (!hasNormalWindowBounds)
                {
                    normalWindowLeft = Left;
                    normalWindowTop = Top;
                    normalWindowWidth = Width;
                    normalWindowHeight = Height;
                    hasNormalWindowBounds = true;
                }
                isFullOverlayMode = true;
                settings.FullOverlayMode = true;
                ConfigureFullOverlayWindow();
                ApplyFullOverlayPrivacyStyles();
            }
            else
            {
                SaveFullOverlayBounds();
                isFullOverlayMode = false;
                settings.FullOverlayMode = false;
                RestoreNormalWindow();
                ClearFullOverlayPrivacyStyles();
            }
            settings.Save();
            FullOverlayModeEnabled.IsChecked = isFullOverlayMode;
            Show();
            if (isFullOverlayMode)
                Dispatcher.BeginInvoke(new Action(ApplyFullOverlayPrivacyStyles), DispatcherPriority.Render);
            else
            {
                ClearFullOverlayPrivacyStyles();
                Dispatcher.BeginInvoke(new Action(ClearFullOverlayPrivacyStyles), DispatcherPriority.Render);
            }
            Activate();
            UpdateFullOverlayStatus();
        }
        catch (Exception ex)
        {
            FullOverlayModeEnabled.IsChecked = isFullOverlayMode;
            FullOverlayStatusText.Text = $"Could not change overlay mode: {ex.Message}";
            Show();
        }
    }

    private void ConfigureFullOverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        Topmost = true;
        ShowInTaskbar = false;
        Background = (Brush)FindResource("BackgroundBrush");
        RootGrid.Margin = new Thickness(14);
        BrandLogo.Width = 44;
        BrandLogo.Height = 44;
        HeaderSubtitle.Visibility = Visibility.Collapsed;
        MinWidth = 460;
        MinHeight = 560;
        Width = Math.Clamp(settings.FullOverlayWidth, MinWidth,
            Math.Max(MinWidth, SystemParameters.VirtualScreenWidth));
        Height = Math.Clamp(settings.FullOverlayHeight, MinHeight,
            Math.Max(MinHeight, SystemParameters.VirtualScreenHeight));
        Left = Math.Clamp(settings.FullOverlayLeft, SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width);
        Top = Math.Clamp(settings.FullOverlayTop, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - Height);
        OverlayReturnButton.Visibility = Visibility.Visible;
        OverlayModeBadge.Visibility = Visibility.Visible;
    }

    private void RestoreNormalWindow()
    {
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.NoResize;
        Topmost = false;
        ShowInTaskbar = true;
        RootGrid.Margin = new Thickness(22);
        BrandLogo.Width = 58;
        BrandLogo.Height = 58;
        HeaderSubtitle.Visibility = Visibility.Visible;
        MinWidth = 0;
        MinHeight = 0;
        Width = normalWindowWidth;
        Height = normalWindowHeight;
        Left = normalWindowLeft;
        Top = normalWindowTop;
        OverlayReturnButton.Visibility = Visibility.Collapsed;
        OverlayModeBadge.Visibility = Visibility.Collapsed;
    }

    private void ApplyFullOverlayPrivacyStyles()
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        long current = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        long updated = current | NativeMethods.WsExToolWindow | NativeMethods.WsExTopmost;
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GwlExStyle, new IntPtr(updated));
        NativeMethods.SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0020);
        long actual = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        FullOverlayToolWindowActive = (actual & NativeMethods.WsExToolWindow) != 0;
        FullOverlayCaptureExclusionActive = NativeMethods.SetWindowDisplayAffinity(handle, NativeMethods.WdaExcludeFromCapture);
        Topmost = true;
    }

    private void EnsureFullOverlayStyles()
    {
        if (applyingOverlayStyles)
            return;
        IntPtr handle = windowHandle != IntPtr.Zero ? windowHandle : new WindowInteropHelper(this).Handle;
        long style = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        uint affinity = 0;
        NativeMethods.GetWindowDisplayAffinity(handle, out affinity);
        if (!isFullOverlayMode)
        {
            if (affinity != 0)
                ClearFullOverlayPrivacyStyles();
            return;
        }
        if ((style & (long)(NativeMethods.WsExToolWindow | NativeMethods.WsExTopmost)) ==
            (long)(NativeMethods.WsExToolWindow | NativeMethods.WsExTopmost) &&
            affinity == NativeMethods.WdaExcludeFromCapture)
            return;
        applyingOverlayStyles = true;
        try
        {
            ApplyFullOverlayPrivacyStyles();
        }
        finally
        {
            applyingOverlayStyles = false;
        }
    }

    private void ClearFullOverlayPrivacyStyles()
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        long current = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        long updated = current & ~(long)(NativeMethods.WsExToolWindow | NativeMethods.WsExTopmost);
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GwlExStyle, new IntPtr(updated));
        NativeMethods.SetWindowPos(handle, new IntPtr(-2), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0020);
        NativeMethods.SetWindowDisplayAffinity(handle, 0);
        FullOverlayToolWindowActive = false;
        FullOverlayCaptureExclusionActive = false;
    }

    private void SaveFullOverlayBounds()
    {
        settings.FullOverlayLeft = Left;
        settings.FullOverlayTop = Top;
        settings.FullOverlayWidth = Width;
        settings.FullOverlayHeight = Height;
    }

    private void UpdateFullOverlayStatus()
    {
        if (FullOverlayStatusText is null)
            return;
        FullOverlayStatusText.Text = !isFullOverlayMode
            ? "Full-window overlay is off."
            : FullOverlayCaptureExclusionActive
                ? "Full overlay active: capture-excluded, topmost, resizable, draggable, and hidden from taskbar/Alt+Tab."
                : "Full overlay active, but Windows capture exclusion is unavailable on this system.";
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
        geminiCancellation?.Cancel();
        overlayWindow?.Close();
        if (isFullOverlayMode)
            SaveFullOverlayBounds();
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
        geminiCancellation?.Cancel();
        overlayWindow?.Close();
        if (isFullOverlayMode)
            SaveFullOverlayBounds();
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
        var candidates = new (uint Key, string Name)[]
        {
            (0x78, "F9"), (0x79, "F10"), (0x7A, "F11"), (0x7B, "F12"), (0x2C, "Pause")
        };
        foreach (var candidate in candidates)
        {
            if (NativeMethods.RegisterHotKey(windowHandle, StopHotkeyId, HotkeyModifiers, candidate.Key))
            {
                activeStopHotkey = candidate.Name;
                FooterText.Text = $"v{UpdateService.Version}  •  Windows 10/11 x64  •  Stop hotkey: Ctrl+Alt+Shift+{activeStopHotkey}";
                return;
            }
        }
        FooterText.Text = $"v{UpdateService.Version}  •  Windows 10/11 x64  •  Stop hotkey unavailable; use Stop button";
        DetailText.Text = "Could not register a global stop hotkey; use the Stop button instead.";
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (isFullOverlayMode && message == 0x007A && !applyingOverlayStyles)
        {
            applyingOverlayStyles = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (isFullOverlayMode)
                    ApplyFullOverlayPrivacyStyles();
                applyingOverlayStyles = false;
            }), DispatcherPriority.Render);
        }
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
        if (windowHandle != IntPtr.Zero && activeStopHotkey is not null)
            NativeMethods.UnregisterHotKey(windowHandle, StopHotkeyId);
        activeStopHotkey = null;
        windowSource?.RemoveHook(WndProc);
    }

}
