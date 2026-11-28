using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using StandaloneCaller.Models;

namespace StandaloneCaller.Services;

/// <summary>
/// Local archive of received calls, stored as JSON Lines so it survives
/// broker-side data loss (free platforms often drop or cap message history).
/// File: %LocalAppData%\MqttCaller\received.jsonl
/// </summary>
public static class ReceiveLog
{
    private const int MaxEntries = 500;

    // UTF-8 without BOM: a BOM would corrupt the first JSON line.
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
    private static readonly object Gate = new();
    private static int _writesSinceTrim;

    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string FilePath => Path.Combine(AppSettings.ConfigDir, "received.jsonl");

    public sealed class Entry
    {
        [JsonPropertyName("time")] public string Time { get; set; } = "";
        [JsonPropertyName("content")] public string Content { get; set; } = "";
        [JsonPropertyName("speech")] public bool Speech { get; set; }
        [JsonPropertyName("repeat")] public int Repeat { get; set; }
    }

    /// <summary>Append one received call to the archive.</summary>
    public static void Append(CallMessage message, bool speechPlayed, int repeat)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.ConfigDir);

                var entry = new Entry
                {
                    Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Content = message.Content,
                    Speech = speechPlayed,
                    Repeat = repeat
                };

                File.AppendAllText(FilePath,
                    JsonSerializer.Serialize(entry, Options) + Environment.NewLine,
                    Utf8NoBom);

                // Trim occasionally rather than on every write.
                if (++_writesSinceTrim >= 25)
                {
                    _writesSinceTrim = 0;
                    TrimIfNeeded();
                }
            }
            catch
            {
                // Archiving must never break message handling.
            }
        }
    }

    private static void TrimIfNeeded()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var lines = File.ReadAllLines(FilePath, Utf8NoBom);
            if (lines.Length <= MaxEntries) return;

            var keep = lines.Skip(lines.Length - MaxEntries);
            File.WriteAllLines(FilePath, keep, Utf8NoBom);
        }
        catch { }
    }

    /// <summary>Read the most recent entries, newest first.</summary>
    public static List<Entry> LoadRecent(int max = 200)
    {
        lock (Gate)
        {
            var list = new List<Entry>();
            try
            {
                if (!File.Exists(FilePath)) return list;

                foreach (var line in File.ReadLines(FilePath, Utf8NoBom))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        var e = JsonSerializer.Deserialize<Entry>(line, Options);
                        if (e is not null) list.Add(e);
                    }
                    catch { /* skip malformed line */ }
                }

                if (list.Count > max)
                    list = list.Skip(list.Count - max).ToList();

                list.Reverse();
            }
            catch { }
            return list;
        }
    }

    public static int Count()
    {
        try
        {
            return File.Exists(FilePath) ? File.ReadLines(FilePath, Utf8NoBom).Count(l => l.Trim().Length > 0) : 0;
        }
        catch { return 0; }
    }
}
