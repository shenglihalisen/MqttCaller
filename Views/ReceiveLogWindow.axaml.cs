using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using StandaloneCaller.Services;

namespace StandaloneCaller.Views;

/// <summary>
/// Shows locally archived received calls, independent of any broker-side
/// history. Also lets the user open the raw JSONL file.
/// </summary>
public partial class ReceiveLogWindow : Window
{
    public ReceiveLogWindow()
    {
        InitializeComponent();
        OpenFolderButton.Click += OnOpenFile;
        RefreshButton.Click += (_, _) => Reload();
        CloseButton.Click += (_, _) => Close();
        Reload();
    }

    private void Reload()
    {
        var entries = ReceiveLog.LoadRecent(300);
        ListHost.ItemsSource = entries;

        var total = ReceiveLog.Count();
        CountText.Text = $"共 {total} 条 · 显示最近 {entries.Count} 条";
        SummaryText.Text = entries.Count == 0
            ? "还没有接收记录。收到喊话消息后会自动存档到本地。"
            : $"存档位置：{ReceiveLog.FilePath}（保留最近 {500} 条）";
    }

    private void OnOpenFile(object? sender, RoutedEventArgs e)
    {
        try
        {
            var path = ReceiveLog.FilePath;
            if (System.IO.File.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppSettings_ConfigDir}\"") { UseShellExecute = true });
        }
        catch { }
    }

    private static string AppSettings_ConfigDir => Models.AppSettings.ConfigDir;
}
