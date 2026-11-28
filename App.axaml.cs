using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using StandaloneCaller.Models;
using StandaloneCaller.Services;
using StandaloneCaller.Views;

namespace StandaloneCaller;

public partial class App : Application
{
    public static AppSettings? Settings { get; private set; }
    public static CallPopupService? PopupService { get; private set; }
    public static MqttCallService? MqttService { get; private set; }

    private SettingsWindow? _settingsWindow;
    private CallSpeechService? _speech;
    private TrayIcon? _tray;
    private NativeMenuItem? _pauseItem;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Tray-only app: never exit just because no window is open.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.Exit += OnAppExit;

            Settings = AppSettings.Load();

            _speech = new CallSpeechService();
            PopupService = new CallPopupService(_speech, Settings);
            MqttService = new MqttCallService(PopupService, Settings);

            BuildTray();

            Logger.Info($"应用启动，配置目录 {AppSettings.ConfigDir}，主题 {Settings.FullTopic}");

            // Connect in the background; failures surface in the tray/settings status.
            _ = MqttService.StartAsync();

            // Allow "--settings" / "--log" to open a window right away (handy for shortcuts).
            var args = Environment.GetCommandLineArgs();
            if (args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
                ShowSettings();
            else if (args.Any(a => a.Equals("--log", StringComparison.OrdinalIgnoreCase)))
                OnReceiveLogClick(null, EventArgs.Empty);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Build the tray icon and menu in code - x:Name inside TrayIcon.Icons does
    /// not generate fields, and we need to mutate the pause item's header.
    /// </summary>
    private void BuildTray()
    {
        _pauseItem = new NativeMenuItem { Header = "暂停接收" };
        _pauseItem.Click += OnPauseClick;

        var settingsItem = new NativeMenuItem { Header = "打开设置…" };
        settingsItem.Click += OnSettingsClick;

        var testItem = new NativeMenuItem { Header = "发送测试消息" };
        testItem.Click += OnTestClick;

        var logItem = new NativeMenuItem { Header = "接收记录…" };
        logItem.Click += OnReceiveLogClick;

        var exitItem = new NativeMenuItem { Header = "退出" };
        exitItem.Click += OnExitClick;

        var menu = new NativeMenu();
        menu.Items.Add(settingsItem);
        menu.Items.Add(testItem);
        menu.Items.Add(logItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(exitItem);

        _tray = new TrayIcon
        {
            Icon = LoadTrayIcon(),
            ToolTipText = "MQTT 喊人",
            Menu = menu,
            IsVisible = true
        };
        _tray.Clicked += OnTrayClicked;

        TrayIcon.SetIcons(this, new TrayIcons { _tray });
        UpdatePauseHeader();
    }

    private static WindowIcon? LoadTrayIcon()
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://MqttCaller/Assets/icon.ico"));
            return new WindowIcon(stream);
        }
        catch
        {
            return null;
        }
    }

    private void OnAppExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        Logger.Info("应用退出");
        PopupService?.CloseCurrent();
        _speech?.Dispose();
        if (MqttService is not null)
            _ = MqttService.DisposeAsync();
    }

    private void UpdatePauseHeader()
    {
        if (_pauseItem is null || Settings is null) return;
        _pauseItem.Header = Settings.Paused ? "恢复接收" : "暂停接收";
    }

    private void ShowSettings()
    {
        if (Settings is null || MqttService is null) return;
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(Settings, MqttService);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        else
        {
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }
        _settingsWindow.RefreshStatus();
    }

    // ---- Tray menu handlers ----
    private void OnTrayClicked(object? sender, EventArgs e) => ShowSettings();

    private void OnSettingsClick(object? sender, EventArgs e) => ShowSettings();

    private void OnTestClick(object? sender, EventArgs e)
    {
        if (Settings is null || PopupService is null) return;
        var msg = new CallMessage
        {
            Content = "这是一条测试消息，用来确认弹窗和语音是否正常。",
            Speech = Settings.SpeechEnabled,
            Repeat = Math.Clamp(Settings.DefaultRepeat, 1, 10)
        };
        PopupService.Show(msg, Settings.SpeechEnabled ? msg.Repeat : 0);
    }

    private ReceiveLogWindow? _logWindow;

    private void OnReceiveLogClick(object? sender, EventArgs e)
    {
        if (_logWindow is null)
        {
            _logWindow = new ReceiveLogWindow();
            _logWindow.Closed += (_, _) => _logWindow = null;
            _logWindow.Show();
        }
        else
        {
            _logWindow.Show();
            _logWindow.Activate();
        }
    }

    private void OnPauseClick(object? sender, EventArgs e)
    {
        if (Settings is null) return;
        Settings.Paused = !Settings.Paused;
        Settings.Save();
        UpdatePauseHeader();
        if (Settings.Paused) PopupService?.CloseCurrent();
    }

    private void OnExitClick(object? sender, EventArgs e)
    {
        _settingsWindow?.ForceClose();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }
}
