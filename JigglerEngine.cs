using System.Diagnostics;
using System.Windows;

namespace PhantomMotion;

public sealed class JigglerEngine : IDisposable
{
    private readonly JigglerSettings settings;
    private CancellationTokenSource? cancellation;
    private Task? worker;
    private Task? typerWorker;
    private readonly List<NativeMethods.Point> recentTargets = [];
    private string lastMessage = "Stopped";
    private int moves;
    private int typedCharacters;
    private DateTime startedAt;

    public JigglerEngine(JigglerSettings settings) => this.settings = settings;

    public bool IsRunning => cancellation is not null;
    public int Moves => Volatile.Read(ref moves);
    public int TypedCharacters => Volatile.Read(ref typedCharacters);
    public string LastMessage => Volatile.Read(ref lastMessage);

    public TimeSpan Elapsed => IsRunning ? DateTime.Now - startedAt : TimeSpan.Zero;

    public void Start()
    {
        if (IsRunning)
            return;
        cancellation = new CancellationTokenSource();
        startedAt = DateTime.Now;
        Volatile.Write(ref moves, 0);
        Volatile.Write(ref typedCharacters, 0);
        Volatile.Write(ref lastMessage, "Starting…");
        worker = Task.Run(() => Run(cancellation.Token));
    }

    public void Stop()
    {
        cancellation?.Cancel();
        NativeMethods.SetThreadExecutionState(NativeMethods.Continuous);
        Volatile.Write(ref lastMessage, "Stopped");
    }

    public async Task StopAsync()
    {
        Stop();
        if (worker is not null)
            await worker;
        if (typerWorker is not null)
            await typerWorker;
        cancellation?.Dispose();
        cancellation = null;
        worker = null;
        typerWorker = null;
    }

    public void Dispose()
    {
        Stop();
        cancellation?.Dispose();
    }

    private async Task Run(CancellationToken token)
    {
        try
        {
            KeepAwake();
            int width = NativeMethods.GetSystemMetrics(0);
            int height = NativeMethods.GetSystemMetrics(1);
            var random = Random.Shared;
            double diagonal = Math.Sqrt((width * width) + (height * height));
            var bounds = new Bounds(width, height);
            var session = new SessionState(bounds, diagonal);

            if (settings.AutoTypeEnabled && !string.IsNullOrWhiteSpace(settings.AutoTypeText))
                typerWorker = Task.Run(() => RunAutoTyper(token), token);

            while (!token.IsCancellationRequested)
            {
                await WaitAsync(random.Next(settings.MinimumIntervalSeconds, settings.MaximumIntervalSeconds + 1), token);
                KeepAwake();
                NativeMethods.mouse_event(NativeMethods.Move, 0, 0, 0, UIntPtr.Zero);
                NativeMethods.GetCursorPos(out var current);
                if (session.IsNearEdge(current))
                    await GlideAsync(current, session.RandomInterior(random), session, random, token);

                NativeMethods.GetCursorPos(out current);
                var target = session.RandomTarget(current, random);
                if (await GlideAsync(current, target, session, random, token))
                {
                    session.Remember(target);
                    Interlocked.Increment(ref moves);
                    Volatile.Write(ref lastMessage, $"Last target: {target.X}, {target.Y}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            Volatile.Write(ref lastMessage, $"Error: {ex.Message}");
            cancellation?.Cancel();
        }
        finally
        {
            NativeMethods.SetThreadExecutionState(NativeMethods.Continuous);
        }
    }

    private async Task RunAutoTyper(CancellationToken token)
    {
        try
        {
            for (int countdown = 3; countdown > 0; countdown--)
            {
                Volatile.Write(ref lastMessage, $"Auto typer starts in {countdown}…");
                await Task.Delay(1000, token);
            }

            do
            {
                Volatile.Write(ref lastMessage, "Auto typer waiting for another app…");
                bool completed = await AutoTyper.TypeOnceAsync(settings.AutoTypeText,
                    settings.TypingWordsPerMinute, token, _ => Interlocked.Increment(ref typedCharacters),
                    settings.TypingDwellMilliseconds, settings.TypingBurstMode, settings.TypingCorrectionPercent);
                if (!completed)
                    break;
                Volatile.Write(ref lastMessage, $"Auto typer typed {TypedCharacters} characters");
                if (!settings.RepeatAutoTypeText)
                    break;
                await Task.Delay(1500, token);
            } while (!token.IsCancellationRequested);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Volatile.Write(ref lastMessage, $"Auto typer error: {ex.Message}");
        }
    }

    private void KeepAwake()
    {
        uint flags = NativeMethods.Continuous | NativeMethods.SystemRequired;
        if (settings.KeepDisplayAwake)
            flags |= NativeMethods.DisplayRequired;
        NativeMethods.SetThreadExecutionState(flags);
    }

    private async Task WaitAsync(int seconds, CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!token.IsCancellationRequested)
        {
            double remaining = seconds - stopwatch.Elapsed.TotalSeconds;
            if (remaining <= 0)
                return;
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(250, remaining * 1000)), token);
            KeepAwake();
            NativeMethods.mouse_event(NativeMethods.Move, 0, 0, 0, UIntPtr.Zero);
        }
        token.ThrowIfCancellationRequested();
    }

    private async Task<bool> GlideAsync(NativeMethods.Point start, NativeMethods.Point end,
        SessionState session, Random random, CancellationToken token)
    {
        double distance = session.Distance(start, end);
        if (distance < 10)
            return false;

        var control = session.ControlPoint(start, end, distance, random);
        int durationMs = Math.Min(3000, (int)(350 + distance * 0.55 + random.Next(500)));
        int steps = Math.Max(25, durationMs / 12);
        int pauseAt = random.Next((int)(steps * 0.3), (int)(steps * 0.7));
        bool paused = false;
        var lastCommanded = start;
        bool isRdp = Environment.GetEnvironmentVariable("SESSIONNAME")?.StartsWith("RDP", StringComparison.OrdinalIgnoreCase) == true;

        for (int i = 1; i <= steps; i++)
        {
            token.ThrowIfCancellationRequested();
            if (!isRdp && settings.PauseOnManualMovement && NativeMethods.GetCursorPos(out var beforeMove) &&
                (Math.Abs(beforeMove.X - lastCommanded.X) > 80 || Math.Abs(beforeMove.Y - lastCommanded.Y) > 80))
            {
                Volatile.Write(ref lastMessage, "Paused: manual mouse movement detected");
                return false;
            }
            double t = (double)i / steps;
            double eased = t * t * (3 - 2 * t);
            double x = ((1 - eased) * (1 - eased) * start.X) + (2 * (1 - eased) * eased * control.X) + (eased * eased * end.X) + random.Next(-1, 2);
            double y = ((1 - eased) * (1 - eased) * start.Y) + (2 * (1 - eased) * eased * control.Y) + (eased * eased * end.Y) + random.Next(-1, 2);
            var point = new NativeMethods.Point { X = session.ClampScreenX(x), Y = session.ClampScreenY(y) };
            NativeMethods.SetCursorPos(point.X, point.Y);
            NativeMethods.mouse_event(NativeMethods.Move, 0, 0, 0, UIntPtr.Zero);
            lastCommanded = point;

            if (!paused && i >= pauseAt && random.Next(100) < 8)
            {
                await Task.Delay(random.Next(80, 251), token);
                paused = true;
            }
            await Task.Delay(random.Next(7, 16), token);
        }
        return true;
    }

    public static string SmokeTest()
    {
        try
        {
            NativeMethods.GetCursorPos(out var point);
            var state = new SessionState(new Bounds(NativeMethods.GetSystemMetrics(0), NativeMethods.GetSystemMetrics(1)), 1);
            var target = state.RandomTarget(point, new Random(42));
            uint result = NativeMethods.SetThreadExecutionState(NativeMethods.Continuous);
            if (result == 0)
                return "FAIL: Windows rejected the keep-awake request.";
            NativeMethods.SetThreadExecutionState(NativeMethods.Continuous);
            return $"PASS: Win32 input APIs available; cursor {point.X},{point.Y}; target {target.X},{target.Y}.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
    }
}
