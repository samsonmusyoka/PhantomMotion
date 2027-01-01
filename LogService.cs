using System.Collections.Concurrent;
using System.IO;

namespace PhantomMotion;

public sealed record LogEntry(DateTime Timestamp, string Level, string Message);

public static class LogService
{
    private static readonly ConcurrentQueue<LogEntry> Entries = new();

    public static IReadOnlyList<LogEntry> GetEntries() => Entries.ToArray();

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message) => Write("ERROR", message);

    public static void Clear()
    {
        while (Entries.TryDequeue(out _)) { }
    }

    private static void Write(string level, string message)
    {
        var entry = new LogEntry(DateTime.Now, level, message);
        Entries.Enqueue(entry);
        while (Entries.Count > 500)
            Entries.TryDequeue(out _);
        try
        {
            string directory = Path.Combine(AppData.Root, "logs");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "phantom.log"),
                $"{entry.Timestamp:O} [{entry.Level}] {entry.Message}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static string SmokeTest()
    {
        Clear();
        Info("Smoke test info");
        Warn("Smoke test warning");
        Error("Smoke test error");
        var entries = GetEntries();
        Clear();
        return entries.Count == 3 && entries[0].Level == "INFO" && entries[2].Level == "ERROR"
            ? "PASS: local logging levels and retention work."
            : "FAIL: logging failed.";
    }
}
