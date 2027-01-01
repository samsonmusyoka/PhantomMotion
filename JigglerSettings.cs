using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhantomMotion;

public sealed class JigglerSettings
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhantomMotion");

    [JsonIgnore]
    public static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    [JsonPropertyName("minimumIntervalSeconds")]
    public int MinimumIntervalSeconds { get; set; } = 12;

    [JsonPropertyName("maximumIntervalSeconds")]
    public int MaximumIntervalSeconds { get; set; } = 18;

    [JsonPropertyName("pauseOnManualMovement")]
    public bool PauseOnManualMovement { get; set; } = true;

    [JsonPropertyName("keepDisplayAwake")]
    public bool KeepDisplayAwake { get; set; } = true;

    [JsonPropertyName("autoTypeEnabled")]
    public bool AutoTypeEnabled { get; set; }

    [JsonPropertyName("autoTypeText")]
    public string AutoTypeText { get; set; } = "";

    [JsonPropertyName("typingWordsPerMinute")]
    public int TypingWordsPerMinute { get; set; } = 80;

    [JsonPropertyName("repeatAutoTypeText")]
    public bool RepeatAutoTypeText { get; set; } = true;

    [JsonPropertyName("overlayEnabled")]
    public bool OverlayEnabled { get; set; }

    [JsonPropertyName("autoUpdateEnabled")]
    public bool AutoUpdateEnabled { get; set; } = true;

    public static JigglerSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new JigglerSettings();
            var settings = JsonSerializer.Deserialize<JigglerSettings>(File.ReadAllText(SettingsPath));
            if (settings is null)
                return new JigglerSettings();
            settings.MinimumIntervalSeconds = Math.Clamp(settings.MinimumIntervalSeconds, 1, 3600);
            settings.MaximumIntervalSeconds = Math.Clamp(settings.MaximumIntervalSeconds, settings.MinimumIntervalSeconds, 3600);
            settings.TypingWordsPerMinute = Math.Clamp(settings.TypingWordsPerMinute, 20, 300);
            settings.AutoTypeText ??= "";
            if (settings.AutoTypeText.Length > 10000)
                settings.AutoTypeText = settings.AutoTypeText[..10000];
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new JigglerSettings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings are optional; the application remains usable when storage is unavailable.
        }
    }
}
