using System.Text.Json.Serialization;

namespace StandaloneCaller.Models;

/// <summary>
/// A "call someone" message delivered over MQTT.
/// Plain-text payloads are normalized into this type with default settings.
/// </summary>
public class CallMessage
{
    [JsonPropertyName("content")]
    public string Content { get; set; } = "";

    [JsonPropertyName("speech")]
    public bool Speech { get; set; } = true;

    [JsonPropertyName("repeat")]
    public int Repeat { get; set; } = 1;

    [JsonIgnore]
    public DateTime ReceivedAt { get; set; } = DateTime.Now;
}
