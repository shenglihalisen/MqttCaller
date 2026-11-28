using Avalonia.Controls;
using Avalonia.Interactivity;
using StandaloneCaller.Models;
using StandaloneCaller.Services;

namespace StandaloneCaller.Views;

/// <summary>
/// Settings window. Closing it hides the window instead of exiting, since the
/// app lives in the tray. All values are written back into the shared
/// <see cref="AppSettings"/> instance so services pick them up immediately.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly MqttCallService _mqtt;
    private bool _allowClose;

    public SettingsWindow(AppSettings settings, MqttCallService mqtt)
    {
        _settings = settings;
        _mqtt = mqtt;
        InitializeComponent();

        _mqtt.StatusChanged += OnStatusChanged;
        Closing += OnClosing;
        FillFromSettings();
        UpdateTopicHint();
        StatusText.Text = _mqtt.Status;

        UserBox.TextChanged += (_, _) => UpdateTopicHint();
        ProjectBox.TextChanged += (_, _) => UpdateTopicHint();
        TopicBox.TextChanged += (_, _) => UpdateTopicHint();
        FullTopicBox.TextChanged += (_, _) => UpdateTopicHint();
        AckTopicBox.TextChanged += (_, _) => UpdateTopicHint();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        Hide();
    }

    /// <summary>Allow the app to really close this window on exit.</summary>
    public void ForceClose()
    {
        _allowClose = true;
        _mqtt.StatusChanged -= OnStatusChanged;
        Close();
    }

    public void RefreshStatus() => StatusText.Text = _mqtt.Status;

    private void OnStatusChanged(object? sender, string status) => StatusText.Text = status;

    private void FillFromSettings()
    {
        BrokerBox.Text = _settings.Broker;
        PortBox.Value = _settings.Port;
        TlsCheck.IsChecked = _settings.UseTls;
        UserBox.Text = _settings.User;
        PasswordBox.Text = _settings.Password;
        ProjectBox.Text = _settings.Project;
        TopicBox.Text = _settings.Topic;
        FullTopicBox.Text = _settings.FullTopicOverride;

        SpeechCheck.IsChecked = _settings.SpeechEnabled;
        RepeatBox.Value = _settings.DefaultRepeat;
        DisplaySecondsBox.Value = _settings.DisplaySeconds;
        PausedCheck.IsChecked = _settings.Paused;

        AckCheck.IsChecked = _settings.AckEnabled;
        AckTopicBox.Text = _settings.AckTopic;

        OpacityBox.Value = (decimal)_settings.Opacity;
        CornerRadiusBox.Value = _settings.CornerRadius;

        foreach (var item in PositionCombo.Items.OfType<ComboBoxItem>())
        {
            if ((item.Tag as string) == _settings.PopupPosition)
            {
                PositionCombo.SelectedItem = item;
                break;
            }
        }
        PositionCombo.SelectedItem ??= PositionCombo.Items[0];

        StartupCheck.IsChecked = _settings.RunAtStartup;
    }

    private void UpdateTopicHint()
    {
        var u = UserBox.Text?.Trim() ?? "";
        var p = ProjectBox.Text?.Trim() ?? "";
        var t = string.IsNullOrWhiteSpace(TopicBox.Text) ? "call" : TopicBox.Text!.Trim();
        var full = FullTopicBox.Text?.Trim() ?? "";
        var callTopic = !string.IsNullOrEmpty(full)
            ? full
            : (u.Length > 0 && p.Length > 0 ? $"{u}/{p}/{t}" : t);
        TopicHint.Text = $"将订阅：{callTopic}";

        var ack = AckTopicBox.Text?.Trim() ?? "";
        AckHint.Text = $"回执将发布到：{(ack.Length > 0 ? ack : callTopic + "_ack")}";
    }

    private async void SaveButton_OnClick(object? sender, RoutedEventArgs e)
    {
        _settings.Broker = BrokerBox.Text?.Trim() ?? "";
        _settings.Port = (int)(PortBox.Value ?? 1883);
        _settings.UseTls = TlsCheck.IsChecked ?? false;
        _settings.User = UserBox.Text?.Trim() ?? "";
        _settings.Password = PasswordBox.Text ?? "";
        _settings.Project = ProjectBox.Text?.Trim() ?? "";
        _settings.Topic = string.IsNullOrWhiteSpace(TopicBox.Text) ? "call" : TopicBox.Text!.Trim();
        _settings.FullTopicOverride = FullTopicBox.Text?.Trim() ?? "";

        _settings.SpeechEnabled = SpeechCheck.IsChecked ?? true;
        _settings.DefaultRepeat = (int)(RepeatBox.Value ?? 1);
        _settings.DisplaySeconds = (int)(DisplaySecondsBox.Value ?? 15);
        _settings.Paused = PausedCheck.IsChecked ?? false;
        _settings.AckEnabled = AckCheck.IsChecked ?? true;
        _settings.AckTopic = AckTopicBox.Text?.Trim() ?? "";

        _settings.Opacity = (double)(OpacityBox.Value ?? 1m);
        _settings.CornerRadius = (int)(CornerRadiusBox.Value ?? 18);
        if (PositionCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string tag)
            _settings.PopupPosition = tag;

        var wantStartup = StartupCheck.IsChecked ?? false;
        if (wantStartup != _settings.RunAtStartup)
        {
            _settings.RunAtStartup = wantStartup;
            StartupManager.Apply(wantStartup);
        }

        _settings.Save();
        _mqtt.UpdateSettings(_settings);

        StatusText.Text = "设置已保存，正在重连…";
        SaveButton.IsEnabled = false;
        try
        {
            await _mqtt.RestartAsync();
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private void TestButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var msg = new CallMessage
        {
            Content = "这是一条测试消息，用来确认弹窗和语音是否正常。",
            Speech = _settings.SpeechEnabled,
            Repeat = Math.Clamp(_settings.DefaultRepeat, 1, 10)
        };
        var repeat = _settings.SpeechEnabled ? msg.Repeat : 0;
        App.PopupService?.Show(msg, repeat);
    }

    private void CloseButton_OnClick(object? sender, RoutedEventArgs e) => Hide();
}
