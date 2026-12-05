using System.Diagnostics;
using System.Text;

namespace StandaloneCaller.Services;

/// <summary>
/// Per-user auto-start registration.
/// Windows: HKCU Run key (no admin rights needed).
/// macOS:   LaunchAgent plist in ~/Library/LaunchAgents.
/// Other platforms: no-op.
/// </summary>
public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MqttCaller";
    private const string MacLabel = "com.mqttcaller.app";

    /// <summary>Whether auto-start can be configured on this platform.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    public static void Apply(bool enable)
    {
        if (OperatingSystem.IsWindows()) ApplyWindows(enable);
        else if (OperatingSystem.IsMacOS()) ApplyMac(enable);
    }

    // ---------- Windows ----------
    private static void ApplyWindows(bool enable)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key is null) return;

            if (enable)
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return;
                key.SetValue(ValueName, $"\"{exe}\"");
            }
            else
            {
                if (key.GetValue(ValueName) is not null)
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Non-fatal: startup registration is a convenience, not a requirement.
        }
    }

    // ---------- macOS ----------
    private static string MacPlistPath
    {
        get
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, "Library", "LaunchAgents", $"{MacLabel}.plist");
        }
    }

    private static void ApplyMac(bool enable)
    {
        try
        {
            if (!enable)
            {
                if (File.Exists(MacPlistPath))
                {
                    Run("/bin/launchctl", $"unload -w \"{MacPlistPath}\"");
                    File.Delete(MacPlistPath);
                }
                return;
            }

            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;

            Directory.CreateDirectory(Path.GetDirectoryName(MacPlistPath)!);

            var plist = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                <plist version="1.0">
                <dict>
                    <key>Label</key>
                    <string>{MacLabel}</string>
                    <key>ProgramArguments</key>
                    <array>
                        <string>{System.Security.SecurityElement.Escape(exe)}</string>
                    </array>
                    <key>RunAtLoad</key>
                    <true/>
                    <key>KeepAlive</key>
                    <false/>
                </dict>
                </plist>
                """;

            File.WriteAllText(MacPlistPath, plist, new UTF8Encoding(false));
            Run("/bin/launchctl", $"load -w \"{MacPlistPath}\"");
        }
        catch
        {
            // Non-fatal.
        }
    }

    private static void Run(string file, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            p?.WaitForExit(3000);
        }
        catch { }
    }
}
