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
        ApplyAdaptiveSize();

        // Re-fit when the monitor layout or DPI scaling changes.
        Screens.Changed += OnScreensChanged;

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

    /// <summary>
    /// Fit the window to the current screen: height grows with content up to a
    /// share of the working area, width shrinks on small screens. Combined with
    /// SizeToContent="Height" this keeps the window snug around its content.
    /// </summary>
    private void ApplyAdaptiveSize()
    {
        var screen = Screens.Primary ?? Screens.All.FirstOrDefault();
        if (screen is null) return;

        var wa = screen.WorkingArea;
        var scaling = screen.Scaling <= 0 ? 1.0 : screen.Scaling;
        var maxH = wa.Height / scaling * 0.88;
        var maxW = wa.Width / scaling * 0.92;

        MaxHeight = Math.Max(480, maxH);
        Width = Math.Max(460, Math.Min(580, maxW));
    }

    private void OnScreensChanged(object? sender, EventArgs e) => ApplyAdaptiveSize();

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
        Screens.Changed -= OnScreensChanged;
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
        RepeatSlider.Value = Math.Clamp(_settings.DefaultRepeat, 1, 10);
        DurationSlider.Value = Math.Clamp(_settings.DisplaySeconds, 3, 180);
        PausedCheck.IsChecked = _settings.Paused;

        AckCheck.IsChecked = _settings.AckEnabled;
        AckTopicBox.Text = _settings.AckTopic;

        OpacitySlider.Value = Math.Clamp(_settings.Opacity, 0.3, 1.0);
        CornerSlider.Value = Math.Clamp(_settings.CornerRadius, 0, 32);
        OpacitySlider.ValueChanged += (_, _) => UpdatePreview();
        CornerSlider.ValueChanged += (_, _) => UpdatePreview();
        DurationSlider.ValueChanged += (_, _) => UpdatePreview();
        RepeatSlider.ValueChanged += (_, _) => UpdatePreview();
        UpdatePreview();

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

    /// <summary>
    /// Reflect slider values in the preview card and the value labels.
    /// Opacity is applied to the card background only, matching the real popup.
    /// </summary>
    private void UpdatePreview()
    {
        if (PreviewCard is null) return;

        var op = Math.Clamp(OpacitySlider.Value, 0.3, 1.0);
        var radius = Math.Clamp(CornerSlider.Value, 0, 32);

        PreviewCard.Background = new Avalonia.Media.SolidColorBrush(
            Avalonia.Media.Color.Parse("#FFFFFF"), op);
        PreviewCard.BorderBrush = new Avalonia.Media.SolidColorBrush(
            Avalonia.Media.Color.Parse("#FFFFFF"), op * 0.45);
        PreviewCard.CornerRadius = new Avalonia.CornerRadius(radius);

        OpacityValue.Text = $"{op:0.00}";
        CornerValue.Text = $"{radius:0}";
        DurationValue.Text = $"{(int)DurationSlider.Value} 秒";
        RepeatValue.Text = $"{(int)RepeatSlider.Value} 次";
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
        _settings.DefaultRepeat = Math.Clamp((int)RepeatSlider.Value, 1, 10);
        _settings.DisplaySeconds = Math.Clamp((int)DurationSlider.Value, 3, 180);
        _settings.Paused = PausedCheck.IsChecked ?? false;
        _settings.AckEnabled = AckCheck.IsChecked ?? true;
        _settings.AckTopic = AckTopicBox.Text?.Trim() ?? "";

        _settings.Opacity = Math.Clamp(OpacitySlider.Value, 0.3, 1.0);
        _settings.CornerRadius = Math.Clamp((int)CornerSlider.Value, 0, 32);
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
