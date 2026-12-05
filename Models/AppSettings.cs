using System.Text.Json;
using System.Text.Json.Serialization;

namespace StandaloneCaller.Models;

/// <summary>
/// Application settings, persisted as JSON under %LocalAppData%\MqttCaller\settings.json.
/// Credentials stay on this machine only.
/// </summary>
public class AppSettings
{
    // ---- MQTT ----
    public string Broker { get; set; } = "mixio.mixly.cn";
    public int Port { get; set; } = 1883;
    public bool UseTls { get; set; }
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string Project { get; set; } = "";
    public string Topic { get; set; } = "call";
    /// <summary>Optional explicit full topic; overrides auto-composition when set.</summary>
    public string FullTopicOverride { get; set; } = "";

    // ---- Acknowledgement ----
    /// <summary>Publish a receipt confirmation after a message is received.</summary>
    public bool AckEnabled { get; set; } = true;
    /// <summary>Optional explicit ack topic; empty means "&lt;full topic&gt;_ack".</summary>
    public string AckTopic { get; set; } = "";

    // ---- Behavior ----
    public bool SpeechEnabled { get; set; } = true;
    public int DefaultRepeat { get; set; } = 1;
    public int DisplaySeconds { get; set; } = 15;
    public bool Paused { get; set; }

    // ---- Appearance ----
    public double Opacity { get; set; } = 1.0;
    public int CornerRadius { get; set; } = 18;
    /// <summary>Popup anchor: BottomRight | TopCenter | Center.</summary>
    public string PopupPosition { get; set; } = "BottomRight";

    // ---- Startup ----
    public bool RunAtStartup { get; set; }

    [JsonIgnore]
    public string FullTopic =>
        !string.IsNullOrWhiteSpace(FullTopicOverride)
            ? FullTopicOverride.Trim()
            : (string.IsNullOrWhiteSpace(User) || string.IsNullOrWhiteSpace(Project)
                ? Topic
                : $"{User}/{Project}/{Topic}");

    /// <summary>
    /// Topic this device publishes receipts to. Defaults to the call topic plus
    /// "_ack", e.g. user/project/call_ack.
    /// </summary>
    [JsonIgnore]
    public string FullAckTopic =>
        !string.IsNullOrWhiteSpace(AckTopic) ? AckTopic.Trim() : FullTopic + "_ack";

    // ---- Persistence ----
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// Per-user config folder. Windows keeps the existing
    /// %LocalAppData%\MqttCaller so upgrades find their settings; macOS uses
    /// the conventional ~/Library/Application Support location.
    /// </summary>
    public static string ConfigDir
    {
        get
        {
            if (OperatingSystem.IsMacOS())
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(home, "Library", "Application Support", "MqttCaller");
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MqttCaller");
        }
    }

    private static string ConfigPath => Path.Combine(ConfigDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null) return loaded;
            }
        }
        catch
        {
            // Corrupted config: fall back to defaults rather than crashing at startup.
        }
        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, JsonOptions));
    }
}
