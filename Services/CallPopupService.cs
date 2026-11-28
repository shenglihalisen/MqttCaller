using Avalonia;
using Avalonia.Threading;
using StandaloneCaller.Models;
using StandaloneCaller.Views;

namespace StandaloneCaller.Services;

/// <summary>
/// Manages up to <see cref="MaxVisible"/> popups stacked on screen.
/// A new call does not cover the previous one: older popups move up (or down,
/// depending on the anchor) to make room, and the oldest is dropped once the
/// limit is exceeded.
/// Speech is queued, so simultaneous calls are all read rather than cut off.
/// </summary>
public class CallPopupService
{
    private const int MaxVisible = 5;

    private readonly CallSpeechService _speech;
    private readonly AppSettings _settings;
    private readonly List<CallPopupWindow> _windows = new();

    public CallPopupService(CallSpeechService speech, AppSettings settings)
    {
        _speech = speech;
        _settings = settings;
    }

    /// <summary>
    /// Show a call popup as the newest card. If repeat &gt; 0 the content is
    /// spoken that many times, then the card starts its countdown.
    /// </summary>
    public void Show(CallMessage message, int repeat)
    {
        Dispatcher.UIThread.Post(() => ShowCore(message, repeat));
    }

    private void ShowCore(CallMessage message, int repeat)
    {
        // Drop the oldest card when the stack is full.
        while (_windows.Count >= MaxVisible)
        {
            var oldest = _windows[0];
            _windows.RemoveAt(0);
            oldest.CloseSilently();
        }

        var win = new CallPopupWindow(_settings);
        win.SetContent(message.Content);
        win.Closed += (_, _) => OnWindowClosed(win);
        win.SizeChanged += (_, _) => Relayout();
        win.ReadyForLayout += (_, _) => Relayout();
        _windows.Add(win);
        win.Show();

        // Place after the first layout pass so Bounds.Height is known.
        Dispatcher.UIThread.Post(Relayout, DispatcherPriority.Loaded);
        Dispatcher.UIThread.Post(Relayout, DispatcherPriority.Background);

        var cts = new CancellationTokenSource();
        win.Closed += (_, _) => cts.Cancel();

        var display = TimeSpan.FromSeconds(Math.Clamp(_settings.DisplaySeconds, 3, 180));
        void StartCountdown()
        {
            if (cts.IsCancellationRequested) return;
            win.StartCountdown(display);
        }

        if (repeat > 0)
            _speech.Speak(message.Content, repeat, () => Dispatcher.UIThread.Post(StartCountdown));
        else
            StartCountdown();
    }

    private void OnWindowClosed(CallPopupWindow win)
    {
        if (_windows.Remove(win))
            Relayout();
    }

    /// <summary>
    /// Re-stack all popups: the newest sits closest to the anchor, older ones
    /// are pushed inward. With the default bottom-right anchor, older cards
    /// move upward as new ones arrive.
    /// </summary>
    public void Relayout()
    {
        if (_windows.Count == 0) return;

        var screens = _windows[0].Screens;
        var screen = screens.Primary ?? screens.All.FirstOrDefault();
        if (screen is null) return;

        var wa = screen.WorkingArea;
        var scaling = screen.Scaling <= 0 ? 1.0 : screen.Scaling;
        var margin = (int)Math.Round(16 * scaling);
        var gap = (int)Math.Round(10 * scaling);

        var anchor = (_settings.PopupPosition ?? "BottomRight").Trim();
        var stackUp = anchor != "TopCenter";   // bottom-right / center stack upward

        // Measure every card first: heights vary with content and font scaling.
        var heights = new int[_windows.Count];
        var widths = new int[_windows.Count];
        var totalH = 0;
        for (var i = 0; i < _windows.Count; i++)
        {
            var b = _windows[i].Bounds;
            heights[i] = b.Height > 0 ? (int)Math.Round(b.Height * scaling) : (int)Math.Round(180 * scaling);
            widths[i] = b.Width > 0 ? (int)Math.Round(b.Width * scaling) : (int)Math.Round(620 * scaling);
            totalH += heights[i];
        }
        totalH += gap * Math.Max(0, _windows.Count - 1);

        // cursorY is the near edge of the stack: bottom edge for upward stacks,
        // top edge for downward, or the block's bottom edge when centered.
        var cursorY = anchor switch
        {
            "TopCenter" => wa.Y + margin,
            "Center" => wa.Y + (wa.Height + totalH) / 2,
            _ => wa.Bottom - margin
        };

        // Newest is last in the list; iterate backwards so it lands nearest the
        // anchor and older ones trail behind.
        for (var i = _windows.Count - 1; i >= 0; i--)
        {
            var win = _windows[i];
            var h = heights[i];
            var w = widths[i];

            var x = anchor == "BottomRight"
                ? wa.X + wa.Width - w - margin
                : wa.X + (wa.Width - w) / 2;

            if (stackUp)
            {
                cursorY -= h;
                win.Position = new PixelPoint(x, cursorY);
                cursorY -= gap;
            }
            else
            {
                win.Position = new PixelPoint(x, cursorY);
                cursorY += h + gap;
            }
        }
    }

    /// <summary>Close every visible popup (exit / pause).</summary>
    public void CloseCurrent()
    {
        foreach (var w in _windows.ToList())
            w.CloseSilently();
        _windows.Clear();
        _speech.Cancel();
    }
}
