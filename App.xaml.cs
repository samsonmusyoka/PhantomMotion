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
