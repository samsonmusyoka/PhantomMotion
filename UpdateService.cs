using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace PhantomMotion;

public sealed record UpdateInfo(Version Version, string TagName, string DownloadUrl, string ChecksumsUrl, string ReleaseNotes);

public static class UpdateService
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/samsonmusyoka/PhantomMotion/releases/latest";
    private static readonly Version CurrentVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 3, 0);

    public static Version Version => CurrentVersion;

    public static async Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken token)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"PhantomMotion/{CurrentVersion}");
        client.Timeout = TimeSpan.FromSeconds(20);
        using var response = await client.GetAsync(LatestReleaseUrl, token);
        if (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("GitHub update check is rate-limited (403). Try again later.");
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        var root = document.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out Version? remoteVersion) || remoteVersion <= CurrentVersion)
            return null;

        string? downloadUrl = null;
        string? checksumsUrl = null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "";
            string url = asset.GetProperty("browser_download_url").GetString() ?? "";
            if (name.Equals("PhantomMotion.exe", StringComparison.OrdinalIgnoreCase))
                downloadUrl = url;
            else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                checksumsUrl = url;
        }

        if (downloadUrl is null || checksumsUrl is null)
            throw new InvalidOperationException("The latest release is missing the executable or checksum file.");
        ValidateDownloadUrl(downloadUrl);
        ValidateDownloadUrl(checksumsUrl);
        string notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "";
        return new UpdateInfo(remoteVersion, tag, downloadUrl, checksumsUrl, notes);
    }

    public static async Task<string> DownloadAndVerifyAsync(UpdateInfo update, CancellationToken token)
    {
        string directory = Path.Combine(Path.GetTempPath(), "PhantomMotion-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string executablePath = Path.Combine(directory, "PhantomMotion.exe");
        string checksumsPath = Path.Combine(directory, "SHA256SUMS.txt");
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"PhantomMotion/{CurrentVersion}");
        client.Timeout = TimeSpan.FromMinutes(10);
        await DownloadAsync(client, update.DownloadUrl, executablePath, token);
        await DownloadAsync(client, update.ChecksumsUrl, checksumsPath, token);

        string expected = ParseExpectedHash(await File.ReadAllTextAsync(checksumsPath, token), "PhantomMotion.exe");
        string actual = ComputeSha256(executablePath);
        if (!expected.Equals(actual, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The downloaded update failed SHA-256 verification.");
        return executablePath;
    }

    public static void LaunchUpdaterAndRestart(string downloadedExecutable)
    {
        string currentExecutable = Environment.ProcessPath ??
            throw new InvalidOperationException("Could not determine the running executable path.");
        string updaterExecutable = Path.Combine(Path.GetDirectoryName(downloadedExecutable)!,
            "PhantomMotion.Updater." + Guid.NewGuid().ToString("N") + ".exe");
        File.Copy(currentExecutable, updaterExecutable);
        var startInfo = new ProcessStartInfo
        {
            FileName = updaterExecutable,
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory
        };
        startInfo.ArgumentList.Add("--apply-update");
        startInfo.ArgumentList.Add(downloadedExecutable);
        startInfo.ArgumentList.Add(currentExecutable);
        startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(startInfo);
    }

    public static string ApplyUpdate(string downloadedExecutable, string targetExecutable, int parentProcessId)
    {
        string reportPath = Path.Combine(Path.GetTempPath(), "PhantomMotion-update.txt");
        try
        {
            try
            {
                using var parent = Process.GetProcessById(parentProcessId);
                if (!parent.WaitForExit(30_000))
                    throw new TimeoutException("The running PhantomMotion process did not exit in time.");
            }
            catch (ArgumentException)
            {
                // The parent exited before the updater process started waiting.
            }
            for (int attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    File.Copy(downloadedExecutable, targetExecutable, true);
                    break;
                }
                catch (IOException) when (attempt < 19)
                {
                    Thread.Sleep(500);
                }
            }
            Process.Start(new ProcessStartInfo(targetExecutable) { UseShellExecute = true });
            string result = "PASS: update installed and PhantomMotion restarted.";
            File.WriteAllText(reportPath, result);
            return result;
        }
        catch (Exception ex)
        {
            string result = $"FAIL: {ex.Message}";
            File.WriteAllText(reportPath, result);
            return result;
        }
    }

    public static string SmokeTest()
    {
        try
        {
            if (!IsNewerVersion(new Version(1, 3, 0), new Version(1, 2, 0)))
                return "FAIL: version comparison is incorrect.";
            string path = Path.Combine(Path.GetTempPath(), "PhantomMotion-update-smoke-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "PhantomMotion update smoke test");
            string hash = ComputeSha256(path);
            string parsed = ParseExpectedHash($"{hash}  PhantomMotion.exe{Environment.NewLine}", "PhantomMotion.exe");
            File.Delete(path);
            return parsed.Equals(hash, StringComparison.OrdinalIgnoreCase)
                ? "PASS: update version comparison and SHA-256 verification are valid."
                : "FAIL: checksum parsing is incorrect.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
    }

    public static bool IsNewerVersion(Version candidate, Version current) => candidate > current;

    private static async Task DownloadAsync(HttpClient client, string url, string destination, CancellationToken token)
    {
        using var response = await client.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(token);
        await using var destinationStream = File.Create(destination);
        await source.CopyToAsync(destinationStream, token);
    }

    private static string ParseExpectedHash(string checksums, string assetName)
    {
        foreach (string line in checksums.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && parts[^1].TrimStart('*').Equals(assetName, StringComparison.OrdinalIgnoreCase))
                return parts[0];
        }
        throw new InvalidDataException($"No checksum found for {assetName}.");
    }

    private static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static void ValidateDownloadUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !(uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
              uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("The release asset URL is not a trusted HTTPS GitHub URL.");
    }
}
