using System.Text;
using Avalonia.Threading;
using MQTTnet;
using MQTTnet.Client;
using StandaloneCaller.Models;

namespace StandaloneCaller.Services;

/// <summary>
/// MQTT client. Connects on start, auto-reconnects, and forwards received call
/// messages to <see cref="CallPopupService"/> on the UI thread.
/// </summary>
public class MqttCallService : IAsyncDisposable
{
    private readonly CallPopupService _popup;
    private AppSettings _settings;
    private IMqttClient? _client;
    private bool _disposed;
    private CancellationTokenSource? _reconnectCts;

    public bool IsConnected => _client?.IsConnected ?? false;
    public string Status { get; private set; } = "未连接";

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<CallMessage>? MessageReceived;

    public MqttCallService(CallPopupService popup, AppSettings settings)
    {
        _popup = popup;
        _settings = settings;
    }

    /// <summary>Swap in new settings (after the settings window saves).</summary>
    public void UpdateSettings(AppSettings settings) => _settings = settings;

    public async Task StartAsync()
    {
        await ConnectLoopAsync();
    }

    private async Task ConnectLoopAsync()
    {
        _reconnectCts?.Cancel();
        _reconnectCts = new CancellationTokenSource();
        var token = _reconnectCts.Token;

        while (!token.IsCancellationRequested && !_disposed)
        {
            var ok = await TryConnectOnceAsync();
            if (ok)
            {
                while (_client?.IsConnected == true && !token.IsCancellationRequested)
                {
                    try { await Task.Delay(1000, token); }
                    catch (TaskCanceledException) { return; }
                }
            }

            if (token.IsCancellationRequested) return;
            SetStatus("连接断开，5 秒后重连…");
            try { await Task.Delay(5000, token); }
            catch (TaskCanceledException) { return; }
        }
    }

    private async Task<bool> TryConnectOnceAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.User) || string.IsNullOrWhiteSpace(_settings.Password))
        {
            SetStatus("未配置账号或密钥");
            Logger.Info("未配置账号或密钥，MQTT 未启动");
            return false;
        }

        try
        {
            SetStatus("正在连接…");
            _client?.Dispose();
            _client = new MqttFactory().CreateMqttClient();

            var builder = new MqttClientOptionsBuilder()
                .WithTcpServer(_settings.Broker, _settings.Port)
                .WithCredentials(_settings.User, _settings.Password)
                .WithClientId($"mqttcaller-{Guid.NewGuid():N}")
                .WithCleanSession()
                .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
                .WithTimeout(TimeSpan.FromSeconds(15));

            if (_settings.UseTls)
                builder.WithTlsOptions(o => o.UseTls());

            _client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;
            _client.DisconnectedAsync += _ =>
            {
                SetStatus("连接已断开");
                return Task.CompletedTask;
            };

            await _client.ConnectAsync(builder.Build());

            var topic = _settings.FullTopic;
            await _client.SubscribeAsync(topic, MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce);
            SetStatus($"已连接 · 订阅 {topic}");
            Logger.Info($"已连接并订阅 {topic}");
            return true;
        }
        catch (Exception ex)
        {
            SetStatus($"连接失败：{ex.Message}");
            Logger.Error("MQTT 连接失败", ex);
            return false;
        }
    }

    private async Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        if (_settings.Paused) return;

        var raw = Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment);
        var msg = CallMessageParser.Parse(raw);
        Logger.Info($"收到消息: {msg.Content} (speech={msg.Speech}, repeat={msg.Repeat})");

        // Archive locally so history survives broker-side data loss.
        var willSpeak = _settings.SpeechEnabled && msg.Speech;
        ReceiveLog.Append(msg, willSpeak, msg.Repeat);

        // Receipt first: the sender should learn about delivery even if the
        // popup later fails to render.
        await PublishAckAsync(msg);

        Dispatcher.UIThread.Post(() =>
        {
            MessageReceived?.Invoke(this, msg);
            var repeat = (_settings.SpeechEnabled && msg.Speech) ? msg.Repeat : 0;
            _popup.Show(msg, repeat);
        });
    }

    /// <summary>
    /// Publish a receipt on the ack topic so the sender knows this device
    /// received the call. Payload: {"ack":true,"content":"...","ts":...,"source":"PC-NAME"}.
    /// </summary>
    private async Task PublishAckAsync(CallMessage msg)
    {
        if (!_settings.AckEnabled) return;
        var client = _client;
        if (client is null || !client.IsConnected) return;

        try
        {
            var payload = System.Text.Json.JsonSerializer.Serialize(new
            {
                ack = true,
                content = msg.Content,
                ts = DateTimeOffset.Now.ToUnixTimeMilliseconds(),
                source = Environment.MachineName
            });

            var message = new MqttApplicationMessageBuilder()
                .WithTopic(_settings.FullAckTopic)
                .WithPayload(payload)
                .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
                .Build();

            await client.PublishAsync(message);
            Logger.Info($"已回执 → {_settings.FullAckTopic}");
        }
        catch (Exception ex)
        {
            Logger.Error("回执发送失败", ex);
        }
    }

    /// <summary>Re-connect with current settings.</summary>
    public async Task RestartAsync()
    {
        _reconnectCts?.Cancel();
        if (_client is { IsConnected: true })
        {
            try { await _client.DisconnectAsync(); } catch { }
        }
        await StartAsync();
    }

    private void SetStatus(string status)
    {
        Status = status;
        Dispatcher.UIThread.Post(() => StatusChanged?.Invoke(this, status));
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _reconnectCts?.Cancel();
        if (_client is { IsConnected: true })
        {
            try { await _client.DisconnectAsync(); } catch { }
        }
        _client?.Dispose();
        _reconnectCts?.Dispose();
    }
}
