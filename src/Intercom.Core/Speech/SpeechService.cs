namespace Intercom.Speech;

/// <summary>Speaks text with the Kokoro voice, or with the Windows voice when
/// Kokoro cannot. New text replaces the text that is spoken now.</summary>
public sealed class SpeechService : IDisposable
{
    public static readonly TimeSpan DefaultIdleTime = TimeSpan.FromMinutes(2);

    readonly ISpeechEngine _kokoro;
    readonly ISpeechEngine _windows;
    readonly ISpeechPlayer _player;
    readonly TimeSpan _idleTime;
    readonly ITimer _idleTimer;
    readonly SemaphoreSlim _engineGate = new(1, 1);
    readonly object _playerGate = new();
    CancellationTokenSource _current = new();

    public SpeechService(ISpeechEngine kokoro, ISpeechEngine windows, ISpeechPlayer player,
        TimeSpan? idleTime = null, TimeProvider? timeProvider = null)
    {
        _kokoro = kokoro;
        _windows = windows;
        _player = player;
        _idleTime = idleTime ?? DefaultIdleTime;
        _idleTimer = (timeProvider ?? TimeProvider.System).CreateTimer(
            _ => UnloadIfIdle(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Raised with the type name of the error only, because the text
    /// of a conversation must not go into a log (ADR-0005).</summary>
    public event Action<string>? EngineFailed;

    /// <summary>Completes when all the speech is prepared or replaced. It does
    /// not throw when an engine fails.</summary>
    public async Task SpeakAsync(string text, string? voiceId)
    {
        var cancellationToken = Restart();
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            await _engineGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try { await SpeakPartsAsync(text, SpeechVoice.FindOrDefault(voiceId), cancellationToken).ConfigureAwait(false); }
            finally
            {
                _engineGate.Release();
                _idleTimer.Change(_idleTime, Timeout.InfiniteTimeSpan);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Newer text or Stop replaced this text.
        }
    }

    public void Stop() => Restart();

    async Task SpeakPartsAsync(string text, SpeechVoice voice, CancellationToken cancellationToken)
    {
        var speakable = SpeechText.RemoveUnspeakable(text);
        var useKokoro = voice.Id != SpeechVoice.WindowsId && SpeechText.IsSuitableForEnglishVoice(speakable);
        foreach (var part in SpeechText.SplitIntoParts(useKokoro ? speakable : text))
        {
            var wav = useKokoro ? await TrySynthesizeAsync(_kokoro, part, voice, cancellationToken).ConfigureAwait(false) : null;
            useKokoro = wav is not null;
            wav ??= await TrySynthesizeAsync(_windows, part, voice, cancellationToken).ConfigureAwait(false);
            if (wav is null) return;
            Play(wav, cancellationToken);
        }
    }

    async Task<byte[]?> TrySynthesizeAsync(ISpeechEngine engine, string part, SpeechVoice voice, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try { return await engine.SynthesizeAsync(part, voice.Id, cancellationToken).ConfigureAwait(false); }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            EngineFailed?.Invoke(ex.GetType().Name);
            return null;
        }
    }

    CancellationToken Restart()
    {
        lock (_playerGate)
        {
            _current.Cancel();
            _current.Dispose();
            _current = new CancellationTokenSource();
            _player.Stop();
            return _current.Token;
        }
    }

    void Play(byte[] wav, CancellationToken cancellationToken)
    {
        lock (_playerGate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _player.Enqueue(wav);
        }
    }

    void UnloadIfIdle()
    {
        // When an engine is in use, the timer starts again after that speech.
        if (!_engineGate.Wait(0)) return;
        try { _kokoro.Unload(); }
        finally { _engineGate.Release(); }
    }

    public void Dispose()
    {
        _idleTimer.Dispose();
        Stop();
        _player.Dispose();
        _kokoro.Dispose();
        _windows.Dispose();
    }
}
