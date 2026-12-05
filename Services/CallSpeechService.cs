using System.Diagnostics;
using System.Speech.Synthesis;

namespace StandaloneCaller.Services;

/// <summary>
/// Speaks announcement text with a queued, cancellable queue.
///
/// Backends:
///   Windows  - System.Speech (SAPI), gives an accurate completion event.
///   macOS    - /usr/bin/say, a system tool present on every Mac.
///   Other    - silent; callbacks still fire so popups behave the same.
/// </summary>
public class CallSpeechService : IDisposable
{
    private enum Backend { None, Sapi, MacSay }

    private readonly Backend _backend;
    private readonly SpeechSynthesizer? _synth;
    private readonly Queue<Item> _queue = new();

    private int _remaining;
    private string _currentText = "";
    private Action? _onCurrentDone;
    private bool _busy;
    private Process? _sayProcess;

    private readonly record struct Item(string Text, int Times, Action? OnDone);

    public CallSpeechService()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                _synth = new SpeechSynthesizer();
                _synth.SetOutputToDefaultAudioDevice();
                _synth.SpeakCompleted += OnSapiCompleted;
                _backend = Backend.Sapi;
            }
            catch
            {
                _backend = Backend.None;
            }
        }
        else if (OperatingSystem.IsMacOS() && File.Exists("/usr/bin/say"))
        {
            _backend = Backend.MacSay;
        }
        else
        {
            _backend = Backend.None;
        }
    }

    /// <summary>True when audio playback is actually available.</summary>
    public bool IsAvailable => _backend != Backend.None;

    /// <summary>
    /// Queue text to be spoken <paramref name="times"/> times, then invoke
    /// <paramref name="onDone"/>.
    /// </summary>
    public void Speak(string text, int times, Action? onDone)
    {
        if (string.IsNullOrWhiteSpace(text) || times <= 0 || _backend == Backend.None)
        {
            onDone?.Invoke();
            return;
        }

        _queue.Enqueue(new Item(text, times, onDone));
        if (!_busy) StartNext();
    }

    private void StartNext()
    {
        if (_queue.Count == 0)
        {
            _busy = false;
            return;
        }

        var item = _queue.Dequeue();
        _busy = true;
        _currentText = item.Text;
        _remaining = item.Times;
        _onCurrentDone = item.OnDone;

        SpeakOnce(item.Text);
    }

    private void SpeakOnce(string text)
    {
        try
        {
            if (_backend == Backend.Sapi)
            {
                _synth!.SpeakAsync(text);
            }
            else if (_backend == Backend.MacSay)
            {
                StartMacSay(text);
            }
            else
            {
                FinishCurrent();
            }
        }
        catch
        {
            // Synthesis unavailable: still honour the callback.
            FinishCurrent();
        }
    }

    // ---------- macOS ----------
    private void StartMacSay(string text)
    {
        var psi = new ProcessStartInfo("/usr/bin/say")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // ArgumentList handles quoting/escaping correctly for arbitrary text.
        psi.ArgumentList.Add(text);

        var p = Process.Start(psi);
        if (p is null)
        {
            FinishCurrent();
            return;
        }

        _sayProcess = p;
        p.EnableRaisingEvents = true;
        p.Exited += (_, _) =>
        {
            try { p.Dispose(); } catch { }
            OnUtteranceDone();
        };
    }

    // ---------- Windows SAPI ----------
    private void OnSapiCompleted(object? sender, SpeakCompletedEventArgs e) => OnUtteranceDone();

    /// <summary>One utterance finished; either repeat or move to the next item.</summary>
    private void OnUtteranceDone()
    {
        if (!_busy) return;

        _remaining--;
        if (_remaining > 0)
            SpeakOnce(_currentText);
        else
            FinishCurrent();
    }

    private void FinishCurrent()
    {
        var done = _onCurrentDone;
        _onCurrentDone = null;
        _remaining = 0;
        done?.Invoke();
        StartNext();
    }

    /// <summary>Drop everything queued and stop the current utterance.</summary>
    public void Cancel()
    {
        _queue.Clear();
        _busy = false;
        _remaining = 0;
        _onCurrentDone = null;

        try
        {
            if (_backend == Backend.Sapi) _synth?.SpeakAsyncCancelAll();
            else if (_backend == Backend.MacSay) _sayProcess?.Kill();
        }
        catch { }
    }

    public void SetVolume(int volume)
    {
        if (_synth is not null) _synth.Volume = Math.Clamp(volume, 0, 100);
    }

    public void Dispose()
    {
        Cancel();
        if (_synth is not null)
        {
            _synth.SpeakCompleted -= OnSapiCompleted;
            _synth.Dispose();
        }
        try { _sayProcess?.Dispose(); } catch { }
    }
}
