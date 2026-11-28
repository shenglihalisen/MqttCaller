using System.Text.Json;
using StandaloneCaller.Models;

namespace StandaloneCaller.Services;

/// <summary>
/// Parses raw MQTT payloads into <see cref="CallMessage"/>.
/// Brokers pass payloads through verbatim, so we must tolerate:
/// valid JSON with/without fields, plain text, and malformed JSON.
/// </summary>
public static class CallMessageParser
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public const int MaxRepeat = 10;

    public static CallMessage Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new CallMessage { Content = "(空消息)", Speech = false, Repeat = 1 };

        var text = raw.Trim();

        // Try JSON object first. Require a non-empty content field.
        if (text.StartsWith('{') && text.EndsWith('}'))
        {
            try
            {
                var msg = JsonSerializer.Deserialize<CallMessage>(text, Options);
                if (msg is not null && !string.IsNullOrWhiteSpace(msg.Content))
                {
                    msg.Repeat = Math.Clamp(msg.Repeat, 1, MaxRepeat);
                    return msg;
                }
            }
            catch (JsonException)
            {
                // fall through: treat as plain text
            }
        }

        // Plain text or malformed JSON: show verbatim, speak once.
        return new CallMessage { Content = text, Speech = true, Repeat = 1 };
    }
}
