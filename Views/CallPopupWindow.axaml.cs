using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using StandaloneCaller.Models;
using StandaloneCaller.Services;
using System.Globalization;

namespace StandaloneCaller.Views;

/// <summary>
/// Standalone call notification popup, anchored to a screen corner/edge.
/// Shows a countdown bar and closes when time runs out or the user clicks X.
/// </summary>
public partial class CallPopupWindow : Window
{
    /// <summary>Overflow below this many pixels is left alone (no jitter for rounding).</summary>
    private const double MinMarqueeOverflow = 12;

    /// <summary>Frames to hold at the end of the run before wrapping (30ms each).</summary>
    private const int PauseFramesAtEnd = 40;

    private DispatcherTimer? _countdownTimer;
    private DispatcherTimer? _marqueeTimer;
    private Action? _onClosed;
    private DateTime _deadline;
    private TimeSpan _total;
    private readonly AppSettings _settings;

    private double _marqueeOffset;
    private double _marqueeMax;
    private int _marqueePauseFrames;
    private double _lastLayoutWidth;

    public CallPopupWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>
    /// Raised once the window has a real size, so the service can stack it
    /// accurately instead of guessing its height.
    /// </summary>
    public event EventHandler? ReadyForLayout;

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        ApplyAppearance();
        PositionOnScreen();   // initial guess; the service re-stacks all popups afterwards
        _lastLayoutWidth = Width;
        SizeChanged += OnPopupSizeChanged;

        Dispatcher.UIThread.Post(SetupMarquee, DispatcherPriority.Background);

        // Report the measured size so stacking uses real heights, not estimates.
        Dispatcher.UIThread.Post(() => ReadyForLayout?.Invoke(this, EventArgs.Empty),
            DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Recompute the scroll range when the card width actually changes (screen
    /// resize, adaptive width), but ignore no-op size notifications.
    /// </summary>
    private void OnPopupSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (Math.Abs(e.NewSize.Width - _lastLayoutWidth) < 1) return;
        _lastLayoutWidth = e.NewSize.Width;
        Dispatcher.UIThread.Post(SetupMarquee, DispatcherPriority.Background);
    }

    /// <summary>
    /// Close without running the countdown callback. Used when a popup is
    /// evicted from the stack or the app exits.
    /// </summary>
    public void CloseSilently()
    {
        _countdownTimer?.Stop();
        _marqueeTimer?.Stop();
        _onClosed = null;
        Close();
    }

    private void ApplyAppearance()
    {
        // Fit the popup width to the screen so it never overflows on small displays.
        var screen = Screens.Primary ?? Screens.All.FirstOrDefault();
        if (screen is not null && screen.Scaling > 0)
        {
            var maxW = screen.WorkingArea.Width / screen.Scaling * 0.92;
            if (Width > maxW) Width = Math.Max(320, maxW);
        }

        var op = Math.Clamp(_settings.Opacity, 0.3, 1.0);

        // Fade only the card background, not the whole window: applying
        // Window.Opacity would fade the text too and make it unreadable.
        if (RootBorder.Background is Avalonia.Media.ISolidColorBrush sb)
            RootBorder.Background = new Avalonia.Media.SolidColorBrush(sb.Color, op);
        else
            Opacity = op; // fallback if the theme brush isn't a solid color

        var radius = Math.Clamp(_settings.CornerRadius, 0, 32);
        RootBorder.CornerRadius = new CornerRadius(radius);
        IconBorder.CornerRadius = new CornerRadius(Math.Max(4, radius - 2));
    }

    /// <summary>
    /// Place the popup according to the configured anchor:
    /// BottomRight (default), TopCenter, or Center.
    /// Avalonia Position is in physical pixels; Bounds in logical units.
    /// </summary>
    private void PositionOnScreen()
    {
        var screen = Screens.Primary ?? Screens.All.FirstOrDefault();
        if (screen is null) return;

        var wa = screen.WorkingArea;
        var scaling = screen.Scaling;
        var w = (int)Math.Round(Bounds.Width * scaling);
        var h = (int)Math.Round(Bounds.Height * scaling);
        var margin = (int)Math.Round(16 * scaling);

        int x, y;
        switch ((_settings.PopupPosition ?? "BottomRight").Trim())
        {
            case "TopCenter":
                x = wa.X + (wa.Width - w) / 2;
                y = wa.Y + margin;
                break;
            case "Center":
                x = wa.X + (wa.Width - w) / 2;
                y = wa.Y + (wa.Height - h) / 2;
                break;
            default: // BottomRight
                x = wa.X + wa.Width - w - margin;
                y = wa.Y + wa.Height - h - margin;
                break;
        }

        // Clamp inside the working area so it never lands off-screen.
        x = Math.Max(wa.X, Math.Min(x, wa.X + wa.Width - w));
        y = Math.Max(wa.Y, Math.Min(y, wa.Y + wa.Height - h));
        Position = new PixelPoint(x, y);
    }

    public void SetContent(string text) => ContentText.Text = text;

    /// <summary>
    /// One-way marquee: only scrolls when the text is wider than the viewport.
    ///
    /// Width used to be estimated from character counts. A few pixels of
    /// estimation error then produced a tiny scroll range, so the offset hit
    /// the end within 2-3 frames and reset to zero — the text visibly jittered.
    /// Now the width is measured properly, small overflows are not animated at
    /// all, and the end of the run pauses briefly before wrapping.
    /// </summary>
    private void SetupMarquee()
    {
        _marqueeTimer?.Stop();
        _marqueeTimer = null;
        _marqueeOffset = 0;
        _marqueePauseFrames = 0;
        MarqueeViewport.Offset = new Vector(0, 0);

        var s = ContentText.Text ?? "";
        if (s.Length == 0) return;

        var textW = MeasureTextWidth(s);
        var viewW = MarqueeViewport.Bounds.Width;
        if (viewW <= 1) viewW = Width > 0 ? Math.Max(200, Width - 80) : 400;

        _marqueeMax = Math.Max(0, textW - viewW);
        if (_marqueeMax <= MinMarqueeOverflow) return;

        _marqueeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _marqueeTimer.Tick += (_, _) =>
        {
            if (_marqueeOffset >= _marqueeMax)
            {
                // Hold at the end so wrapping back is not a jarring jump.
                if (++_marqueePauseFrames < PauseFramesAtEnd) return;
                _marqueeOffset = 0;
                _marqueePauseFrames = 0;
            }
            else
            {
                _marqueeOffset += 1.5;
                if (_marqueeOffset > _marqueeMax) _marqueeOffset = _marqueeMax;
            }
            MarqueeViewport.Offset = new Vector(_marqueeOffset, 0);
        };
        _marqueeTimer.Start();
    }

    /// <summary>Measure the rendered text width using the control's own font.</summary>
    private double MeasureTextWidth(string text)
    {
        try
        {
            var ft = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(ContentText.FontFamily, ContentText.FontStyle, ContentText.FontWeight),
                ContentText.FontSize,
                Brushes.Black);
            return ft.Width;
        }
        catch
        {
            // Fallback estimate if the platform cannot build a FormattedText.
            return text.Sum(c => c > 0x7F ? ContentText.FontSize : ContentText.FontSize * 0.55);
        }
    }

    /// <summary>
    /// Start the countdown bar; closes the window and invokes onClosed when done.
    /// </summary>
    public void StartCountdown(TimeSpan duration, Action? onClosed = null)
    {
        _onClosed = onClosed;
        _total = duration <= TimeSpan.Zero ? TimeSpan.FromSeconds(1) : duration;
        _deadline = DateTime.Now + _total;

        _countdownTimer?.Stop();
        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _countdownTimer.Tick += OnCountdownTick;
        CountdownBar.Value = 100;
        _countdownTimer.Start();
    }

    private void OnCountdownTick(object? sender, EventArgs e)
    {
        var remaining = _deadline - DateTime.Now;
        if (remaining <= TimeSpan.Zero)
        {
            CloseNow();
            return;
        }
        CountdownBar.Value = 100.0 * remaining.TotalMilliseconds / _total.TotalMilliseconds;
    }

    private void CloseButton_OnClick(object? sender, RoutedEventArgs e) => CloseNow();

    private void CloseNow()
    {
        _countdownTimer?.Stop();
        _marqueeTimer?.Stop();
        var callback = _onClosed;
        _onClosed = null;
        callback?.Invoke();
        Close();
    }
}
