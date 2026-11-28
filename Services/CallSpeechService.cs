using System.Speech.Synthesis;

namespace StandaloneCaller.Services;

/// <summary>
/// Speaks a message N times using Windows SAPI, with an accurate completion
/// callback so the popup can start its countdown right when speech ends.
/// </summary>
public class CallSpeechService : IDisposable
{
    private readonly SpeechSynthesizer _synth;
    private int _remaining;
    private string _currentText = "";
    private Action? _onAllDone;

    public CallSpeechService()
    {
        _synth = new SpeechSynthesizer();
        try { _synth.SetOutputToDefaultAudioDevice(); } catch { /* no audio device */ }
        _synth.SpeakCompleted += OnSpeakCompleted;
    }

    /// <summary>
    /// Speak text <paramref name="times"/> times, then invoke <paramref name="onDone"/>.
    /// </summary>
    public void Speak(string text, int times, Action? onDone)
    {
        if (string.IsNullOrWhiteSpace(text) || times <= 0)
        {
            onDone?.Invoke();
            return;
        }

        Cancel();
        _currentText = text;
        _remaining = times;
        _onAllDone = onDone;
        try { _synth.SpeakAsync(text); }
        catch { onDone?.Invoke(); }
    }

    private void OnSpeakCompleted(object? sender, SpeakCompletedEventArgs e)
    {
        if (_remaining <= 0) return;
        _remaining--;
        if (_remaining > 0)
        {
            try { _synth.SpeakAsync(_currentText); }
            catch { InvokeDone(); }
        }
        else
        {
            InvokeDone();
        }
    }

    private void InvokeDone()
    {
        var done = _onAllDone;
        _onAllDone = null;
        done?.Invoke();
    }

    public void Cancel()
    {
        _remaining = 0;
        _onAllDone = null;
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
