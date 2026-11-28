using StandaloneCaller.Models;

namespace StandaloneCaller.Services;

/// <summary>
/// Minimal file logger under %LocalAppData%\MqttCaller\app.log.
/// Keeps the last ~200 KB so it never grows without bound.
/// </summary>
public static class Logger
{
    private static readonly object Gate = new();
    private const long MaxBytes = 200 * 1024;

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message} :: {ex.GetType().Name}: {ex.Message}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppSettings.ConfigDir);
                var path = Path.Combine(AppSettings.ConfigDir, "app.log");

                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                {
                    var old = path + ".1";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(path, old);
                }

                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}\n");
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }
}
