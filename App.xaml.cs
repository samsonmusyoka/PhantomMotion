using System.IO;
using System.Windows;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace PhantomMotion;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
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
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                bool completed = await AutoTyper.TypeOnceAsync(text, 300, timeout.Token);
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

        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
