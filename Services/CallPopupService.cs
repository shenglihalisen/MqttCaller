using Avalonia.Threading;
using StandaloneCaller.Models;
using StandaloneCaller.Views;

namespace StandaloneCaller.Services;

/// <summary>
/// Coordinates popup display, speech, and auto-close.
/// A new call replaces the currently displayed one.
/// The countdown starts after speech finishes; with speech off it starts at once.
/// The shared <see cref="AppSettings"/> instance is mutated in place by the
/// settings window, so no reference swapping is needed.
/// </summary>
public class CallPopupService
{
    private readonly CallSpeechService _speech;
    private readonly AppSettings _settings;
    private CallPopupWindow? _window;
    private CancellationTokenSource? _sessionCts;

    public CallPopupService(CallSpeechService speech, AppSettings settings)
    {
        _speech = speech;
        _settings = settings;
    }

    /// <summary>
    /// Show a call popup. If repeat &gt; 0, speak the content that many times,
    /// then start the countdown. If repeat is 0, countdown starts immediately.
    /// </summary>
    public void Show(CallMessage message, int repeat)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _sessionCts?.Cancel();
            _speech.Cancel();
            _window?.Close();
            _window = null;

            var win = new CallPopupWindow(_settings);
            win.SetContent(message.Content);
            _window = win;
            win.Show();

            var cts = new CancellationTokenSource();
            _sessionCts = cts;

            var display = TimeSpan.FromSeconds(Math.Clamp(_settings.DisplaySeconds, 3, 300));
            var startCountdown = () =>
            {
                if (cts.IsCancellationRequested) return;
                win.StartCountdown(display, () => CloseWindow(win, cts));
            };

            if (repeat > 0)
                _speech.Speak(message.Content, repeat, () => Dispatcher.UIThread.Post(startCountdown));
            else
                startCountdown();
        });
    }

    /// <summary>Proactively close any visible popup (e.g. on exit or pause).</summary>
    public void CloseCurrent()
    {
        _sessionCts?.Cancel();
        _speech.Cancel();
        _window?.Close();
        _window = null;
    }

    private void CloseWindow(CallPopupWindow win, CancellationTokenSource cts)
    {
        if (cts.IsCancellationRequested) return;
        cts.Cancel();
        _speech.Cancel();
        win.Close();
        if (ReferenceEquals(_window, win))
            _window = null;
    }
}
