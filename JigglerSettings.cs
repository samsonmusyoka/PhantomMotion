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

    [JsonPropertyName("fullOverlayMode")]
    public bool FullOverlayMode { get; set; }

    [JsonPropertyName("fullOverlayLeft")]
    public double FullOverlayLeft { get; set; } = 100;

    [JsonPropertyName("fullOverlayTop")]
    public double FullOverlayTop { get; set; } = 60;

    [JsonPropertyName("fullOverlayWidth")]
    public double FullOverlayWidth { get; set; } = 560;

    [JsonPropertyName("fullOverlayHeight")]
    public double FullOverlayHeight { get; set; } = 650;

    [JsonPropertyName("typingDwellMilliseconds")]
    public int TypingDwellMilliseconds { get; set; } = 40;

    [JsonPropertyName("typingBurstMode")]
    public bool TypingBurstMode { get; set; } = true;

    [JsonPropertyName("typingCorrectionPercent")]
    public int TypingCorrectionPercent { get; set; } = 2;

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
            settings.TypingDwellMilliseconds = Math.Clamp(settings.TypingDwellMilliseconds, 10, 150);
            settings.TypingCorrectionPercent = Math.Clamp(settings.TypingCorrectionPercent, 0, 10);
            settings.FullOverlayWidth = Math.Clamp(settings.FullOverlayWidth, 420, 1200);
            settings.FullOverlayHeight = Math.Clamp(settings.FullOverlayHeight, 520, 1200);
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
