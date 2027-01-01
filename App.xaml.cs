using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace PhantomMotion;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Any(value => value.Equals("--ui-test-host", StringComparison.OrdinalIgnoreCase) ||
                                value.Equals("--assistant-ui-host", StringComparison.OrdinalIgnoreCase) ||
                                value.EndsWith("-test", StringComparison.OrdinalIgnoreCase)))
        {
            Environment.SetEnvironmentVariable("PHANTOMMOTION_DATA_DIR",
                Path.Combine(Path.GetTempPath(), "PhantomMotion-test-" + Guid.NewGuid().ToString("N")));
        }
        int applyUpdateIndex = Array.FindIndex(e.Args, value => value.Equals("--apply-update", StringComparison.OrdinalIgnoreCase));
        if (applyUpdateIndex >= 0 && applyUpdateIndex + 3 < e.Args.Length)
        {
            UpdateService.ApplyUpdate(e.Args[applyUpdateIndex + 1], e.Args[applyUpdateIndex + 2],
                int.Parse(e.Args[applyUpdateIndex + 3]));
            Shutdown(0);
            return;
        }
        if (e.Args.Contains("--smoke-test", StringComparer.OrdinalIgnoreCase))
        {
            var result = JigglerEngine.SmokeTest();
            string reportPath = Path.Combine(Path.GetTempPath(), "PhantomMotion-smoke-test.txt");
            File.WriteAllText(reportPath, result);
            Shutdown(result.StartsWith("PASS") ? 0 : 1);
            return;
        }
        if (e.Args.Contains("--engine-test", StringComparer.OrdinalIgnoreCase))
        {
            string reportPath = Path.Combine(Path.GetTempPath(), "PhantomMotion-engine-test.txt");
            using var engine = new JigglerEngine(new JigglerSettings
            {
                MinimumIntervalSeconds = 1,
                MaximumIntervalSeconds = 1,
                PauseOnManualMovement = false
            });
            try
            {
                engine.Start();
                await Task.Delay(8000);
                await engine.StopAsync();
                string result = engine.Moves > 0
                    ? $"PASS: engine completed {engine.Moves} moves and stopped cleanly."
                    : "FAIL: engine did not complete a movement cycle.";
                File.WriteAllText(reportPath, result);
                Shutdown(engine.Moves > 0 ? 0 : 1);
            }
            catch (Exception ex)
            {
                File.WriteAllText(reportPath, $"FAIL: {ex.Message}");
                Shutdown(1);
            }
            return;
        }

        int typerTestIndex = Array.FindIndex(e.Args, value => value.Equals("--typer-test", StringComparison.OrdinalIgnoreCase));
        int typerFileIndex = Array.FindIndex(e.Args, value => value.Equals("--typer-test-file", StringComparison.OrdinalIgnoreCase));
        if (typerTestIndex >= 0 || typerFileIndex >= 0)
        {
            string reportPath = Path.Combine(Path.GetTempPath(), "PhantomMotion-typer-test.txt");
            string text = typerFileIndex >= 0 && typerFileIndex + 1 < e.Args.Length
                ? File.ReadAllText(e.Args[typerFileIndex + 1])
                : typerTestIndex + 1 < e.Args.Length ? e.Args[typerTestIndex + 1] : "PhantomMotion typer test";
            try
            {
                string layout = AutoTyper.SmokeTest();
                if (!layout.StartsWith("PASS"))
                    throw new InvalidOperationException(layout);
                int delayIndex = Array.FindIndex(e.Args, value => value.Equals("--typer-delay", StringComparison.OrdinalIgnoreCase));
                if (delayIndex >= 0 && delayIndex + 1 < e.Args.Length && int.TryParse(e.Args[delayIndex + 1], out int delayMs))
                    await Task.Delay(Math.Clamp(delayMs, 0, 10000));
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                bool completed = await AutoTyper.TypeOnceAsync(text, 120, timeout.Token,
                    dwellMilliseconds: 40, burstMode: true, correctionPercent: 2);
                string result = completed ? $"PASS: typed {text.Length} characters into the foreground app." : "FAIL: no text was typed.";
                File.WriteAllText(reportPath, result);
                Shutdown(completed ? 0 : 1);
            }
            catch (Exception ex)
            {
                File.WriteAllText(reportPath, $"FAIL: {ex.Message}");
                Shutdown(1);
            }
            return;
        }
        if (e.Args.Contains("--overlay-test", StringComparer.OrdinalIgnoreCase))
        {
            var overlay = new OverlayWindow();
            overlay.Show();
            await Task.Delay(600);
            string result = overlay.CaptureExclusionActive && overlay.ClickThroughActive && overlay.ToolWindowActive &&
                            overlay.Topmost && !overlay.ShowInTaskbar
                ? "PASS: overlay is capture-excluded, click-through, topmost, and hidden from the taskbar."
                : $"FAIL: capture={overlay.CaptureExclusionActive}, clickThrough={overlay.ClickThroughActive}, toolWindow={overlay.ToolWindowActive}, topmost={overlay.Topmost}, taskbar={overlay.ShowInTaskbar}.";
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-overlay-test.txt"), result);
            overlay.Close();
            Shutdown(result.StartsWith("PASS") ? 0 : 1);
            return;
        }
        if (e.Args.Contains("--full-overlay-test", StringComparer.OrdinalIgnoreCase))
        {
            var window = new MainWindow(startInFullOverlay: true);
            window.Show();
            await Task.Delay(700);
            string result = window.FullOverlayCaptureExclusionActive && window.FullOverlayToolWindowActive &&
                            window.Topmost && !window.ShowInTaskbar && window.WindowStyle == WindowStyle.None &&
                            window.ResizeMode == ResizeMode.CanResize
                ? "PASS: full overlay is capture-excluded, opaque, topmost, resizable, and taskbar-hidden."
                : $"FAIL: capture={window.FullOverlayCaptureExclusionActive}, toolWindow={window.FullOverlayToolWindowActive}, topmost={window.Topmost}, taskbar={window.ShowInTaskbar}, style={window.WindowStyle}, resize={window.ResizeMode}.";
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-full-overlay-test.txt"), result);
            Application.Current.Shutdown(result.StartsWith("PASS") ? 0 : 1);
            return;
        }
        if (e.Args.Contains("--full-overlay-render-test", StringComparer.OrdinalIgnoreCase))
        {
            var window = new MainWindow(startInFullOverlay: true);
            window.Show();
            await Task.Delay(800);
            window.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            string imagePath = Path.Combine(Path.GetTempPath(), "PhantomMotion-full-overlay.png");
            using (var stream = File.Create(imagePath))
                encoder.Save(stream);
            string result = $"PASS: full overlay rendered to {imagePath}";
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-full-overlay-render-test.txt"), result);
            Application.Current.Shutdown(0);
            return;
        }
        if (e.Args.Contains("--assistant-test", StringComparer.OrdinalIgnoreCase))
        {
            string[] results =
            [
                SecretStore.SmokeTest(),
                await ScreenshotService.SmokeTest(),
                GeminiService.SmokeTest()
            ];
            string result = results.All(value => value.StartsWith("PASS"))
                ? "PASS: assistant key protection, visible screenshot capture, and Gemini formatting are valid."
                : string.Join(Environment.NewLine, results);
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-assistant-test.txt"), result);
            Shutdown(result.StartsWith("PASS") ? 0 : 1);
            return;
        }
        if (e.Args.Contains("--productivity-test", StringComparer.OrdinalIgnoreCase))
        {
            string[] results =
            [
                ChatStore.SmokeTest(),
                await AttachmentService.SmokeTest(),
                CodeExtractor.SmokeTest(),
                await ScreenshotService.RegionSmokeTest(),
                LogService.SmokeTest()
            ];
            string result = results.All(value => value.StartsWith("PASS"))
                ? "PASS: chats, attachments, code extraction, region capture, and local logs are valid."
                : string.Join(Environment.NewLine, results);
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-productivity-test.txt"), result);
            Shutdown(result.StartsWith("PASS") ? 0 : 1);
            return;
        }
        if (e.Args.Contains("--assistant-render-test", StringComparer.OrdinalIgnoreCase))
        {
            var window = new MainWindow(startInFullOverlay: true);
            window.Show();
            window.AssistantTab.IsChecked = true;
            await Task.Delay(800);
            window.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),
                (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            string imagePath = Path.Combine(Path.GetTempPath(), "PhantomMotion-assistant.png");
            using (var stream = File.Create(imagePath))
                encoder.Save(stream);
            string result = $"PASS: assistant panel rendered to {imagePath}";
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-assistant-render-test.txt"), result);
            Application.Current.Shutdown(0);
            return;
        }
        if (e.Args.Contains("--assistant-handoff-test", StringComparer.OrdinalIgnoreCase))
        {
            var window = new MainWindow();
            window.GeminiAnswer.Text = "Test answer from Gemini";
            window.LoadAnswerIntoAutoTyper();
            bool valid = window.AutoTypeText.Text == "Test answer from Gemini" &&
                         window.AutoTypeEnabled.IsChecked == true &&
                         window.RepeatAutoTypeText.IsChecked == false &&
                         window.TyperTab.IsChecked == true;
            string result = valid
                ? "PASS: Gemini answer loaded into Auto Typer with repeat disabled and typer tab selected."
                : "FAIL: Gemini answer handoff did not update the typer controls.";
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-assistant-handoff-test.txt"), result);
            Application.Current.Shutdown(valid ? 0 : 1);
            return;
        }
        if (e.Args.Contains("--ui-test-host", StringComparer.OrdinalIgnoreCase) ||
            e.Args.Contains("--assistant-ui-host", StringComparer.OrdinalIgnoreCase))
        {
            MainWindow = new MainWindow(ignoreSavedOverlay: true);
            MainWindow.Show();
            return;
        }
        if (e.Args.Contains("--update-test", StringComparer.OrdinalIgnoreCase))
        {
            string result = UpdateService.SmokeTest();
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "PhantomMotion-update-test.txt"), result);
            Shutdown(result.StartsWith("PASS") ? 0 : 1);
            return;
        }
        if (e.Args.Contains("--check-update", StringComparer.OrdinalIgnoreCase))
        {
            string reportPath = Path.Combine(Path.GetTempPath(), "PhantomMotion-update-check.txt");
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                var update = await UpdateService.CheckForUpdateAsync(timeout.Token);
                string result = update is null
                    ? $"PASS: PhantomMotion {UpdateService.Version} is up to date."
                    : $"PASS: update available: {update.TagName}.";
                File.WriteAllText(reportPath, result);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(reportPath, $"FAIL: {ex.Message}");
                Shutdown(1);
            }
            return;
        }

        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
