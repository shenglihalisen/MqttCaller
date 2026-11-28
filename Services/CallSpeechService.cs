using System.Speech.Synthesis;

namespace StandaloneCaller.Services;

/// <summary>
/// Speaks messages using Windows SAPI. Calls are queued so that several
/// announcements arriving at once are all read out instead of cutting each
/// other off. The completion callback fires when that item's repeats finish.
/// </summary>
public class CallSpeechService : IDisposable
{
    private readonly SpeechSynthesizer _synth;
    private readonly Queue<Item> _queue = new();

    private int _remaining;
    private string _currentText = "";
    private Action? _onCurrentDone;
    private bool _busy;

    private readonly record struct Item(string Text, int Times, Action? OnDone);

    public CallSpeechService()
    {
        _synth = new SpeechSynthesizer();
        try { _synth.SetOutputToDefaultAudioDevice(); } catch { /* no audio device */ }
        _synth.SpeakCompleted += OnSpeakCompleted;
    }

    /// <summary>
    /// Queue text to be spoken <paramref name="times"/> times, then invoke
    /// <paramref name="onDone"/>.
    /// </summary>
    public void Speak(string text, int times, Action? onDone)
    {
        if (string.IsNullOrWhiteSpace(text) || times <= 0)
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

        try { _synth.SpeakAsync(item.Text); }
        catch
        {
            // Synthesis unavailable: still honour the callback.
            FinishCurrent();
        }
    }

    private void OnSpeakCompleted(object? sender, SpeakCompletedEventArgs e)
    {
        if (!_busy) return;

        _remaining--;
        if (_remaining > 0)
        {
            try { _synth.SpeakAsync(_currentText); }
            catch { FinishCurrent(); }
        }
        else
        {
            FinishCurrent();
        }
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
        try { _synth.SpeakAsyncCancelAll(); } catch { }
    }

    public void SetVolume(int volume) => _synth.Volume = Math.Clamp(volume, 0, 100);

    public void Dispose()
    {
        Cancel();
        _synth.SpeakCompleted -= OnSpeakCompleted;
        _synth.Dispose();
    }
}
