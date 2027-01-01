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
                await Task.Delay(4500);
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

        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
